using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Sequences bilingual cabin announcements over the shared audio queue. Only one
/// segment is enqueued at a time, so Purser/CabinCrew and Chinese/English segments keep
/// their order without ever occupying two output paths. A section interrupted by a
/// higher-priority playback stays pending and can be resumed from that exact segment.
/// </summary>
public sealed class CabinAnnouncementService
{
    private readonly GlobalAudioManager _audio;
    private readonly string? _outputChannel;
    private RunState? _run;
    private Repeatable? _repeatable;

    public CabinAnnouncementService(
        GlobalAudioManager audio,
        string? outputChannel = null)
    {
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _outputChannel = NormalizeOutputChannel(outputChannel);
    }

    public bool AutoPhaseEnabled { get; set; } = true;

    public FlightPhase CurrentPhase { get; private set; } = FlightPhase.Unknown;

    public bool CurrentPhaseAnnounced { get; private set; }

    public CabinAnnouncementStartResult? LastStart { get; private set; }

    public CabinAnnouncementControlResult? LastControl { get; private set; }

    public string? LastError { get; private set; }

    /// <summary>
    /// Observes a phase transition. The automatic announcement is deduplicated for the
    /// same phase, and disabling automatic playback still tracks the phase for manual use.
    /// </summary>
    public CabinAnnouncementStartResult NotifyPhase(
        FlightPhase phase,
        CabinAnnouncementLanguage language = CabinAnnouncementLanguage.Both)
    {
        if (!Enum.IsDefined(phase) || phase == FlightPhase.Unknown)
        {
            return RecordStart(new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.InvalidPhase,
                Message = "飞行阶段无效，不能触发客舱广播。"
            });
        }

        if (CurrentPhase != phase)
        {
            CurrentPhase = phase;
            CurrentPhaseAnnounced = false;
        }

        if (!Enum.IsDefined(language))
        {
            return RecordStart(new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.InvalidLanguage,
                Message = "广播语言无效。"
            });
        }

        if (!CabinAnnouncementText.TryMapPhase(phase, out var kind))
        {
            return RecordStart(new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.NoAnnouncementForPhase,
                Message = "该飞行阶段没有自动客舱广播。"
            });
        }

        if (CurrentPhaseAnnounced)
        {
            return RecordStart(new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.AlreadyAnnounced,
                Kind = kind,
                Message = "该飞行阶段的客舱广播已播报或已入队。"
            });
        }

        if (!AutoPhaseEnabled)
        {
            return RecordStart(new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.AutomaticDisabled,
                Message = "自动客舱广播已关闭。"
            });
        }

        var result = StartCore(kind, language, CabinAnnouncementTriggerSource.Automatic);
        if (result.IsStarted)
        {
            CurrentPhaseAnnounced = true;
        }

        return RecordStart(result);
    }

    public CabinAnnouncementStartResult StartManual(
        CabinAnnouncementKind kind,
        CabinAnnouncementLanguage language = CabinAnnouncementLanguage.Both)
    {
        if (!Enum.IsDefined(kind))
        {
            return RecordStart(new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.InvalidKind,
                Message = "未知的客舱广播类型。"
            });
        }

        if (!Enum.IsDefined(language))
        {
            return RecordStart(new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.InvalidLanguage,
                Message = "广播语言无效。"
            });
        }

        var result = StartCore(kind, language, CabinAnnouncementTriggerSource.Manual);
        if (result.IsStarted
            && CabinAnnouncementText.TryMapPhase(CurrentPhase, out var mapped)
            && mapped == kind)
        {
            CurrentPhaseAnnounced = true;
        }

        return RecordStart(result);
    }

    /// <summary>
    /// Reconciles the run with the shared audio manager: promotes a queued segment to
    /// playing, advances after a completed segment and suspends when a higher-priority
    /// request cancelled the active section.
    /// </summary>
    public void Refresh()
    {
        if (_run is null
            || _run.Status is not (CabinAnnouncementRunStatus.Queued or CabinAnnouncementRunStatus.Playing))
        {
            return;
        }

        while (true)
        {
            if (_run.CurrentIndex >= _run.Segments.Count)
            {
                CompleteRun(_run);
                return;
            }

            var segment = _run.Segments[_run.CurrentIndex];
            if (segment.Status == CabinAnnouncementSegmentStatus.Pending
                && !EnqueueSegment(_run, segment))
            {
                _run.Status = CabinAnnouncementRunStatus.Suspended;
                return;
            }

            var active = _audio.ActivePlaybackForChannel(_outputChannel);
            if (active is not null
                && string.Equals(active.Request.RequestId, segment.RequestId, StringComparison.Ordinal))
            {
                var started = _audio.HasOutputStarted(active.PlaybackId);
                segment.Status = started ? CabinAnnouncementSegmentStatus.Playing : CabinAnnouncementSegmentStatus.Queued;
                _run.Status = started ? CabinAnnouncementRunStatus.Playing : CabinAnnouncementRunStatus.Queued;
                return;
            }

            var history = FindHistory(segment.RequestId);
            if (history is not null)
            {
                if (history.Status == AudioPlaybackOperationStatus.Completed)
                {
                    segment.Status = CabinAnnouncementSegmentStatus.Completed;
                    _run.CurrentIndex++;
                    if (_run.CurrentIndex >= _run.Segments.Count)
                    {
                        CompleteRun(_run);
                        return;
                    }

                    _run.Status = CabinAnnouncementRunStatus.Queued;
                    continue;
                }

                if (history.Status is AudioPlaybackOperationStatus.Cancelled
                    or AudioPlaybackOperationStatus.Failed
                    or AudioPlaybackOperationStatus.Stopped)
                {
                    segment.Status = CabinAnnouncementSegmentStatus.Pending;
                    segment.RequestId = null;
                    _run.Status = CabinAnnouncementRunStatus.Suspended;
                    return;
                }
            }

            if (_audio.IsDeviceManaged && segment.RequestId is { } removedId
                && !_audio.PendingRequests.Any(item => item.RequestId == removedId))
            {
                // Removed before device start, not a completed segment.
                segment.Status = CabinAnnouncementSegmentStatus.Pending;
                segment.RequestId = null;
                _run.Status = CabinAnnouncementRunStatus.Suspended;
                return;
            }
            _run.Status = CabinAnnouncementRunStatus.Queued;
            return;
        }
    }

    public CabinAnnouncementControlResult Pause()
    {
        Refresh();
        var active = MatchingActive();
        if (active is null)
        {
            return Control(CabinAnnouncementControlStatus.NoActivePlayback, "没有正在播放的客舱广播。");
        }

        if (_audio.IsActivePlaybackPausedForChannel(_outputChannel))
        {
            return Control(CabinAnnouncementControlStatus.Paused, "客舱广播已暂停。");
        }

        var result = _audio.PausePlayback(active.PlaybackId);
        return result.Status is AudioPlaybackOperationStatus.Paused or AudioPlaybackOperationStatus.AlreadyPaused
            ? Control(CabinAnnouncementControlStatus.Paused, "客舱广播已暂停。")
            : Control(CabinAnnouncementControlStatus.Rejected, result.Message);
    }

    public CabinAnnouncementControlResult Resume()
    {
        Refresh();
        var active = MatchingActive();
        if (active is null)
        {
            return Control(CabinAnnouncementControlStatus.NoActivePlayback, "没有可恢复的客舱广播。");
        }

        var result = _audio.ResumePlayback(active.PlaybackId);
        return result.Status == AudioPlaybackOperationStatus.Resumed
            ? Control(CabinAnnouncementControlStatus.Resumed, "客舱广播已恢复。")
            : Control(CabinAnnouncementControlStatus.Rejected, result.Message);
    }

    public CabinAnnouncementControlResult Stop()
    {
        Refresh();
        if (_run is null
            || _run.Status is CabinAnnouncementRunStatus.Completed or CabinAnnouncementRunStatus.Cancelled)
        {
            return Control(CabinAnnouncementControlStatus.NoActivePlayback, "没有可停止的客舱广播。");
        }

        var stoppingDevice = _audio.IsDeviceManaged && MatchingActive() is not null;
        if (_run.CurrentIndex < _run.Segments.Count)
        {
            CancelCurrent(_run.Segments[_run.CurrentIndex]);
        }

        foreach (var segment in _run.Segments)
        {
            if (segment.Status != CabinAnnouncementSegmentStatus.Completed)
            {
                segment.Status = CabinAnnouncementSegmentStatus.Cancelled;
                segment.RequestId = null;
            }
        }

        _run.Status = CabinAnnouncementRunStatus.Cancelled;
        return Control(CabinAnnouncementControlStatus.Stopped, stoppingDevice
            ? "已取消剩余客舱广播并请求停止设备，等待设备终态确认。" : "客舱广播已停止，未播报段落已取消。");
    }

    /// <summary>
    /// Suspends the run at the current segment, preserving completed sections. Use
    /// <see cref="ResumeInterrupted"/> to enqueue the remaining segments.
    /// </summary>
    public CabinAnnouncementControlResult Interrupt()
    {
        Refresh();
        if (_run is null
            || _run.Status is not (CabinAnnouncementRunStatus.Queued or CabinAnnouncementRunStatus.Playing)
            || _run.CurrentIndex >= _run.Segments.Count)
        {
            return Control(CabinAnnouncementControlStatus.NoActivePlayback, "没有可打断的客舱广播。");
        }

        var segment = _run.Segments[_run.CurrentIndex];
        CancelCurrent(segment);
        segment.Status = CabinAnnouncementSegmentStatus.Pending;
        segment.RequestId = null;
        _run.Status = CabinAnnouncementRunStatus.Suspended;
        return Control(CabinAnnouncementControlStatus.Interrupted, _audio.IsDeviceManaged
            ? "已请求停止设备并保留剩余段落；设备确认终态后方可重新输出。" : "客舱广播已暂停在剩余段落，等待恢复。");
    }

    public CabinAnnouncementControlResult ResumeInterrupted()
    {
        if (_run is null || _run.Status != CabinAnnouncementRunStatus.Suspended)
        {
            return Control(CabinAnnouncementControlStatus.NoSuspendedBroadcast, "没有待恢复的客舱广播。");
        }

        _run.Status = CabinAnnouncementRunStatus.Queued;
        Refresh();
        if (_run is null || _run.Status == CabinAnnouncementRunStatus.Suspended)
        {
            return Control(
                CabinAnnouncementControlStatus.Rejected,
                string.IsNullOrWhiteSpace(LastError) ? "恢复客舱广播失败。" : LastError);
        }

        return Control(CabinAnnouncementControlStatus.Restored, "已恢复剩余客舱广播段落。");
    }

    public CabinAnnouncementControlResult Repeat()
    {
        if (_run is { Status: CabinAnnouncementRunStatus.Queued or CabinAnnouncementRunStatus.Playing or CabinAnnouncementRunStatus.Suspended })
        {
            return Control(CabinAnnouncementControlStatus.Busy, "当前仍有客舱广播未结束，不能重播。");
        }

        if (_repeatable is null)
        {
            return Control(CabinAnnouncementControlStatus.NoPreviousAnnouncement, "尚无可重播的客舱广播。");
        }

        var result = StartCore(_repeatable.Kind, _repeatable.Language, CabinAnnouncementTriggerSource.Manual);
        if (!result.IsStarted)
        {
            return Control(CabinAnnouncementControlStatus.Rejected, result.Message);
        }

        if (CabinAnnouncementText.TryMapPhase(CurrentPhase, out var mapped) && mapped == _repeatable.Kind)
        {
            CurrentPhaseAnnounced = true;
        }

        return Control(CabinAnnouncementControlStatus.Replayed, "已重新提交完整客舱广播。");
    }

    public CabinAnnouncementSnapshot Snapshot()
    {
        Refresh();
        if (_run is null)
        {
            return new CabinAnnouncementSnapshot();
        }

        var current = _run.CurrentIndex < _run.Segments.Count
            ? _run.Segments[_run.CurrentIndex]
            : null;
        var active = MatchingActive();
        return new CabinAnnouncementSnapshot
        {
            BroadcastId = _run.BroadcastId,
            Kind = _run.Kind,
            Language = _run.Language,
            TriggerSource = _run.TriggerSource,
            Status = _run.Status,
            CurrentSegmentIndex = _run.CurrentIndex,
            CurrentRequestId = current?.RequestId,
            IsPaused = active is not null && _audio.IsActivePlaybackPausedForChannel(_outputChannel),
            Segments = _run.Segments
                .Select(segment => new CabinAnnouncementSegment
                {
                    Index = segment.Index,
                    Speaker = segment.Speaker,
                    Language = segment.Language,
                    Text = segment.Text,
                    Status = segment.Status,
                    RequestId = segment.RequestId
                })
                .ToArray()
        };
    }

    private CabinAnnouncementStartResult StartCore(
        CabinAnnouncementKind kind,
        CabinAnnouncementLanguage language,
        CabinAnnouncementTriggerSource source)
    {
        if (_run is { Status: CabinAnnouncementRunStatus.Queued or CabinAnnouncementRunStatus.Playing or CabinAnnouncementRunStatus.Suspended })
        {
            return new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.Busy,
                Kind = kind,
                Language = language,
                Message = "已有客舱广播正在进行，不能同时开始另一路。"
            };
        }

        if (!CabinAnnouncementText.TryBuild(kind, language, out var templates, out var error))
        {
            return new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.InvalidKind,
                Kind = kind,
                Language = language,
                Message = error
            };
        }

        var broadcastId = "cabin-" + Guid.NewGuid().ToString("N");
        var segments = templates
            .Select((template, index) => new SegmentState(
                index,
                template.Speaker,
                template.Language,
                template.Text))
            .ToList();
        var run = new RunState(broadcastId, kind, language, source, segments);
        _run = run;
        if (!EnqueueSegment(run, segments[0]))
        {
            _run = null;
            return new CabinAnnouncementStartResult
            {
                Status = CabinAnnouncementStartStatus.QueueRejected,
                Kind = kind,
                Language = language,
                Message = string.IsNullOrWhiteSpace(LastError)
                    ? "音频队列拒绝了客舱广播。"
                    : LastError
            };
        }

        return new CabinAnnouncementStartResult
        {
            Status = CabinAnnouncementStartStatus.Started,
            Kind = kind,
            Language = language,
            BroadcastId = broadcastId,
            Message = $"已提交客舱广播（共 {segments.Count} 段，按顺序逐段播报）。",
            RequestIds = new[] { segments[0].RequestId! }
        };
    }

    private bool EnqueueSegment(RunState run, SegmentState segment)
    {
        var requestId = $"{run.BroadcastId}-{segment.Index:00}-{run.NextRequestSequence++:00}";
        var request = new AudioRequest
        {
            RequestId = requestId,
            Role = segment.Speaker == CabinAnnouncementSpeaker.Purser
                ? AudioRole.Purser
                : AudioRole.CabinCrew,
            Text = segment.Text,
            Language = segment.Language,
            OutputChannel = _outputChannel,
            Priority = CabinAnnouncementText.IsSafetyBriefing(run.Kind)
                ? AudioPriority.Normal
                : AudioPriority.Routine,
            InterruptionPolicy = AudioInterruptionPolicy.Cancel
        };
        var result = _audio.Enqueue(request);
        if (!result.IsEnqueued)
        {
            LastError = result.Message;
            return false;
        }

        LastError = null;
        segment.RequestId = requestId;
        segment.Status = CabinAnnouncementSegmentStatus.Queued;
        return true;
    }

    private void CancelCurrent(SegmentState segment)
    {
        if (segment.RequestId is not { } requestId)
        {
            return;
        }

        _audio.RemovePending(requestId);
        var active = _audio.ActivePlaybacks
            .FirstOrDefault(playback => string.Equals(playback.Request.RequestId, requestId, StringComparison.Ordinal));
        if (active is not null)
        {
            _audio.CancelPlayback(active.PlaybackId);
        }
    }

    private AudioPlaybackHistoryEntry? FindHistory(string? requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId))
        {
            return null;
        }

        for (var index = _audio.PlaybackHistory.Count - 1; index >= 0; index--)
        {
            var entry = _audio.PlaybackHistory[index];
            if (string.Equals(entry.Request.RequestId, requestId, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }

    private AudioPlayback? MatchingActive()
    {
        if (_run is null || _run.CurrentIndex >= _run.Segments.Count)
        {
            return null;
        }

        var active = _audio.ActivePlaybackForChannel(_outputChannel);
        return active is not null
            && string.Equals(active.Request.RequestId, _run.Segments[_run.CurrentIndex].RequestId, StringComparison.Ordinal)
            ? active
            : null;
    }

    private void CompleteRun(RunState run)
    {
        run.Status = CabinAnnouncementRunStatus.Completed;
        _repeatable = new Repeatable(run.Kind, run.Language);
    }

    private CabinAnnouncementStartResult RecordStart(CabinAnnouncementStartResult result)
    {
        LastStart = result;
        return result;
    }

    private CabinAnnouncementControlResult Control(CabinAnnouncementControlStatus status, string message)
    {
        var result = new CabinAnnouncementControlResult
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

    private sealed class SegmentState
    {
        public SegmentState(
            int index,
            CabinAnnouncementSpeaker speaker,
            AtcPhraseologyLanguage language,
            string text)
        {
            Index = index;
            Speaker = speaker;
            Language = language;
            Text = text;
        }

        public int Index { get; }
        public CabinAnnouncementSpeaker Speaker { get; }
        public AtcPhraseologyLanguage Language { get; }
        public string Text { get; }
        public CabinAnnouncementSegmentStatus Status { get; set; } = CabinAnnouncementSegmentStatus.Pending;
        public string? RequestId { get; set; }
    }

    private sealed class RunState
    {
        public RunState(
            string broadcastId,
            CabinAnnouncementKind kind,
            CabinAnnouncementLanguage language,
            CabinAnnouncementTriggerSource triggerSource,
            List<SegmentState> segments)
        {
            BroadcastId = broadcastId;
            Kind = kind;
            Language = language;
            TriggerSource = triggerSource;
            Segments = segments;
        }

        public string BroadcastId { get; }
        public CabinAnnouncementKind Kind { get; }
        public CabinAnnouncementLanguage Language { get; }
        public CabinAnnouncementTriggerSource TriggerSource { get; }
        public List<SegmentState> Segments { get; }
        public int CurrentIndex { get; set; }
        public int NextRequestSequence { get; set; }
        public CabinAnnouncementRunStatus Status { get; set; } = CabinAnnouncementRunStatus.Queued;
    }

    private sealed record Repeatable(
        CabinAnnouncementKind Kind,
        CabinAnnouncementLanguage Language);
}
