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
