namespace ChineseAiAtc.Core.Models;

/// <summary>Localizer/glideslope capture state (R04.06). Unknown is the safe default.</summary>
public enum ApproachCaptureState
{
    Unknown,
    NotCaptured,
    Capturing,
    Captured
}

/// <summary>Landing-gear state (R04.06). Unknown is the safe default.</summary>
public enum ApproachGearState
{
    Unknown,
    Down,
    Up
}

/// <summary>Runway occupancy as asserted by evidence (R04.06). Unknown is the safe default.</summary>
public enum RunwayOccupancyState
{
    Unknown,
    Clear,
    Occupied
}

/// <summary>Approach action decided by the evaluator. None = no executable action.</summary>
public enum ApproachGuidanceAction
{
    None,
    ContinueApproach,
    HandoffToTower,
    GoAround
}

/// <summary>Evaluation status. Rejected is the default; never default-accept.</summary>
public enum ApproachGuidanceStatus
{
    Rejected,
    Accepted
}

/// <summary>
/// Runway occupancy evidence. A bare "clear" assertion is never trusted:
/// source, UTC observation time, airport, runway and full-runway coverage
/// must all be present and consistent, otherwise the runway is Unknown.
/// </summary>
public sealed record RunwayOccupancyObservation
{
    public RunwayOccupancyState State { get; init; }
    public string? Source { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }

    /// <summary>True only when the observation covers the full runway. Null = unknown.</summary>
    public bool? CoversFullRunway { get; init; }
}

/// <summary>
/// Landing-clearance evidence bound to one aircraft, airport and runway.
/// Missing, mismatched, revoked, unknown-revocation, non-tower, future,
/// expired or untrusted-source evidence is treated as no clearance.
/// Note: a tower handoff suggestion is NOT a landing clearance; only
/// validated evidence of this type counts as one.
/// </summary>
public sealed record LandingClearanceEvidence
{
    public string? ClearanceId { get; init; }

    /// <summary>Claimed evidence source; only the RunwayEvidenceSources whitelist is trusted.</summary>
    public string? Source { get; init; }
    public string? Callsign { get; init; }
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }
    public DateTimeOffset? IssuedAtUtc { get; init; }
    public AtcStation IssuedByStation { get; init; }

    /// <summary>Null = revocation state unknown, which is not a valid clearance.</summary>
    public bool? IsRevoked { get; init; }
}

/// <summary>One approach-guidance evaluation request (R04.06 offline).</summary>
public sealed record ApproachGuidanceRequest
{
    public string? Callsign { get; init; }
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }
    public DateTimeOffset? EvaluationTimeUtc { get; init; }

    public ApproachCaptureState LocalizerState { get; init; }
    public ApproachCaptureState GlideslopeState { get; init; }
    public ApproachGearState GearState { get; init; }

    /// <summary>Radio altitude in feet. Null = unknown; never guessed.</summary>
    public double? RadioAltitudeFeet { get; init; }
    public double? AirspeedKnots { get; init; }
    public double? TargetSpeedKnots { get; init; }
    public double? VerticalSpeedFpm { get; init; }

    /// <summary>Go-around altitude in metres, only when the caller supplies one.</summary>
    public double? GoAroundAltitudeMeters { get; init; }

    public RunwayOccupancyObservation? RunwayObservation { get; init; }
    public LandingClearanceEvidence? LandingClearance { get; init; }
}

/// <summary>One issue: stable code plus a Chinese explanation.</summary>
public sealed record ApproachGuidanceIssue(string Code, string Message);

/// <summary>
/// Evaluation result. The default instance is Rejected with no action and
/// no instruction text, so a forgotten assignment can never release an
/// aircraft to land or hand it to tower.
/// </summary>
public sealed record ApproachGuidanceResult
{
    public ApproachGuidanceStatus Status { get; init; }
    public ApproachGuidanceAction Action { get; init; }
    public bool IsAccepted => Status == ApproachGuidanceStatus.Accepted;

    /// <summary>Trusted runway state after evidence validation; Unknown when untrusted.</summary>
    public RunwayOccupancyState TrustedRunwayState { get; init; }

    /// <summary>True only when landing-clearance evidence validated.</summary>
    public bool HasTrustedLandingClearance { get; init; }

    public IReadOnlyList<ApproachGuidanceIssue> Issues { get; init; } = [];
    public IReadOnlyList<ApproachGuidanceIssue> EvidenceIssues { get; init; } = [];

    /// <summary>Chinese controller phraseology; empty when rejected.</summary>
    public string ChineseText { get; init; } = string.Empty;
}

/// <summary>Thresholds for <see cref="Services.ApproachGuidanceEvaluator"/>.</summary>
public sealed record ApproachGuidanceOptions
{
    /// <summary>Stabilized-approach gate, feet AGL.</summary>
    public double StabilizedGateFeet { get; init; } = 1000;

    /// <summary>Below this height trusted clearance and trusted clear runway are mandatory.</summary>
    public double LowAltitudeProtectionFeet { get; init; } = 500;

    public double MaxSpeedAboveTargetKnots { get; init; } = 10;
    public double MaxSpeedBelowTargetKnots { get; init; } = 5;
    public double MaxDescentRateFpm { get; init; } = 1000;

    /// <summary>Maximum age of runway occupancy evidence.</summary>
    public TimeSpan RunwayObservationMaxAge { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Maximum age of landing-clearance evidence.</summary>
    public TimeSpan LandingClearanceMaxAge { get; init; } = TimeSpan.FromMinutes(10);

    public void Validate()
    {
        if (!double.IsFinite(StabilizedGateFeet) || StabilizedGateFeet <= 0
            || !double.IsFinite(LowAltitudeProtectionFeet)
            || LowAltitudeProtectionFeet < 0
            || LowAltitudeProtectionFeet > StabilizedGateFeet
            || !double.IsFinite(MaxSpeedAboveTargetKnots) || MaxSpeedAboveTargetKnots < 0
            || !double.IsFinite(MaxSpeedBelowTargetKnots) || MaxSpeedBelowTargetKnots < 0
            || !double.IsFinite(MaxDescentRateFpm) || MaxDescentRateFpm <= 0
            || RunwayObservationMaxAge <= TimeSpan.Zero
            || LandingClearanceMaxAge <= TimeSpan.Zero)
            throw new ArgumentException("Invalid approach guidance options.");
    }
}
