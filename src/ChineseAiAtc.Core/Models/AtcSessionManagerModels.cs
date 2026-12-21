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
    EventConflict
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

    public bool IsProcessed => Status == AtcPilotMessageRoutingStatus.Processed;
}
