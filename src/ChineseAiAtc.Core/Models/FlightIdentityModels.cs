namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Durable identity of one flight session, persisted so a restarted process
/// can restore the same flight (same flight id and session id) instead of
/// silently creating a new one. Restoring the session id also reconnects the
/// durable processed-event dedupe, which is keyed by session id.
/// </summary>
public sealed record FlightIdentityRecord
{
    /// <summary>Stable flight identity across process restarts.</summary>
    public string FlightId { get; init; } = string.Empty;

    /// <summary>Stable aircraft/session registry key, for example <c>sim:user</c>.</summary>
    public string AircraftKey { get; init; } = string.Empty;

    /// <summary>Session id to restore; must match the dedupe journal identity.</summary>
    public string SessionId { get; init; } = string.Empty;

    public string Callsign { get; init; } = string.Empty;
    public FlightPhase Phase { get; init; }
    public AtcStation Station { get; init; }

    /// <summary>Trusted project airport record id, when one was established.</summary>
    public string? AirportRecordId { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>Outcome of looking up a persisted flight identity for recovery.</summary>
public enum FlightIdentityLookupStatus
{
    /// <summary>A single consistent latest identity was found.</summary>
    Found,

    /// <summary>No identity was persisted for the requested key.</summary>
    NotFound,

    /// <summary>The identity journal is corrupt or unreadable; recovery fails closed.</summary>
    Corrupt,

    /// <summary>
    /// Persisted identities disagree (same flight id under different aircraft
    /// keys or callsigns); recovery fails closed instead of picking one.
    /// </summary>
    Conflict
}

/// <summary>Result of a flight-identity lookup; carries a reason on failure.</summary>
public sealed record FlightIdentityLookupResult
{
    public FlightIdentityLookupStatus Status { get; init; }
    public FlightIdentityRecord? Record { get; init; }
    public string? ErrorCode { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsFound => Status == FlightIdentityLookupStatus.Found;
}
