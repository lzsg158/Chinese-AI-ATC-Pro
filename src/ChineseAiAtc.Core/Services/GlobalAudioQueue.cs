using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// One shared priority queue for every voice role. Pending requests are ordered by priority
/// (higher first), then by enqueue order within the same priority. Expired requests are
/// discarded on dequeue or PruneExpired. The queue is thread-safe and owns only pending
/// text requests; synthesis, physical playback, active interruption/resume and history are
/// later R13 work.
/// </summary>
public sealed class GlobalAudioQueue
{
    public const int MaxRequestIdLength = 128;
    public const int MaxTextLength = 4096;
    public const int MaxOutputChannelLength = 64;

    private readonly int _capacity;
    public GlobalAudioQueue(int capacity = 1024)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _capacity = capacity;
    }

    private readonly object _gate = new();
    private readonly List<AudioRequest> _pending = [];
    private readonly HashSet<string> _pendingIds = new(StringComparer.Ordinal);

    public int Count
    {
        get { lock (_gate) return _pending.Count; }
    }

    /// <summary>
    /// Adds one request to the shared queue. IDs are unique among pending entries only;
    /// enqueueing the same ID after its earlier request was dequeued is allowed because
    /// durable/played-history deduplication is not part of this queue.
    /// </summary>
    public AudioQueueEnqueueResult Enqueue(AudioRequest? request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var requestId = request.RequestId is null ? string.Empty : request.RequestId.Trim();
        if (requestId.Length is 0 or > MaxRequestIdLength)
            return Reject(
                AudioQueueEnqueueStatus.InvalidRequestId,
                requestId,
                $"音频请求编号长度必须在 1 至 {MaxRequestIdLength} 之间。");

        if (!Enum.IsDefined(request.Role))
            return Reject(AudioQueueEnqueueStatus.InvalidRole, requestId, "音频角色无效。");

        if (!Enum.IsDefined(request.Language))
            return Reject(AudioQueueEnqueueStatus.InvalidLanguage, requestId, "音频语言无效。");

        if (!Enum.IsDefined(request.Priority))
            return Reject(AudioQueueEnqueueStatus.InvalidPriority, requestId, "音频优先级无效。");

        if (!Enum.IsDefined(request.InterruptionPolicy))
            return Reject(AudioQueueEnqueueStatus.InvalidInterruptionPolicy, requestId, "音频中断策略无效。");

        var outputChannel = NormalizeChannel(request.OutputChannel);
        if (outputChannel is { Length: > MaxOutputChannelLength })
            return Reject(
                AudioQueueEnqueueStatus.InvalidOutputChannel,
                requestId,
                $"音频输出通道长度不能超过 {MaxOutputChannelLength} 个字符。");

        if (request.ExpiresAtUtc is { } expiry
            && (expiry == default || expiry.Offset != TimeSpan.Zero))
            return Reject(
                AudioQueueEnqueueStatus.InvalidExpiry,
                requestId,
                "音频过期时间必须是有效的 UTC 时间。");

        var text = request.Text is null ? string.Empty : request.Text.Trim();
        if (text.Length is 0 or > MaxTextLength)
            return Reject(
                AudioQueueEnqueueStatus.InvalidText,
                requestId,
                $"音频文本长度必须在 1 至 {MaxTextLength} 之间。");

        var normalized = request with
        {
            RequestId = requestId,
            Text = text,
            OutputChannel = outputChannel
        };
        lock (_gate)
        {
            if (_pendingIds.Contains(requestId))
                return Reject(AudioQueueEnqueueStatus.DuplicateRequestId, requestId, "待播报队列中已存在相同的请求编号。");
            if (_pending.Count >= _capacity)
                return Reject(AudioQueueEnqueueStatus.QueueFull, requestId, "音频队列已满，请保留文字并稍后重试。");
            _pendingIds.Add(requestId);

            var index = 0;
            while (index < _pending.Count
                && AudioPriorityOrder.Rank(_pending[index].Priority) >= AudioPriorityOrder.Rank(normalized.Priority))
                index++;
            _pending.Insert(index, normalized);
        }

        return new AudioQueueEnqueueResult
        {
            Status = AudioQueueEnqueueStatus.Enqueued,
            RequestId = requestId,
            Message = "音频请求已进入共享队列。"
        };
    }

    /// <summary>
    /// Prunes expired entries and returns a copy of the highest-priority oldest request for
    /// one logical output channel. Null/blank selects the default channel. Does not remove it.
    /// </summary>
    public bool TryPeekForChannel(
        string? channel, out AudioRequest? request, DateTimeOffset? nowUtc = null)
    {
        var normalizedChannel = NormalizeChannel(channel);
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        lock (_gate)
        {
            PruneExpiredCore(now);
            var index = FindChannelIndex(normalizedChannel);
            if (index < 0)
            {
                request = null;
                return false;
            }

            request = _pending[index];
            return true;
        }
    }

    /// <summary>
    /// Removes expired pending requests and then the highest-priority oldest request for one
    /// logical output channel. Null/blank selects the default channel. Returns false when no
    /// unexpired request for that channel remains.
    /// </summary>
    public bool TryDequeueForChannel(
        string? channel, out AudioRequest? request, DateTimeOffset? nowUtc = null)
    {
        var normalizedChannel = NormalizeChannel(channel);
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        lock (_gate)
        {
            PruneExpiredCore(now);
            var index = FindChannelIndex(normalizedChannel);
            if (index < 0)
            {
                request = null;
                return false;
            }

            request = _pending[index];
            _pending.RemoveAt(index);
            _pendingIds.Remove(request.RequestId);
            return true;
        }
    }

    /// <summary>
    /// Removes expired pending requests and then the highest-priority oldest request.
    /// Returns false when no unexpired request remains. nowUtc defaults to current UTC.
    /// </summary>
    public bool TryDequeue(out AudioRequest? request, DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        lock (_gate)
        {
            PruneExpiredCore(now);
            if (_pending.Count == 0)
            {
                request = null;
                return false;
            }

            request = _pending[0];
            _pending.RemoveAt(0);
            _pendingIds.Remove(request.RequestId);
            return true;
        }
    }

    /// <summary>
    /// Prunes expired entries and returns a copy of the next scheduled request without removing it.
    /// Returns false when no unexpired request is pending.
    /// </summary>
    public bool TryPeek(out AudioRequest? request, DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        lock (_gate)
        {
            PruneExpiredCore(now);
            if (_pending.Count == 0)
            {
                request = null;
                return false;
            }

            request = _pending[0];
            return true;
        }
    }

    /// <summary>
    /// Removes every pending request whose expiry is at or before nowUtc.
    /// Returns how many requests were discarded.
    /// </summary>
    public int PruneExpired(DateTimeOffset nowUtc)
    {
        lock (_gate)
            return PruneExpiredCore(nowUtc);
    }

    /// <summary>
    /// Copies pending requests in their current scheduling order. Expired requests remain
    /// visible here until TryDequeue or PruneExpired removes them.
    /// </summary>
    public IReadOnlyList<AudioRequest> Snapshot()
    {
        lock (_gate)
            return _pending.ToArray();
    }

    /// <summary>
    /// Removes one pending request by ID (superseded or cancelled before it
    /// started). Returns false when no such pending request exists; an
    /// already-active playback is not affected.
    /// </summary>
    public bool RemovePending(string? requestId)
    {
        var id = requestId?.Trim();
        if (string.IsNullOrEmpty(id)) return false;
        lock (_gate)
        {
            var index = _pending.FindIndex(item =>
                string.Equals(item.RequestId, id, StringComparison.Ordinal));
            if (index < 0) return false;
            _pending.RemoveAt(index);
            _pendingIds.Remove(id);
            return true;
        }
    }

    /// <summary>Removes all pending requests and returns how many were removed.</summary>
    public int Clear()
    {
        lock (_gate)
        {
            var count = _pending.Count;
            _pending.Clear();
            _pendingIds.Clear();
            return count;
        }
    }

    private int FindChannelIndex(string? normalizedChannel)
    {
        for (var index = 0; index < _pending.Count; index++)
        {
            if (string.Equals(_pending[index].OutputChannel, normalizedChannel, StringComparison.Ordinal))
                return index;
        }

        return -1;
    }

    private static string? NormalizeChannel(string? channel)
    {
        var trimmed = channel?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private int PruneExpiredCore(DateTimeOffset nowUtc)
    {
        var removed = 0;
        for (var index = _pending.Count - 1; index >= 0; index--)
        {
            var item = _pending[index];
            if (item.ExpiresAtUtc is not { } expires || expires > nowUtc)
                continue;

            _pendingIds.Remove(item.RequestId);
            _pending.RemoveAt(index);
            removed++;
        }

        return removed;
    }

    private static AudioQueueEnqueueResult Reject(
        AudioQueueEnqueueStatus status, string requestId, string message) =>
        new()
        {
            Status = status,
            RequestId = requestId,
            Message = message
        };
}
