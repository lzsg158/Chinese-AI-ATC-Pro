using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Coordinates one active audio playback at a time over the shared GlobalAudioQueue.
/// The manager enforces a single logical output: the host must report completion, failure
/// or cancellation for the exact active playback ID before another request can start.
/// A higher-priority pending request can request preemption, but the host must stop the
/// active audio and confirm that stop before the higher-priority request may start. It does
/// not synthesize or play audio, pause/resume, restore from a played segment or retain history.
/// </summary>
public sealed class GlobalAudioManager
{
    public const int MaxPlaybackHistoryEntries = 1024;
    private const int MaxReasonLength = 256;

    private readonly object _gate = new();
    private readonly GlobalAudioQueue _queue;
    private readonly List<AudioPlaybackHistoryEntry> _history = [];
    private AudioPlayback? _activePlayback;
    private bool _stopRequested;
    private bool _paused;

    public GlobalAudioManager(GlobalAudioQueue? queue = null)
    {
        _queue = queue ?? new GlobalAudioQueue();
    }

    public int PendingCount => _queue.Count;

    public AudioPlayback? ActivePlayback
    {
        get { lock (_gate) return _activePlayback; }
    }

    public bool IsStopConfirmationPending
    {
        get { lock (_gate) return _stopRequested; }
    }

    public bool IsActivePlaybackPaused
    {
        get { lock (_gate) return _activePlayback is not null && _paused; }
    }

    /// <summary>Copies terminal playback attempts in chronological completion order (in-memory only).</summary>
    public IReadOnlyList<AudioPlaybackHistoryEntry> PlaybackHistory
    {
        get { lock (_gate) return _history.ToArray(); }
    }

    public int ClearPlaybackHistory()
    {
        lock (_gate)
        {
            var count = _history.Count;
            _history.Clear();
            return count;
        }
    }

    /// <summary>
    /// Adds a request to the shared queue. The active playback's ID and pending IDs are both
    /// treated as reserved until that playback leaves the active slot.
    /// </summary>
    public AudioQueueEnqueueResult Enqueue(AudioRequest? request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var requestId = request.RequestId is null ? string.Empty : request.RequestId.Trim();
        lock (_gate)
        {
            if (requestId.Length > 0
                && _activePlayback is { } active
                && string.Equals(active.Request.RequestId, requestId, StringComparison.Ordinal))
                return new AudioQueueEnqueueResult
                {
                    Status = AudioQueueEnqueueStatus.DuplicateRequestId,
                    RequestId = requestId,
                    Message = "活动播报或待播报队列中已存在相同的请求编号。"
                };

            return _queue.Enqueue(request);
        }
    }

    /// <summary>
    /// When idle, starts the highest-priority unexpired pending request. When a playback is
    /// active, returns PlaybackAlreadyActive unless a strictly higher-priority request is
    /// waiting; in that case it marks InterruptionRequired and waits for ConfirmStopped.
    /// The host must acknowledge the stop before calling this again to start the next item.
    /// </summary>
    public AudioPlaybackResult TryStartNext(DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        lock (_gate)
        {
            if (_activePlayback is { } active)
            {
                if (_stopRequested)
                    return Rejected(
                        AudioPlaybackOperationStatus.WaitingForStopConfirmation,
                        "已请求停止当前播报，等待宿主确认停止后才能开始下一条。",
                        active);

                if (_queue.TryPeek(out var pending, now)
                    && pending is not null
                    && (int)pending.Priority > (int)active.Request.Priority)
                {
                    _stopRequested = true;
                    return new AudioPlaybackResult
                    {
                        PlaybackId = active.PlaybackId,
                        Request = active.Request,
                        Status = AudioPlaybackOperationStatus.InterruptionRequired,
                        Message = "检测到更高优先级请求，请先停止当前播报并确认停止。"
                    };
                }

                if (_paused)
                    return Rejected(
                        AudioPlaybackOperationStatus.PlaybackPaused,
                        "当前音频播报已暂停，不能在同一输出上开始另一条。",
                        active);

                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackAlreadyActive,
                    "已有音频播报正在进行，不能在同一输出上重叠播放。",
                    active);
            }

            if (!_queue.TryDequeue(out var request, now) || request is null)
                return Rejected(
                    AudioPlaybackOperationStatus.NoPendingRequest,
                    "没有待播报的音频请求。");

            _stopRequested = false;
            _paused = false;
            var playback = new AudioPlayback(
                Guid.NewGuid().ToString("N"),
                request,
                now);
            _activePlayback = playback;
            return new AudioPlaybackResult
            {
                PlaybackId = playback.PlaybackId,
                Request = request,
                Status = AudioPlaybackOperationStatus.Started,
                Message = "音频播报已开始。"
            };
        }
    }

    /// <summary>
    /// Confirms that the host has physically stopped the active playback after an
    /// InterruptionRequired result. The active request is either dropped (Cancel policy)
    /// or re-queued for a full restart later (Restart policy). This method never starts the
    /// next request; the host must call TryStartNext after the active slot is released.
    /// </summary>
    public AudioPlaybackResult ConfirmStopped(string playbackId, DateTimeOffset? nowUtc = null)
    {
        if (string.IsNullOrWhiteSpace(playbackId))
            throw new ArgumentException("A playback ID is required.", nameof(playbackId));

        var normalizedId = playbackId.Trim();
        lock (_gate)
        {
            if (_activePlayback is not { } active
                || !string.Equals(active.PlaybackId, normalizedId, StringComparison.Ordinal))
                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackNotFound,
                    "未找到与该播报编号匹配的活动播报。");

            if (!_stopRequested)
                return Rejected(
                    AudioPlaybackOperationStatus.StopNotRequested,
                    "当前播报没有待确认的抢占停止请求。",
                    active);

            _activePlayback = null;
            _stopRequested = false;
            _paused = false;

            var message = "音频播报已停止并丢弃。";
            if (active.Request.InterruptionPolicy == AudioInterruptionPolicy.Restart)
            {
                var requeued = _queue.Enqueue(active.Request);
                message = requeued.IsEnqueued
                    ? "音频播报已停止并重新排队。"
                    : $"音频播报已停止，但重新排队失败：{requeued.Message}";
            }

            RecordHistory(active, AudioPlaybackOperationStatus.Stopped, message, nowUtc ?? DateTimeOffset.UtcNow);
            return new AudioPlaybackResult
            {
                PlaybackId = active.PlaybackId,
                Request = active.Request,
                Status = AudioPlaybackOperationStatus.Stopped,
                Message = message
            };
        }
    }

    /// <summary>
    /// Pauses the exact active playback. A paused attempt still owns the single active slot;
    /// it must be resumed, completed, failed, cancelled or preempted after stop confirmation.
    /// </summary>
    public AudioPlaybackResult PausePlayback(string playbackId)
    {
        if (string.IsNullOrWhiteSpace(playbackId))
            throw new ArgumentException("A playback ID is required.", nameof(playbackId));

        var normalized = playbackId.Trim();
        lock (_gate)
        {
            if (_activePlayback is not { } active
                || !string.Equals(active.PlaybackId, normalized, StringComparison.Ordinal))
                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackNotFound,
                    "未找到与该播报编号匹配的活动播报。");

            if (_stopRequested)
                return Rejected(
                    AudioPlaybackOperationStatus.WaitingForStopConfirmation,
                    "已请求停止当前播报，等待宿主确认停止后才能操作暂停/恢复。",
                    active);

            if (_paused)
                return Rejected(
                    AudioPlaybackOperationStatus.AlreadyPaused,
                    "音频播报已经处于暂停状态。",
                    active);

            _paused = true;
            return new AudioPlaybackResult
            {
                PlaybackId = active.PlaybackId,
                Request = active.Request,
                Status = AudioPlaybackOperationStatus.Paused,
                Message = "音频播报已暂停。"
            };
        }
    }

    /// <summary>Resumes the exact paused active playback without changing the active slot.</summary>
    public AudioPlaybackResult ResumePlayback(string playbackId)
    {
        if (string.IsNullOrWhiteSpace(playbackId))
            throw new ArgumentException("A playback ID is required.", nameof(playbackId));

        var normalized = playbackId.Trim();
        lock (_gate)
        {
            if (_activePlayback is not { } active
                || !string.Equals(active.PlaybackId, normalized, StringComparison.Ordinal))
                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackNotFound,
                    "未找到与该播报编号匹配的活动播报。");

            if (_stopRequested)
                return Rejected(
                    AudioPlaybackOperationStatus.WaitingForStopConfirmation,
                    "已请求停止当前播报，等待宿主确认停止后才能操作暂停/恢复。",
                    active);

            if (!_paused)
                return Rejected(
                    AudioPlaybackOperationStatus.NotPaused,
                    "音频播报当前未暂停。",
                    active);

            _paused = false;
            return new AudioPlaybackResult
            {
                PlaybackId = active.PlaybackId,
                Request = active.Request,
                Status = AudioPlaybackOperationStatus.Resumed,
                Message = "音频播报已恢复。"
            };
        }
    }

    public AudioPlaybackResult CompletePlayback(string playbackId, DateTimeOffset? nowUtc = null) =>
        FinishPlayback(
            playbackId,
            AudioPlaybackOperationStatus.Completed,
            "音频播报已完成。",
            _ => "音频播报已完成。",
            nowUtc);

    public AudioPlaybackResult FailPlayback(
        string playbackId, string? reason = null, DateTimeOffset? nowUtc = null) =>
        FinishPlayback(
            playbackId,
            AudioPlaybackOperationStatus.Failed,
            "音频播报失败。",
            fallback => NormalizeReason(reason, fallback),
            nowUtc);

    public AudioPlaybackResult CancelPlayback(
        string playbackId, string? reason = null, DateTimeOffset? nowUtc = null) =>
        FinishPlayback(
            playbackId,
            AudioPlaybackOperationStatus.Cancelled,
            "音频播报已取消。",
            fallback => NormalizeReason(reason, fallback),
            nowUtc);

    private AudioPlaybackResult FinishPlayback(
        string playbackId,
        AudioPlaybackOperationStatus status,
        string defaultMessage,
        Func<string, string> message,
        DateTimeOffset? nowUtc)
    {
        if (string.IsNullOrWhiteSpace(playbackId))
            throw new ArgumentException("A playback ID is required.", nameof(playbackId));

        var normalizedId = playbackId.Trim();
        lock (_gate)
        {
            if (_activePlayback is not { } active
                || !string.Equals(active.PlaybackId, normalizedId, StringComparison.Ordinal))
                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackNotFound,
                    "未找到与该播报编号匹配的活动播报。");

            _activePlayback = null;
            _stopRequested = false;
            _paused = false;
            var text = message(defaultMessage);
            RecordHistory(active, status, text, nowUtc ?? DateTimeOffset.UtcNow);
            return new AudioPlaybackResult
            {
                PlaybackId = active.PlaybackId,
                Request = active.Request,
                Status = status,
                Message = text
            };
        }
    }

    private void RecordHistory(
        AudioPlayback active,
        AudioPlaybackOperationStatus status,
        string message,
        DateTimeOffset endedAtUtc)
    {
        if (endedAtUtc < active.StartedAtUtc)
            endedAtUtc = active.StartedAtUtc;

        _history.Add(new AudioPlaybackHistoryEntry(
            active.PlaybackId,
            active.Request,
            active.StartedAtUtc,
            endedAtUtc,
            status,
            message));
        if (_history.Count > MaxPlaybackHistoryEntries)
            _history.RemoveAt(0);
    }

    private static AudioPlaybackResult Rejected(
        AudioPlaybackOperationStatus status,
        string message,
        AudioPlayback? active = null) =>
        new()
        {
            PlaybackId = active?.PlaybackId,
            Request = active?.Request,
            Status = status,
            Message = message
        };

    private static string NormalizeReason(string? reason, string fallback)
    {
        var value = reason?.Trim();
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return value.Length <= MaxReasonLength ? value : value[..MaxReasonLength];
    }
}
