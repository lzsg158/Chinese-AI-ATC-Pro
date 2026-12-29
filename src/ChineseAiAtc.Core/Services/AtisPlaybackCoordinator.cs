using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R14.04: coordinates ATIS playback over <see cref="AtisInformationManager"/>
/// (which edition is current) and <see cref="GlobalAudioManager"/> (the
/// shared queue). Automatic, operator-manual and caller-recognised voice
/// requests all enqueue the same edition text at the lowest
/// <see cref="AudioPriority.Routine"/> priority with role
/// <see cref="AudioRole.Atis"/>, so ATIS never preempts safety alerts or
/// higher-priority roles and always yields to them in queue order.
///
/// Same-edition repeats deduplicate by stable request ID while pending or
/// playing; automatic triggers additionally never replay an edition that
/// already finished. A newer edition supersedes a still-pending older
/// request on the same language/channel; an older or expired edition never
/// replaces a newer one. No STT/TTS/player, clearance, seat, frequency or
/// flight-state change happens here.
/// </summary>
public sealed class AtisPlaybackCoordinator
{
    private readonly object _gate = new();
    private readonly AtisInformationManager _atis;
    private readonly GlobalAudioManager _audio;
    private readonly Func<DateTimeOffset> _clock;

    // key: language|channel -> latest tracked request for that output
    private readonly Dictionary<string, Tracked> _latestByOutput = new();
    private readonly Dictionary<string, Tracked> _byRequestId = new();

    private sealed class Tracked(AtisPlaybackRequest request)
    {
        public AtisPlaybackRequest Request { get; } = request;
        public bool Finished { get; set; }
    }

    public AtisPlaybackCoordinator(
        AtisInformationManager atis,
        GlobalAudioManager audio,
        Func<DateTimeOffset>? clock = null)
    {
        _atis = atis ?? throw new ArgumentNullException(nameof(atis));
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public AtisPlaybackResult RequestAutomatic(
        AtcPhraseologyLanguage language, string? outputChannel = null) =>
        Request(AtisPlaybackTrigger.Automatic, language, outputChannel, null);

    public AtisPlaybackResult RequestManual(
        AtcPhraseologyLanguage language, string? outputChannel = null,
        long? expectedEditionSequence = null) =>
        Request(AtisPlaybackTrigger.Manual, language, outputChannel,
            expectedEditionSequence);

    /// <summary>
    /// Accepts only an already-recognised ATIS request intent. The text is
    /// carried for traceability and is never parsed as audio or a clearance.
    /// </summary>
    public AtisPlaybackResult RequestFromRecognizedVoice(
        AtisVoiceRequestInput? input,
        AtcPhraseologyLanguage language, string? outputChannel = null)
    {
        if (input is null || input.Intent != AtisRecognizedIntent.RequestAtis
            || string.IsNullOrWhiteSpace(input.RecognizedText))
            return Reject(AtisPlaybackRequestStatus.RejectedInvalid,
                "语音请求未识别为ATIS请求，已忽略。");
        return Request(AtisPlaybackTrigger.VoiceRequest, language,
            outputChannel, input.ExpectedEditionSequence);
    }

    /// <summary>Discards pending ATIS requests whose edition has expired.</summary>
    public int PruneExpired(DateTimeOffset? now = null)
    {
        var at = now ?? _clock();
        var removed = _audio.PruneExpiredPending(at);
        lock (_gate)
        {
            foreach (var tracked in _byRequestId.Values)
                if (!tracked.Finished && tracked.Request.ExpiresAt <= at)
                    tracked.Finished = true;
        }
        return removed;
    }

    /// <summary>Cancels a pending request, or the active playback if started.</summary>
    public AtisPlaybackResult Cancel(string? requestId, string? reason = null) =>
        Finish(requestId, AtisPlaybackRequestStatus.Cancelled, reason);

    /// <summary>Marks a request failed (pending removed, active failed).</summary>
    public AtisPlaybackResult Fail(string? requestId, string? reason = null) =>
        Finish(requestId, AtisPlaybackRequestStatus.Failed, reason);

    /// <summary>Marks an active playback completed; pending is left queued.</summary>
    public AtisPlaybackResult Complete(string? requestId) =>
        Finish(requestId, AtisPlaybackRequestStatus.Completed, null);

    private AtisPlaybackResult Request(
        AtisPlaybackTrigger trigger,
        AtcPhraseologyLanguage language,
        string? outputChannel,
        long? expectedEditionSequence)
    {
        if (!Enum.IsDefined(language))
            return Reject(AtisPlaybackRequestStatus.RejectedInvalid, "语言无效。");
        var channel = string.IsNullOrWhiteSpace(outputChannel)
            ? null : outputChannel.Trim();
        if (channel is { Length: > GlobalAudioQueue.MaxOutputChannelLength })
            return Reject(AtisPlaybackRequestStatus.RejectedInvalid,
                "逻辑输出通道过长。");

        var now = _clock();
        var edition = _atis.GetBroadcastable(now);
        if (edition is null)
            return Reject(AtisPlaybackRequestStatus.RejectedNoBroadcastableEdition,
                "当前无有效ATIS版次（未发布或已过期），不播放。");
        if (expectedEditionSequence is { } expected)
        {
            if (expected < edition.Sequence)
                return Reject(AtisPlaybackRequestStatus.RejectedStaleEdition,
                    "请求的ATIS版次已过期，不覆盖当前版次。");
            if (expected > edition.Sequence)
                return Reject(AtisPlaybackRequestStatus.RejectedInvalid,
                    "请求的ATIS版次不存在。");
        }

        var key = $"{language}|{channel ?? string.Empty}";
        lock (_gate)
        {
            _latestByOutput.TryGetValue(key, out var latest);
            if (latest is not null && !latest.Finished
                && !_audio.PendingRequests.Any(item => string.Equals(
                    item.RequestId, latest.Request.RequestId, StringComparison.Ordinal))
                && !_audio.ActivePlaybacks.Any(item => string.Equals(
                    item.Request.RequestId, latest.Request.RequestId, StringComparison.Ordinal)))
            {
                // The shared audio manager already consumed the request through
                // another output path (device completion, cancellation or failure).
                latest.Finished = true;
            }
            if (latest is not null
                && latest.Request.EditionSequence == edition.Sequence)
            {
                if (!latest.Finished)
                    return new AtisPlaybackResult(
                        AtisPlaybackRequestStatus.Deduplicated, latest.Request,
                        "同版次ATIS已在待播或播放中，去重。");
                if (trigger == AtisPlaybackTrigger.Automatic)
                    return new AtisPlaybackResult(
                        AtisPlaybackRequestStatus.Deduplicated, latest.Request,
                        "同版次ATIS已自动播放过，不重复。");
            }
            if (latest is not null
                && latest.Request.EditionSequence > edition.Sequence)
                return Reject(AtisPlaybackRequestStatus.RejectedStaleEdition,
                    "已有更新版次ATIS，旧版次不覆盖。");

            var superseded = false;
            if (latest is not null && !latest.Finished
                && latest.Request.EditionSequence < edition.Sequence)
            {
                // Newer edition replaces a still-pending older request. An
                // already-playing older edition is left to finish; the new
                // request queues behind higher-priority work as usual.
                if (_audio.RemovePending(latest.Request.RequestId))
                {
                    latest.Finished = true;
                    superseded = true;
                }
            }

            var request = new AtisPlaybackRequest
            {
                RequestId = StableId(edition, language, channel),
                AirportId = edition.AirportId,
                EditionSequence = edition.Sequence,
                InformationCode = edition.Code,
                Language = language,
                Role = AudioRole.Atis,
                OutputChannel = channel,
                Trigger = trigger,
                RequestedAt = now,
                ExpiresAt = edition.ValidUntil
            };

            var enqueue = _audio.Enqueue(new AudioRequest
            {
                RequestId = request.RequestId,
                Role = AudioRole.Atis,
                Text = language == AtcPhraseologyLanguage.Chinese
                    ? edition.TextZh : edition.TextEn,
                Language = language,
                OutputChannel = channel,
                Priority = AudioPriority.Routine,
                InterruptionPolicy = AudioInterruptionPolicy.Cancel,
                ExpiresAtUtc = edition.ValidUntil.ToUniversalTime()
            });

            if (enqueue.Status == AudioQueueEnqueueStatus.DuplicateRequestId)
                return new AtisPlaybackResult(
                    AtisPlaybackRequestStatus.Deduplicated, request,
                    "同版次ATIS请求已存在，去重。");
            if (!enqueue.IsEnqueued)
                return Reject(AtisPlaybackRequestStatus.RejectedInvalid,
                    enqueue.Message);

            var tracked = new Tracked(request);
            _latestByOutput[key] = tracked;
            _byRequestId[request.RequestId] = tracked;
            return new AtisPlaybackResult(
                superseded
                    ? AtisPlaybackRequestStatus.SupersededPending
                    : AtisPlaybackRequestStatus.Queued,
                request,
                superseded ? "新版次ATIS已替换待播的旧版次。" : "ATIS已进入播放队列。");
        }
    }

    private AtisPlaybackResult Finish(
        string? requestId, AtisPlaybackRequestStatus status, string? reason)
    {
        var id = requestId?.Trim();
        if (string.IsNullOrEmpty(id))
            return Reject(AtisPlaybackRequestStatus.RejectedInvalid,
                "请求编号为空。");
        lock (_gate)
        {
            if (!_byRequestId.TryGetValue(id, out var tracked) || tracked.Finished)
                return Reject(AtisPlaybackRequestStatus.NotFound,
                    "未找到待处理或播放中的ATIS请求。");

            var active = _audio.ActivePlaybacks.FirstOrDefault(p =>
                string.Equals(p.Request.RequestId, id, StringComparison.Ordinal));
            if (active is not null)
            {
                var now = _clock();
                var result = status switch
                {
                    AtisPlaybackRequestStatus.Cancelled =>
                        _audio.CancelPlayback(active.PlaybackId, reason, now),
                    AtisPlaybackRequestStatus.Failed =>
                        _audio.FailPlayback(active.PlaybackId, reason, now),
                    _ => _audio.CompletePlayback(active.PlaybackId, now)
                };
                if (!result.IsAccepted)
                    return Reject(AtisPlaybackRequestStatus.NotFound,
                        result.Message);
            }
            else if (status == AtisPlaybackRequestStatus.Completed)
            {
                return Reject(AtisPlaybackRequestStatus.NotFound,
                    "ATIS尚未开始播放，不能标记完成。");
            }
            else if (!_audio.RemovePending(id))
            {
                return Reject(AtisPlaybackRequestStatus.NotFound,
                    "ATIS请求不在待播队列中。");
            }

            tracked.Finished = true;
            return new AtisPlaybackResult(status, tracked.Request,
                status switch
                {
                    AtisPlaybackRequestStatus.Cancelled => "ATIS播放已取消。",
                    AtisPlaybackRequestStatus.Failed => "ATIS播放已标记失败。",
                    _ => "ATIS播放已完成。"
                });
        }
    }

    private static string StableId(
        AtisEdition edition, AtcPhraseologyLanguage language, string? channel)
    {
        var airport = new string(edition.AirportId
            .Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        var id = $"atis:{airport}:{edition.Sequence}:{edition.Code}:"
            + $"{language}:{(channel ?? "default")}";
        return id.Length <= GlobalAudioQueue.MaxRequestIdLength
            ? id : id[..GlobalAudioQueue.MaxRequestIdLength];
    }

    private static AtisPlaybackResult Reject(
        AtisPlaybackRequestStatus status, string message) =>
        new(status, null, message);
}
