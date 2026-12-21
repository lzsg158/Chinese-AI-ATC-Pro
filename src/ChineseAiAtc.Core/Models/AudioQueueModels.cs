namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Logical voice owner for the shared audio queue. The queue does not yet apply
/// priorities, interruption or per-role voice settings; those remain later work.
/// </summary>
public enum AudioRole
{
    AtcController,
    Copilot,
    Captain,
    Purser,
    CabinCrew,
    SystemAlert,
    Atis,
    Preview
}

/// <summary>
/// One text request waiting in the shared audio queue. Text is not synthesized or played
/// by the queue itself. Request IDs are unique among currently queued requests.
/// </summary>
public sealed record AudioRequest
{
    public string RequestId { get; init; } = string.Empty;
    public AudioRole Role { get; init; }
    public string Text { get; init; } = string.Empty;
    public AtcPhraseologyLanguage Language { get; init; } = AtcPhraseologyLanguage.Chinese;
}

public enum AudioQueueEnqueueStatus
{
    Enqueued,
    DuplicateRequestId,
    InvalidRequestId,
    InvalidRole,
    InvalidText,
    InvalidLanguage
}

public sealed record AudioQueueEnqueueResult
{
    public AudioQueueEnqueueStatus Status { get; init; }
    public string RequestId { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;

    public bool IsEnqueued => Status == AudioQueueEnqueueStatus.Enqueued;
}
