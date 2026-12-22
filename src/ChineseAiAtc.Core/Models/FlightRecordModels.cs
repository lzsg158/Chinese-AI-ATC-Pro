namespace ChineseAiAtc.Core.Models;

/// <summary>Kinds of offline flight-record events (MOD-32 / R15.01).</summary>
public enum FlightRecordEventType
{
    FlightStarted,
    StatusObserved,
    PhaseChanged,
    RouteObserved,
    ControllerEvent,
    ReadbackEvent,
    FrequencyChanged,
    FlightEnded,
    // R15.02: appended values keep schema v1 JSONL readable; old records
    // without crew fields load with null role/source. Records containing
    // these new types require a reader that knows them (additive migration,
    // no rewrite of existing files).
    CopilotEvent,
    CabinEvent
}

/// <summary>Who produced a crew flight-record event (R15.02).</summary>
public enum FlightRecordActorRole
{
    Unknown,
    PilotFlying,
    PilotMonitoring,
    Copilot,
    Captain,
    CabinCrew,
    System
}

/// <summary>Where a crew flight-record event came from (R15.02).</summary>
public enum FlightRecordEventSource
{
    Unknown,
    ManualEntry,
    Checklist,
    CabinInterphone,
    Announcement,
    SystemGenerated,
    Imported
}

/// <summary>
/// Caller-supplied observed values for one flight-record event. The recorder
/// assigns the per-flight sequence and UTC timestamp; every payload field is
/// optional and a missing value stays missing — it is never inferred.
/// </summary>
public sealed record FlightRecordEventDraft
{
    public string FlightId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public FlightRecordEventType Type { get; init; }
    public FlightPhase Phase { get; init; } = FlightPhase.Unknown;

    // Status observations (only what the caller actually observed).
    public double? AltitudeFeet { get; init; }
    public double? IndicatedAirspeedKnots { get; init; }
    public double? GroundSpeedKnots { get; init; }
    public double? HeadingDegrees { get; init; }
    public double? VerticalSpeedFeetPerMinute { get; init; }
    public double? LatitudeDegrees { get; init; }
    public double? LongitudeDegrees { get; init; }
    public bool? IsOnGround { get; init; }

    // Phase / route observations.
    public FlightPhase? PreviousPhase { get; init; }
    public string? OriginAirportId { get; init; }
    public string? DestinationAirportId { get; init; }
    public string? RouteText { get; init; }
    public string? NextWaypointId { get; init; }

    // Controller / readback observations.
    public AtcStation? Station { get; init; }
    public string? InstructionId { get; init; }
    public string? InstructionText { get; init; }
    public string? ReadbackText { get; init; }
    public ReadbackStatus? ReadbackStatus { get; init; }

    // Frequency-change observations.
    public AtcStation? FromStation { get; init; }
    public AtcStation? ToStation { get; init; }
    public decimal? FromFrequencyMHz { get; init; }
    public decimal? ToFrequencyMHz { get; init; }
    public RadioUnit? RadioUnit { get; init; }


    // Crew observations (R15.02). Null means not observed / not applicable;
    // role and source are required for copilot/cabin events by validation.
    public FlightRecordActorRole? ActorRole { get; init; }
    public FlightRecordEventSource? EventSource { get; init; }
    public string? CrewEventCode { get; init; }
    public string? EventText { get; init; }

    public string? Note { get; init; }
}

/// <summary>
/// One versioned, immutable flight-record event. Identity, monotonic
/// per-flight sequence, UTC timestamp, type and phase are always present;
/// payload fields carry only caller-observed values.
/// </summary>
public sealed record FlightRecordEvent
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public string FlightId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public long Sequence { get; init; }
    public DateTimeOffset TimestampUtc { get; init; }
    public FlightRecordEventType Type { get; init; }
    public FlightPhase Phase { get; init; } = FlightPhase.Unknown;

    public double? AltitudeFeet { get; init; }
    public double? IndicatedAirspeedKnots { get; init; }
    public double? GroundSpeedKnots { get; init; }
    public double? HeadingDegrees { get; init; }
    public double? VerticalSpeedFeetPerMinute { get; init; }
    public double? LatitudeDegrees { get; init; }
    public double? LongitudeDegrees { get; init; }
    public bool? IsOnGround { get; init; }

    public FlightPhase? PreviousPhase { get; init; }
    public string? OriginAirportId { get; init; }
    public string? DestinationAirportId { get; init; }
    public string? RouteText { get; init; }
    public string? NextWaypointId { get; init; }

    public AtcStation? Station { get; init; }
    public string? InstructionId { get; init; }
    public string? InstructionText { get; init; }
    public string? ReadbackText { get; init; }
    public ReadbackStatus? ReadbackStatus { get; init; }

    public AtcStation? FromStation { get; init; }
    public AtcStation? ToStation { get; init; }
    public decimal? FromFrequencyMHz { get; init; }
    public decimal? ToFrequencyMHz { get; init; }
    public RadioUnit? RadioUnit { get; init; }


    // Crew observations (R15.02). Null means not observed / not applicable;
    // role and source are required for copilot/cabin events by validation.
    public FlightRecordActorRole? ActorRole { get; init; }
    public FlightRecordEventSource? EventSource { get; init; }
    public string? CrewEventCode { get; init; }
    public string? EventText { get; init; }

    public string? Note { get; init; }
}

/// <summary>One validation problem found in a flight-record event.</summary>
public sealed record FlightRecordValidationIssue(string Code, string Path, string Message);

/// <summary>A run of missing sequence numbers for one flight. Never filled.</summary>
public sealed record FlightRecordSequenceGap(long FromSequence, long ToSequence);

/// <summary>One flight recovered from local JSONL storage.</summary>
public sealed record RecoveredFlightRecord
{
    public string FlightId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public IReadOnlyList<FlightRecordEvent> Events { get; init; } = [];
    public IReadOnlyList<FlightRecordSequenceGap> Gaps { get; init; } = [];
    public int DuplicateCount { get; init; }
    public bool HasGaps => Gaps.Count > 0;
    public long NextSequence =>
        Events.Count == 0 ? 1 : Events.Max(recordEvent => recordEvent.Sequence) + 1;
}

/// <summary>One non-fatal problem found while recovering a JSONL file.</summary>
public sealed record FlightRecordRecoveryIssue(int LineNumber, string Code, string Message);

/// <summary>Result of loading a local JSONL flight-record file.</summary>
public sealed record FlightRecordRecoveryResult
{
    public IReadOnlyDictionary<string, RecoveredFlightRecord> Flights { get; init; } =
        new Dictionary<string, RecoveredFlightRecord>();
    public IReadOnlyList<FlightRecordRecoveryIssue> Issues { get; init; } = [];
}
