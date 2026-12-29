namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Result of adding one ATC session to the multi-aircraft registry.
/// </summary>
public enum AtcSessionRegistrationStatus
{
    Registered,
    AircraftKeyAlreadyRegistered,
    SessionAlreadyRegistered
}

public sealed record AtcSessionRegistrationResult
{
    public AtcSessionRegistrationStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;

    public bool IsRegistered => Status == AtcSessionRegistrationStatus.Registered;
}

/// <summary>
/// Immutable snapshot of one session for host/UI reading. It contains copied values,
/// never a mutable session collection or response reference.
/// </summary>
public sealed record AtcSessionSummary
{
    public string AircraftKey { get; init; } = string.Empty;
    public string SessionId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public AtcStation ActiveStation { get; init; }
    public AtcPhraseologyLanguage PhraseologyLanguage { get; init; }
    public FlightPhase CurrentFlightPhase { get; init; }
    public AtcStation? ExpectedNextStation { get; init; }
    public AtcStation? PendingHandoffStation { get; init; }
    public bool HasPendingReadback { get; init; }
    public long ActiveFlightPlanVersion { get; init; }
    public string? ActiveFlightPlanOrigin { get; init; }
    public string? ActiveFlightPlanDestination { get; init; }
    public string? ActiveFlightPlanOriginRecordId { get; init; }
    public string? ActiveFlightPlanDestinationRecordId { get; init; }
    public string ActiveFlightPlanLabel => ActiveFlightPlanVersion <= 0
        ? "—"
        : $"#{ActiveFlightPlanVersion} {ActiveFlightPlanOrigin ?? ActiveFlightPlanOriginRecordId}→{ActiveFlightPlanDestination ?? ActiveFlightPlanDestinationRecordId}";
    public int HistoryCount { get; init; }
    public string? LastControllerResponse { get; init; }
    public int EventJournalCount { get; init; }
    public AtcSessionEventJournalPersistenceStatus EventJournalPersistenceStatus { get; init; }
    public string? EventJournalPersistenceErrorCode { get; init; }
}

/// <summary>
/// Outcome of routing one pilot message to a specific aircraft session.
/// </summary>
public enum AtcPilotMessageRoutingStatus
{
    Processed,
    AircraftNotFound,
    AmbiguousCallsign,
    CallsignNotUsable,
    CallsignMismatch,
    DuplicateEvent,
    EventConflict,
    HandoffContextChanged
}

public sealed record AtcPilotMessageRoutingResult
{
    public AtcPilotMessageRoutingStatus Status { get; init; }
    public string? EventId { get; init; }
    public string? AircraftKey { get; init; }
    public string? Callsign { get; init; }
    public AtcResponse? Response { get; init; }
    public IReadOnlyList<string> MatchingAircraftKeys { get; init; } = Array.Empty<string>();
    public string Message { get; init; } = string.Empty;
    public AiIntentCandidateEvaluation? AiIntentCandidateEvaluation { get; init; }

    public bool IsProcessed => Status == AtcPilotMessageRoutingStatus.Processed;
}
