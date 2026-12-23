using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// One approach-sequencing update fed to the host entry point (V06).
/// Evaluation time comes from the host clock; records carry their own
/// whitelisted source and observation time. No real approach-ETA
/// producer exists yet (Bridge does not supply it); callers must not
/// invent traffic records.
/// </summary>
public sealed record HostApproachSequenceUpdate
{
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }
    public IReadOnlyList<RunwayApproachTrafficRecord?>? Approaches { get; init; }
    public bool? ApproachSetComplete { get; init; }
}

/// <summary>Outcome of one host approach-sequencing evaluation.</summary>
public enum HostApproachSequenceStatus
{
    /// <summary>Rejected by a gate or validation; no sequence. Safe default.</summary>
    Rejected,
    Sequenced,
    SequencedWithConflicts,
    ManualSequenced,
    ManualSequencedWithConflicts
}

public sealed record HostApproachSequenceResult
{
    public HostApproachSequenceStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public ApproachSequenceResult? Evaluation { get; init; }
    public string Message { get; init; } = string.Empty;

    /// <summary>True only for a conflict-free sequence; never a landing clearance.</summary>
    public bool IsAccepted => Status is HostApproachSequenceStatus.Sequenced
        or HostApproachSequenceStatus.ManualSequenced;
}

/// <summary>One bounded audit entry for sequencing decisions (V06).</summary>
public sealed record HostApproachSequenceAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
