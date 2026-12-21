using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Coordinates one active audio playback at a time over the shared GlobalAudioQueue.
/// The manager enforces a single logical output: the host must report completion, failure
/// or cancellation for the exact active playback ID before another request can start.
/// It does not synthesize or play audio, apply preemption, pause/resume or retain history;
/// those are later R13 work.
/// </summary>
public sealed class GlobalAudioManager
{
    private const int MaxReasonLength = 256;

    private readonly object _gate = new();
    private readonly GlobalAudioQueue _queue;
    private AudioPlayback? _activePlayback;

    public GlobalAudioManager(GlobalAudioQueue? queue = null)
    {
        _queue = queue ?? new GlobalAudioQueue();
    }

    public int PendingCount => _queue.Count;

    public AudioPlayback? ActivePlayback
    {
        get { lock (_gate) return _activePlayback; }
    }

    public AudioQueueEnqueueResult Enqueue(AudioRequest? request) => _queue.Enqueue(request);

    /// <summary>
    /// Starts the highest-priority unexpired pending request when no playback is active.
    /// The returned playback ID identifies the single active attempt; no lower-priority
    /// request can overlap it until Complete/Fail/Cancel clears that exact ID.
    /// </summary>
    public AudioPlaybackResult TryStartNext(DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        lock (_gate)
        {
            if (_activePlayback is { } active)
                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackAlreadyActive,
                    "已有音频播报正在进行，不能在同一输出上重叠播放。",
                    active);

            if (!_queue.TryDequeue(out var request, now) || request is null)
                return Rejected(
                    AudioPlaybackOperationStatus.NoPendingRequest,
                    "没有待播报的音频请求。");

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
