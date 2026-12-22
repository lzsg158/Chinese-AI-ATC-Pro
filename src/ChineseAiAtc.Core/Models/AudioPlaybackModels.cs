namespace ChineseAiAtc.Core.Models;

public enum AudioPlaybackOperationStatus
{
    Started,
    Completed,
    Failed,
    Cancelled,
    PlaybackAlreadyActive,
    NoPendingRequest,
    PlaybackNotFound,
    InterruptionRequired,
    WaitingForStopConfirmation,
    Stopped,
    StopNotRequested
}

/// <summary>The currently active playback handed to the host/TTS output adapter.</summary>
public sealed record AudioPlayback(
    string PlaybackId,
    AudioRequest Request,
    DateTimeOffset StartedAtUtc);

public sealed record AudioPlaybackResult
{
    public string? PlaybackId { get; init; }
    public AudioRequest? Request { get; init; }
    public AudioPlaybackOperationStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public bool IsAccepted => Status is AudioPlaybackOperationStatus.Started
        or AudioPlaybackOperationStatus.Completed
        or AudioPlaybackOperationStatus.Failed
        or AudioPlaybackOperationStatus.Cancelled
        or AudioPlaybackOperationStatus.Stopped;
}
