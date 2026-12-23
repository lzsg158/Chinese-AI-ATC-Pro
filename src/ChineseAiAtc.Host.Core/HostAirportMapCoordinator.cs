using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// MOD-09 host entry: map view (R05.01), scenery identification
/// (R05.02) and geometry recalculation (R05.09) bound to a live
/// session. Session/trust/takeover gates first, host clock for time,
/// then Core <see cref="AirportMapService"/>. Manual requests through
/// this same coordinator remain available during pilot takeover.
/// WPF rendering is not wired yet; nothing is drawn by this entry.
/// </summary>
public sealed class HostAirportMapCoordinator
{
    private const int MaxAuditEvents = 512;
    private readonly HostSessionWorkspace _workspace;
    private readonly AirportMapService _service;
    private readonly Func<DateTimeOffset> _clock;
    private readonly HashSet<string> _takeover = new(StringComparer.Ordinal);
    private readonly List<HostAirportMapAuditEvent> _audit = [];

    public HostAirportMapCoordinator(HostSessionWorkspace workspace,
        AirportMapOptions? options = null, Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _service = new AirportMapService(options);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public IReadOnlyList<HostAirportMapAuditEvent> AuditEvents => _audit.ToArray();

    public void SetPilotTakeover(string? aircraftKey, bool takeover)
    {
        var key = RequireKey(aircraftKey);
        if (takeover) _takeover.Add(key); else _takeover.Remove(key);
        Audit(key, takeover ? "PilotTakeover" : "PilotTakeoverReleased",
            takeover ? "飞行员已接管，自动机场地图更新停止。" : "飞行员接管解除。");
    }

    public bool IsPilotTakeoverActive(string? aircraftKey) =>
        _takeover.Contains(RequireKey(aircraftKey));

    public HostAirportMapResult ObserveMap(string? aircraftKey, HostAirportMapUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator) =>
        Gate(aircraftKey, trust, manual: false) is { } reject ? reject
        : Map(NormalizeKey(aircraftKey)!, update, manual: false);

    public HostAirportMapResult RequestManualMap(string? aircraftKey, HostAirportMapUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.OperatorConfirmed) =>
        Gate(aircraftKey, trust, manual: true) is { } reject ? reject
        : Map(NormalizeKey(aircraftKey)!, update, manual: true);

    public HostAirportMapResult ObserveScenery(string? aircraftKey, HostSceneryUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (Gate(aircraftKey, trust, manual: false) is { } reject) return reject;
        var key = NormalizeKey(aircraftKey)!;
        var result = _service.IdentifyScenery(new SceneryIdentificationRequest
        {
            AirportRecordId = update.AirportRecordId,
            EvaluationTimeUtc = _clock(),
            Observations = update.Observations,
            ObservationSetComplete = update.ObservationSetComplete
        });
        Audit(key, "SceneryIdentification", result.ChineseText);
        return new()
        {
            Status = result.Status switch
            {
                AirportMapStatus.Accepted => HostAirportMapStatus.Accepted,
                AirportMapStatus.Degraded => HostAirportMapStatus.Degraded,
                _ => HostAirportMapStatus.Rejected
            },
            AircraftKey = key,
            Scenery = result,
            Message = result.ChineseText.Length > 0 ? result.ChineseText
                : string.Join("；", result.Issues.Select(i => i.Message))
        };
    }

    public HostAirportMapResult RequestGeometryRecalculation(string? aircraftKey,
        GeometryRecalculationRequest request,
        AircraftObservationTrust trust = AircraftObservationTrust.OperatorConfirmed)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Gate(aircraftKey, trust, manual: true) is { } reject) return reject;
        var key = NormalizeKey(aircraftKey)!;
        var result = _service.Recalculate(request with { EvaluationTimeUtc = _clock() });
        Audit(key, "GeometryRecalculation", result.ChineseText);
        return new()
        {
            Status = result.Status == GeometryRecalculationStatus.Recalculated
                ? HostAirportMapStatus.ManualAccepted
                : result.Status == GeometryRecalculationStatus.KeptPreviousStale
                    ? HostAirportMapStatus.ManualDegraded
                    : HostAirportMapStatus.Rejected,
            AircraftKey = key,
            Recalculation = result,
            Message = result.ChineseText.Length > 0 ? result.ChineseText
                : string.Join("；", result.Issues.Select(i => i.Message))
        };
    }

    private HostAirportMapResult Map(string key, HostAirportMapUpdate update, bool manual)
    {
        ArgumentNullException.ThrowIfNull(update);
        var result = _service.BuildMapView(new AirportMapViewRequest
        {
            AirportRecordId = update.AirportRecordId,
            EvaluationTimeUtc = _clock(),
            Features = update.Features,
            FeatureSetComplete = update.FeatureSetComplete,
            VisibleLayers = update.VisibleLayers,
            ZoomLevel = update.ZoomLevel,
            CenterEastMm = update.CenterEastMm,
            CenterNorthMm = update.CenterNorthMm
        });
        Audit(key, manual ? "ManualAirportMap" : "AirportMap", result.ChineseText);
        return new()
        {
            Status = result.Status switch
            {
                AirportMapStatus.Accepted => manual
                    ? HostAirportMapStatus.ManualAccepted : HostAirportMapStatus.Accepted,
                AirportMapStatus.Degraded => manual
                    ? HostAirportMapStatus.ManualDegraded : HostAirportMapStatus.Degraded,
                _ => HostAirportMapStatus.Rejected
            },
            AircraftKey = key,
            Map = result,
            Message = result.ChineseText.Length > 0 ? result.ChineseText
                : string.Join("；", result.Issues.Select(i => i.Message))
        };
    }

    private HostAirportMapResult? Gate(string? aircraftKey,
        AircraftObservationTrust trust, bool manual)
    {
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，机场地图未应用。");
        if (_workspace.GetSummary(key) is null)
            return Reject(key, "未找到航空器会话，机场地图未应用。");
        if (trust is not (AircraftObservationTrust.TrustedSimulator
            or AircraftObservationTrust.OperatorConfirmed))
        {
            Audit(key, "AirportMapRejected", "观测来源不可信，机场地图未应用。");
            return Reject(key, "观测来源不可信，机场地图未应用。");
        }
        if (!manual && _takeover.Contains(key))
        {
            Audit(key, "AirportMapRejected", "飞行员接管中，自动机场地图更新停止。");
            return Reject(key, "飞行员接管中，自动机场地图更新停止，不覆盖人工决定。");
        }
        return null;
    }

    private static string? NormalizeKey(string? k) =>
        string.IsNullOrWhiteSpace(k?.Trim()) ? null : k.Trim();
    private static string RequireKey(string? k) => NormalizeKey(k)
        ?? throw new ArgumentException("Aircraft key is required.", nameof(k));

    private void Audit(string key, string kind, string message)
    {
        _audit.Add(new() { Timestamp = _clock(), AircraftKey = key, Kind = kind, Message = message });
        if (_audit.Count > MaxAuditEvents) _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
    }

    private static HostAirportMapResult Reject(string key, string message) =>
        new() { Status = HostAirportMapStatus.Rejected, AircraftKey = key, Message = message };
}
