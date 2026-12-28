namespace ChineseAiAtc.Core.Models;

/// <summary>Outcome of one telemetry flight-phase inference sample.</summary>
public enum TelemetryPhaseInferenceStatus
{
    /// <summary>A different phase was inferred, confirmed by debounce and is a legal transition.</summary>
    Inferred,

    /// <summary>Telemetry agrees with the current phase; no transition is suggested.</summary>
    NoChange,

    /// <summary>Required telemetry is missing, so no phase is inferred instead of guessing.</summary>
    InsufficientData,

    /// <summary>The snapshot timestamp is too old (or too far in the future) to trust.</summary>
    StaleTelemetry,

    /// <summary>The snapshot reuses or predates the previous timestamp; it is not a new sample.</summary>
    DuplicateTelemetry,

    /// <summary>Telemetry values are physically invalid (NaN, negative speed, etc.).</summary>
    InvalidTelemetry,

    /// <summary>A phase was inferred but reaching it from the current phase is not a legal transition.</summary>
    IllegalTransition,

    /// <summary>A different phase was inferred but has not yet repeated for enough consecutive samples.</summary>
    Debouncing
}

/// <summary>How strongly the available telemetry supports the inferred phase.</summary>
public enum TelemetryPhaseConfidence
{
    None,
    Low,
    Medium,
    High
}

/// <summary>
/// Optional trusted context for telemetry phase inference. Every field may be
/// missing; missing values degrade the inference (for example Descent cannot
/// become Approach without a height above ground) and are never fabricated.
/// </summary>
public sealed record TelemetryFlightPhaseContext
{
    /// <summary>Trusted height above ground in feet, when the adapter provides it.</summary>
    public double? HeightAboveGroundFeet { get; init; }

    /// <summary>
    /// Trusted airport elevation in feet. Used only to derive height above
    /// ground as altitude minus elevation when no direct height is provided.
    /// </summary>
    public double? AirportElevationFeet { get; init; }
}

/// <summary>
/// Thresholds for <see cref="Services.TelemetryFlightPhaseInferenceService"/>.
/// Defaults are conservative transport-aircraft values; they are inference
/// heuristics only and never override an explicit operator phase change.
/// </summary>
public sealed record TelemetryFlightPhaseOptions
{
    /// <summary>Ground speed at or below this (knots) counts as stopped.</summary>
    public double ParkedMaxGroundSpeedKnots { get; init; } = 1.0;

    /// <summary>
    /// Ground speed at or below this (knots) while leaving Parked/Pushback
    /// counts as pushback rather than taxi.
    /// </summary>
    public double PushbackMaxGroundSpeedKnots { get; init; } = 5.0;

    /// <summary>Ground speed above this (knots) on the ground counts as takeoff roll / landing rollout.</summary>
    public double TaxiMaxGroundSpeedKnots { get; init; } = 35.0;

    /// <summary>Vertical speed at or above this (fpm) counts as climbing.</summary>
    public double ClimbMinVerticalSpeedFpm { get; init; } = 300.0;

    /// <summary>Vertical speed at or below the negative of this (fpm) counts as descending.</summary>
    public double DescentMinVerticalSpeedFpm { get; init; } = 300.0;

    /// <summary>
    /// Vertical speed at or above this (fpm) while in Approach counts as a
    /// go-around rather than a normal climb.
    /// </summary>
    public double GoAroundMinVerticalSpeedFpm { get; init; } = 500.0;

    /// <summary>
    /// Height above ground at or below this (feet) while descending from
    /// Descent counts as Approach. Requires trusted height/elevation input.
    /// </summary>
    public double ApproachMaxHeightAboveGroundFeet { get; init; } = 3000.0;

    /// <summary>Oldest accepted snapshot age; older telemetry is reported stale, not inferred from.</summary>
    public TimeSpan MaxTelemetryAge { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>How far a snapshot timestamp may lie in the future before it is reported stale.</summary>
    public TimeSpan MaxFutureSkew { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Consecutive samples that must agree on a new phase before a transition
    /// is suggested. 1 disables debouncing.
    /// </summary>
    public int RequiredConsecutiveSamples { get; init; } = 3;

    public void Validate()
    {
        RequirePositiveFinite(ParkedMaxGroundSpeedKnots, nameof(ParkedMaxGroundSpeedKnots));
        RequirePositiveFinite(PushbackMaxGroundSpeedKnots, nameof(PushbackMaxGroundSpeedKnots));
        RequirePositiveFinite(TaxiMaxGroundSpeedKnots, nameof(TaxiMaxGroundSpeedKnots));
        RequirePositiveFinite(ClimbMinVerticalSpeedFpm, nameof(ClimbMinVerticalSpeedFpm));
        RequirePositiveFinite(DescentMinVerticalSpeedFpm, nameof(DescentMinVerticalSpeedFpm));
        RequirePositiveFinite(GoAroundMinVerticalSpeedFpm, nameof(GoAroundMinVerticalSpeedFpm));
        RequirePositiveFinite(
            ApproachMaxHeightAboveGroundFeet, nameof(ApproachMaxHeightAboveGroundFeet));

        if (PushbackMaxGroundSpeedKnots < ParkedMaxGroundSpeedKnots)
        {
            throw new ArgumentException(
                "Pushback speed threshold must not be below the parked threshold.",
                nameof(PushbackMaxGroundSpeedKnots));
        }

        if (TaxiMaxGroundSpeedKnots < PushbackMaxGroundSpeedKnots)
        {
            throw new ArgumentException(
                "Taxi speed threshold must not be below the pushback threshold.",
                nameof(TaxiMaxGroundSpeedKnots));
        }

        if (MaxTelemetryAge <= TimeSpan.Zero)
        {
            throw new ArgumentException(
                "Maximum telemetry age must be positive.", nameof(MaxTelemetryAge));
        }

        if (MaxFutureSkew < TimeSpan.Zero)
        {
            throw new ArgumentException(
                "Maximum future skew must not be negative.", nameof(MaxFutureSkew));
        }

        if (RequiredConsecutiveSamples < 1)
        {
            throw new ArgumentException(
                "Required consecutive samples must be at least 1.",
                nameof(RequiredConsecutiveSamples));
        }
    }

    private static void RequirePositiveFinite(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            throw new ArgumentException($"{name} must be a positive finite number.", name);
        }
    }
}

/// <summary>Result of one telemetry flight-phase inference sample.</summary>
public sealed record TelemetryFlightPhaseInference
{
    public FlightPhase CurrentPhase { get; init; }

    /// <summary>
    /// Phase the telemetry points to. Equals <see cref="CurrentPhase"/> when
    /// nothing different can be inferred; <see cref="FlightPhase.Unknown"/>
    /// only when telemetry is unusable and the current phase is also unknown.
    /// </summary>
    public FlightPhase InferredPhase { get; init; }

    public TelemetryPhaseInferenceStatus Status { get; init; }
    public TelemetryPhaseConfidence Confidence { get; init; }

    /// <summary>
    /// True only when the inferred phase differs from the current phase, has
    /// survived debouncing, and is a legal next transition. The caller still
    /// applies it through the normal phase-transition path; this service
    /// never mutates session state itself.
    /// </summary>
    public bool ShouldTransition { get; init; }

    /// <summary>Consecutive samples so far agreeing on <see cref="InferredPhase"/>.</summary>
    public int ConsecutiveSamples { get; init; }

    /// <summary>Human-readable evidence lines behind the inference, in the requested language.</summary>
    public IReadOnlyList<string> Basis { get; init; } = Array.Empty<string>();

    public string Message { get; init; } = string.Empty;
}
