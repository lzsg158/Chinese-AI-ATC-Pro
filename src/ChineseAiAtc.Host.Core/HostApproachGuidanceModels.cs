using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// One approach update fed to the host entry point (R04.06). Callsign and
/// evaluation time are taken from the live session and host clock by the
/// coordinator, so a payload cannot forge them. All state defaults to
/// Unknown/null: missing data stays missing.
/// </summary>
public sealed record HostApproachUpdate
{
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }
    public ApproachCaptureState LocalizerState { get; init; }
    public ApproachCaptureState GlideslopeState { get; init; }
    public ApproachGearState GearState { get; init; }
    public double? RadioAltitudeFeet { get; init; }
    public double? AirspeedKnots { get; init; }
    public double? TargetSpeedKnots { get; init; }
    public double? VerticalSpeedFpm { get; init; }
    public double? GoAroundAltitudeMeters { get; init; }
    public RunwayOccupancyObservation? RunwayObservation { get; init; }
    public LandingClearanceEvidence? LandingClearance { get; init; }
}

/// <summary>Outcome of one host approach-guidance application.</summary>
public enum HostApproachApplicationStatus
{
    /// <summary>Rejected by a gate or validation; no state changed. Safe default.</summary>
    Rejected,
    ContinueApproach,
    HandoffSuggested,
    GoAroundApplied,
    ManualGoAroundApplied
}

public sealed record HostApproachApplicationResult
{
    public HostApproachApplicationStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public FlightPhase PreviousPhase { get; init; }
    public FlightPhase CurrentPhase { get; init; }
    public ApproachGuidanceResult? Evaluation { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsApplied => Status is HostApproachApplicationStatus.ContinueApproach
        or HostApproachApplicationStatus.HandoffSuggested
        or HostApproachApplicationStatus.GoAroundApplied
        or HostApproachApplicationStatus.ManualGoAroundApplied;
}

/// <summary>One bounded audit entry for approach-guidance decisions (R04.06).</summary>
public sealed record HostApproachAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
