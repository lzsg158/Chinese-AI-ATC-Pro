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
