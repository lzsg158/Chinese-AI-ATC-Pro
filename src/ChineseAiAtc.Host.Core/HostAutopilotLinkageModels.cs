using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// One linkage update fed to the host entry point (V07). Enable state,
/// manual-control and takeover state live in the coordinator (pilot
/// actions), evaluation time comes from the host clock and the evidence
/// source from the trust gate; the caller supplies the R04.05 vector and
/// its UTC observation time. The PC-10 auto-linkage re-runs
/// host-registered contexts on complete snapshots through this entry;
/// no real autopilot is connected and callers must not invent vectors.
/// </summary>
public sealed record HostAutopilotLinkageUpdate
{
    public RadarVectorRequest? Vector { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }
}

/// <summary>Host linkage outcome. Rejected is the safe default (0).</summary>
public enum HostAutopilotLinkageStatus
{
    Rejected = 0,
    DisabledNotLinked,
    DisengagedByPilot,
    CommandPreparedNotExecuted,
    LinkageEnabled,
    LinkageDisabled
}

public sealed record HostAutopilotLinkageResult
{
    public HostAutopilotLinkageStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public AutopilotLinkageState State { get; init; } = AutopilotLinkageState.Disabled;
    public AutopilotLinkageResult? CoreResult { get; init; }
    public string Message { get; init; } = string.Empty;

    /// <summary>Always false offline: no real autopilot is connected.</summary>
    public bool ActuallyExecuted => false;
}

/// <summary>One bounded audit entry for linkage decisions (V07).</summary>
public sealed record HostAutopilotLinkageAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
