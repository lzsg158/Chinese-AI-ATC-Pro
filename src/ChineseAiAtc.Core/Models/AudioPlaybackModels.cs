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
    StopNotRequested,
    Paused,
    Resumed,
    PlaybackPaused,
    AlreadyPaused,
    NotPaused,
    DeviceManaged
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
        or AudioPlaybackOperationStatus.Stopped
        or AudioPlaybackOperationStatus.Paused
        or AudioPlaybackOperationStatus.Resumed;
}


/// <summary>
/// One terminal playback attempt retained in the manager's in-memory history.
/// Pause/resume transitions are state changes of the active attempt, not separate entries.
/// </summary>
public sealed record AudioPlaybackHistoryEntry(
    string PlaybackId,
    AudioRequest Request,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset EndedAtUtc,
    AudioPlaybackOperationStatus Status,
    string Message);
