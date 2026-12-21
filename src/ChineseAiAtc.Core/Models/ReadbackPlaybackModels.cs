namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Lifecycle state of one physical readback playback attempt. Dispatch readiness,
/// playback start, playback completion, playback failure and readback verification
/// remain separate events.
/// </summary>
public enum ReadbackPlaybackStatus
{
    Playing,
    Completed,
    Failed,
    Cancelled
}

public enum ReadbackPlaybackOperationStatus
{
    Started,
    Completed,
    Failed,
    Cancelled,
    NoDispatchedText,
    PlaybackAlreadyActive,
    PlaybackNotFound
}

/// <summary>
/// Result of starting or finishing one readback playback attempt. A playback ID is required
/// to complete, fail or cancel the specific attempt; stale IDs cannot affect another attempt.
/// </summary>
public sealed record ReadbackPlaybackResult
{
    public string? PlaybackId { get; init; }
    public string? InstructionId { get; init; }
    public string Text { get; init; } = string.Empty;
    public AtcPhraseologyLanguage Language { get; init; } = AtcPhraseologyLanguage.Chinese;
    public ReadbackPlaybackOperationStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public bool IsAccepted => Status is ReadbackPlaybackOperationStatus.Started
        or ReadbackPlaybackOperationStatus.Completed
        or ReadbackPlaybackOperationStatus.Failed
        or ReadbackPlaybackOperationStatus.Cancelled;
}
