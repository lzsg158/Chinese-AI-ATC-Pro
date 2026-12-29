namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Scheduling priority for an audio request. Safety-critical items are selected before
/// routine items, but the queue does not yet interrupt an already-active playback.
/// </summary>
public enum AudioPriority
{
    Routine = 0,
    Normal = 1,
    High = 2,
    SafetyCritical = 3,
    // Appended to preserve stored numeric values. Rank is between Normal and High.
    ControllerRoutine = 4
}

public static class AudioPriorityOrder
{
    public static int Rank(AudioPriority priority) => priority switch
    {
        AudioPriority.Routine => 0, AudioPriority.Normal => 1,
        AudioPriority.ControllerRoutine => 2, AudioPriority.High => 3,
        AudioPriority.SafetyCritical => 4, _ => -1
    };
}

/// <summary>
/// What to do with an active request when a higher-priority request must preempt it.
/// Cancel drops it; Restart re-queues the whole request for a later full playback.
/// Segment-level resume is not implemented yet.
/// </summary>
public enum AudioInterruptionPolicy
{
    Cancel,
    Restart
}

/// <summary>
/// Logical voice owner for the shared audio queue. Interruption, role settings and
/// playback history are coordinated by GlobalAudioManager; physical audio remains a host task.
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
    Preview,
    // Appended to preserve stored numeric values; terminal PA is separate from cabin roles.
    TerminalAnnouncement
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

    /// <summary>
    /// Optional per-request synthesis settings. A manager configured with role settings fills
    /// this from the role profile at enqueue time so later profile edits do not rewrite an
    /// already queued request. Null means no synthesis settings were applied.
    /// </summary>
    public AudioSynthesisSettings? Synthesis { get; init; }

    /// <summary>
    /// Optional logical output channel (trimmed, at most 64 characters). Null or blank means
    /// the manager's default channel. Distinct channel IDs may play concurrently only when
    /// they are backed by distinct physical outputs; the caller owns that mapping.
    /// </summary>
    public string? OutputChannel { get; init; }
    public AudioPriority Priority { get; init; } = AudioPriority.Routine;
    public AudioInterruptionPolicy InterruptionPolicy { get; init; } = AudioInterruptionPolicy.Cancel;

    /// <summary>
    /// Optional absolute UTC expiry. Expired requests are discarded on dequeue or
    /// PruneExpired, regardless of priority. Null means no expiry window.
    /// </summary>
    public DateTimeOffset? ExpiresAtUtc { get; init; }
}

public enum AudioQueueEnqueueStatus
{
    Enqueued,
    DuplicateRequestId,
    InvalidRequestId,
    InvalidRole,
    InvalidText,
    InvalidLanguage,
    InvalidPriority,
    InvalidExpiry,
    InvalidInterruptionPolicy,
    InvalidOutputChannel,
    QueueFull,
    DeviceUnavailable
}

public sealed record AudioQueueEnqueueResult
{
    public AudioQueueEnqueueStatus Status { get; init; }
    public string RequestId { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;

    public bool IsEnqueued => Status == AudioQueueEnqueueStatus.Enqueued;
}
