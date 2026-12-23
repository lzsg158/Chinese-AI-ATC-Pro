using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R04.08 voice radar guidance (offline): turns a validated R04.05 vector
/// into Chinese broadcast text and enqueues it on the shared
/// <see cref="GlobalAudioManager"/> queue, so priority ordering, expiry
/// pruning and same-channel anti-overlap are exactly the unified audio
/// rules (R13) instead of a parallel queue. Guidance defaults to
/// <see cref="AudioPriority.High"/> with a short expiry and the Cancel
/// interruption policy: a preempted or expired guidance is dropped, never
/// restarted stale.
///
/// Fail-closed: untrusted source, missing/stale/future evidence, an illegal
/// vector (R04.05 validator), an undefined priority, a bad channel/expiry
/// or a duplicate request ID all reject the broadcast. No TTS or player is
/// connected here; a queued result always reports ActuallyPlayed=false.
/// </summary>
public sealed class VoiceRadarGuidanceService
{
    private readonly GlobalAudioManager _audio;
    private readonly RadarVectorInstructionValidator _validator;
    private readonly VoiceRadarGuidanceOptions _options;

    public VoiceRadarGuidanceService(
        GlobalAudioManager audio,
        RadarVectorInstructionValidator? validator = null,
        VoiceRadarGuidanceOptions? options = null)
    {
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _validator = validator ?? new RadarVectorInstructionValidator();
        _options = options ?? new VoiceRadarGuidanceOptions();
        _options.Validate();
    }

    /// <summary>Validates and enqueues one guidance broadcast; never plays audio.</summary>
    public VoiceRadarGuidanceResult EnqueueGuidance(VoiceRadarGuidanceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<(string Code, string Message)>();

        var requestId = request.RequestId?.Trim();
        if (string.IsNullOrEmpty(requestId)
            || requestId.Length > GlobalAudioQueue.MaxRequestIdLength
            || requestId.Any(char.IsControl))
            issues.Add(("INVALID_REQUEST_ID", "语音引导请求编号缺失、超长或含控制字符。"));

        var now = TrustedEvidenceTime.Validate(
            request.Source, request.ObservedAtUtc, request.EvaluationTimeUtc,
            _options.EvidenceMaxAge, issues);

        var priority = AudioPriority.High;
        if (request.Priority is { } requestedPriority)
        {
            if (!Enum.IsDefined(requestedPriority))
                issues.Add(("INVALID_PRIORITY", "语音引导优先级未定义，已拒绝。"));
            else if (requestedPriority == AudioPriority.SafetyCritical)
                // Safety-critical is reserved for safety alerts (R13);
                // routine vectoring guidance must not claim it.
                issues.Add(("PRIORITY_RESERVED",
                    "安全最高优先级保留给安全提示，语音引导不得冒用。"));
            else
                priority = requestedPriority;
        }

        var channel = string.IsNullOrWhiteSpace(request.OutputChannel)
            ? null
            : request.OutputChannel.Trim();
        if (channel is { Length: > GlobalAudioQueue.MaxOutputChannelLength }
            || (channel?.Any(char.IsControl) ?? false))
            issues.Add(("INVALID_OUTPUT_CHANNEL", "语音引导输出通道无效。"));

        DateTimeOffset? expiresAt = null;
        if (request.ExpiresAtUtc is { } expiry)
        {
            if (expiry.Offset != TimeSpan.Zero)
                issues.Add(("EXPIRY_NOT_UTC", "语音引导过期时间必须为 UTC。"));
            else if (now is { } at && expiry <= at)
                issues.Add(("GUIDANCE_ALREADY_EXPIRED", "语音引导已过期，不播报。"));
            else if (now is { } at2 && expiry - at2 > _options.MaxPlaybackWindow)
                issues.Add(("EXPIRY_TOO_FAR", "语音引导过期时间过远，过期引导不得滞留队列。"));
            else
                expiresAt = expiry;
        }
        else if (now is { } at3)
        {
            expiresAt = at3 + _options.PlaybackWindow;
        }

        RadarVectorInstruction? instruction = null;
        if (request.Vector is null)
        {
            issues.Add(("MISSING_VECTOR", "语音引导缺少引导指令，按未知处理。"));
        }
        else
        {
            var validation = _validator.Validate(request.Vector);
            if (!validation.IsAccepted || validation.Instruction is null)
            {
                foreach (var issue in validation.Issues)
                    issues.Add((issue.Code, issue.Message));
                if (validation.Issues.Count == 0)
                    issues.Add(("VECTOR_REJECTED", "引导指令不合法，不播报。"));
            }
            else
            {
                instruction = validation.Instruction;
            }
        }

        if (issues.Count > 0 || instruction is null || requestId is null || expiresAt is null)
            return Reject(issues);

        var audioRequest = new AudioRequest
        {
            RequestId = requestId,
            Role = AudioRole.AtcController,
            Text = instruction.ChineseText,
            Language = AtcPhraseologyLanguage.Chinese,
            OutputChannel = channel,
            Priority = priority,
            InterruptionPolicy = AudioInterruptionPolicy.Cancel,
            ExpiresAtUtc = expiresAt
        };
        var enqueue = _audio.Enqueue(audioRequest);
        if (!enqueue.IsEnqueued)
        {
            issues.Add(("AUDIO_QUEUE_REJECTED", enqueue.Message));
            return Reject(issues);
        }

        return new VoiceRadarGuidanceResult
        {
            Status = VoiceRadarGuidanceStatus.Queued,
            Instruction = instruction,
            AudioRequest = audioRequest,
            Message = $"语音雷达引导已进入统一音频队列（优先级 {priority}，"
                + "过期自动丢弃，同通道不重叠）；离线未真实播放。"
        };
    }

    /// <summary>
    /// Removes one still-pending guidance request (superseded, or pilot
    /// takeover). An already-active playback is the host adapter's to stop;
    /// this never claims physical audio stopped.
    /// </summary>
    public bool RemovePendingGuidance(string? requestId) =>
        _audio.RemovePending(requestId);

    private static VoiceRadarGuidanceResult Reject(
        List<(string Code, string Message)> issues) => new()
        {
            Status = VoiceRadarGuidanceStatus.Rejected,
            Issues = issues
                .Select(issue => new VoiceRadarGuidanceIssue(issue.Code, issue.Message))
                .ToArray(),
            Message = "语音雷达引导已拒绝，未入队、未播报："
                + string.Join("；", issues.Select(issue => issue.Message))
        };
}
