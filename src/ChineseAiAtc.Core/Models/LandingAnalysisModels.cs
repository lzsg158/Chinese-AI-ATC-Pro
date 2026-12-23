namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Offline landing-analysis input. The analyzer consumes caller-supplied samples,
/// optional runway geometry, optional weather and optional aircraft/runway scoring rules.
/// It never reads a simulator or invents missing observations.
/// </summary>
public sealed record LandingAnalysisSample
{
    public DateTimeOffset TimestampUtc { get; init; }
    public FlightPhase Phase { get; init; } = FlightPhase.Unknown;
    public bool IsOnGround { get; init; }
    public double? AltitudeFeet { get; init; }
    public double? HeightAboveGroundFeet { get; init; }
    public double? VerticalSpeedFpm { get; init; }
    public double? GroundSpeedKnots { get; init; }
    public double? PitchDegrees { get; init; }
    public double? RollDegrees { get; init; }
    public double? LatitudeDegrees { get; init; }
    public double? LongitudeDegrees { get; init; }
    public bool? GearDown { get; init; }
    public double? FlapsDegrees { get; init; }
    public bool? SpoilersDeployed { get; init; }
}

public sealed record LandingAnalysisPolicy
{
    public double MaximumTransitionGapSeconds { get; init; } = 5.0;
    public double BounceWindowSeconds { get; init; } = 8.0;

    public bool IsValid =>
        double.IsFinite(MaximumTransitionGapSeconds)
        && MaximumTransitionGapSeconds > 0
        && MaximumTransitionGapSeconds <= 60
        && double.IsFinite(BounceWindowSeconds)
        && BounceWindowSeconds > 0
        && BounceWindowSeconds <= 120;
}

/// <summary>
/// Caller-provided runway geometry. Threshold, true heading, length and width
/// must all be present for centerline calculations; otherwise none is computed.
/// </summary>
public sealed record LandingRunwayGeometry
{
    public string AirportId { get; init; } = string.Empty;
    public string RunwayDesignator { get; init; } = string.Empty;
    public double ThresholdLatitudeDegrees { get; init; }
    public double ThresholdLongitudeDegrees { get; init; }
    public double TrueHeadingDegrees { get; init; }
    public double LengthMeters { get; init; }
    public double WidthMeters { get; init; }

    public bool IsStructurallyValid =>
        !string.IsNullOrWhiteSpace(AirportId)
        && !string.IsNullOrWhiteSpace(RunwayDesignator)
        && double.IsFinite(ThresholdLatitudeDegrees)
        && ThresholdLatitudeDegrees is >= -90 and <= 90
        && double.IsFinite(ThresholdLongitudeDegrees)
        && ThresholdLongitudeDegrees is >= -180 and <= 180
        && double.IsFinite(TrueHeadingDegrees)
        && TrueHeadingDegrees is >= 0 and <= 360
        && double.IsFinite(LengthMeters)
        && LengthMeters > 0
        && LengthMeters <= 10_000
        && double.IsFinite(WidthMeters)
        && WidthMeters > 0
        && WidthMeters <= 300;
}

public sealed record LandingAnalysisRequest
{
    public string FlightId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public string AircraftType { get; init; } = string.Empty;
    public string AirportId { get; init; } = string.Empty;
    public string RunwayDesignator { get; init; } = string.Empty;
    public LandingRunwayGeometry? RunwayGeometry { get; init; }
    public StructuredWeatherObservation? Weather { get; init; }
    public IReadOnlyList<LandingAnalysisSample> Samples { get; init; } = [];
    public LandingAnalysisPolicy Policy { get; init; } = new();
    public LandingScoringRuleSet? ScoringRules { get; init; }
}

public enum LandingTouchdownKind
{
    Normal,
    Bounce,
    SubsequentLanding
}

public enum LandingMetricKind
{
    VerticalSpeedFpm,
    GroundSpeedKnots,
    PitchDegrees,
    RollDegrees,
    TouchdownLatitudeDegrees,
    TouchdownLongitudeDegrees,
    AlongRunwayMeters,
    CenterlineDeviationMeters,
    GearDown,
    FlapsDegrees,
    SpoilersDeployed
}

public enum LandingMetricAvailability
{
    Available,
    Missing
}

public enum LandingMetricMissingReason
{
    None,
    NotObserved,
    InvalidValue,
    RunwayGeometryUnavailable,
    RunwayGeometryInvalid,
    RunwayGeometryMismatch
}

/// <summary>
/// One reported metric. Missing values carry an explicit reason and a source;
/// no value is inferred from another sample or from a different runway.
/// </summary>
public sealed record LandingMetricReport
{
    public LandingMetricKind Kind { get; init; }
    public string Unit { get; init; } = string.Empty;
    public double? Value { get; init; }
    public LandingMetricAvailability Availability { get; init; }
    public LandingMetricMissingReason MissingReason { get; init; }
    public string Source { get; init; } = string.Empty;
}

public sealed record LandingTouchdownReport
{
    public int TouchdownNumber { get; init; }
    public int GroupNumber { get; init; }
    public LandingTouchdownKind Kind { get; init; }
    public DateTimeOffset TouchdownTimestampUtc { get; init; }
    public LandingAnalysisSample PreviousAirborneSample { get; init; } = new();
    public LandingAnalysisSample TouchdownSample { get; init; } = new();
    public double EvidenceGapSeconds { get; init; }
    public bool GoAroundAfterTouchdown { get; init; }
    public IReadOnlyList<LandingMetricReport> Metrics { get; init; } = [];
    public LandingScoringResult Scoring { get; init; } = new();
}

public sealed record LandingGoAroundReport
{
    public int SampleIndex { get; init; }
    public DateTimeOffset TimestampUtc { get; init; }
    public LandingAnalysisSample Sample { get; init; } = new();
}

public sealed record LandingAnalysisIssue(string Code, string Message);

public sealed record LandingWeatherContext
{
    public StructuredWeatherObservation? Observation { get; init; }
    public bool Usable { get; init; }
    public string? UnavailableReason { get; init; }
}

public enum LandingRuleCategory
{
    Safety,
    Trajectory,
    Touchdown
}

public sealed record LandingScoringRule
{
    public string Code { get; init; } = string.Empty;
    public LandingRuleCategory Category { get; init; }
    public LandingMetricKind Metric { get; init; }
    public double? Minimum { get; init; }
    public double? Maximum { get; init; }
    public string Unit { get; init; } = string.Empty;
    public string EvidenceReference { get; init; } = string.Empty;
}

/// <summary>
/// Project-supplied aircraft/runway rule set. The engine does not ship universal
/// aircraft limits; scoring is unavailable until a matching, evidenced rule set exists.
/// </summary>
public sealed record LandingScoringRuleSet
{
    public required string RuleSetId { get; init; }
    public required string RuleVersion { get; init; }
    public required string AircraftType { get; init; }
    public required string RunwayDesignator { get; init; }
    public IReadOnlyList<LandingScoringRule> Rules { get; init; } = [];
}

public enum LandingRuleEvaluationStatus
{
    Passed,
    Failed,
    Missing
}

public sealed record LandingRuleResult
{
    public string Code { get; init; } = string.Empty;
    public LandingRuleCategory Category { get; init; }
    public LandingMetricKind Metric { get; init; }
    public string Unit { get; init; } = string.Empty;
    public double? Minimum { get; init; }
    public double? Maximum { get; init; }
    public double? Value { get; init; }
    public LandingRuleEvaluationStatus Status { get; init; }
    public string EvidenceReference { get; init; } = string.Empty;
}

public sealed record LandingLayerScore
{
    public LandingRuleCategory Category { get; init; }
    public int PassedRules { get; init; }
    public int FailedRules { get; init; }
    public double Score { get; init; }
    public bool Passed { get; init; }
}

public enum LandingScoringStatus
{
    Unavailable,
    Incomplete,
    Complete
}

public sealed record LandingScoringResult
{
    public LandingScoringStatus Status { get; init; } = LandingScoringStatus.Unavailable;
    public string? UnavailableReason { get; init; }
    public string RuleSetId { get; init; } = string.Empty;
    public string RuleVersion { get; init; } = string.Empty;
    public string AircraftType { get; init; } = string.Empty;
    public string RunwayDesignator { get; init; } = string.Empty;
    public IReadOnlyList<LandingRuleResult> RuleResults { get; init; } = [];
    public IReadOnlyList<LandingLayerScore> Layers { get; init; } = [];
    public double? OverallScore { get; init; }
    public bool Passed { get; init; }
    public bool SafetyFailed { get; init; }
}

public sealed record LandingAnalysisReport
{
    public string FlightId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public string AircraftType { get; init; } = string.Empty;
    public string AirportId { get; init; } = string.Empty;
    public string RunwayDesignator { get; init; } = string.Empty;
    public bool RunwayGeometryAvailable { get; init; }
    public LandingWeatherContext Weather { get; init; } = new();
    public IReadOnlyList<LandingTouchdownReport> Touchdowns { get; init; } = [];
    public IReadOnlyList<LandingGoAroundReport> GoArounds { get; init; } = [];
    public IReadOnlyList<LandingAnalysisIssue> Issues { get; init; } = [];
}
