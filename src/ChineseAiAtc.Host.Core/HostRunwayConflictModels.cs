using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// One runway-conflict check fed to the host entry point (R04.07).
/// Subject identity, callsign and evaluation time are taken from the
/// live session and host clock by the coordinator, so a payload cannot
/// forge them. All data defaults to null/Unknown: missing stays missing.
/// No producer of real runway-occupancy data exists yet (Bridge does
/// not supply it); callers must not invent occupancy records.
/// </summary>
public sealed record HostRunwayConflictUpdate
{
    public RunwayOperation Operation { get; init; }
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }
    public double? SubjectEstimatedSecondsToTouchdown { get; init; }
    public RunwayOccupancyObservation? RunwayObservation { get; init; }
    public IReadOnlyList<RunwayOccupantRecord?>? Occupants { get; init; }
    public bool? OccupantSetComplete { get; init; }
    public IReadOnlyList<RunwayApproachTrafficRecord?>? Approaches { get; init; }
    public bool? ApproachSetComplete { get; init; }
}

/// <summary>Outcome of one host runway-conflict check.</summary>
public enum HostRunwayConflictStatus
{
    /// <summary>Rejected by a gate, validation or conflict; no state changed. Safe default.</summary>
    Rejected,
    NoConflictFound,
    ManualNoConflictFound
}

public sealed record HostRunwayConflictResult
{
    public HostRunwayConflictStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public RunwayConflictResult? Evaluation { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsAccepted => Status is HostRunwayConflictStatus.NoConflictFound
        or HostRunwayConflictStatus.ManualNoConflictFound;
}

/// <summary>One bounded audit entry for runway-conflict decisions (R04.07).</summary>
public sealed record HostRunwayConflictAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
