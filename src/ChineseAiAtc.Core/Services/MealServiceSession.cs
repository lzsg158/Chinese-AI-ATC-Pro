using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic meal-service state for one aircraft. Automatic and manual entry points
/// share one service instance. The service only queues original texts into the unified
/// Global Audio Manager; it does not synthesize or play audio.
/// </summary>
public sealed class MealServiceSession
{
    private readonly GlobalAudioManager _audio;
    private readonly Func<DateTimeOffset> _clock;
    private readonly string? _outputChannel;
    private readonly HashSet<MealServiceContent> _announced = [];
    private readonly Dictionary<string, PendingKind> _pending = new(StringComparer.Ordinal);
    private MealServiceStatus _status = MealServiceStatus.NotStarted;
    private MealServicePauseReason _pauseReasons = MealServicePauseReason.None;
    private MealServiceStartSource? _startSource;
    private MealServiceContent? _lastContent;
    private string _serviceId = string.Empty;
    private int _requestSequence;

    public MealServiceSession(
        GlobalAudioManager audio,
        Func<DateTimeOffset>? clock = null,
        string? outputChannel = null)
    {
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _outputChannel = NormalizeChannel(outputChannel);
    }

    public bool AutoStartOnCruise { get; set; } = true;

    public FlightPhase CurrentPhase { get; private set; } = FlightPhase.Unknown;

    public MealServiceSnapshot Snapshot() => new()
    {
        ServiceId = _serviceId,
        Status = _status,
        PauseReasons = _pauseReasons,
        StartSource = _startSource,
        LastContent = _lastContent,
        AnnouncedContents = _announced.OrderBy(item => item).ToArray(),
        Language = _language,
        CurrentPhase = CurrentPhase,
        AutoStartOnCruise = AutoStartOnCruise
    };

    private AtcPhraseologyLanguage _language = AtcPhraseologyLanguage.Chinese;

    /// <summary>
    /// Tracks the accepted flight phase. Only entering Cruise starts the service
    /// automatically; all other phases leave the current state untouched.
    /// </summary>
    public MealServiceOperationResult NotifyPhase(
        FlightPhase phase,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        if (!IsValidLanguage(language))
        {
            return Result(MealServiceOperationStatus.InvalidLanguage, "广播语言无效。");
        }

        if (!Enum.IsDefined(phase) || phase == FlightPhase.Unknown)
        {
            return Result(MealServiceOperationStatus.InvalidPhase, "飞行阶段无效。");
        }

        CurrentPhase = phase;
        if (phase != FlightPhase.Cruise)
        {
            return Result(MealServiceOperationStatus.NoAutomaticAction, "当前阶段不触发送餐自动开始。");
        }

        if (_status == MealServiceStatus.Ended)
        {
            return Result(MealServiceOperationStatus.AlreadyEnded, "送餐服务已结束，不能再次自动开始。");
        }

        if (_status != MealServiceStatus.NotStarted)
        {
            return Result(MealServiceOperationStatus.AlreadyStarted, "送餐服务已经开始或已暂停。");
        }

        if (!AutoStartOnCruise)
        {
            return Result(MealServiceOperationStatus.AutomaticDisabled, "自动巡航开始已关闭。");
        }

        return Start(MealServiceStartSource.Automatic, language);
    }

    public MealServiceOperationResult Start(
        MealServiceStartSource source,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        if (!Enum.IsDefined(source))
        {
            return Result(MealServiceOperationStatus.InvalidSource, "开始来源无效。");
        }

        if (!IsValidLanguage(language))
        {
            return Result(MealServiceOperationStatus.InvalidLanguage, "广播语言无效。");
        }

        if (source == MealServiceStartSource.Automatic && !AutoStartOnCruise)
        {
            return Result(MealServiceOperationStatus.AutomaticDisabled, "自动巡航开始已关闭。");
        }

        if (_status == MealServiceStatus.Ended)
        {
            return Result(MealServiceOperationStatus.AlreadyEnded, "送餐服务已结束，不能重新开始。");
        }

        if (_status != MealServiceStatus.NotStarted)
        {
            return Result(MealServiceOperationStatus.AlreadyStarted, "送餐服务已经开始。");
        }

        var serviceId = Guid.NewGuid().ToString("N");
        var requestId = $"meal:{serviceId}:{++_requestSequence}";
        var queued = Enqueue(requestId, MealServiceText.Start(language), language,
            AudioPriority.Normal, PendingKind.Start);
        if (!queued.IsEnqueued)
        {
            return Result(MealServiceOperationStatus.QueueRejected,
                $"送餐开始广播入队失败：{queued.Message}");
        }

        _serviceId = serviceId;
        _status = MealServiceStatus.InService;
        _pauseReasons = MealServicePauseReason.None;
        _startSource = source;
        _lastContent = null;
        _language = language;
        _announced.Clear();
        return Result(MealServiceOperationStatus.Started, "送餐服务已开始。");
    }

    public MealServiceOperationResult QueueContent(
        MealServiceContent content,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        if (!Enum.IsDefined(content))
        {
            return Result(MealServiceOperationStatus.InvalidContent, "送餐广播内容无效。");
        }

        if (!IsValidLanguage(language))
        {
            return Result(MealServiceOperationStatus.InvalidLanguage, "广播语言无效。");
        }

        if (_status == MealServiceStatus.Ended)
        {
            return Result(MealServiceOperationStatus.AlreadyEnded, "送餐服务已结束，菜单广播作废。");
        }

        if (_status == MealServiceStatus.NotStarted)
        {
            return Result(MealServiceOperationStatus.NotInService, "送餐服务尚未开始。");
        }

        if (_status == MealServiceStatus.Paused)
        {
            return Result(MealServiceOperationStatus.BlockedWhilePaused, "送餐服务已暂停，不能播放菜单广播。");
        }

        var requestId = NextRequestId();
        var queued = Enqueue(requestId, MealServiceText.Content(content, language), language,
            AudioPriority.Routine, PendingKind.Content);
        if (!queued.IsEnqueued)
        {
            return Result(MealServiceOperationStatus.QueueRejected,
                $"送餐广播入队失败：{queued.Message}");
        }

        _lastContent = content;
        _language = language;
        _announced.Add(content);
        return Result(MealServiceOperationStatus.ContentQueued,
            $"已入队{ContentLabel(content)}广播。");
    }

    public MealServiceOperationResult Pause(
        MealServicePauseReason reason,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        if (!IsValidLanguage(language))
        {
            return Result(MealServiceOperationStatus.InvalidLanguage, "广播语言无效。");
        }

        if (!IsSinglePauseReason(reason))
        {
            return Result(MealServiceOperationStatus.InvalidReason, "暂停原因必须是手动、颠簸或安全事件之一。");
        }

        if (_status == MealServiceStatus.Ended)
        {
            return Result(MealServiceOperationStatus.AlreadyEnded, "送餐服务已结束，暂停操作无效。");
        }

        if (_status == MealServiceStatus.NotStarted)
        {
            return Result(MealServiceOperationStatus.NotInService, "送餐服务尚未开始。");
        }

        if (_pauseReasons.HasFlag(reason))
        {
            return Result(MealServiceOperationStatus.AlreadyPaused, $"送餐服务已处于{MealServiceText.Reason(reason)}。");
        }

        _pauseReasons |= reason;
        _status = MealServiceStatus.Paused;
        _language = language;
        RemovePending();
        var priority = reason == MealServicePauseReason.Manual
            ? AudioPriority.Normal
            : AudioPriority.SafetyCritical;
        var queued = Enqueue(NextRequestId(), MealServiceText.Pause(reason, language), language,
            priority, PendingKind.Pause);
        return Result(MealServiceOperationStatus.Paused,
            queued.IsEnqueued
                ? $"送餐服务已暂停（{MealServiceText.Reason(reason)}）。"
                : $"送餐服务已暂停（{MealServiceText.Reason(reason)}），但暂停广播入队失败：{queued.Message}");
    }

    public MealServiceOperationResult Resume(
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        if (!IsValidLanguage(language))
        {
            return Result(MealServiceOperationStatus.InvalidLanguage, "广播语言无效。");
        }

        if (_status == MealServiceStatus.Ended)
        {
            return Result(MealServiceOperationStatus.AlreadyEnded, "送餐服务已结束，迟到的恢复无效。");
        }

        if (_status == MealServiceStatus.NotStarted)
        {
            return Result(MealServiceOperationStatus.NotInService, "送餐服务尚未开始。");
        }

        if (_status == MealServiceStatus.InService)
        {
            return Result(MealServiceOperationStatus.NotPaused, "送餐服务当前未暂停。");
        }

        if (IsSafetyPaused())
        {
            return Result(MealServiceOperationStatus.BlockedBySafety, "颠簸或安全事件未解除，不能恢复送餐。");
        }

        _pauseReasons = MealServicePauseReason.None;
        _status = MealServiceStatus.InService;
        _language = language;
        RemovePending();
        var queued = Enqueue(NextRequestId(), MealServiceText.Resume(language), language,
            AudioPriority.Normal, PendingKind.Resume);
        return Result(MealServiceOperationStatus.Resumed,
            queued.IsEnqueued
                ? "送餐服务已恢复。"
                : $"送餐服务已恢复，但恢复广播入队失败：{queued.Message}");
    }

    public MealServiceOperationResult ClearReason(
        MealServicePauseReason reason,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        if (!IsValidLanguage(language))
        {
            return Result(MealServiceOperationStatus.InvalidLanguage, "广播语言无效。");
        }

        if (reason is not (MealServicePauseReason.Turbulence or MealServicePauseReason.Safety))
        {
            return Result(MealServiceOperationStatus.InvalidReason, "只能解除颠簸或安全暂停原因。");
        }

        if (_status == MealServiceStatus.Ended)
        {
            return Result(MealServiceOperationStatus.AlreadyEnded, "送餐服务已结束，解除暂停无效。");
        }

        if (_status == MealServiceStatus.NotStarted)
        {
            return Result(MealServiceOperationStatus.NotInService, "送餐服务尚未开始。");
        }

        if (!_pauseReasons.HasFlag(reason))
        {
            return Result(MealServiceOperationStatus.ReasonNotActive, $"当前没有{MealServiceText.Reason(reason)}。");
        }

        _pauseReasons &= ~reason;
        _language = language;
        // Clearing a safety reason does not resume service automatically; the
        // operator must explicitly call Resume after the restraint is lifted.
        return Result(MealServiceOperationStatus.ReasonCleared, $"已解除{MealServiceText.Reason(reason)}。");
    }

    public MealServiceOperationResult SetTurbulence(
        bool active,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        active
            ? Pause(MealServicePauseReason.Turbulence, language)
            : ClearReason(MealServicePauseReason.Turbulence, language);

    public MealServiceOperationResult SetSafetyEvent(
        bool active,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        active
            ? Pause(MealServicePauseReason.Safety, language)
            : ClearReason(MealServicePauseReason.Safety, language);

    public MealServiceOperationResult End(
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        if (!IsValidLanguage(language))
        {
            return Result(MealServiceOperationStatus.InvalidLanguage, "广播语言无效。");
        }

        if (_status == MealServiceStatus.Ended)
        {
            return Result(MealServiceOperationStatus.AlreadyEnded, "送餐服务已经结束。");
        }

        if (_status == MealServiceStatus.NotStarted)
        {
            return Result(MealServiceOperationStatus.NotInService, "送餐服务尚未开始。");
        }

        _status = MealServiceStatus.Ended;
        _pauseReasons = MealServicePauseReason.None;
        _language = language;
        RemovePending();
        var queued = Enqueue(NextRequestId(), MealServiceText.End(language), language,
            AudioPriority.Normal, PendingKind.End);
        return Result(MealServiceOperationStatus.Ended,
            queued.IsEnqueued
                ? "送餐服务已结束。"
                : $"送餐服务已结束，但结束广播入队失败：{queued.Message}");
    }

    public MealServiceOperationResult ResetForNextFlight()
    {
        if (_status != MealServiceStatus.Ended)
        {
            return Result(MealServiceOperationStatus.NotEnded, "只有已结束的送餐服务才能为下一航班重置。");
        }

        RemovePending();
        _status = MealServiceStatus.NotStarted;
        _pauseReasons = MealServicePauseReason.None;
        _startSource = null;
        _lastContent = null;
        _serviceId = string.Empty;
        _language = AtcPhraseologyLanguage.Chinese;
        _announced.Clear();
        return Result(MealServiceOperationStatus.Reset, "送餐服务已为下一航班重置。");
    }

    private string NextRequestId() => $"meal:{_serviceId}:{++_requestSequence}";

    private AudioQueueEnqueueResult Enqueue(
        string requestId,
        string text,
        AtcPhraseologyLanguage language,
        AudioPriority priority,
        PendingKind kind)
    {
        var result = _audio.Enqueue(new AudioRequest
        {
            RequestId = requestId,
            Role = AudioRole.CabinCrew,
            Text = text,
            Language = language,
            OutputChannel = _outputChannel,
            Priority = priority,
            InterruptionPolicy = AudioInterruptionPolicy.Cancel,
            ExpiresAtUtc = _clock().AddMinutes(10)
        });
        if (result.IsEnqueued)
        {
            _pending[requestId] = kind;
        }

        return result;
    }

    private void RemovePending()
    {
        foreach (var requestId in _pending.Keys)
        {
            _audio.RemovePending(requestId);
        }

        _pending.Clear();
    }

    private bool IsSafetyPaused() =>
        (_pauseReasons & (MealServicePauseReason.Turbulence | MealServicePauseReason.Safety)) != 0;

    private MealServiceOperationResult Result(MealServiceOperationStatus status, string message) => new()
    {
        Status = status,
        Message = message,
        Snapshot = Snapshot()
    };

    private static bool IsValidLanguage(AtcPhraseologyLanguage language) =>
        language is AtcPhraseologyLanguage.Chinese or AtcPhraseologyLanguage.English;

    private static bool IsSinglePauseReason(MealServicePauseReason reason) =>
        reason is MealServicePauseReason.Manual
            or MealServicePauseReason.Turbulence
            or MealServicePauseReason.Safety;

    private static string ContentLabel(MealServiceContent content) => content switch
    {
        MealServiceContent.Meal => "餐食",
        MealServiceContent.Beverage => "饮品",
        MealServiceContent.SpecialMeal => "特殊餐",
        _ => content.ToString()
    };

    private static string? NormalizeChannel(string? channel)
    {
        if (string.IsNullOrWhiteSpace(channel))
        {
            return null;
        }

        var trimmed = channel.Trim();
        return trimmed.Length <= 64 ? trimmed : trimmed[..64];
    }

    private enum PendingKind
    {
        Start,
        Content,
        Pause,
        Resume,
        End
    }
}
