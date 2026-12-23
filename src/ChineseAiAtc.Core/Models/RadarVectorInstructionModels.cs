namespace ChineseAiAtc.Core.Models;

/// <summary>
/// One component of a radar vectoring instruction (MOD-06 / R04.05 offline).
/// <see cref="Unknown"/> is the default (0) on purpose: a component whose
/// kind was never set is rejected by the validator instead of silently
/// becoming a turn instruction. Any undefined value (for example
/// <c>(RadarVectorComponentKind)999</c>) is rejected the same way.
/// </summary>
public enum RadarVectorComponentKind
{
    Unknown = 0,
    /// <summary>Turn left to an absolute heading (Value = heading degrees).</summary>
    TurnLeftToHeading,
    /// <summary>Turn right to an absolute heading (Value = heading degrees).</summary>
    TurnRightToHeading,
    /// <summary>Turn the shortest way to an absolute heading (Value = heading degrees).</summary>
    TurnToHeading,
    /// <summary>Turn left by a relative amount (Value = degrees, 1-180).</summary>
    TurnLeftByDegrees,
    /// <summary>Turn right by a relative amount (Value = degrees, 1-180).</summary>
    TurnRightByDegrees,
    /// <summary>Maintain heading (Value = heading degrees, or null for current).</summary>
    MaintainHeading,
    /// <summary>Climb to an altitude (Value = metres, integer).</summary>
    ClimbToAltitude,
    /// <summary>Descend to an altitude (Value = metres, integer).</summary>
    DescendToAltitude,
    /// <summary>Maintain altitude (Value = metres, or null for current).</summary>
    MaintainAltitude,
    /// <summary>Increase speed to a value (Value = knots, integer).</summary>
    IncreaseSpeedTo,
    /// <summary>Decrease speed to a value (Value = knots, integer).</summary>
    DecreaseSpeedTo,
    /// <summary>Maintain speed (Value = knots, or null for current).</summary>
    MaintainSpeed
}

/// <summary>None is the default (0): no direction is assumed.</summary>
public enum RadarTurnDirection
{
    None = 0,
    Left,
    Right
}

/// <summary>
/// One requested vectoring component. A request carries at most one heading,
/// one altitude and one speed component; duplicates or contradictions
/// (left+right, climb+descend, increase+decrease, maintain+change) are
/// rejected by the validator instead of being silently merged.
/// </summary>
public sealed record RadarVectorComponent
{
    public RadarVectorComponentKind Kind { get; init; } = RadarVectorComponentKind.Unknown;
    public double? Value { get; init; }
}

/// <summary>
/// A radar vectoring request plus the aircraft's current state. Current
/// values are required for every component whose meaning depends on them
/// (absolute and relative turns, climb/descend, speed change, maintain):
/// unknown state is rejected, never guessed, so an accepted heading
/// instruction always carries a concrete target heading. Radar vectoring
/// only serves airborne aircraft: a supplied current altitude must be in
/// (MinAltitude, MaxAltitude] and a supplied current speed in
/// [MinSpeed, MaxSpeed].
/// </summary>
public sealed record RadarVectorRequest
{
    public string? Callsign { get; init; }
    public double? CurrentHeadingDegrees { get; init; }
    public double? CurrentAltitudeMeters { get; init; }
    public double? CurrentSpeedKnots { get; init; }
    public IReadOnlyList<RadarVectorComponent> Components { get; init; } = [];
}

/// <summary>Validated, normalized vectoring instruction ready to speak.</summary>
public sealed record RadarVectorInstruction
{
    public string Callsign { get; init; } = string.Empty;

    /// <summary>
    /// Normalized target heading in (0, 360]; 0 and 360 both mean 360.
    /// Null only when no heading component was given.
    /// </summary>
    public double? TargetHeadingDegrees { get; init; }
    public RadarTurnDirection TurnDirection { get; init; } = RadarTurnDirection.None;

    /// <summary>Degrees to turn; null when no heading component was given.</summary>
    public double? TurnAmountDegrees { get; init; }
    public bool MaintainHeading { get; init; }

    public double? TargetAltitudeMeters { get; init; }
    public bool MaintainAltitude { get; init; }

    public double? TargetSpeedKnots { get; init; }
    public bool MaintainSpeed { get; init; }

    /// <summary>Chinese controller phraseology for the whole instruction.</summary>
    public string ChineseText { get; init; } = string.Empty;
}

/// <summary>One rejection reason: stable code plus a Chinese explanation.</summary>
public sealed record RadarVectorIssue(string Code, string Message);

/// <summary>Rejected is the default (0): a default result never releases an instruction.</summary>
public enum RadarVectorValidationStatus
{
    Rejected = 0,
    Accepted
}

/// <summary>
/// Business rejection is a result object, never an exception. The default
/// instance is a rejection with no instruction: callers must check
/// <see cref="IsAccepted"/> (or <see cref="Status"/>) before using
/// <see cref="Instruction"/>, which is null unless accepted.
/// </summary>
public sealed record RadarVectorValidationResult
{
    public RadarVectorValidationStatus Status { get; init; } = RadarVectorValidationStatus.Rejected;
    public bool IsAccepted => Status == RadarVectorValidationStatus.Accepted;
    public RadarVectorInstruction? Instruction { get; init; }
    public IReadOnlyList<RadarVectorIssue> Issues { get; init; } = [];
}

public sealed record RadarVectorOptions
{
    /// <summary>Largest single turn allowed, in degrees. Capped at 180.</summary>
    public double MaxTurnDegrees { get; init; } = 180;
    public double MinAltitudeMeters { get; init; } = 0;
    public double MaxAltitudeMeters { get; init; } = 15000;
    public double MinSpeedKnots { get; init; } = 60;
    public double MaxSpeedKnots { get; init; } = 600;

    public void Validate()
    {
        if (!double.IsFinite(MaxTurnDegrees) || MaxTurnDegrees <= 0 || MaxTurnDegrees > 180)
            throw new ArgumentException("Maximum turn must be within (0, 180] degrees.", nameof(MaxTurnDegrees));
        if (!double.IsFinite(MinAltitudeMeters) || MinAltitudeMeters < 0)
            throw new ArgumentException("Minimum altitude must be finite and not negative.", nameof(MinAltitudeMeters));
        if (!double.IsFinite(MaxAltitudeMeters) || MaxAltitudeMeters <= MinAltitudeMeters)
            throw new ArgumentException("Maximum altitude must exceed the minimum.", nameof(MaxAltitudeMeters));
        if (!double.IsFinite(MinSpeedKnots) || MinSpeedKnots <= 0)
            throw new ArgumentException("Minimum speed must be finite and positive.", nameof(MinSpeedKnots));
        if (!double.IsFinite(MaxSpeedKnots) || MaxSpeedKnots <= MinSpeedKnots)
            throw new ArgumentException("Maximum speed must exceed the minimum.", nameof(MaxSpeedKnots));
    }
}
