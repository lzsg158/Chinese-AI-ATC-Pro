namespace ChineseAiAtc.Core.Models;

/// <summary>Read-only replay clock state (MOD-33 / R15.03).</summary>
public enum FlightPlaybackState
{
    Paused,
    Playing,
    Ended
}

/// <summary>
/// A missing sequence interval in a replay timeline. It is marked as a
/// breakpoint; missing events are never fabricated or interpolated.
/// </summary>
public sealed record FlightPlaybackBreakpoint(
    long FromSequence,
    long ToSequence,
    DateTimeOffset? BeforeUtc,
    DateTimeOffset? AfterUtc);

/// <summary>One observed track point (only events with a real position).</summary>
public sealed record FlightPlaybackTrackPoint(
    long Sequence,
    DateTimeOffset TimestampUtc,
    double LatitudeDegrees,
    double LongitudeDegrees,
    double? AltitudeFeet,
    double? HeadingDegrees);

/// <summary>Kind of text shown in sync with replay (R15.04).</summary>
public enum FlightPlaybackTextKind
{
    Instruction,
    Readback,
    Crew,
    Note
}

/// <summary>One observed text message in sync with the replay position.</summary>
public sealed record FlightPlaybackTextMessage(
    long Sequence,
    DateTimeOffset TimestampUtc,
    FlightPlaybackTextKind Kind,
    AtcStation? Station,
    FlightRecordActorRole? ActorRole,
    string Text);

/// <summary>
/// Flight state rebuilt from events at or before the replay position.
/// Fields carry the last observed value; unobserved fields stay null.
/// </summary>
public sealed record RebuiltFlightState
{
    public FlightPhase Phase { get; init; } = FlightPhase.Unknown;
    public double? AltitudeFeet { get; init; }
    public double? IndicatedAirspeedKnots { get; init; }
    public double? GroundSpeedKnots { get; init; }
    public double? HeadingDegrees { get; init; }
    public double? VerticalSpeedFeetPerMinute { get; init; }
    public double? LatitudeDegrees { get; init; }
    public double? LongitudeDegrees { get; init; }
    public bool? IsOnGround { get; init; }
    public string? OriginAirportId { get; init; }
    public string? DestinationAirportId { get; init; }
    public string? RouteText { get; init; }
    public string? NextWaypointId { get; init; }
    public AtcStation? Station { get; init; }
    public decimal? FrequencyMHz { get; init; }
    public RadioUnit? RadioUnit { get; init; }
    public string? LastInstructionText { get; init; }
    public string? LastReadbackText { get; init; }
    public ReadbackStatus? LastReadbackStatus { get; init; }
    public string? LastCrewEventCode { get; init; }
    public string? LastCrewEventText { get; init; }
    public long? LastSequence { get; init; }
    public DateTimeOffset? LastEventUtc { get; init; }
}

/// <summary>
/// One synchronized replay frame: rebuilt state, track, text messages and
/// event log all reflect exactly the events at or before the position.
/// </summary>
public sealed record FlightPlaybackFrame
{
    public DateTimeOffset? PositionUtc { get; init; }
    public FlightPlaybackState State { get; init; }
    public double Speed { get; init; } = 1;
    public bool IsAtEnd { get; init; }
    public int AppliedEventCount { get; init; }
    public FlightRecordEvent? CurrentEvent { get; init; }
    public RebuiltFlightState FlightState { get; init; } = new();
    public IReadOnlyList<FlightPlaybackTrackPoint> Track { get; init; } = [];
    public IReadOnlyList<FlightPlaybackTextMessage> Messages { get; init; } = [];
    public IReadOnlyList<FlightRecordEvent> EventLog { get; init; } = [];
    public IReadOnlyList<FlightPlaybackBreakpoint> Breakpoints { get; init; } = [];
    public FlightPlaybackBreakpoint? ActiveBreakpoint { get; init; }
    public bool InBreakpoint => ActiveBreakpoint is not null;
}
