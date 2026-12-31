using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// One UI-thread-owned speech runtime for the Host. No physical device or
/// provider is created by default. Adapters are explicitly injected; the
/// single leased audio output is the only authority for playback completion.
/// </summary>
public sealed class HostSpeechWorkspace
{
    private sealed record Context(string Key, AtcSession Session, string Callsign,
        AtcStation Station, FlightPhase Phase, ActiveFlightPlan? Plan,
        AtcPhraseologyLanguage Language, ReadbackMode Mode, ReadbackInstruction? Instruction,
        string? HandoffId, HostSpeechRadioBinding? Radio);
    private sealed record Publication(Context Context, string Id, string Text,
        string? HandoffReadback)
    {
        public bool Heard { get; set; }
        public bool Dispatched { get; set; }
    }
    private sealed record Ticket(Context Context, Publication? Publication, bool PilotReadback);
    private sealed record PttTurn(Context Context, string Id, long Generation,
        IHostSpeechCaptureTurn Capture, CancellationTokenSource Cancellation);

    private readonly HostSessionWorkspace sessions;
    private readonly GlobalAudioManager audio;
    private readonly GlobalAudioManager.DeviceOutput outputOwner;
    private readonly HostSpeechAdapters? adapters;
    private readonly Func<string, HostSpeechRadioBinding?> radio;
    private readonly TimeProvider clock;
    private readonly Func<string> newId;
    private readonly SpeechTranscriptTurnGate turnGate = new();
    private readonly Dictionary<string, Ticket> tickets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Publication> publications = new(StringComparer.Ordinal);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<AtcResponse, object> publishedResponses = new();
    private PttTurn? turn;
    private bool recognizing;
    private bool pumping;
    private bool closed;
    private bool uncertainOutput;
    private string? selectedKey;
    private CancellationTokenSource? playbackCancellation;
    private AudioPlaybackResult? active;
    private Ticket? activeTicket;
    private sealed class OutputSignal { public int Started; }
    private OutputSignal? outputSignal;
    private bool reportedStart;
    private string? activeReadbackId;
    private const int MaxPcmBytes = 32 * 1024 * 1024;
    private static readonly TimeSpan RecognitionTimeout = TimeSpan.FromSeconds(8);

    public HostSpeechWorkspace(HostSessionWorkspace sessions, GlobalAudioManager audio,
        HostSpeechAdapters? adapters = null, Func<string, HostSpeechRadioBinding?>? radio = null,
        TimeProvider? clock = null, Func<string>? newId = null)
    {
        this.sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        this.audio = audio ?? throw new ArgumentNullException(nameof(audio));
        this.adapters = adapters is { Capture: not null, Recognizer: not null, Synthesizer: not null, Output: not null }
            ? adapters : null;
        this.radio = radio ?? (_ => null);
        this.clock = clock ?? TimeProvider.System;
        this.newId = newId ?? (() => Guid.NewGuid().ToString("N"));
        outputOwner = audio.AttachDeviceOutput(this.adapters is not null);
        outputOwner.StopRequested += id =>
        {
            if (active?.PlaybackId == id) playbackCancellation?.Cancel();
        };
        sessions.AttachSpeechWorkspace(this);
        Status = new(Available ? Prefix + "语音适配器已配置，等待发话。" : "语音未配置/不可用；请继续使用文本通话和文字复诵。");
    }

    public bool Available => adapters is not null && !closed && !uncertainOutput;
    public bool IsOfflineSimulation => adapters?.IsOfflineSimulation == true;
    public string Prefix => adapters?.IsOfflineSimulation == true ? "离线模拟 · " : "";
    public HostSpeechStatus Status { get; private set; }
    public event Action<HostSpeechStatus>? StatusChanged;
    /// <summary>Raised with a final transcript that must be reviewed by the operator
    /// before it can enter the common dialogue path (missing/low confidence or
    /// normalization requiring manual review). Never submits the message itself.</summary>
    public event Action<string>? TranscriptNeedsReview;
    /// <summary>One common text/voice dialogue entry, explicitly wired by Host.
    /// The callback returns only after the message has traversed the same route
    /// and clearance pipeline as typed text. Never receives partial STT.</summary>
    public Func<string, string, HostPilotMessageSource, Task>? SubmitPilotMessageAsync { get; set; }

    public bool IsCapturing => turn is not null && !recognizing;
    public bool IsRecognizing => recognizing;
    public bool IsDevicePlaying => active is not null;
    public bool BlocksHandoff(string key) =>
        active is not null
        || tickets.Values.Any(ticket => ticket.Context.Key == key)
        || turn?.Context.Key == key || recognizing;

    private DateTimeOffset Now => clock.GetUtcNow();
    private void SetStatus(string message, string? transcript = null, string? speakingText = null)
    {
        Status = new(Prefix + message, transcript ?? Status.Transcript, speakingText);
        StatusChanged?.Invoke(Status);
    }

    private void OfferReview(string? transcript, string message)
    {
        SetStatus(message, transcript);
        var offer = transcript?.Trim();
        if (string.IsNullOrWhiteSpace(offer) || offer.Length > 2000) return;
        try { TranscriptNeedsReview?.Invoke(offer); } catch { /* a display failure must not submit or fake recognition */ }
    }

    private HostSpeechRadioBinding? ReadRadio(string key)
    {
        try { return radio(key); } catch { return null; }
    }

    private Context? Capture(string key)
    {
        if (!sessions.TryGetSession(key, out var session) || session is null) return null;
        return new(key, session, session.Aircraft.Callsign, session.ActiveStation,
            session.CurrentFlightPhase, session.ActiveFlightPlan, session.PhraseologyLanguage, session.ReadbackMode,
            session.PendingReadbackInstruction, session.PendingHandoffId, ReadRadio(key));
    }

    private bool Current(Context captured, bool requireRadio = false)
    {
        var current = Capture(captured.Key);
        return !closed && current is not null && ReferenceEquals(current.Session, captured.Session)
            && captured.Callsign == current.Callsign && captured.Station == current.Station
            && captured.Phase == current.Phase && ReferenceEquals(captured.Plan, current.Plan)
            && captured.Language == current.Language && captured.Mode == current.Mode
            && ReferenceEquals(captured.Instruction, current.Instruction)
            && captured.HandoffId == current.HandoffId
            && captured.Radio == current.Radio && (!requireRadio || captured.Radio is not null)
            && (selectedKey is null || selectedKey == captured.Key);
    }

    /// <summary>Explicit selection changes invalidate old PTT results and audio.
    /// Call after the UI has restored selection following collection refresh.</summary>
    public void Select(string? key)
    {
        if (key == selectedKey) return;
        if (selectedKey is null && key is not null) { selectedKey = key; return; }
        selectedKey = key;
        CancelAll("所选会话已变化，取消旧语音。");
    }

    public bool BeginPtt(string key)
    {
        if (!Available || SubmitPilotMessageAsync is null)
        {
            SetStatus("语音未配置/不可用，请使用文本。");
            return false;
        }
        if (turn is not null || recognizing) return false;
        if (active is not null)
        {
            // Stop first; don't capture our own still-playing output.
            audio.CancelPlayback(active.PlaybackId!);
            SetStatus("已请求停止播报；设备确认停止后请重新按住 PTT。");
            return false;
        }
        var captured = Capture(key);
        if (captured is null || !Current(captured))
        {
            SetStatus("当前会话不可用，请先选择航空器。");
            return false;
        }
        // A manual transmission supersedes any not-yet-played automatic
        // readback, but does not clear the pending clearance.
        CancelPending(key);
        try
        {
            var id = newId();
            var capture = adapters!.Capture.Begin();
            turn = new(captured, id, turnGate.BeginTurn(id), capture, new CancellationTokenSource());
            SetStatus("PTT 采集中，松开后识别。");
            return true;
        }
        catch
        {
            turnGate.Cancel();
            SetStatus("语音采集启动失败，请重试或使用文本。");
            return false;
        }
    }

    public async Task<bool> EndPttAsync()
    {
        if (turn is not { } original || recognizing) return false;
        recognizing = true;
        SetStatus("正在识别本次 PTT。");
        try
        {
            var token = original.Cancellation.Token;
            var pcm = await original.Capture.StopAsync(token).WaitAsync(RecognitionTimeout, clock, token);
            if (pcm.IsEmpty || pcm.Length > MaxPcmBytes)
            {
                SetStatus("采集为空或超出限制，未提交通话；请重试或使用文本。");
                return false;
            }
            var recognized = await adapters!.Recognizer.RecognizeAsync(pcm, token)
                .WaitAsync(RecognitionTimeout, clock, token);
            if (!ReferenceEquals(turn, original) || token.IsCancellationRequested || !Current(original.Context))
            {
                SetStatus("语音话轮已失效，未提交旧识别内容。");
                return false;
            }
            if (recognized.Text is { Length: > 2000 })
            {
                SetStatus("识别文本超出通话长度限制，未提交；请缩短通话或使用文字。");
                return false;
            }
            if (!recognized.IsFinal)
            {
                SetStatus("识别没有最终结果，未提交；请重试或使用文本。", recognized.Text);
                return false;
            }
            if (recognized.Confidence is not double confidence)
            {
                OfferReview(recognized.Text, "识别缺少可信置信度，未自动提交；已填入输入框，请核对后手动发送。");
                return false;
            }
            var update = turnGate.AcceptFinal(original.Id, original.Generation, recognized.Text, confidence);
            if (update.Status == SpeechTranscriptUpdateStatus.FinalAccepted
                && !string.IsNullOrWhiteSpace(update.FinalNormalizedText))
            {
                var submissionText = update.FinalNormalizedText;
                // Release PTT before entering the common dialogue path; no second
                // state machine is allowed to consume the transcript.
                turn = null;
                recognizing = false;
                SetStatus("语音识别已提交：" + submissionText, recognized.Text);
                await SubmitPilotMessageAsync!(original.Context.Key, submissionText,
                    adapters!.IsOfflineSimulation ? HostPilotMessageSource.OfflineSimulation : HostPilotMessageSource.Speech);
                return true;
            }
            if (update.Status == SpeechTranscriptUpdateStatus.FinalRequiresManualReview)
            {
                OfferReview(recognized.Text, "识别置信度不足或需复核，未自动提交；已填入输入框，请核对后手动发送。");
                return false;
            }
            if (update.Status == SpeechTranscriptUpdateStatus.RejectedInvalidConfidence)
            {
                OfferReview(recognized.Text, "识别置信度无效，未自动提交；已填入输入框，请核对后手动发送。");
                return false;
            }
            SetStatus("识别为空、不清晰或需复核，未提交；请重试或使用文本。", recognized.Text);
            return false;
        }
        catch (TimeoutException)
        {
            original.Cancellation.Cancel();
            SetStatus("语音识别超时，未提交；请重试或使用文本。");
            return false;
        }
        catch (OperationCanceledException)
        {
            SetStatus("语音话轮已取消，未提交。");
            return false;
        }
        catch
        {
            // Never display provider exception details (can contain credentials).
            SetStatus("语音识别失败，未提交；请重试或使用文本。");
            return false;
        }
        finally
        {
            if (ReferenceEquals(turn, original))
            {
                turn = null;
                recognizing = false;
                turnGate.Cancel();
                try { original.Capture.Cancel(); } catch { }
            }
            original.Cancellation.Dispose();
        }
    }

    internal void BeforeManualMessage(string? key)
    {
        if (turn is not null) CancelCapture();
        // Text remains an independent fallback. A queued or playing generated
        // readback is revoked; the pending instruction itself is not cleared.
        if (key is not null) CancelPending(key, pilotOnly: true);
        else
            foreach (var item in tickets.Values.Select(t => t.Context.Key).Distinct().ToArray())
                CancelPending(item, pilotOnly: true);
        if (activeTicket?.PilotReadback == true && (key is null || activeTicket.Context.Key == key))
            RequestStop();
    }

    private void RequestStop()
    {
        if (active?.PlaybackId is { } id && !audio.IsStopConfirmationPendingForChannel(active.Request?.OutputChannel))
        {
            audio.CancelPlayback(id);
            SetStatus("已请求停止语音输出，等待设备终态确认。");
        }
        playbackCancellation?.Cancel();
    }

    private void CancelCapture()
    {
        var original = turn;
        var wasRecognizing = recognizing;
        turn = null;
        recognizing = false;
        turnGate.Cancel();
        if (original is null) return;
        original.Cancellation.Cancel();
        try { original.Capture.Cancel(); } catch { }
        // EndPtt owns disposal while its async adapter call is outstanding.
        if (!wasRecognizing) original.Cancellation.Dispose();
    }

    private void CancelPending(string key, bool pilotOnly = false)
    {
        foreach (var item in tickets.Where(pair => pair.Value.Context.Key == key
            && (!pilotOnly || pair.Value.PilotReadback)).ToArray())
        {
            audio.RemovePending(item.Key);
            tickets.Remove(item.Key);
        }
    }

    public void CancelPtt(string reason)
    {
        CancelCapture();
        SetStatus(reason);
    }

    public void CancelAll(string reason)
    {
        CancelCapture();
        foreach (var request in audio.PendingRequests) audio.RemovePending(request.RequestId);
        tickets.Clear();
        publications.Clear();
        RequestStop();
        SetStatus(reason);
    }

    public void Close()
    {
        if (closed) return;
        closed = true;
        outputOwner.Disable();
        CancelAll("语音运行时已关闭；等待设备停止确认。");
        foreach (var request in audio.PendingRequests) audio.RemovePending(request.RequestId);
    }

    private bool Enqueue(Context context, string text, AudioPriority priority, Publication? publication,
        bool pilot = false)
    {
        if (!Available)
        {
            SetStatus("语音输出未配置；文本仍可读取和复诵。");
            return false;
        }
        if (!Current(context, pilot) || string.IsNullOrWhiteSpace(text) || text != text.Trim()) return false;
        var id = "host-voice-" + newId();
        var result = audio.Enqueue(new AudioRequest
        {
            RequestId = id, Role = pilot ? AudioRole.Copilot : AudioRole.AtcController,
            Text = text, Language = context.Language, Priority = priority,
            InterruptionPolicy = AudioInterruptionPolicy.Cancel
        });
        if (!result.IsEnqueued)
        {
            SetStatus("语音入队失败，保留文字：" + result.Message);
            return false;
        }
        tickets.Add(id, new(context, publication, pilot));
        SetStatus("等待语音输出。", speakingText: text);
        return true;
    }

    /// <summary>Called only from the actual shared dialogue composition after
    /// deterministic routing and clearance review. Never speak the superseded
    /// legacy reply when the clearance attempt was rejected or authorized.</summary>
    internal void Publish(AtcPilotMessageRoutingResult routed, HostClearanceAttempt clearance)
    {
        if (!routed.IsProcessed || routed.Response is not { } response || routed.AircraftKey is not { } key
            || Capture(key) is not { } context || !Current(context)
            || !ReferenceEquals(context.Session.History.LastOrDefault(), response)
            || publishedResponses.TryGetValue(response, out _)) return;
        publishedResponses.Add(response, new object());

        if (clearance is { Status: HostClearanceAttemptStatus.Generated, Phraseology: { } authorized }
            && authorized.SafetyNote.IsClearanceAuthorized && authorized.ClearanceApprovalId is { } approval
            && context.Instruction is { } instruction && instruction.ClearanceApprovalId == approval)
        {
            var publication = new Publication(context, instruction.Id, authorized.Text, null);
            publications[key] = publication;
            Enqueue(context, publication.Text, AudioPriority.High, publication);
            return;
        }
        if (clearance.Status != HostClearanceAttemptStatus.NotApplicable) return;
        // The successful V2 acknowledgement describes an intermediate
        // state. Never queue that stale phrase ahead of radio execution.
        if (response.HandoffReadbackStatus == ReadbackStatus.Correct) return;
        if (response.HandoffReadbackStatus is not null || response.ClearanceReadbackStatus is not null)
        {
            // Correction/acknowledgement is the deterministic verifier's
            // published text, never a substitute authorization.
            Enqueue(context, response.Text, AudioPriority.High, null);
            return;
        }
        // Only non-authorizing routine responses; no legacy unreviewed
        // clearance or validation-required reply is spoken.
        if (!response.RequiresOperationalValidation)
            Enqueue(context, response.Text, AudioPriority.ControllerRoutine, null);
    }

    /// <summary>Controller-initiated planning advisory only; never creates a
    /// clearance, a pending readback or a synthetic pilot message.</summary>
    public bool PublishDescentAdvisory(string key, ActiveFlightPlan plan, FlightTodAdvisory advisory)
    {
        if (Capture(key) is not { } context || !ReferenceEquals(context.Plan, plan)
            || context.Phase != FlightPhase.Cruise
            || context.Station is not (AtcStation.Center or AtcStation.Approach)
            || context.Instruction is not null || context.HandoffId is not null
            || BlocksHandoff(key) || advisory.Minutes is < 1 or > 5
            || !Current(context)) return false;
        return Enqueue(context, context.Callsign + "，" + advisory.Text(context.Language),
            AudioPriority.ControllerRoutine, null);
    }

    internal void PublishAutomaticClearance(string key, ActiveFlightPlan plan, HostClearanceAttempt clearance)
    {
        if (clearance is not { Status: HostClearanceAttemptStatus.Generated, Phraseology: { } authorized }
            || !authorized.SafetyNote.IsClearanceAuthorized || authorized.ClearanceApprovalId is not { } approval
            || Capture(key) is not { } context || !ReferenceEquals(context.Plan,plan)
            || !Current(context) || context.Instruction is not { } instruction
            || instruction.ClearanceApprovalId!=approval) return;
        var publication=new Publication(context,instruction.Id,authorized.Text,null);
        publications[key]=publication;
        Enqueue(context,publication.Text,AudioPriority.High,publication);
    }

    internal void PublishHandoff(string key, HostRadioHandoffStatus result)
    {
        if (result is not { Stage: HostHandoffStage.AwaitingReadback, Request: { } request,
                NewPhraseology: { } text, TargetName: { } target }
            || Capture(key) is not { } context || context.HandoffId != request.HandoffId
            || context.Instruction is not null || context.Radio is null
            || context.Radio.ActiveFrequencyMHz != request.ExpectedActiveFrequencyMHz
            || context.Radio.Unit != request.RadioUnit) return;
        var readback = context.Callsign + "，联系" + target + "，频率"
            + request.TargetFrequencyMHz.ToString("0.000", CultureInfo.InvariantCulture) + "。";
        var publication = new Publication(context, request.HandoffId, text, readback);
        publications[key] = publication;
        Enqueue(context, text, AudioPriority.High, publication);
    }

    /// <summary>One click/key/automatic trigger per exact heard publication.
    /// Missing radio proof, changed frequency or failed playback cannot dispatch.</summary>
    public bool TriggerReadback(string key, ReadbackTrigger trigger)
    {
        if (!Available || !publications.TryGetValue(key, out var publication) || !publication.Heard
            || publication.Dispatched || !Current(publication.Context, requireRadio: true))
        {
            SetStatus("没有已听到且当前无线电一致的待复诵；请使用文字/手动语音。");
            return false;
        }
        var expected = publication.Context.Session.ReadbackMode switch
        {
            ReadbackMode.Automatic => ReadbackTrigger.Automatic,
            ReadbackMode.ManualClick => ReadbackTrigger.ManualClick,
            _ => ReadbackTrigger.PushToTalk
        };
        if (trigger != expected) { SetStatus("当前复诵模式不接受此触发。"); return false; }
        string text;
        if (publication.HandoffReadback is { } handoffText)
            text = handoffText;
        else
        {
            var dispatch = publication.Context.Session.DispatchAuthorizedReadback(publication.Id, trigger);
            if (!dispatch.IsReadyToSpeak) { SetStatus(dispatch.Message); return false; }
            text = dispatch.Text;
        }
        // Reserve once even if queue/device later fails. Text fallback remains
        // available without replaying an uncertain transmission.
        publication.Dispatched = true;
        return Enqueue(publication.Context, text, AudioPriority.High, publication, pilot: true);
    }

    /// <summary>Call frequently on the UI thread while an output is outstanding;
    /// cancellation never releases the slot before the device terminal callback.</summary>
    public void Poll()
    {
        if (turn is { } captured && !Current(captured.Context))
        {
            CancelCapture();
            SetStatus("会话或无线电状态已变化，PTT 已取消。");
        }
        var pendingIds = audio.PendingRequests.Select(request => request.RequestId).ToHashSet(StringComparer.Ordinal);
        foreach (var item in tickets.ToArray())
        {
            if (!Current(item.Value.Context, item.Value.PilotReadback)
                || !pendingIds.Contains(item.Key))
            {
                audio.RemovePending(item.Key);
                tickets.Remove(item.Key);
            }
        }
        foreach (var item in publications.ToArray())
            if (!Current(item.Value.Context))
                publications.Remove(item.Key);
        if (active is not { } playback) return;
        if (playback.Request?.ExpiresAtUtc is { } requestExpiry && Now >= requestExpiry) RequestStop();
        if (activeTicket is { } ticket && !Current(ticket.Context, ticket.PilotReadback))
            RequestStop();
        if (audio.PendingRequests.FirstOrDefault() is { } next && playback.Request is { } playing
            && AudioPriorityOrder.Rank(next.Priority) > AudioPriorityOrder.Rank(playing.Priority)
            && playback.PlaybackId is { } playbackId)
            audio.CancelPlayback(playbackId); // never requeue a possibly transmitted clearance
        ReportStart();
    }

    private void ReportStart()
    {
        if (uncertainOutput || reportedStart || (outputSignal is not { } signal || Volatile.Read(ref signal.Started) == 0) || active?.PlaybackId is not { } id
            || playbackCancellation?.IsCancellationRequested == true) return;
        if (activeTicket is { } ticket && !Current(ticket.Context, ticket.PilotReadback))
        {
            RequestStop();
            return;
        }
        reportedStart = outputOwner.ConfirmStarted(id);
        if (reportedStart && activeTicket is { PilotReadback: true, Publication.HandoffReadback: null } pilot)
        {
            var started = pilot.Context.Session.StartReadbackPlayback();
            if (!started.IsAccepted || started.InstructionId != pilot.Publication?.Id)
                RequestStop();
            else activeReadbackId = started.PlaybackId;
        }
        if (reportedStart) SetStatus("设备已开始播报。", speakingText: active?.Request?.Text);
    }

    /// <summary>Single physical output pump. The returned task completes only
    /// after a terminal device callback (or pre-output synthesis failure).</summary>
    public async Task PumpOnceAsync()
    {
        Poll();
        if (!Available || pumping || turn is not null || recognizing) return;
        pumping = true;
        Ticket? finished = null;
        string? playedText = null;
        bool success = false;
        bool waitingForDevice = false;
        try
        {
            var started = outputOwner.StartNext(Now);
            if (started.Status != AudioPlaybackOperationStatus.Started
                || started.PlaybackId is not { } id || started.Request is not { } request) return;
            active = started;
            playedText = request.Text;
            tickets.Remove(request.RequestId, out activeTicket);
            finished = activeTicket;
            using var stop = new CancellationTokenSource();
            playbackCancellation = stop;
            if (audio.IsStopConfirmationPendingForChannel(request.OutputChannel)) stop.Cancel();
            var signal = new OutputSignal();
            outputSignal = signal;
            reportedStart = false;
            activeReadbackId = null;
            HostAudioTerminal terminal = HostAudioTerminal.Failed;
            bool submittedToDevice = false;
            try
            {
                if ((request.Role == AudioRole.AtcController && finished is null)
                    || (finished is not null && !Current(finished.Context, finished.PilotReadback)))
                    stop.Cancel();
                if (stop.IsCancellationRequested) throw new OperationCanceledException();
                var speech = await adapters!.Synthesizer.SynthesizeAsync(request, stop.Token)
                    .WaitAsync(RecognitionTimeout, clock, stop.Token);
                if (speech is { Pcm.IsEmpty: false, SampleRate: >= 8000 and <= 48000 }
                    && speech.Pcm.Length <= MaxPcmBytes && speech.Pcm.Length % 2 == 0 && !stop.IsCancellationRequested
                    && (finished is null || Current(finished.Context, finished.PilotReadback)))
                {
                    // Do NOT WaitAsync with cancellation: the output must
                    // report its terminal callback before releasing the slot.
                    submittedToDevice = true;
                    terminal = await adapters!.Output.PlayAsync(speech,
                        () => Interlocked.Exchange(ref signal.Started, 1), stop.Token);
                }
            }
            catch
            {
                if (submittedToDevice)
                {
                    // Exception after device submission is not a stop callback.
                    // Do not release the slot or start another physical output.
                    uncertainOutput = waitingForDevice = true;
                    outputOwner.Disable();
                    stop.Cancel();
                    if (activeReadbackId is { } failedReadbackId && finished is { } unknownPilot)
                        unknownPilot.Context.Session.FailReadbackPlayback(failedReadbackId, "设备未确认停止。");
                    SetStatus("设备终态未知，已禁止后续语音输出；保留文本模式。");
                    return;
                }
                terminal = stop.IsCancellationRequested ? HostAudioTerminal.Cancelled : HostAudioTerminal.Failed;
            }
            ReportStart();
            if (stop.IsCancellationRequested || closed ||
                (finished is not null && !Current(finished.Context, finished.PilotReadback)))
                terminal = HostAudioTerminal.Cancelled;
            success = terminal == HostAudioTerminal.Completed && reportedStart;
            var managerResult = outputOwner.Finish(id, success ? AudioPlaybackOperationStatus.Completed
                : terminal == HostAudioTerminal.Cancelled ? AudioPlaybackOperationStatus.Cancelled
                : AudioPlaybackOperationStatus.Failed, Now);
            success &= managerResult.Status == AudioPlaybackOperationStatus.Completed;
            if (activeReadbackId is { } rb && finished is { } pilot)
            {
                var session = pilot.Context.Session;
                var outcome = success ? session.CompleteReadbackPlayback(rb)
                    : terminal == HostAudioTerminal.Cancelled ? session.CancelReadbackPlayback(rb, "设备播报取消。")
                    : session.FailReadbackPlayback(rb, "设备播报失败。");
                success &= outcome.Status == ReadbackPlaybackOperationStatus.Completed;
            }
            SetStatus(success ? "设备确认播报完成。"
                : terminal == HostAudioTerminal.Cancelled ? "播报已取消；文字仍可使用，未确认复诵。"
                : !submittedToDevice ? "语音合成失败或无有效音频；保留文字，未确认复诵。"
                : terminal == HostAudioTerminal.Completed ? "缺少有效设备开始/复诵回执，未确认成功。"
                : "音频设备报告失败；保留文字，未确认复诵。");
        }
        finally
        {
            playbackCancellation = null;
            if (!waitingForDevice)
            {
                active = null;
                activeTicket = null;
                activeReadbackId = null;
                outputSignal = null;
            }
            pumping = false;
        }
        // The slot is released only now (actual terminal callback).
        if (!success || finished is not { Publication: { } publication }
            || !Current(finished.Context, finished.PilotReadback)) return;
        if (!finished.PilotReadback)
        {
            publication.Heard = true;
            if (publication.Context.Session.ReadbackMode == ReadbackMode.Automatic)
                TriggerReadback(publication.Context.Key, ReadbackTrigger.Automatic);
            return;
        }
        if (SubmitPilotMessageAsync is { } submit)
        {
            var text = playedText;
            if (!string.IsNullOrWhiteSpace(text))
                await submit(publication.Context.Key, text,
                    adapters!.IsOfflineSimulation ? HostPilotMessageSource.OfflineDeviceReadback : HostPilotMessageSource.DeviceReadback);
        }
    }
}
