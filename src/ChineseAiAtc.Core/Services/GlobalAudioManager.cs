using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Coordinates active audio playback per logical output channel over the shared
/// GlobalAudioQueue. Each channel has at most one active playback, while distinct channels
/// may play concurrently only when the host maps them to distinct physical outputs. The
/// default channel (null/blank) preserves the original single-output API. A higher-priority
/// pending request on the same channel can request preemption, but the host must stop the
/// active audio and confirm that stop before the higher-priority request may start. The
/// manager does not synthesize or play audio, pause/resume physical audio, restore played
/// segments or persist history.
/// </summary>
public sealed class GlobalAudioManager
{
    public const int MaxPlaybackHistoryEntries = 1024;
    private const int MaxReasonLength = 256;

    private readonly object _gate = new();
    private readonly GlobalAudioQueue _queue;
    private readonly GlobalAudioSettings? _settings;
    private readonly List<AudioPlaybackHistoryEntry> _history = [];
    private readonly Dictionary<string, ChannelState> _channels = new(StringComparer.Ordinal);
    private DeviceOutput? _device;

    /// <summary>Only one explicit Host device owner may drive playback. Legacy logical
    /// controls cannot fabricate a completion or start another output in this mode.</summary>
    public DeviceOutput AttachDeviceOutput(bool available = true)
    {
        lock (_gate)
        {
            if (_device is not null || _channels.Values.Any(state => state.ActivePlayback is not null))
                throw new InvalidOperationException("音频输出已有所有者或活动播报。");
            return _device = new DeviceOutput(this, available);
        }
    }

    public bool IsDeviceManaged { get { lock (_gate) return _device is not null; } }

    public sealed class DeviceOutput
    {
        private readonly GlobalAudioManager _owner;
        internal DeviceOutput(GlobalAudioManager owner, bool available)
        {
            _owner = owner;
            Available = available;
        }
        internal bool Available { get; private set; }
        public void Disable()
        {
            lock (_owner._gate)
            {
                Available = false;
                foreach (var request in _owner._queue.Snapshot()) _owner._queue.RemovePending(request.RequestId);
            }
        }
        public event Action<string>? StopRequested;
        internal void RequestStop(string playbackId) => StopRequested?.Invoke(playbackId);

        // One physical output for this composition, even if role profiles name
        // different logical channels. Never depend on unverified device mapping.
        public AudioPlaybackResult StartNext(DateTimeOffset now)
        {
            lock (_owner._gate)
            {
                if (!Available) return Rejected(AudioPlaybackOperationStatus.DeviceManaged, "音频设备未配置或不可用。");
                if (_owner._channels.Values.Any(state => state.ActivePlayback is not null))
                    return Rejected(AudioPlaybackOperationStatus.PlaybackAlreadyActive, "已有设备输出。");
                _owner._queue.PruneExpired(now);
                var next = _owner._queue.Snapshot().FirstOrDefault();
                return next is null
                    ? Rejected(AudioPlaybackOperationStatus.NoPendingRequest, "没有待播报的音频请求。")
                    : _owner.StartCore(next.OutputChannel, now, deviceOwned: true);
            }
        }

        public bool ConfirmStarted(string playbackId)
        {
            AudioRequest request;
            lock (_owner._gate)
            {
                if (!_owner.TryFindState(playbackId, out var state, out var active) || state.OutputStarted || state.StopRequested)
                    return false;
                state.OutputStarted = true;
                request = active.Request;
            }
            _owner.PlaybackStarted?.Invoke(request);
            return true;
        }

        public AudioPlaybackResult Finish(string playbackId, AudioPlaybackOperationStatus terminal,
            DateTimeOffset now)
        {
            if (terminal is not (AudioPlaybackOperationStatus.Completed or AudioPlaybackOperationStatus.Failed
                or AudioPlaybackOperationStatus.Cancelled))
                throw new ArgumentOutOfRangeException(nameof(terminal));
            lock (_owner._gate)
            {
                if (!_owner.TryFindState(playbackId, out var state, out _))
                    return Rejected(AudioPlaybackOperationStatus.PlaybackNotFound, "设备回执已失效。");
                if (terminal == AudioPlaybackOperationStatus.Completed)
                    terminal = state.StopRequested ? AudioPlaybackOperationStatus.Cancelled
                        : !state.OutputStarted ? AudioPlaybackOperationStatus.Failed : terminal;
                var message = terminal switch
                {
                    AudioPlaybackOperationStatus.Completed => "设备确认播报完成。",
                    AudioPlaybackOperationStatus.Cancelled => "设备确认播报取消。",
                    _ => "语音合成或设备播报失败。"
                };
                return _owner.FinishPlayback(playbackId, terminal, message, _ => message, now, deviceOwned: true);
            }
        }
    }

    private AudioPlaybackResult DeviceManaged(string? playbackId = null) => new()
    {
        PlaybackId = playbackId, Status = AudioPlaybackOperationStatus.DeviceManaged,
        Message = "由语音设备运行时管理，不能手工标记播放成功或启动另一条。"
    };


    /// <summary>
    /// Raised after a request transitions to Started on a channel. In the offline
    /// model this is the first audio-frame signal; real audio output and first-frame
    /// confirmation remain Windows/audio verification items.
    /// </summary>
    public event Action<AudioRequest>? PlaybackStarted;

    public GlobalAudioManager(
        GlobalAudioQueue? queue = null,
        GlobalAudioSettings? settings = null)
    {
        _queue = queue ?? new GlobalAudioQueue();
        _settings = settings;
    }

    /// <summary>
    /// Optional live role settings applied to requests accepted by this manager. A null value
    /// keeps the original behavior of queueing requests exactly as supplied.
    /// </summary>
    public GlobalAudioSettings? Settings => _settings;

    public int PendingCount => _queue.Count;

    /// <summary>
    /// Copies pending requests in their current scheduling order. Expired entries remain
    /// visible until dequeue or PruneExpired removes them.
    /// </summary>
    public IReadOnlyList<AudioRequest> PendingRequests => _queue.Snapshot();

    /// <summary>Active playback on the default channel (compatibility convenience).</summary>
    public AudioPlayback? ActivePlayback => ActivePlaybackForChannel(null);

    public AudioPlayback? ActivePlaybackForChannel(string? channel)
    {
        var key = NormalizeChannel(channel) ?? string.Empty;
        lock (_gate)
            return _channels.TryGetValue(key, out var state) ? state.ActivePlayback : null;
    }

    /// <summary>Copies active playbacks across all channels, ordered by channel ID.</summary>
    public IReadOnlyList<AudioPlayback> ActivePlaybacks
    {
        get
        {
            lock (_gate)
                return _channels.Values
                    .Where(state => state.ActivePlayback is not null)
                    .OrderBy(state => state.Channel, StringComparer.Ordinal)
                    .Select(state => state.ActivePlayback!)
                    .ToArray();
        }
    }

    /// <summary>True only after the device start callback (or legacy logical start).</summary>
    public bool HasOutputStarted(string playbackId)
    {
        lock (_gate) return TryFindState(playbackId, out var state, out _) && state.OutputStarted;
    }

    public bool IsStopConfirmationPending => IsStopConfirmationPendingForChannel(null);

    public bool IsStopConfirmationPendingForChannel(string? channel)
    {
        var key = NormalizeChannel(channel) ?? string.Empty;
        lock (_gate)
            return _channels.TryGetValue(key, out var state) && state.StopRequested;
    }

    public bool IsActivePlaybackPaused => IsActivePlaybackPausedForChannel(null);

    public bool IsActivePlaybackPausedForChannel(string? channel)
    {
        var key = NormalizeChannel(channel) ?? string.Empty;
        lock (_gate)
            return _channels.TryGetValue(key, out var state)
                && state.ActivePlayback is not null
                && state.Paused;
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
    /// Adds a request to the shared queue. Any currently active request ID across channels and
    /// any pending ID are reserved until that playback leaves its active slot.
    /// </summary>
    public AudioQueueEnqueueResult Enqueue(AudioRequest? request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var requestId = request.RequestId is null ? string.Empty : request.RequestId.Trim();
        lock (_gate)
        {
            if (_device is { Available: false }) return new()
            {
                Status = AudioQueueEnqueueStatus.DeviceUnavailable, RequestId = requestId,
                Message = "音频设备未配置或不可用，未入队。"
            };
            if (requestId.Length > 0
                && _channels.Values.Any(state =>
                    state.ActivePlayback is { } active
                    && string.Equals(active.Request.RequestId, requestId, StringComparison.Ordinal)))
                return new AudioQueueEnqueueResult
                {
                    Status = AudioQueueEnqueueStatus.DuplicateRequestId,
                    RequestId = requestId,
                    Message = "活动播报或待播报队列中已存在相同的请求编号。"
                };

            return _queue.Enqueue(ApplyRoleSettings(request));
        }
    }

    /// <summary>
    /// Copies the current role profile into a request snapshot. An explicit request channel is
    /// preserved; otherwise the role channel becomes the request channel. Voice, volume, speed
    /// and style are always resolved for the request so the TTS adapter does not need to look
    /// up mutable settings later.
    /// </summary>
    private AudioRequest ApplyRoleSettings(AudioRequest request)
    {
        if (_settings is null)
            return request;

        var profile = _settings.GetProfile(request.Role);
        if (profile is null)
            return request;

        var synthesis = new AudioSynthesisSettings
        {
            VoiceId = _settings.GetEffectiveVoiceId(request.Role, request.Language),
            Volume = profile.Volume,
            Speed = profile.Speed,
            Style = profile.Style
        };
        return request with
        {
            OutputChannel = string.IsNullOrWhiteSpace(request.OutputChannel)
                ? profile.OutputChannel
                : request.OutputChannel,
            Synthesis = synthesis
        };
    }

    /// <summary>Removes one still-pending request by ID; active playbacks are untouched.</summary>
    public bool RemovePending(string? requestId) => _queue.RemovePending(requestId);

    /// <summary>Discards pending requests expired at or before nowUtc; returns the count.</summary>
    public int PruneExpiredPending(DateTimeOffset nowUtc) => _queue.PruneExpired(nowUtc);

    /// <summary>Starts the next request on the default channel; other channels are untouched.</summary>
    public AudioPlaybackResult TryStartNext(DateTimeOffset? nowUtc = null) =>
        TryStartNextForChannel(null, nowUtc);

    /// <summary>
    /// On one channel, when idle starts the highest-priority unexpired pending request.
    /// When a playback is active on that channel, returns PlaybackAlreadyActive unless a
    /// strictly higher-priority request is waiting for the same channel; then it marks
    /// InterruptionRequired and waits for ConfirmStopped. Null/blank selects the default
    /// channel. Other channels may start and play concurrently if they use distinct channels.
    /// </summary>
    public AudioPlaybackResult TryStartNextForChannel(
        string? channel, DateTimeOffset? nowUtc = null) =>
        StartCore(channel, nowUtc);

    private AudioPlaybackResult StartCore(
        string? channel, DateTimeOffset? nowUtc, bool deviceOwned = false)
    {
        var normalizedChannel = NormalizeChannel(channel);
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        AudioRequest? startedRequest = null;
        AudioPlaybackResult result;
        lock (_gate)
        {
            if (_device is not null && !deviceOwned) return DeviceManaged();
            var state = GetOrCreateState(normalizedChannel);
            if (state.ActivePlayback is { } active)
            {
                if (state.StopRequested)
                    return Rejected(
                        AudioPlaybackOperationStatus.WaitingForStopConfirmation,
                        "已请求停止当前播报，等待宿主确认停止后才能开始下一条。",
                        active);

                if (_queue.TryPeekForChannel(normalizedChannel, out var pending, now)
                    && pending is not null
                    && AudioPriorityOrder.Rank(pending.Priority) > AudioPriorityOrder.Rank(active.Request.Priority))
                {
                    state.StopRequested = true;
                    return new AudioPlaybackResult
                    {
                        PlaybackId = active.PlaybackId,
                        Request = active.Request,
                        Status = AudioPlaybackOperationStatus.InterruptionRequired,
                        Message = "检测到同通道更高优先级请求，请先停止当前播报并确认停止。"
                    };
                }

                if (state.Paused)
                    return Rejected(
                        AudioPlaybackOperationStatus.PlaybackPaused,
                        "当前音频播报已暂停，不能在同一输出上开始另一条。",
                        active);

                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackAlreadyActive,
                    "已有音频播报正在进行，不能在同一输出上重叠播放。",
                    active);
            }

            if (!_queue.TryDequeueForChannel(normalizedChannel, out var request, now)
                || request is null)
                return Rejected(
                    AudioPlaybackOperationStatus.NoPendingRequest,
                    "没有待播报的音频请求。");

            state.StopRequested = false;
            state.Paused = false;
            var playback = new AudioPlayback(
                Guid.NewGuid().ToString("N"),
                request,
                now);
            state.ActivePlayback = playback;
            state.OutputStarted = !deviceOwned;
            startedRequest = deviceOwned ? null : request;
            result = new AudioPlaybackResult
            {
                PlaybackId = playback.PlaybackId,
                Request = request,
                Status = AudioPlaybackOperationStatus.Started,
                Message = deviceOwned ? "已预留设备输出，等待设备开始回执。" : "音频播报已开始。"
            };
        }

        if (startedRequest is not null)
            PlaybackStarted?.Invoke(startedRequest);
        return result;
    }

    /// <summary>
    /// Confirms that the host has physically stopped an active playback after an
    /// InterruptionRequired result. The interrupted request is either dropped (Cancel policy)
    /// or re-queued for a full restart later (Restart policy). This method never starts the
    /// next request; the host must call TryStartNextForChannel after the slot is released.
    /// </summary>
    public AudioPlaybackResult ConfirmStopped(string playbackId, DateTimeOffset? nowUtc = null)
    {
        if (string.IsNullOrWhiteSpace(playbackId))
            throw new ArgumentException("A playback ID is required.", nameof(playbackId));

        var normalizedId = playbackId.Trim();
        lock (_gate)
        {
            if (_device is not null) return DeviceManaged(playbackId);
            if (!TryFindState(normalizedId, out var state, out var active))
                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackNotFound,
                    "未找到与该播报编号匹配的活动播报。");

            if (!state.StopRequested)
                return Rejected(
                    AudioPlaybackOperationStatus.StopNotRequested,
                    "当前播报没有待确认的抢占停止请求。",
                    active);

            ClearActive(state);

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
    /// Pauses the exact active playback. A paused attempt still owns its channel slot; it
    /// must be resumed, completed, failed, cancelled or preempted after stop confirmation.
    /// </summary>
    public AudioPlaybackResult PausePlayback(string playbackId)
    {
        if (IsDeviceManaged) return CancelPlayback(playbackId); // explicit stop; no unverified pause/resume

        if (string.IsNullOrWhiteSpace(playbackId))
            throw new ArgumentException("A playback ID is required.", nameof(playbackId));

        var normalized = playbackId.Trim();
        lock (_gate)
        {
            if (!TryFindState(normalized, out var state, out var active))
                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackNotFound,
                    "未找到与该播报编号匹配的活动播报。");

            if (state.StopRequested)
                return Rejected(
                    AudioPlaybackOperationStatus.WaitingForStopConfirmation,
                    "已请求停止当前播报，等待宿主确认停止后才能操作暂停/恢复。",
                    active);

            if (state.Paused)
                return Rejected(
                    AudioPlaybackOperationStatus.AlreadyPaused,
                    "音频播报已经处于暂停状态。",
                    active);

            state.Paused = true;
            return new AudioPlaybackResult
            {
                PlaybackId = active.PlaybackId,
                Request = active.Request,
                Status = AudioPlaybackOperationStatus.Paused,
                Message = "音频播报已暂停。"
            };
        }
    }

    /// <summary>Resumes the exact paused active playback without changing its channel slot.</summary>
    public AudioPlaybackResult ResumePlayback(string playbackId)
    {
        if (IsDeviceManaged) return DeviceManaged(playbackId);

        if (string.IsNullOrWhiteSpace(playbackId))
            throw new ArgumentException("A playback ID is required.", nameof(playbackId));

        var normalized = playbackId.Trim();
        lock (_gate)
        {
            if (!TryFindState(normalized, out var state, out var active))
                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackNotFound,
                    "未找到与该播报编号匹配的活动播报。");

            if (state.StopRequested)
                return Rejected(
                    AudioPlaybackOperationStatus.WaitingForStopConfirmation,
                    "已请求停止当前播报，等待宿主确认停止后才能操作暂停/恢复。",
                    active);

            if (!state.Paused)
                return Rejected(
                    AudioPlaybackOperationStatus.NotPaused,
                    "音频播报当前未暂停。",
                    active);

            state.Paused = false;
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

    public AudioPlaybackResult CancelPlayback(string playbackId, string? reason = null, DateTimeOffset? nowUtc = null)
    {
        DeviceOutput? device;
        AudioPlayback? pendingStop = null;
        lock (_gate)
        {
            device = _device;
            if (device is not null)
            {
                if (!TryFindState(playbackId, out var state, out var playback))
                    return Rejected(AudioPlaybackOperationStatus.PlaybackNotFound, "没有匹配的活动设备输出。");
                state.StopRequested = true;
                pendingStop = playback;
            }
        }
        if (device is not null)
        {
            device.RequestStop(playbackId);
            return Rejected(AudioPlaybackOperationStatus.WaitingForStopConfirmation,
                "已请求停止设备输出，等待真实终态确认。", pendingStop);
        }
        return FinishPlayback(playbackId, AudioPlaybackOperationStatus.Cancelled, "音频播报已取消。",
            fallback => NormalizeReason(reason, fallback), nowUtc);
    }

    private AudioPlaybackResult FinishPlayback(
        string playbackId,
        AudioPlaybackOperationStatus status,
        string defaultMessage,
        Func<string, string> message,
        DateTimeOffset? nowUtc, bool deviceOwned = false)
    {
        if (string.IsNullOrWhiteSpace(playbackId))
            throw new ArgumentException("A playback ID is required.", nameof(playbackId));

        var normalizedId = playbackId.Trim();
        lock (_gate)
        {
            if (_device is not null && !deviceOwned) return DeviceManaged(playbackId);
            if (!TryFindState(normalizedId, out var state, out var active))
                return Rejected(
                    AudioPlaybackOperationStatus.PlaybackNotFound,
                    "未找到与该播报编号匹配的活动播报。");

            ClearActive(state);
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

    private ChannelState GetOrCreateState(string? normalizedChannel)
    {
        var key = normalizedChannel ?? string.Empty;
        if (!_channels.TryGetValue(key, out var state))
        {
            state = new ChannelState(key);
            _channels[key] = state;
        }

        return state;
    }

    private bool TryFindState(
        string normalizedPlaybackId,
        out ChannelState state,
        out AudioPlayback active)
    {
        foreach (var candidate in _channels.Values)
        {
            if (candidate.ActivePlayback is { } playback
                && string.Equals(playback.PlaybackId, normalizedPlaybackId, StringComparison.Ordinal))
            {
                state = candidate;
                active = playback;
                return true;
            }
        }

        state = null!;
        active = null!;
        return false;
    }

    private static void ClearActive(ChannelState state)
    {
        state.ActivePlayback = null;
        state.StopRequested = false;
        state.Paused = false;
        state.OutputStarted = false;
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

    private static string? NormalizeChannel(string? channel)
    {
        var trimmed = channel?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private sealed class ChannelState
    {
        public ChannelState(string channel)
        {
            Channel = channel;
        }

        public string Channel { get; }
        public AudioPlayback? ActivePlayback { get; set; }
        public bool StopRequested { get; set; }
        public bool Paused { get; set; }
        public bool OutputStarted { get; set; }
    }
}
