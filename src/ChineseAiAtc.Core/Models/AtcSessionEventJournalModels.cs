namespace ChineseAiAtc.Core.Models;

public enum AtcSessionEventJournalPersistenceStatus
{
    NotConfigured,
    Healthy,
    Degraded
}

public sealed record AtcSessionEventJournalSummary(
    string SessionId,
    long EventCount,
    DateTimeOffset LastEventAt,
    long FileSizeBytes);

/// <summary>
/// One pilot/controller conversation turn reconstructed from correlated journal events.
/// A null response means the session ended before a controller response was durably recorded.
/// </summary>
public sealed record AtcCallHistoryEntry(
    string SessionId,
    string CorrelationId,
    string? Callsign,
    string? PilotMessage,
    DateTimeOffset ReceivedAtUtc,
    long ReceivedSequence,
    string? ControllerResponse,
    DateTimeOffset? ResponseAtUtc,
    long? ResponseSequence,
    AtcStation? ControllerStation);


/// <summary>
/// Optional filters for searching locally persisted pilot/controller call history.
/// Time bounds refer to the pilot message's UTC receipt time.
/// </summary>
public sealed record AtcCallHistorySearchQuery
{
    public string? SessionId { get; init; }
    public string? Callsign { get; init; }
    public string? Text { get; init; }
    public AtcStation? ControllerStation { get; init; }
    public DateTimeOffset? FromUtc { get; init; }
    public DateTimeOffset? ToUtc { get; init; }
    public int MaxResults { get; init; } = 500;
}
