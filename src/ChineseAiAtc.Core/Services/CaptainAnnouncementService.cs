using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Queues bilingual captain announcements into the shared audio queue. This service
/// manages bounded request state and playback controls; real synthesis and output remain
/// the responsibility of the host audio adapter.
/// </summary>
public sealed class CaptainAnnouncementService
{
    private static readonly TimeSpan RoutineLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ScenarioLifetime = TimeSpan.FromMinutes(10);

    private readonly GlobalAudioManager _audio;
    private readonly Func<DateTimeOffset> _clock;
    private readonly string? _outputChannel;
    private readonly Dictionary<string, CaptainAnnouncementKind> _tracked = new(StringComparer.Ordinal);
    private readonly HashSet<CaptainAnnouncementKind> _announcedScenarios = [];
    private AnnouncementRecord? _repeatable;

    public CaptainAnnouncementService(
        GlobalAudioManager audio,
        Func<DateTimeOffset>? clock = null,
        string? outputChannel = null)
    {
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _outputChannel = NormalizeOutputChannel(outputChannel);
    }

    public bool AutoPhaseEnabled { get; set; } = true;

    public FlightPhase CurrentPhase { get; private set; } = FlightPhase.Unknown;

    public bool CurrentPhaseAnnounced { get; private set; }

    public CaptainAnnouncementEnqueueResult? LastEnqueue { get; private set; }

    public CaptainAnnouncementControlResult? LastControl { get; private set; }

    /// <summary>
    /// Observes a phase transition. Automatic announcements are suppressed when
    /// <see cref="AutoPhaseEnabled"/> is false, but the observed phase still advances so a
    /// later manual announcement is still deduplicated correctly.
    /// </summary>
    public CaptainAnnouncementEnqueueResult NotifyPhase(
        FlightPhase phase,
        CaptainAnnouncementLanguage language = CaptainAnnouncementLanguage.Both)
    {
        if (!Enum.IsDefined(phase) || phase == FlightPhase.Unknown)
        {
            return Record(new CaptainAnnouncementEnqueueResult
            {
                Status = CaptainAnnouncementEnqueueStatus.InvalidPhase,
                Message = "飞行阶段无效，不能触发机长广播。"
            });
        }

        if (CurrentPhase != phase)
        {
            CurrentPhase = phase;
            CurrentPhaseAnnounced = false;
        }

        if (!AutoPhaseEnabled)
        {
            return Record(new CaptainAnnouncementEnqueueResult
            {
                Status = CaptainAnnouncementEnqueueStatus.AutomaticDisabled,
                Message = "自动机长广播已关闭。"
            });
        }

        if (!Enum.IsDefined(language))
        {
            return Record(new CaptainAnnouncementEnqueueResult
            {
                Status = CaptainAnnouncementEnqueueStatus.InvalidLanguage,
                Message = "广播语言无效。"
            });
        }

        if (!CaptainAnnouncementText.TryMapPhase(phase, out var kind))
        {
            return Record(new CaptainAnnouncementEnqueueResult
            {
                Status = CaptainAnnouncementEnqueueStatus.NoAnnouncementForPhase,
                Message = "该飞行阶段没有自动机长广播。"
            });
        }

        if (CurrentPhaseAnnounced)
        {
            return Record(new CaptainAnnouncementEnqueueResult
            {
                Status = CaptainAnnouncementEnqueueStatus.AlreadyAnnounced,
                Kind = kind,
                Message = "该飞行阶段的机长广播已播报或已入队。"
            });
        }

        var result = EnqueueCore(new AnnouncementRecord(kind, null, language));
        if (result.IsEnqueued)
        {
            CurrentPhaseAnnounced = true;
        }

        return Record(result);
    }

    /// <summary>
    /// Queues a manually selected announcement. Phase announcements are deduplicated
    /// against the current automatic announcement; scenario broadcasts need verified or
    /// pilot/operator input and cannot be restored after invalidation.
    /// </summary>
    /// <summary>
    /// Queues the kind mapped from the observed phase as a manual operator action.
    /// Unknown phases and phases without a captain announcement fail without queueing.
    /// </summary>
    public CaptainAnnouncementEnqueueResult QueueCurrentPhase(
        CaptainAnnouncementLanguage language = CaptainAnnouncementLanguage.Both)
    {
        if (!CaptainAnnouncementText.TryMapPhase(CurrentPhase, out var kind))
        {
            return Record(new CaptainAnnouncementEnqueueResult
            {
                Status = CurrentPhase == FlightPhase.Unknown
                    ? CaptainAnnouncementEnqueueStatus.InvalidPhase
                    : CaptainAnnouncementEnqueueStatus.NoAnnouncementForPhase,
                Message = CurrentPhase == FlightPhase.Unknown
                    ? "当前飞行阶段未知，不能生成机长广播。"
                    : "当前飞行阶段没有对应的机长广播。"
            });
        }

        return QueueManual(kind, null, language);
    }

    public CaptainAnnouncementEnqueueResult QueueManual(
        CaptainAnnouncementKind kind,
        CaptainAnnouncementInput? input,
        CaptainAnnouncementLanguage language = CaptainAnnouncementLanguage.Both)
    {
        if (!Enum.IsDefined(kind))
        {
            return Record(new CaptainAnnouncementEnqueueResult
            {
                Status = CaptainAnnouncementEnqueueStatus.InvalidInput,
                Message = "未知的机长广播类型。"
            });
        }

        if (!Enum.IsDefined(language))
        {
            return Record(new CaptainAnnouncementEnqueueResult
            {
                Status = CaptainAnnouncementEnqueueStatus.InvalidLanguage,
                Message = "广播语言无效。"
            });
        }

        if (CaptainAnnouncementText.IsScenario(kind))
        {
            if (_announcedScenarios.Contains(kind))
            {
                return Record(new CaptainAnnouncementEnqueueResult
                {
                    Status = CaptainAnnouncementEnqueueStatus.AlreadyAnnounced,
                    Kind = kind,
                    Message = "该场景广播已入队；如需重新播报，请先使旧场景失效或使用重播。"
                });
            }

            var scenarioResult = EnqueueCore(new AnnouncementRecord(kind, input, language));
            if (scenarioResult.IsEnqueued)
            {
                _announcedScenarios.Add(kind);
            }

            return Record(scenarioResult);
        }

        var matchesCurrent = CaptainAnnouncementText.TryGetPhaseForKind(kind, out var phase)
            && phase == CurrentPhase;
        if (matchesCurrent && CurrentPhaseAnnounced)
        {
            return Record(new CaptainAnnouncementEnqueueResult
            {
                Status = CaptainAnnouncementEnqueueStatus.AlreadyAnnounced,
                Kind = kind,
                Message = "当前飞行阶段的机长广播已播报或已入队。"
            });
        }

        var result = EnqueueCore(new AnnouncementRecord(kind, null, language));
        if (result.IsEnqueued && matchesCurrent)
        {
            CurrentPhaseAnnounced = true;
        }

        return Record(result);
    }

    public CaptainAnnouncementControlResult Pause()
    {
        PruneCompleted();
        var active = ActiveTracked();
        if (active.Count == 0)
        {
            return Control(CaptainAnnouncementControlStatus.NoActivePlayback, "没有正在播放的机长广播。");
        }

        var paused = 0;
        var failure = string.Empty;
        foreach (var playback in active)
        {
            var result = _audio.PausePlayback(playback.PlaybackId);
            if (result.IsAccepted || result.Status == AudioPlaybackOperationStatus.AlreadyPaused)
            {
                paused++;
            }
            else if (string.IsNullOrWhiteSpace(failure))
            {
                failure = result.Message;
            }
        }

        if (paused == active.Count)
        {
            return Control(CaptainAnnouncementControlStatus.Paused, "机长广播已暂停。");
        }

        if (paused == 0)
        {
            return Control(CaptainAnnouncementControlStatus.Rejected, failure.Length == 0 ? "暂停机长广播失败。" : failure);
        }

        return Control(CaptainAnnouncementControlStatus.Paused, "部分机长广播已暂停。");
    }

    public CaptainAnnouncementControlResult Resume()
    {
        PruneCompleted();
        var active = ActiveTracked();
        if (active.Count == 0)
        {
            return Control(CaptainAnnouncementControlStatus.NoActivePlayback, "没有可恢复的机长广播。");
        }

        var resumed = 0;
        var failure = string.Empty;
        foreach (var playback in active)
        {
            var result = _audio.ResumePlayback(playback.PlaybackId);
            if (result.IsAccepted)
            {
                resumed++;
            }
            else if (string.IsNullOrWhiteSpace(failure))
            {
                failure = result.Message;
            }
        }

        if (resumed == active.Count)
        {
            return Control(CaptainAnnouncementControlStatus.Resumed, "机长广播已恢复。");
        }

        if (resumed == 0)
        {
            return Control(CaptainAnnouncementControlStatus.Rejected, failure.Length == 0 ? "恢复机长广播失败。" : failure);
        }

        return Control(CaptainAnnouncementControlStatus.Resumed, "部分机长广播已恢复。");
    }

    public CaptainAnnouncementControlResult Stop()
    {
        PruneCompleted();
        var removed = 0;
        var cancelled = 0;
        var stopping = 0;

        foreach (var requestId in _tracked.Keys.ToArray())
        {
            if (_audio.RemovePending(requestId))
            {
                removed++;
                _tracked.Remove(requestId);
            }
        }

        foreach (var playback in _audio.ActivePlaybacks.ToArray())
        {
            if (!_tracked.ContainsKey(playback.Request.RequestId))
            {
                continue;
            }

            var result = _audio.CancelPlayback(playback.PlaybackId);
            if (result.IsAccepted)
            {
                cancelled++;
                _tracked.Remove(playback.Request.RequestId);
            }
            else if (result.Status == AudioPlaybackOperationStatus.WaitingForStopConfirmation) stopping++;
        }

        if (stopping > 0)
            return Control(CaptainAnnouncementControlStatus.Stopped, "已取消待播机长广播并请求设备停止，等待终态确认。");
        if (removed + cancelled == 0)
        {
            return Control(CaptainAnnouncementControlStatus.NoActivePlayback, "没有可停止的机长广播。");
        }

        return Control(CaptainAnnouncementControlStatus.Stopped, "机长广播已停止。");
    }

    /// <summary>
    /// Replays the most recent announcement using fresh audio requests. A scenario must
    /// still be valid; invalidation clears the replay record.
    /// </summary>
    public CaptainAnnouncementControlResult Repeat()
    {
        if (_repeatable is null)
        {
            return Control(CaptainAnnouncementControlStatus.NoPreviousAnnouncement, "尚无可重播的机长广播。");
        }

        var request = _repeatable;
        if (CaptainAnnouncementText.IsScenario(request.Kind) && !_announcedScenarios.Contains(request.Kind))
        {
            _repeatable = null;
            return Control(CaptainAnnouncementControlStatus.NoPreviousAnnouncement, "场景已失效，不能重播旧内容。");
        }

        var now = _clock();
        if (request.Input?.ExpiresAtUtc is { } expires && expires <= now)
        {
            if (CaptainAnnouncementText.IsScenario(request.Kind))
            {
                _announcedScenarios.Remove(request.Kind);
            }

            _repeatable = null;
            return Control(CaptainAnnouncementControlStatus.Rejected, "场景输入已过期，不能重播。");
        }

        var result = EnqueueCore(request);
        if (result.IsEnqueued)
        {
            return Control(CaptainAnnouncementControlStatus.Replayed, "已重新提交机长广播。");
        }

        return Control(CaptainAnnouncementControlStatus.Rejected, result.Message);
    }

    /// <summary>
    /// Invalidates a scenario broadcast and cancels its queued or active requests. Returns
    /// the number of requests removed or cancelled.
    /// </summary>
    public int InvalidateScenario(CaptainAnnouncementKind kind)
    {
        if (!Enum.IsDefined(kind) || !CaptainAnnouncementText.IsScenario(kind))
        {
            return 0;
        }

        var requestIds = _tracked
            .Where(pair => pair.Value == kind)
            .Select(pair => pair.Key)
            .ToArray();
        if (requestIds.Length == 0 && !_announcedScenarios.Contains(kind))
        {
            if (_repeatable?.Kind == kind)
            {
                _repeatable = null;
            }

            return 0;
        }

        var activeIds = new HashSet<string>(requestIds, StringComparer.Ordinal);
        var active = _audio.ActivePlaybacks
            .Where(playback => activeIds.Contains(playback.Request.RequestId))
            .ToArray();

        var changed = 0;
        foreach (var requestId in requestIds)
        {
            if (_audio.RemovePending(requestId))
            {
                changed++;
            }

            _tracked.Remove(requestId);
        }

        foreach (var playback in active)
        {
            var result = _audio.CancelPlayback(playback.PlaybackId);
            if (result.IsAccepted)
            {
                changed++;
            }
        }

        _announcedScenarios.Remove(kind);
        if (_repeatable?.Kind == kind)
        {
            _repeatable = null;
        }

        return changed;
    }

    private CaptainAnnouncementEnqueueResult EnqueueCore(AnnouncementRecord request)
    {
        PruneCompleted();

        var now = _clock();
        var buildStatus = CaptainAnnouncementText.TryBuild(
            request.Kind,
            request.Input,
            now,
            out var chinese,
            out var english,
            out var error);
        if (buildStatus != CaptainAnnouncementBuildStatus.Ok)
        {
            return new CaptainAnnouncementEnqueueResult
            {
                Status = buildStatus == CaptainAnnouncementBuildStatus.MissingVerifiedInput
                    ? CaptainAnnouncementEnqueueStatus.MissingVerifiedInput
                    : CaptainAnnouncementEnqueueStatus.InvalidInput,
                Kind = request.Kind,
                Message = error
            };
        }

        var scenario = CaptainAnnouncementText.IsScenario(request.Kind);
        var expiresAt = request.Input?.ExpiresAtUtc ?? now + (scenario ? ScenarioLifetime : RoutineLifetime);
        var baseId = $"captain-{Guid.NewGuid():N}";
        var requests = new List<AudioRequest>(2);
        if (request.Language is CaptainAnnouncementLanguage.Chinese or CaptainAnnouncementLanguage.Both)
        {
            requests.Add(CreateRequest(baseId + "-zh", chinese, AtcPhraseologyLanguage.Chinese, request.Kind, expiresAt));
        }

        if (request.Language is CaptainAnnouncementLanguage.English or CaptainAnnouncementLanguage.Both)
        {
            requests.Add(CreateRequest(baseId + "-en", english, AtcPhraseologyLanguage.English, request.Kind, expiresAt));
        }

        var accepted = new List<string>(requests.Count);
        foreach (var audioRequest in requests)
        {
            var enqueue = _audio.Enqueue(audioRequest);
            if (!enqueue.IsEnqueued)
            {
                foreach (var requestId in accepted)
                {
                    _audio.RemovePending(requestId);
                }

                return new CaptainAnnouncementEnqueueResult
                {
                    Status = CaptainAnnouncementEnqueueStatus.QueueRejected,
                    Kind = request.Kind,
                    Message = string.IsNullOrWhiteSpace(enqueue.Message)
                        ? "音频队列拒绝了机长广播。"
                        : enqueue.Message
                };
            }

            accepted.Add(audioRequest.RequestId);
        }

        foreach (var requestId in accepted)
        {
            _tracked[requestId] = request.Kind;
        }

        _repeatable = request;
        return new CaptainAnnouncementEnqueueResult
        {
            Status = CaptainAnnouncementEnqueueStatus.Enqueued,
            Kind = request.Kind,
            Message = $"已提交机长广播（{accepted.Count} 条语音请求）。",
            RequestIds = accepted
        };
    }

    private AudioRequest CreateRequest(
        string requestId,
        string text,
        AtcPhraseologyLanguage language,
        CaptainAnnouncementKind kind,
        DateTimeOffset expiresAtUtc)
    {
        return new AudioRequest
        {
            RequestId = requestId,
            Role = kind == CaptainAnnouncementKind.Boarding ? AudioRole.Purser : AudioRole.Captain,
            Text = text,
            Language = language,
            OutputChannel = _outputChannel,
            Priority = CaptainAnnouncementText.IsScenario(kind) ? AudioPriority.Normal : AudioPriority.Routine,
            InterruptionPolicy = AudioInterruptionPolicy.Cancel,
            ExpiresAtUtc = expiresAtUtc
        };
    }

    private List<AudioPlayback> ActiveTracked()
    {
        return _audio.ActivePlaybacks
            .Where(playback => _tracked.ContainsKey(playback.Request.RequestId))
            .ToList();
    }

    private void PruneCompleted()
    {
        if (_audio.PlaybackHistory.Count == 0)
        {
            return;
        }

        foreach (var entry in _audio.PlaybackHistory)
        {
            _tracked.Remove(entry.Request.RequestId);
        }
    }

    private CaptainAnnouncementEnqueueResult Record(CaptainAnnouncementEnqueueResult result)
    {
        LastEnqueue = result;
        return result;
    }

    private CaptainAnnouncementControlResult Control(CaptainAnnouncementControlStatus status, string message)
    {
        var result = new CaptainAnnouncementControlResult
        {
            Status = status,
            Message = message
        };
        LastControl = result;
        return result;
    }

    private static string? NormalizeOutputChannel(string? outputChannel)
    {
        if (string.IsNullOrWhiteSpace(outputChannel))
        {
            return null;
        }

        var trimmed = outputChannel.Trim();
        if (trimmed.Length > GlobalAudioQueue.MaxOutputChannelLength)
        {
            throw new ArgumentException("Output channel is too long.", nameof(outputChannel));
        }

        return trimmed;
    }

    private sealed record AnnouncementRecord(
        CaptainAnnouncementKind Kind,
        CaptainAnnouncementInput? Input,
        CaptainAnnouncementLanguage Language);
}
