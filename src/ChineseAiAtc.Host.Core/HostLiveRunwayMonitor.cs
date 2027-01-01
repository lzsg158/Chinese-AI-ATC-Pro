using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Nonblocking, session-bound observation for the default traffic view.
/// Loads a complete simulator facility via the shared native query; the
/// independently reviewed clearance source is deliberately not attached.
/// All calls are serialized by the host UI thread.
/// </summary>
public sealed class HostLiveRunwayMonitor
{
    private sealed record Scope(Guid Process, ulong Generation, ulong Flight,
        string RecordId, string Icao, string Region);

    // Display-only, project-selected thresholds; not a real-world separation
    // standard or an operational approval policy.
    private static readonly RunwayOccupancyPolicy DisplayPolicy = new(5, 2, 5, 3, 15, 150);
    private readonly Func<string, CancellationToken, Task<HostAirportFacilityGeometryResult>> _load;
    private readonly RunwayOccupancyEvaluator _evaluator = new();
    private Scope? _scope;
    private Task<HostAirportFacilityGeometryResult>? _pending;
    private CancellationTokenSource? _request;
    private ObservedRunwayFacility? _facility;
    private DateTimeOffset _nextRequest;
    private DateTimeOffset _observedAt;

    public HostLiveRunwayMonitor(Func<string, CancellationToken, Task<HostAirportFacilityGeometryResult>> load)
        => _load = load ?? throw new ArgumentNullException(nameof(load));

    public sealed record View(string Message, IReadOnlyList<RunwayOccupancyAssessment> Assessments);

    public View Observe(BridgeDiagnosticSnapshot? bridge, HostCurrentAirportObservation? airport, DateTimeOffset now)
    {
        var scope = ReadScope(bridge, airport, now);
        if (scope is null)
        {
            Clear();
            return new("跑道观察：等待同航班新鲜遥测与明确机场识别。", []);
        }
        if (scope != _scope)
        {
            Clear();
            _scope = scope;
        }

        if (_pending is { IsCompleted: true } pending)
        {
            _pending = null;
            _request?.Dispose();
            _request = null;
            _facility = null;
            try
            {
                var result = pending.GetAwaiter().GetResult();
                if (result.Succeeded && result.Ident == scope.Icao
                    && result.ObservedRunways is { } facility
                    && string.Equals(facility.Icao, scope.Icao, StringComparison.Ordinal)
                    && string.Equals(facility.Region, scope.Region, StringComparison.OrdinalIgnoreCase))
                {
                    _facility = facility;
                    _observedAt = now;
                }
            }
            catch (Exception)
            {
                // A failed SDK query can only produce unknown observation.
                // Keep the retry time below; never use an earlier airport.
            }
            _nextRequest = now.AddSeconds(_facility is null ? 15 : 60);
        }

        // Geometry is stable only within the bounded load period and exact
        // flight/airport scope. The cache itself has its own invalidation
        // and expiry. No old geometry is labelled current during a refresh.
        if (_facility is not null && (now < _observedAt || now >= _nextRequest))
        {
            if (now < _observedAt) _nextRequest = now;
            _facility = null;
        }

        if (_facility is null && _pending is null && now >= _nextRequest)
        {
            _request = new CancellationTokenSource();
            _nextRequest = now.AddSeconds(15);
            try { _pending = _load(scope.Icao, _request.Token); }
            catch (Exception)
            {
                _request.Dispose();
                _request = null;
            }
        }
        if (_facility is null)
            return new(_pending is not null
                ? $"跑道观察：正在读取 {scope.Icao} 的实际场景跑道…"
                : $"跑道观察：{scope.Icao} 设施不可用，等待重新读取。", []);

        var assessments = _evaluator.EvaluateObserved(_facility, scope.Process, scope.Generation,
            scope.Flight, scope.RecordId, bridge!.Telemetry, bridge.Traffic, DisplayPolicy);
        string Format(RunwayOccupancyAssessment assessment)
        {
            string label = assessment.PhysicalRunway ?? "跑道";
            if (assessment.Status == RunwayObservationStatus.Unknown)
                return $"{label} 未知（{UnknownReason(assessment.Reason)}）";
            if (assessment.Status == RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet)
                return $"{label} 当前枚举未见占用";
            var own = assessment.AircraftInRunwayArea.Count(c => c.IsUserAircraft);
            var other = assessment.AircraftInRunwayArea.Count - own;
            return $"{label} {(assessment.Status == RunwayObservationStatus.AircraftOnRunway ? "跑道范围有飞机" : "跑道低空有飞机")}：本机 {own}，其他 {other}";
        }
        return new($"跑道观察 {scope.Icao}：{string.Join("；", assessments.Select(Format))}。"
            + "仅当前模拟器飞机枚举；不覆盖地面车辆/未枚举目标，不是空闲或许可证明。", assessments);
    }

    public void Clear()
    {
        var pending = _pending;
        var request = _request;
        _pending = null;
        _request = null;
        _scope = null;
        _facility = null;
        _observedAt = default;
        _nextRequest = default;
        if (request is not null)
        {
            request.Cancel();
            if (pending is null) request.Dispose();
            else _ = pending.ContinueWith(task =>
            {
                _ = task.Exception; // observe fault from an abandoned request
                request.Dispose();
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }

    private static Scope? ReadScope(BridgeDiagnosticSnapshot? bridge, HostCurrentAirportObservation? airport,
        DateTimeOffset now)
    {
        if (bridge is not { IsConnected: true, Telemetry: { } telemetry }
            || bridge.ProcessInstance == Guid.Empty || telemetry.ProcessInstance != bridge.ProcessInstance
            || telemetry.Generation == 0 || telemetry.Sequence == 0
            || telemetry.CurrentAgeSeconds is not (>= 0 and <= 2)
            || airport is not { IsIdentified: true, AirportRecordId: { Length: > 0 } record,
                MatchedIcao: { Length: > 0 } icao, MatchedRegion: { Length: > 0 } region }
            || now < airport.EvaluatedAtUtc || now - airport.EvaluatedAtUtc > HostCurrentAirportWorkspace.DefaultMaxTelemetryAge
            || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var flight))
            return null;
        return new(bridge.ProcessInstance, telemetry.Generation, flight, record, icao.Trim().ToUpperInvariant(), region.Trim());
    }

    private static string UnknownReason(RunwayOccupancyEvaluationReason reason) => reason switch
    {
        RunwayOccupancyEvaluationReason.TrafficSnapshotUnavailable => "缺少交通",
        RunwayOccupancyEvaluationReason.TrafficSnapshotIncomplete => "交通枚举不完整",
        RunwayOccupancyEvaluationReason.TrafficSnapshotStale or RunwayOccupancyEvaluationReason.UserTelemetryStale
            or RunwayOccupancyEvaluationReason.SampleTimeMisaligned => "观测已过期或时间不一致",
        RunwayOccupancyEvaluationReason.TrafficCoverageInsufficient => "交通范围未覆盖整条跑道",
        RunwayOccupancyEvaluationReason.TelemetryBindingMismatch => "航班或连接不一致",
        RunwayOccupancyEvaluationReason.RunwayAmbiguous or RunwayOccupancyEvaluationReason.RunwayDesignationInvalid
            or RunwayOccupancyEvaluationReason.RunwayGeometryInvalid or RunwayOccupancyEvaluationReason.RunwayDataIncomplete
            => "跑道标识或几何无效",
        _ => "观测证据不足"
    };
}
