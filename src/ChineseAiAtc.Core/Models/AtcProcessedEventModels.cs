namespace ChineseAiAtc.Core.Models;

/// <summary>Persistence health for manager-level event-ID idempotency.</summary>
public enum AtcProcessedEventPersistenceStatus
{
    NotConfigured,
    Healthy,
    Degraded
}

/// <summary>
/// One durable manager-level processed event ID. The pilot message is represented only by
/// a hash so the idempotency store does not add another plaintext copy of call content.
/// </summary>
public sealed record AtcProcessedEventRecord
{
    public string EventId { get; init; } = string.Empty;
    public string SessionId { get; init; } = string.Empty;
    public string MessageHash { get; init; } = string.Empty;
    public DateTimeOffset RecordedAtUtc { get; init; }
}
