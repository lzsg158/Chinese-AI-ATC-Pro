namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Trusted evidence sources shared by R04.06 and R04.07. Evidence is
/// accepted only from this whitelist; any other source (including a
/// merely non-empty invented string) is unknown and fails closed. The whitelist classifies the claimed source,
/// it does not authenticate the caller: host entry points must still
/// gate on session trust before feeding evidence in.
/// </summary>
public static class RunwayEvidenceSources
{
    public const string TrustedSimulator = "TrustedSimulator";
    public const string OperatorConfirmed = "OperatorConfirmed";

    public static bool IsTrusted(string? source) =>
        source?.Trim() is TrustedSimulator or OperatorConfirmed;
}

/// <summary>How an aircraft occupies a runway (R04.07). Unknown is the safe default.</summary>
public enum RunwayOccupancyKind
{
    Unknown,
    TakeoffRoll,
    LandingRoll,
    Crossing,
    LineUpAndWait
}

/// <summary>Runway operation being checked (R04.07). Unknown is never executable.</summary>
public enum RunwayOperation
{
    Unknown,
    Takeoff,
    Landing,
    Crossing,
    LineUpAndWait
}

/// <summary>Conflict-check status. Rejected is the default; never default-accept.</summary>
public enum RunwayConflictStatus
{
    Rejected,
    Accepted
}

/// <summary>
/// One aircraft observed on the runway. Source, UTC observation time,
/// airport, runway and full-runway coverage must all be present and
/// consistent with the checked runway, otherwise the whole data set is
/// untrusted and the check is rejected.
/// </summary>
public sealed record RunwayOccupantRecord
{
    public string? AircraftId { get; init; }
    public RunwayOccupancyKind Kind { get; init; }
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }
    public string? Source { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }

    /// <summary>True only when the observation covers the full runway. Null = unknown.</summary>
    public bool? CoversFullRunway { get; init; }
}

/// <summary>
/// One other aircraft on approach to the checked runway, with its
/// estimated seconds to touchdown. The subject aircraft must not be
/// listed here; its own estimate travels on the request.
/// </summary>
public sealed record RunwayApproachTrafficRecord
{
    public string? AircraftId { get; init; }
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }

    /// <summary>
    /// Estimated seconds to touchdown, relative to
    /// <see cref="ObservedAtUtc"/>. Null = unknown; never guessed.
    /// </summary>
    public double? EstimatedSecondsToTouchdown { get; init; }

    public string? Source { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }
}

/// <summary>
/// One runway-occupancy / ground-air conflict check (R04.07, offline).
/// The runway evidence reuses the R04.06
/// <see cref="RunwayOccupancyObservation"/> model and freshness rule;
/// occupant and approach sets must be explicitly declared complete,
/// because an undeclared set proves nothing by being empty.
/// </summary>
public sealed record RunwayConflictRequest
{
    public string? SubjectAircraftId { get; init; }
    public string? SubjectCallsign { get; init; }
    public RunwayOperation Operation { get; init; }
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }
    public DateTimeOffset? EvaluationTimeUtc { get; init; }

    /// <summary>Subject estimate, required for a landing check. Null = unknown.</summary>
    public double? SubjectEstimatedSecondsToTouchdown { get; init; }

    public RunwayOccupancyObservation? RunwayObservation { get; init; }

    /// <summary>All aircraft observed on the runway. Null = data missing.</summary>
    public IReadOnlyList<RunwayOccupantRecord?>? Occupants { get; init; }

    /// <summary>True only when the occupant set is known complete. Null = unknown.</summary>
    public bool? OccupantSetComplete { get; init; }

    /// <summary>Other aircraft on approach to this runway. Null = data missing.</summary>
    public IReadOnlyList<RunwayApproachTrafficRecord?>? Approaches { get; init; }

    /// <summary>True only when the approach set is known complete. Null = unknown.</summary>
    public bool? ApproachSetComplete { get; init; }
}

/// <summary>One issue: stable code plus a Chinese explanation.</summary>
public sealed record RunwayConflictIssue(string Code, string Message);

/// <summary>
/// Check result. The default instance is Rejected with no instruction
/// text, so a forgotten assignment can never release a runway operation.
/// Acceptance only means "no ground-air conflict found in trusted data";
/// it is never a takeoff or landing clearance.
/// </summary>
public sealed record RunwayConflictResult
{
    public RunwayConflictStatus Status { get; init; }
    public bool IsAccepted => Status == RunwayConflictStatus.Accepted;

    /// <summary>Trusted runway state after evidence validation; Unknown when untrusted.</summary>
    public RunwayOccupancyState TrustedRunwayState { get; init; }

    /// <summary>Aircraft identifiers in conflict with the subject, if any.</summary>
    public IReadOnlyList<string> ConflictingAircraftIds { get; init; } = [];

    public IReadOnlyList<RunwayConflictIssue> Issues { get; init; } = [];

    /// <summary>Chinese explanation; empty when rejected (no release phraseology).</summary>
    public string ChineseText { get; init; } = string.Empty;
}

/// <summary>Thresholds for <see cref="Services.RunwayConflictEvaluator"/>.</summary>
public sealed record RunwayConflictOptions
{
    /// <summary>Maximum age of runway evidence; same rule as R04.06 (30 s).</summary>
    public TimeSpan EvidenceMaxAge { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Minimum touchdown-time separation between two approaches to the
    /// same runway, seconds. Project design value pending lin's
    /// confirmation; not a real-world procedure standard.
    /// </summary>
    public double MinApproachTouchdownSeparationSeconds { get; init; } = 90;

    /// <summary>
    /// A ground operation (takeoff, crossing, line-up) is rejected while
    /// approach traffic is estimated to touch down within this window,
    /// seconds. Project design value pending lin's confirmation; not a
    /// real-world procedure standard.
    /// </summary>
    public double GroundOperationApproachGuardSeconds { get; init; } = 120;

    public void Validate()
    {
        if (EvidenceMaxAge <= TimeSpan.Zero
            || !double.IsFinite(MinApproachTouchdownSeparationSeconds)
            || MinApproachTouchdownSeparationSeconds <= 0
            || MinApproachTouchdownSeparationSeconds > 3600
            || !double.IsFinite(GroundOperationApproachGuardSeconds)
            || GroundOperationApproachGuardSeconds <= 0
            || GroundOperationApproachGuardSeconds > 3600)
            throw new ArgumentException("Invalid runway conflict options.");
    }
}
