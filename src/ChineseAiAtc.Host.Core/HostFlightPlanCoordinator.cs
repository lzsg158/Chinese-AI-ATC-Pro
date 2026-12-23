using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum HostFlightPlanStatus { Rejected, Accepted }

public sealed record HostFlightPlanResult
{
    public HostFlightPlanStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public SimBriefPlanResult? Plan { get; init; }
    public AiracCompatibilityResult? Airac { get; init; }
    public AircraftCompatibilityResult? Aircraft { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool IsAccepted => Status == HostFlightPlanStatus.Accepted;
}

public sealed record HostFlightPlanAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    /// <summary>Audit text never contains credential material, only references.</summary>
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// MOD-12/14/15 host entry bound to a live session: SimBrief offline plan
/// parsing, AIRAC compatibility and aircraft capability degradation.
/// No SimBrief network, no licence bypass; audit carries no secrets.
/// </summary>
public sealed class HostFlightPlanCoordinator
{
    private const int MaxAuditEvents = 512;
    private readonly HostSessionWorkspace _workspace;
    private readonly SimBriefPlanParser _parser = new();
    private readonly AiracCompatibilityEvaluator _airac = new();
    private readonly AircraftCompatibilityEvaluator _aircraft = new();
    private readonly Func<DateTimeOffset> _clock;
    private readonly List<HostFlightPlanAuditEvent> _audit = [];

    public HostFlightPlanCoordinator(HostSessionWorkspace workspace,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    private readonly object _auditGate = new();
    public IReadOnlyList<HostFlightPlanAuditEvent> AuditEvents
    { get { lock (_auditGate) return _audit.ToArray(); } }

    /// <summary>Fetch for the selected session, rejecting stale session results.
    /// Accepted means preview only, not active plan, clearance or COM change.</summary>
    public async Task<HostFlightPlanResult> FetchSimBriefPlanAsync(string? aircraftKey,
        string? username, bool consent, CancellationToken cancellationToken = default)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var session = _workspace.GetSummary(key)!;
        var plan = await new SimBriefLatestPlanProvider().FetchAsync(username, consent, cancellationToken);
        if (_workspace.GetSummary(key)?.SessionId != session.SessionId || cancellationToken.IsCancellationRequested)
            return new() { Status = HostFlightPlanStatus.Rejected, AircraftKey = key,
                Message = "航空器会话已改变或请求取消，未应用计划。" };
        Audit(key, plan.IsAccepted ? "SimBriefPreviewFetched" : "SimBriefFetchRejected", plan.Message);
        return new() { AircraftKey = key, Plan = plan, Message = plan.Message,
            Status = plan.IsAccepted ? HostFlightPlanStatus.Accepted : HostFlightPlanStatus.Rejected };
    }

    public HostFlightPlanResult ImportSimBriefPlan(string? aircraftKey,
        SimBriefAuthorization? authorization, SimBriefPlanPayload? payload)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var plan = _parser.Parse(authorization, payload, _clock());
        Audit(key, plan.IsAccepted ? "SimBriefPlanParsed" : "SimBriefPlanRejected",
            plan.Message);
        return new()
        {
            Status = plan.IsAccepted ? HostFlightPlanStatus.Accepted : HostFlightPlanStatus.Rejected,
            AircraftKey = key, Plan = plan, Message = plan.Message
        };
    }

    public HostFlightPlanResult CheckAirac(string? aircraftKey,
        AiracCompatibilityRequest? request)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var result = _airac.Evaluate(request);
        Audit(key, result.IsAccepted ? "AiracCompatible" : "AiracConflict", result.Message);
        return new()
        {
            Status = result.IsAccepted ? HostFlightPlanStatus.Accepted : HostFlightPlanStatus.Rejected,
            AircraftKey = key, Airac = result, Message = result.Message
        };
    }

    public HostFlightPlanResult CheckAircraft(string? aircraftKey,
        AircraftCapabilityProfile? profile)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var result = _aircraft.Evaluate(profile);
        Audit(key, result.AtcContinues ? "AircraftChecked" : "AircraftRejected",
            result.Message);
        return new()
        {
            // Degraded still accepts: ATC continues with isolated features.
            Status = result.AtcContinues ? HostFlightPlanStatus.Accepted : HostFlightPlanStatus.Rejected,
            AircraftKey = key, Aircraft = result, Message = result.Message
        };
    }

    private HostFlightPlanResult? Gate(string? aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey?.Trim()))
            return new()
            {
                Status = HostFlightPlanStatus.Rejected,
                Message = "航空器标识缺失，飞行计划判定未应用。"
            };
        if (_workspace.GetSummary(aircraftKey.Trim()) is null)
            return new()
            {
                Status = HostFlightPlanStatus.Rejected,
                AircraftKey = aircraftKey.Trim(),
                Message = "未找到航空器会话，飞行计划判定未应用。"
            };
        return null;
    }

    private void Audit(string key, string kind, string message)
    {
        lock (_auditGate)
        {
            _audit.Add(new() { Timestamp = _clock(), AircraftKey = key, Kind = kind, Message = message });
            if (_audit.Count > MaxAuditEvents) _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
        }
    }
}
