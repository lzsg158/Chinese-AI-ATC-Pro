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
    private const int MaxReasonLength = 256;

    private readonly object _gate = new();
    private readonly GlobalAudioQueue _queue;
    private AudioPlayback? _activePlayback;
    private bool _stopRequested;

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
    public AudioPlaybackResult ConfirmStopped(string playbackId)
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

            var message = "音频播报已停止并丢弃。";
            if (active.Request.InterruptionPolicy == AudioInterruptionPolicy.Restart)
            {
                var requeued = _queue.Enqueue(active.Request);
                message = requeued.IsEnqueued
                    ? "音频播报已停止并重新排队。"
                    : $"音频播报已停止，但重新排队失败：{requeued.Message}";
            }

            return new AudioPlaybackResult
            {
                PlaybackId = active.PlaybackId,
                Request = active.Request,
                Status = AudioPlaybackOperationStatus.Stopped,
                Message = message
            };
        }
    }

    public AudioPlaybackResult CompletePlayback(string playbackId) =>
        FinishPlayback(
            playbackId,
            AudioPlaybackOperationStatus.Completed,
            "音频播报已完成。",
            _ => "音频播报已完成。");

    public AudioPlaybackResult FailPlayback(string playbackId, string? reason = null) =>
        FinishPlayback(
            playbackId,
            AudioPlaybackOperationStatus.Failed,
            "音频播报失败。",
            fallback => NormalizeReason(reason, fallback));

    public AudioPlaybackResult CancelPlayback(string playbackId, string? reason = null) =>
        FinishPlayback(
            playbackId,
            AudioPlaybackOperationStatus.Cancelled,
            "音频播报已取消。",
            fallback => NormalizeReason(reason, fallback));

    private AudioPlaybackResult FinishPlayback(
        string playbackId,
        AudioPlaybackOperationStatus status,
        string defaultMessage,
        Func<string, string> message)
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
            var text = message(defaultMessage);
            return new AudioPlaybackResult
            {
                PlaybackId = active.PlaybackId,
                Request = active.Request,
                Status = status,
                Message = text
            };
        }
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
