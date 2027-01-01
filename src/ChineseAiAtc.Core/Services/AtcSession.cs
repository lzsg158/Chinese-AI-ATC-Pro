using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Trusted controller/Host dependency. Must consume a current, explicit
/// authorization for the exact immutable request, including all spoken fields.
/// This is not an AI candidate provider or a pilot-supplied approval flag.
/// No default authority is installed.
/// </summary>
public interface IAtcPhraseologyClearanceAuthority
{
    AtcPhraseologyApprovalDecision? ConsumeApproval(AtcPhraseologyApprovalRequest request);
}

/// <summary>
/// 单架飞机的对话会话。管理飞行阶段、当前管制席位和待确认的席位交接。
/// 当前阶段由显式事件推进；后续由 MSFS 2024 SimConnect Bridge 提供可信状态事件。
/// </summary>
public sealed class AtcSession
{
    private readonly AtcIntentParser _parser = new();
    private readonly AtcResponseEngine _engine = new();
    private readonly ReadbackVerifier _readbackVerifier = new();
    private readonly ReadbackEvaluator _readbackEvaluator = new();
    private readonly EnglishPilotIntentParser _englishPilotIntentParser = new();
    private readonly ReadbackCorrectionBuilder _readbackCorrectionBuilder = new();
    private readonly ReadbackDispatchCoordinator _readbackDispatchCoordinator = new();
    private readonly FlightPhaseStateMachine _flightPhaseStateMachine = new();
    private OperationalClearanceGate _operationalClearanceGate;
    private IAtcPhraseologyClearanceAuthority? _phraseologyClearanceAuthority;
    private Func<DateTimeOffset> _clearanceUtcNow = () => DateTimeOffset.UtcNow;
    private long _clearanceRuntimeRevision;
    private readonly HashSet<string> _consumedPhraseologyProposals = new(StringComparer.Ordinal);
    private readonly HashSet<string> _consumedPhraseologyApprovals = new(StringComparer.Ordinal);
    private long _phraseologyIdentityRevision;
    private readonly List<AtcSessionEvent> _eventJournal = [];
    private readonly IAtcSessionEventJournalSink? _eventJournalSink;
    private long _nextEventSequence = 1;
    private DateTimeOffset _lastEventTimestamp = DateTimeOffset.MinValue;
    private ActiveReadbackPlayback? _activeReadbackPlayback;
    private ActiveFlightPlan? _activeFlightPlan;
    private FrequencyTransferMode _frequencyTransferMode = FrequencyTransferMode.Automatic;
    private bool _handoffTransferAuthorized;

    public string SessionId { get; }
    public IReadOnlyList<AtcSessionEvent> EventJournal => _eventJournal.AsReadOnly();
    public AtcSessionEventJournalPersistenceStatus EventJournalPersistenceStatus { get; private set; }
    public string? EventJournalPersistenceErrorCode { get; private set; }

    public AircraftSnapshot Aircraft { get; private set; }
    public ActiveFlightPlan? ActiveFlightPlan => _activeFlightPlan;
    public AtcPhraseologyLanguage PhraseologyLanguage { get; private set; } = AtcPhraseologyLanguage.Chinese;
    public AtcStation ActiveStation { get; private set; } = AtcStation.Unknown;
    public FlightPhase CurrentFlightPhase { get; private set; } = FlightPhase.Unknown;
    public AtcStation? ExpectedNextStation { get; private set; }
    public AtcStation? PendingHandoffStation { get; private set; }
    public FrequencyAssignment? PendingHandoffFrequency { get; private set; }
    public DateTimeOffset? PendingHandoffStartedAt { get; private set; }
    public string? PendingHandoffId { get; private set; }

    public List<AtcResponse> History { get; } = [];
    public ReadbackInstruction? PendingReadbackInstruction { get; private set; }
    // Read-only facts about the most recently completed authorized clearance
    // readback. They are set only after VerifyReadback accepted the exact
    // pending instruction; no approval or scenario is inferred from free text.
    public AtcPhraseologyScenario? LastCompletedClearanceReadbackScenario { get; private set; }
    public string? LastCompletedClearanceReadbackApprovalId { get; private set; }
    public DateTimeOffset? LastCompletedClearanceReadbackAtUtc { get; private set; }
    public ReadbackMode ReadbackMode => _readbackDispatchCoordinator.Mode;
    public FrequencyTransferMode FrequencyTransferMode => _frequencyTransferMode;
    public bool IsHandoffTransferAuthorized => _handoffTransferAuthorized;
    public ReadbackDispatchResult? LastReadbackDispatch { get; private set; }
    public ReadbackCorrectionResult? LastReadbackCorrection { get; private set; }
    public ReadbackPlaybackResult? LastReadbackPlayback { get; private set; }
    public ReadbackPlaybackStatus? LastReadbackPlaybackStatus { get; private set; }
    public string? ActiveReadbackPlaybackId => _activeReadbackPlayback?.PlaybackId;
    public List<ReadbackVerificationResult> ReadbackHistory { get; } = [];
    public List<FlightPhaseTransitionRecord> FlightPhaseHistory { get; } = [];
    public List<ControllerHandoffRecord> HandoffHistory { get; } = [];

    public AtcSession(
        AircraftSnapshot? aircraft = null,
        IAtcSessionEventJournalSink? eventJournalSink = null,
        OperationalClearanceGate? operationalClearanceGate = null,
        AtcPhraseologyLanguage phraseologyLanguage = AtcPhraseologyLanguage.Chinese,
        string? restoredSessionId = null,
        IAtcPhraseologyClearanceAuthority? phraseologyClearanceAuthority = null)
    {
        if (!Enum.IsDefined(phraseologyLanguage))
            throw new ArgumentOutOfRangeException(nameof(phraseologyLanguage));

        // A restored session keeps its previous id so durable event dedupe
        // and history stay attached to the same flight (R01.04).
        if (restoredSessionId is not null
            && (string.IsNullOrWhiteSpace(restoredSessionId)
                || restoredSessionId.Trim().Length > 128))
            throw new ArgumentException("恢复的会话 ID 无效。", nameof(restoredSessionId));

        SessionId = restoredSessionId?.Trim() ?? Guid.NewGuid().ToString("N");

        Aircraft = aircraft ?? new AircraftSnapshot();
        _eventJournalSink = eventJournalSink;
        _operationalClearanceGate = operationalClearanceGate ?? new OperationalClearanceGate(null);
        _phraseologyClearanceAuthority = phraseologyClearanceAuthority;
        PhraseologyLanguage = phraseologyLanguage;
        _readbackDispatchCoordinator.SetLanguage(phraseologyLanguage);
        EventJournalPersistenceStatus = eventJournalSink is null
            ? AtcSessionEventJournalPersistenceStatus.NotConfigured
            : AtcSessionEventJournalPersistenceStatus.Healthy;
    }

    /// <summary>
    /// Selects the deterministic phraseology language for future controller replies and
    /// readback/correction text. Existing history is never rewritten, and this setting
    /// does not change any radio, clearance or flight-phase state.
    /// </summary>
    internal void ConfigureClearanceRuntime(OperationalClearanceGate? gate,
        IAtcPhraseologyClearanceAuthority? authority, Func<DateTimeOffset>? utcNow)
    {
        _operationalClearanceGate = gate ?? new OperationalClearanceGate(null);
        _phraseologyClearanceAuthority = authority;
        _clearanceUtcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _clearanceRuntimeRevision++;
        CancelAuthorizedReadback("许可运行时已变化，旧待复诵已取消。");
    }

    public void SetPhraseologyLanguage(AtcPhraseologyLanguage language)
    {
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language));

        if (PhraseologyLanguage != language && PendingReadbackInstruction?.ClearanceScenario == AtcPhraseologyScenario.CenterInstruction)
            CancelAuthorizedReadback("通话语言已变化，旧下降许可待复诵已取消。");
        PhraseologyLanguage = language;
        _readbackDispatchCoordinator.SetLanguage(language);
    }

    public void UpdateAircraft(AircraftSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var previousCallsign = Aircraft.Callsign;
        var callsignChanged = !string.Equals(
            NormalizeCallsign(previousCallsign),
            NormalizeCallsign(snapshot.Callsign),
            StringComparison.Ordinal);
        Aircraft = snapshot;
        // Every instruction, playback attempt and pending handoff is bound to the
        // identity that created it. A changed identity must invalidate all of them
        // before the new snapshot can be used by any controller path.
        if (callsignChanged)
        {
            _activeFlightPlan = null;
            _phraseologyIdentityRevision++;
            InvalidateIdentityBoundOperations(previousCallsign, snapshot.Callsign);
        }
    }

    /// <summary>
    /// Activates an already accepted, explicitly pilot-confirmed plan as this
    /// session's plan context. It never validates navigation identity and never
    /// changes frequency, clearance or controller state. A newer version replaces
    /// the previous plan; replaying an old or already-active version is rejected.
    /// </summary>
    public FlightPlanActivationResult TryActivateFlightPlan(FlightPlanActivationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        FlightPlanActivationResult Reject(string message) => new() { Message = message };

        if (!request.PilotConfirmed)
            return Reject("飞行员未明确确认该计划，未激活。");
        if (request.PreviewVersion <= 0)
            return Reject("飞行计划预览版本无效，未激活。");
        if (request.Plan is not { IsAccepted: true } plan)
            return Reject("飞行计划预览无效，未激活。");
        if (request.Airac is { IsAccepted: false })
            return Reject("AIRAC 兼容性仍有冲突或待确认替代，未激活计划。");
        if (request.Aircraft is { AtcContinues: false })
            return Reject("机模兼容性判定拒绝，未激活计划。");
        var planCallsign = NormalizeCallsign(request.Callsign);
        if (planCallsign.Length == 0 || !string.Equals(planCallsign,
                NormalizeCallsign(plan.Callsign), StringComparison.Ordinal))
            return Reject("激活请求呼号与飞行计划呼号不一致，未激活。");
        var sessionCallsign = NormalizeCallsign(Aircraft.Callsign);
        if (sessionCallsign.Length == 0 || sessionCallsign == "未知呼号")
            return Reject("当前会话呼号无效，未激活飞行计划。");
        if (!string.Equals(sessionCallsign, planCallsign, StringComparison.Ordinal))
            return Reject("飞行计划呼号与当前会话呼号不一致，未激活。");
        if (_activeFlightPlan is { } current && request.PreviewVersion <= current.PreviewVersion)
            return Reject("飞行计划版本不是更新的预览，未替换当前计划。");

        var active = new ActiveFlightPlan
        {
            PreviewVersion = request.PreviewVersion,
            Plan = plan,
            Airac = request.Airac,
            Aircraft = request.Aircraft,
            ConfirmedAtUtc = DateTimeOffset.UtcNow,
            NavigationIdentityValidated = false,
            RouteSyntaxValid = plan.RouteAnalysis?.IsSyntaxValid == true
        };
        CancelAuthorizedReadback("飞行计划已变化，旧许可待复诵已取消。");
        _activeFlightPlan = active;
        if (LastCompletedClearanceReadbackScenario == AtcPhraseologyScenario.CenterInstruction)
            LastCompletedClearanceReadbackScenario = null;
        var details = new List<string>
        {
            $"已激活飞行计划 #{request.PreviewVersion}（{plan.OriginIcao ?? plan.OriginAirportRecordId} → {plan.DestinationIcao ?? plan.DestinationAirportRecordId}）。",
            "导航身份未验证；本会话仅将其作为计划上下文，不用于导航或自动转频。"
        };
        if (request.Airac is null) details.Add("AIRAC 兼容性未核验。");
        if (request.Aircraft is null) details.Add("机模能力未核验。");
        if (!active.RouteSyntaxValid) details.Add("航路语法仍有问题，原计划文本已保留。");
        return new() { IsAccepted = true, ActivePlan = active, Message = string.Join(" ", details) };
    }

    private static string NormalizeCallsign(string? callsign)
    {
        if (string.IsNullOrWhiteSpace(callsign)) return string.Empty;
        return AirlineCallsignCatalog.TryNormalizeCallsign(callsign, out var canonical)
            ? canonical
            : string.Concat(callsign.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
    }

    /// <summary>
    /// Sets the initial controller position only. Later controller changes must use the
    /// frequency-backed handoff workflow so that radio verification cannot be bypassed.
    /// </summary>
    public void SetActiveStation(AtcStation station)
    {
        if (station == AtcStation.Unknown || !Enum.IsDefined(station))
            throw new ArgumentOutOfRangeException(nameof(station), "A valid initial controller station is required.");

        if (PendingHandoffStation is not null)
            throw new InvalidOperationException("A controller handoff is pending radio verification.");

        if (ActiveStation != AtcStation.Unknown && ActiveStation != station)
            throw new InvalidOperationException("The active controller can only change through the handoff workflow.");

        var isInitialAssignment = ActiveStation == AtcStation.Unknown;
        ActiveStation = station;
        if (isInitialAssignment)
        {
            RecordEvent(
                AtcSessionEventType.InitialControllerAssigned,
                callsign: Aircraft.Callsign,
                toStation: station,
                text: Msg($"初始管制席位设为{station}。", $"Initial controller station set to {station}."));
        }

        RefreshExpectedNextStation();
    }

    /// <summary>
    /// Restores the persisted phase and station of the same flight after a
    /// process restart (R01.04). Only a fresh session (no phase, station or
    /// history yet) can be restored; anything else is rejected so recovery
    /// can never overwrite live state. An unknown station stays unassigned.
    /// </summary>
    public bool TryRestoreFlightState(FlightPhase phase, AtcStation station) =>
        TrySetFreshFlightState(phase, station, restored: true);

    /// <summary>
    /// Sets the trusted initial phase and station on first admission
    /// (R01.04). This is not a recovery: it records
    /// <see cref="AtcSessionEventType.InitialFlightStateAssigned"/>, never
    /// SessionRestored. Only a fresh session accepts it.
    /// </summary>
    public bool TrySetInitialFlightState(FlightPhase phase, AtcStation station) =>
        phase != FlightPhase.Unknown
        && TrySetFreshFlightState(phase, station, restored: false);

    private bool TrySetFreshFlightState(FlightPhase phase, AtcStation station, bool restored)
    {
        if (!Enum.IsDefined(phase) || !Enum.IsDefined(station))
            return false;

        if (CurrentFlightPhase != FlightPhase.Unknown
            || ActiveStation != AtcStation.Unknown
            || History.Count != 0
            || FlightPhaseHistory.Count != 0)
            return false;

        CurrentFlightPhase = phase;
        ActiveStation = station;
        RecordEvent(
            restored
                ? AtcSessionEventType.SessionRestored
                : AtcSessionEventType.InitialFlightStateAssigned,
            callsign: Aircraft.Callsign,
            toStation: station == AtcStation.Unknown ? null : station,
            text: restored
                ? Msg(
                    $"已恢复同一飞行会话：阶段 {phase}，席位 {station}。",
                    $"Restored the same flight session: phase {phase}, station {station}.")
                : Msg(
                    $"已按可信证据建立初始飞行状态：阶段 {phase}，席位 {station}。",
                    $"Initial flight state established from trusted evidence: phase {phase}, station {station}."),
            currentFlightPhase: phase);
        RefreshExpectedNextStation();
        return true;
    }

    public FlightPhaseTransitionResult TryTransitionFlightPhase(
        FlightPhase expectedCurrentPhase,
        FlightPhase nextPhase)
    {
        var result = _flightPhaseStateMachine.TryTransition(
            CurrentFlightPhase,
            expectedCurrentPhase,
            nextPhase,
            PhraseologyLanguage);

        if (!result.IsAccepted)
        {
            RecordEvent(
                AtcSessionEventType.FlightPhaseTransitionRejected,
                text: result.Message,
                phaseTransitionStatus: result.Status,
                previousFlightPhase: CurrentFlightPhase,
                currentFlightPhase: nextPhase);
            return result;
        }

        var previousPhase = CurrentFlightPhase;
        CancelAuthorizedReadback("飞行阶段已变化，旧许可待复诵已取消。");
        CurrentFlightPhase = nextPhase;
        FlightPhaseHistory.Add(new FlightPhaseTransitionRecord(
            previousPhase,
            nextPhase,
            DateTimeOffset.UtcNow));
        RecordEvent(
            AtcSessionEventType.FlightPhaseChanged,
            text: result.Message,
            phaseTransitionStatus: result.Status,
            previousFlightPhase: previousPhase,
            currentFlightPhase: nextPhase);

        RefreshExpectedNextStation();
        return result;
    }

    /// <summary>
    /// Starts a handoff only after any pending instruction has been correctly read back.
    /// The target frequency must come from the validated project-authored catalogue.
    /// Starting a handoff never changes the active controller or active COM frequency.
    /// </summary>
    private RadioHandoffSessionV2? _hostHandoff;
    private long _hostHandoffRevision;
    internal long HostHandoffRevision => Interlocked.Read(ref _hostHandoffRevision);
    internal bool HasHostHandoffDialogue => _hostHandoff?.HasPendingHostHandoff == true;
    internal bool AttachHostHandoff(RadioHandoffSessionV2 owner)
    {
        if (_hostHandoff is not null || PendingHandoffId is not null) return false;
        _hostHandoff = owner;
        return true;
    }

    public ControllerHandoffResult TryBeginControllerHandoff(
        AtcStation targetStation,
        FrequencyAssignment targetFrequency) => _hostHandoff is null
        ? BeginHandoff(targetStation, targetFrequency, false)
        : HandoffResult(ControllerHandoffStatus.WrongTarget, "当前会话由 V2 移交工作区管理，禁止旧移交流程。");

    internal ControllerHandoffResult BeginHostHandoff(RadioHandoffSessionV2 owner,
        AtcStation target, FrequencyAssignment frequency, bool center, DateTimeOffset now)
    {
        if (!ReferenceEquals(owner, _hostHandoff))
            return HandoffResult(ControllerHandoffStatus.WrongTarget, "V2 会话所有者不匹配。");
        var result = BeginHandoff(target, frequency, center, now);
        if (result.Status == ControllerHandoffStatus.PendingRadioVerification)
            Interlocked.Increment(ref _hostHandoffRevision);
        return result;
    }


    // Only the V2 owner can supply an approved crossing between distinct ACC
    // positions. Role-only callers retain the original AlreadyActive guard.
    internal ControllerHandoffResult BeginCenterCrossing(FrequencyAssignment targetFrequency) =>
        BeginHandoff(AtcStation.Center, targetFrequency, true);

    private bool InCenterPhase => ActiveStation == AtcStation.Center
        && _flightPhaseStateMachine.GetRequiredControllerStation(CurrentFlightPhase) == AtcStation.Center;

    private ControllerHandoffResult BeginHandoff(AtcStation targetStation,
        FrequencyAssignment targetFrequency, bool centerCrossing, DateTimeOffset? nowUtc = null)
    {
        ArgumentNullException.ThrowIfNull(targetFrequency);
        if (centerCrossing && !InCenterPhase)
            return HandoffResult(ControllerHandoffStatus.WrongTarget, Msg("当前席位或阶段不允许区调间交接。", "Center-to-center handoff is not allowed from the current station or phase."));

        if (targetStation == AtcStation.Unknown || !Enum.IsDefined(targetStation))
            return HandoffResult(ControllerHandoffStatus.WrongTarget, Msg("目标管制席位无效。", "The target controller station is invalid."));

        if (ActiveStation == AtcStation.Unknown)
            return HandoffResult(
                ControllerHandoffStatus.NoExpectedHandoff,
                Msg("尚未设置初始活动管制席位，不能开始席位交接。", "No initial active controller station is set; handoff cannot start."));

        if (_activeReadbackPlayback is not null)
            return HandoffResult(
                ControllerHandoffStatus.ReadbackPending,
                Msg("复诵播报尚未结束，暂不能开始席位交接。", "The readback playback is still active; handoff cannot start yet."));

        if (PendingReadbackInstruction is not null)
            return HandoffResult(
                ControllerHandoffStatus.ReadbackPending,
                Msg("仍有管制指令等待正确复诵，暂不能开始席位交接。", "A controller instruction still awaits a correct readback; handoff cannot start yet."));

        if (PendingHandoffStation is not null)
            return HandoffResult(
                ControllerHandoffStatus.AlreadyPending,
                Msg($"正在等待无线电确认转至 {PendingHandoffStation}。", $"Awaiting radio confirmation of the transfer to {PendingHandoffStation}."));

        if (!centerCrossing && targetStation == ActiveStation)
            return HandoffResult(
                ControllerHandoffStatus.AlreadyActive,
                Msg("目标席位已经是当前活动席位。", "The target station is already the active station."));

        if (!centerCrossing && ExpectedNextStation is null)
            return HandoffResult(
                ControllerHandoffStatus.NoExpectedHandoff,
                Msg("当前飞行阶段没有待交接的目标席位。", "The current flight phase has no handoff target station."));

        if (!centerCrossing && targetStation != ExpectedNextStation)
            return HandoffResult(
                ControllerHandoffStatus.WrongTarget,
                Msg($"当前阶段预期交接至 {ExpectedNextStation}，不能交接至 {targetStation}。", $"This phase expects handoff to {ExpectedNextStation}; handoff to {targetStation} is not allowed."));

        if (!FrequencyPlanValidator.IsValidFrequencyAssignment(targetFrequency, out var validationError))
            return HandoffResult(
                ControllerHandoffStatus.FrequencyNotConfigured,
                Msg($"目标席位没有可用的模拟频率：{validationError}", "The target station has no usable simulated frequency."));

        if (!targetFrequency.Enabled)
            return HandoffResult(
                ControllerHandoffStatus.FrequencyNotConfigured,
                Msg("目标席位频率已停用。", "The target station frequency is disabled."));

        var targetRadioUnit = targetFrequency.RadioUnit;
        if (targetRadioUnit is null)
            return HandoffResult(
                ControllerHandoffStatus.FrequencyNotConfigured,
                Msg("目标席位未指定 COM 设备。", "No COM unit is assigned to the target station."));

        PendingHandoffStation = targetStation;
        PendingHandoffFrequency = targetFrequency;
        PendingHandoffStartedAt = nowUtc ?? DateTimeOffset.UtcNow;
        PendingHandoffId = Guid.NewGuid().ToString("N");
        _handoffTransferAuthorized = _frequencyTransferMode == FrequencyTransferMode.Automatic;

        HandoffHistory.Add(new ControllerHandoffRecord(
            ActiveStation,
            targetStation,
            ControllerHandoffStatus.PendingRadioVerification,
            PendingHandoffStartedAt.Value,
            targetFrequency.FrequencyMHz,
            targetRadioUnit));

        return HandoffResult(
            ControllerHandoffStatus.PendingRadioVerification,
            Msg($"已建立至 {targetStation} 的待交接请求，目标频率 {targetFrequency.FrequencyMHz:0.000} MHz；等待活动 COM 频率核验。", $"Pending handoff to {targetStation} created, target frequency {targetFrequency.FrequencyMHz:0.000} MHz; awaiting active COM frequency verification."));
    }

    /// <summary>
    /// Completes a handoff only from a fresh radio observation whose active frequency and
    /// COM device exactly match the pending catalogue assignment.
    /// </summary>
    public ControllerHandoffResult TryConfirmControllerHandoff(
        AtcStation targetStation,
        RadioState radioState) => _hostHandoff is null
        ? ConfirmHandoff(targetStation, radioState)
        : HandoffResult(ControllerHandoffStatus.RadioNotVerified, "必须使用 V2 调频回执与结算链核验移交。");

    internal ControllerHandoffResult ConfirmHostHandoff(RadioHandoffSessionV2 owner,
        AtcStation target, RadioState radioState, DateTimeOffset now) =>
        ReferenceEquals(owner, _hostHandoff)
            ? ConfirmHandoff(target, radioState, now)
            : HandoffResult(ControllerHandoffStatus.RadioNotVerified, "V2 会话所有者不匹配。");

    private ControllerHandoffResult ConfirmHandoff(AtcStation targetStation,
        RadioState radioState, DateTimeOffset? nowUtc = null)
    {
        ArgumentNullException.ThrowIfNull(radioState);

        if (PendingHandoffStation is null)
            return HandoffResult(
                ControllerHandoffStatus.NoPendingHandoff,
                Msg("当前没有等待确认的管制席位交接。", "No controller handoff is awaiting confirmation."));

        // A pending Center -> Center can only have been created by BeginCenterCrossing.
        if (targetStation != PendingHandoffStation ||
            (targetStation != ExpectedNextStation && !(targetStation == AtcStation.Center && InCenterPhase)))
            return HandoffResult(
                ControllerHandoffStatus.StaleTarget,
                Msg("交接目标已过期或与待交接席位不一致。", "The handoff target is stale or does not match the pending station."));

        if (_activeReadbackPlayback is not null)
            return HandoffResult(
                ControllerHandoffStatus.ReadbackPending,
                Msg("复诵播报尚未结束，暂不能完成席位交接。", "The readback playback is still active; handoff cannot complete yet."));

        if (PendingReadbackInstruction is not null)
            return HandoffResult(
                ControllerHandoffStatus.ReadbackPending,
                Msg("仍有管制指令等待正确复诵，不能完成席位交接。", "A controller instruction still awaits a correct readback; handoff cannot complete."));

        if (!_handoffTransferAuthorized)
            return HandoffResult(
                ControllerHandoffStatus.AwaitingManualTransferAuthorization,
                Msg("当前为手动转频模式，尚未通过点击、快捷键或驾驶舱手调授权转频。", "Manual transfer is selected and has not been authorized by click, shortcut or cockpit tuning."));

        var pendingFrequency = PendingHandoffFrequency;
        var pendingRadioUnit = pendingFrequency?.RadioUnit;
        if (pendingFrequency is null || pendingRadioUnit is null)
            return HandoffResult(
                ControllerHandoffStatus.FrequencyNotConfigured,
                Msg("待交接席位没有有效的目标频率或 COM 设备。", "The pending station has no valid target frequency or COM unit."));

        if (!radioState.IsAvailable)
            return HandoffResult(
                ControllerHandoffStatus.RadioUnavailable,
                Msg("无法读取 COM 电台当前状态，不能确认席位交接。", "The COM radio state cannot be read; handoff cannot be confirmed."));

        if (radioState.RadioUnit != pendingRadioUnit.Value)
            return HandoffResult(
                ControllerHandoffStatus.RadioUnitMismatch,
                Msg($"观测到的设备为 {radioState.RadioUnit}，目标设备为 {pendingRadioUnit.Value}。", $"Observed unit is {radioState.RadioUnit}; target unit is {pendingRadioUnit.Value}."));

        var now = nowUtc ?? DateTimeOffset.UtcNow;
        if (PendingHandoffStartedAt is null
            || radioState.ObservedAt == default
            || radioState.ObservedAt < PendingHandoffStartedAt.Value
            || radioState.ObservedAt > now.AddSeconds(1)
            || now - radioState.ObservedAt > TimeSpan.FromSeconds(10))
            return HandoffResult(
                ControllerHandoffStatus.StaleRadioState,
                Msg("无线电状态观测已过期或早于本次交接请求，必须重新读取 COM 状态。", "The radio state observation is stale or predates this handoff; read the COM state again."));

        if (radioState.ActiveFrequencyMHz is null)
            return HandoffResult(
                ControllerHandoffStatus.RadioNotVerified,
                Msg("COM 活动频率不可用，不能完成席位交接。", "The active COM frequency is unavailable; handoff cannot complete."));

        if (radioState.ActiveFrequencyMHz.Value != pendingFrequency.FrequencyMHz)
            return HandoffResult(
                ControllerHandoffStatus.FrequencyMismatch,
                Msg($"COM 活动频率为 {radioState.ActiveFrequencyMHz.Value:0.000} MHz，与目标 {pendingFrequency.FrequencyMHz:0.000} MHz 不一致。", $"Active COM frequency is {radioState.ActiveFrequencyMHz.Value:0.000} MHz, which does not match the target {pendingFrequency.FrequencyMHz:0.000} MHz."));

        var previousStation = ActiveStation;
        var completedFrequency = pendingFrequency;
        var completedHandoffId = PendingHandoffId;
        ActiveStation = targetStation;
        PendingHandoffStation = null;
        PendingHandoffFrequency = null;
        PendingHandoffStartedAt = null;
        PendingHandoffId = null;
        _handoffTransferAuthorized = false;

        HandoffHistory.Add(new ControllerHandoffRecord(
            previousStation,
            targetStation,
            ControllerHandoffStatus.Completed,
            radioState.ObservedAt,
            completedFrequency.FrequencyMHz,
            completedFrequency.RadioUnit));
        RecordEvent(
            AtcSessionEventType.ControllerHandoffCompleted,
            correlationId: completedHandoffId,
            fromStation: previousStation,
            toStation: targetStation,
            handoffStatus: ControllerHandoffStatus.Completed,
            frequencyMHz: completedFrequency.FrequencyMHz,
            radioUnit: completedFrequency.RadioUnit,
            text: Msg($"已核验{completedFrequency.RadioUnit}活动频率{completedFrequency.FrequencyMHz:0.000} MHz。", $"Verified {completedFrequency.RadioUnit} active frequency {completedFrequency.FrequencyMHz:0.000} MHz."));

        RefreshExpectedNextStation();

        return new ControllerHandoffResult
        {
            Status = ControllerHandoffStatus.Completed,
            ActiveStation = ActiveStation,
            ExpectedNextStation = ExpectedNextStation,
            PendingStation = PendingHandoffStation,
            TargetFrequencyMHz = completedFrequency.FrequencyMHz,
            RadioUnit = completedFrequency.RadioUnit,
            Message = Msg($"已核验 {completedFrequency.RadioUnit} 活动频率 {completedFrequency.FrequencyMHz:0.000} MHz，当前管制席位为 {ActiveStation}。", $"Verified {completedFrequency.RadioUnit} active frequency {completedFrequency.FrequencyMHz:0.000} MHz; active controller station is {ActiveStation}.")
        };
    }

    public ControllerHandoffResult CancelControllerHandoff(string? reason = null)
    {
        if (PendingHandoffStation is null)
            return HandoffResult(
                ControllerHandoffStatus.NoPendingHandoff,
                Msg("当前没有等待取消的管制席位交接。", "No controller handoff is awaiting cancellation."));

        reason ??= Msg("操作员取消交接。", "Handoff cancelled by the operator.");
        var targetStation = PendingHandoffStation.Value;
        var frequency = PendingHandoffFrequency;
        var handoffId = PendingHandoffId;
        HandoffHistory.Add(new ControllerHandoffRecord(
            ActiveStation,
            targetStation,
            ControllerHandoffStatus.CancelledByOperator,
            DateTimeOffset.UtcNow,
            frequency?.FrequencyMHz,
            frequency?.RadioUnit));
        RecordEvent(
            AtcSessionEventType.ControllerHandoffCancelled,
            correlationId: handoffId,
            fromStation: ActiveStation,
            toStation: targetStation,
            handoffStatus: ControllerHandoffStatus.CancelledByOperator,
            frequencyMHz: frequency?.FrequencyMHz,
            radioUnit: frequency?.RadioUnit,
            text: reason);

        PendingHandoffStation = null;
        PendingHandoffFrequency = null;
        PendingHandoffStartedAt = null;
        PendingHandoffId = null;
        _handoffTransferAuthorized = false;

        return new ControllerHandoffResult
        {
            Status = ControllerHandoffStatus.CancelledByOperator,
            ActiveStation = ActiveStation,
            ExpectedNextStation = ExpectedNextStation,
            Message = reason
        };
    }

    public ReadbackDispatchResult ConfigureReadbackMode(ReadbackMode mode)
    {
        _readbackDispatchCoordinator.SetMode(mode);
        RecordEvent(
            AtcSessionEventType.ReadbackModeChanged,
            readbackMode: mode,
            text: Msg($"复诵模式已设置为{mode}。", $"Readback mode set to {mode}."));
        LastReadbackDispatch = _readbackDispatchCoordinator.TryDispatch(ReadbackTrigger.Automatic);
        RecordReadbackDispatchResult(LastReadbackDispatch);
        return LastReadbackDispatch;
    }

    /// <summary>
    /// Selects automatic or manual frequency transfer independently of the readback
    /// trigger. The mode cannot be changed while a handoff is pending, so a manual
    /// request cannot be silently converted into an automatic one mid-flight.
    /// </summary>
    public void ConfigureFrequencyTransferMode(FrequencyTransferMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));

        if (PendingHandoffStation is not null)
            throw new InvalidOperationException(Msg(
                "有待确认的席位交接时不能更改转频模式；请先完成或取消交接。",
                "The frequency-transfer mode cannot change while a handoff is pending; complete or cancel it first."));

        if (_frequencyTransferMode == mode)
            return;

        _frequencyTransferMode = mode;
        _handoffTransferAuthorized = false;
    }

    /// <summary>
    /// Authorizes a pending manual frequency transfer after the configured trigger.
    /// It does not tune a radio or change the active station; the existing
    /// confirmation path still requires a fresh matching COM observation.
    /// </summary>
    public HandoffTransferAuthorizationResult AuthorizeManualHandoffTransfer(HandoffTransferTrigger trigger)
    {
        if (!Enum.IsDefined(trigger))
            throw new ArgumentOutOfRangeException(nameof(trigger));

        HandoffTransferAuthorizationResult Result(
            HandoffTransferAuthorizationStatus status, string message) => new()
            {
                Mode = _frequencyTransferMode,
                Trigger = trigger,
                Status = status,
                Message = message
            };

        if (_activeReadbackPlayback is not null)
            return Result(
                HandoffTransferAuthorizationStatus.ReadbackPending,
                Msg("复诵播报尚未结束，暂不能授权转频。", "The readback playback is still active; transfer cannot be authorized yet."));

        if (PendingReadbackInstruction is not null)
            return Result(
                HandoffTransferAuthorizationStatus.ReadbackPending,
                Msg("仍有管制指令等待正确复诵，不能授权转频。", "A controller instruction still awaits a correct readback; transfer cannot be authorized."));

        if (PendingHandoffStation is null)
            return Result(
                HandoffTransferAuthorizationStatus.NoPendingHandoff,
                Msg("当前没有等待转频确认的交接。", "No handoff is awaiting frequency-transfer confirmation."));

        var manualTrigger = trigger is HandoffTransferTrigger.ManualClick
            or HandoffTransferTrigger.ManualShortcut or HandoffTransferTrigger.CockpitManualTune;

        if (_frequencyTransferMode == FrequencyTransferMode.Automatic)
        {
            if (trigger != HandoffTransferTrigger.Automatic)
                return Result(
                    HandoffTransferAuthorizationStatus.WrongTrigger,
                    Msg("当前是自动转频模式，不需要也不接受手动转频触发。", "Automatic transfer is selected; manual transfer triggers are not accepted."));
            if (_handoffTransferAuthorized)
                return Result(
                    HandoffTransferAuthorizationStatus.AlreadyAuthorized,
                    Msg("当前自动转频已获授权。", "Automatic frequency transfer is already authorized."));
            _handoffTransferAuthorized = true;
            return Result(
                HandoffTransferAuthorizationStatus.Authorized,
                Msg("当前自动转频已获授权。", "Automatic frequency transfer is authorized."));
        }

        if (!manualTrigger)
            return Result(
                HandoffTransferAuthorizationStatus.WrongTrigger,
                Msg("当前是手动转频模式，自动触发不能授权转频。", "Manual transfer is selected; automatic triggers cannot authorize it."));

        if (_handoffTransferAuthorized)
            return Result(
                HandoffTransferAuthorizationStatus.AlreadyAuthorized,
                Msg("等待中的转频已获得手动授权，防止重复写入。", "The pending transfer is already manually authorized; duplicate authorization is blocked."));

        _handoffTransferAuthorized = true;
        return Result(
            HandoffTransferAuthorizationStatus.Authorized,
            Msg("手动转频已授权；仍需等待匹配的 COM 活动频率核验后才能换席。", "Manual frequency transfer is authorized; a matching COM active-frequency observation is still required before changing station."));
    }

    public ReadbackDispatchResult TryDispatchPendingReadback(ReadbackTrigger trigger)
    {
        LastReadbackDispatch = _readbackDispatchCoordinator.TryDispatch(trigger);
        RecordReadbackDispatchResult(LastReadbackDispatch);
        return LastReadbackDispatch;
    }

    /// <summary>Explicit Host speech runtime only: produce readback of the
    /// exact already-authorized pending instruction. The legacy text path
    /// continues to require manual text and cannot create a new clearance.</summary>
    public ReadbackDispatchResult DispatchAuthorizedReadback(string instructionId, ReadbackTrigger trigger)
    {
        if (PendingReadbackInstruction is not { ClearanceApprovalId: not null } instruction
            || instruction.Id != instructionId || HasHostHandoffDialogue || ActiveReadbackPlaybackId is not null)
            return new() { Status = ReadbackDispatchStatus.NoPendingInstruction, Message = "没有匹配的当前授权复诵。" };
        LastReadbackDispatch = _readbackDispatchCoordinator.TryDispatch(trigger, authorizedSpeech: true);
        RecordReadbackDispatchResult(LastReadbackDispatch);
        return LastReadbackDispatch;
    }

    public void SetPendingReadbackInstruction(ReadbackInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        if (PendingHandoffStation is not null)
            throw new InvalidOperationException(Msg("不能在席位交接等待无线电确认期间新增待复诵指令。", "A pending readback instruction cannot be added while a handoff awaits radio confirmation."));

        if (instruction.ClearanceApprovalId is not null || instruction.ClearanceScenario is not null
            || instruction.TaxiRoute is not null || instruction.HoldShortPoint is not null
            || PendingReadbackInstruction?.ClearanceApprovalId is not null)
            throw new InvalidOperationException("不能手工创建或覆盖已授权许可的待复诵。");

        AssignPendingReadbackInstruction(instruction);
    }

    private void AssignPendingReadbackInstruction(ReadbackInstruction instruction)
    {
        ValidateReadbackInstruction(instruction);

        if (_activeReadbackPlayback is not null)
            CancelActivePlaybackForReplacement();

        PendingReadbackInstruction = instruction;
        LastReadbackCorrection = null;
        RecordEvent(
            AtcSessionEventType.ReadbackInstructionAssigned,
            correlationId: instruction.Id,
            callsign: instruction.Callsign,
            instructionId: instruction.Id,
            text: Msg("已建立待复诵指令。", "Pending readback instruction created."));
        LastReadbackDispatch = _readbackDispatchCoordinator.SetPendingInstruction(instruction);
        RecordReadbackDispatchResult(LastReadbackDispatch);
    }

    // Validate before replacing an instruction or revoking a protected V2
    // handoff. A foreign or unknown identity must not change session state.
    internal void ValidateReadbackInstruction(ReadbackInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        if (string.IsNullOrWhiteSpace(instruction.Id))
            throw new ArgumentException("A stable instruction ID is required.", nameof(instruction));

        if (string.IsNullOrWhiteSpace(instruction.Callsign)
            || string.Equals(instruction.Callsign.Trim(), "未知呼号", StringComparison.Ordinal))
            throw new ArgumentException("A valid callsign is required for readback verification.", nameof(instruction));

        var sessionCallsign = NormalizeCallsign(Aircraft.Callsign);
        if (sessionCallsign.Length == 0 || sessionCallsign == "未知呼号")
            throw new InvalidOperationException(Msg("当前会话尚无有效航空器呼号，不能分配待复诵指令。", "A pending readback instruction requires the session's known aircraft identity."));
        if (!string.Equals(sessionCallsign, NormalizeCallsign(instruction.Callsign), StringComparison.Ordinal))
            throw new ArgumentException(Msg("复诵指令呼号与当前会话航空器不一致。", "The readback instruction callsign does not match the session aircraft."), nameof(instruction));

        if (instruction.ClearanceApprovalId is not null
            && !ClearanceReadbackFields.IsValid(instruction))
            throw new ArgumentException("授权复诵字段无效。", nameof(instruction));

        if (instruction.ClearanceScenario is null && instruction.Runway is null
            && instruction.AltitudeFeet is null
            && instruction.HeadingDegrees is null
            && instruction.SpeedKnots is null)
            throw new ArgumentException("At least one protected instruction field is required.", nameof(instruction));

        if (instruction.Runway is not null && !IsValidRunway(instruction.Runway))
            throw new ArgumentException("Runway must be a valid runway number from 01 to 36 with an optional L/R/C suffix.", nameof(instruction));

        if (instruction.AltitudeFeet is < 0 or > 100000)
            throw new ArgumentOutOfRangeException(nameof(instruction), "Altitude must be between 0 and 100000 feet.");

        if (instruction.HeadingDegrees is < 0 or > 359)
            throw new ArgumentOutOfRangeException(nameof(instruction), "Heading must be between 0 and 359 degrees.");

        if (instruction.SpeedKnots is <= 0 or > 999)
            throw new ArgumentOutOfRangeException(nameof(instruction), "Speed must be between 1 and 999 knots.");
    }

    /// <summary>
    /// Starts a physical readback playback attempt for the current dispatched readback text.
    /// The caller must complete, fail or cancel this exact attempt using the returned playback ID.
    /// Dispatch readiness and readback verification remain independent of physical playback.
    /// </summary>
    public ReadbackPlaybackResult StartReadbackPlayback()
    {
        if (_activeReadbackPlayback is { } active)
            return PlaybackRejected(
                ReadbackPlaybackOperationStatus.PlaybackAlreadyActive,
                active.Language,
                PlaybackMessage(active.Language,
                    "已有复诵播报正在进行。",
                    "A readback playback is already active."),
                active.PlaybackId,
                active.InstructionId,
                active.Text);

        if (PendingReadbackInstruction is not { } instruction
            || LastReadbackDispatch is not { IsReadyToSpeak: true } dispatch
            || !string.Equals(dispatch.InstructionId, instruction.Id, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(dispatch.Text))
            return PlaybackRejected(
                ReadbackPlaybackOperationStatus.NoDispatchedText,
                PhraseologyLanguage,
                PlaybackMessage(PhraseologyLanguage,
                    "没有已生成且待播报的复诵文本。",
                    "No generated readback text is ready for playback."));

        var playbackId = Guid.NewGuid().ToString("N");
        RecordEvent(
            AtcSessionEventType.ReadbackPlaybackStarted,
            correlationId: playbackId,
            callsign: instruction.Callsign,
            text: dispatch.Text,
            instructionId: instruction.Id,
            readbackMode: dispatch.Mode,
            readbackTrigger: dispatch.Trigger,
            readbackPlaybackStatus: ReadbackPlaybackStatus.Playing);

        _activeReadbackPlayback = new ActiveReadbackPlayback(
            playbackId,
            instruction.Id,
            instruction.Callsign,
            dispatch.Text,
            dispatch.Language);
        LastReadbackPlaybackStatus = ReadbackPlaybackStatus.Playing;
        return PlaybackAccepted(
            ReadbackPlaybackOperationStatus.Started,
            PlaybackMessage(dispatch.Language,
                "复诵播报已开始。",
                "Readback playback started."),
            _activeReadbackPlayback);
    }

    public ReadbackPlaybackResult CompleteReadbackPlayback(string playbackId)
    {
        var active = RequireActivePlayback(playbackId, out var rejection);
        if (active is null)
            return rejection!;

        RecordEvent(
            AtcSessionEventType.ReadbackPlaybackCompleted,
            correlationId: active.PlaybackId,
            callsign: active.Callsign,
            text: active.Text,
            instructionId: active.InstructionId,
            readbackPlaybackStatus: ReadbackPlaybackStatus.Completed);

        _activeReadbackPlayback = null;
        LastReadbackPlaybackStatus = ReadbackPlaybackStatus.Completed;
        return PlaybackAccepted(
            ReadbackPlaybackOperationStatus.Completed,
            PlaybackMessage(active.Language,
                "复诵播报已完成。",
                "Readback playback completed."),
            active);
    }

    public ReadbackPlaybackResult FailReadbackPlayback(string playbackId, string? reason = null)
    {
        var active = RequireActivePlayback(playbackId, out var rejection);
        if (active is null)
            return rejection!;

        var failure = NormalizePlaybackReason(
            reason,
            PlaybackMessage(active.Language, "播报失败。", "Playback failed."));
        RecordEvent(
            AtcSessionEventType.ReadbackPlaybackFailed,
            correlationId: active.PlaybackId,
            callsign: active.Callsign,
            text: failure,
            instructionId: active.InstructionId,
            readbackPlaybackStatus: ReadbackPlaybackStatus.Failed);

        _activeReadbackPlayback = null;
        LastReadbackPlaybackStatus = ReadbackPlaybackStatus.Failed;
        return PlaybackAccepted(
            ReadbackPlaybackOperationStatus.Failed,
            failure,
            active);
    }

    public ReadbackPlaybackResult CancelReadbackPlayback(string playbackId, string? reason = null)
    {
        var active = RequireActivePlayback(playbackId, out var rejection);
        if (active is null)
            return rejection!;

        var cancellation = NormalizePlaybackReason(
            reason,
            PlaybackMessage(active.Language, "播报已取消。", "Playback cancelled."));
        RecordEvent(
            AtcSessionEventType.ReadbackPlaybackCancelled,
            correlationId: active.PlaybackId,
            callsign: active.Callsign,
            text: cancellation,
            instructionId: active.InstructionId,
            readbackPlaybackStatus: ReadbackPlaybackStatus.Cancelled);

        _activeReadbackPlayback = null;
        LastReadbackPlaybackStatus = ReadbackPlaybackStatus.Cancelled;
        return PlaybackAccepted(
            ReadbackPlaybackOperationStatus.Cancelled,
            cancellation,
            active);
    }

    public ReadbackVerificationResult VerifyReadback(string pilotMessage)
    {
        var instruction = PendingReadbackInstruction;
        var result = _readbackVerifier.Verify(instruction, pilotMessage);
        LastReadbackCorrection = _readbackCorrectionBuilder.Build(instruction, result, PhraseologyLanguage);
        RecordEvent(
            AtcSessionEventType.ReadbackVerified,
            correlationId: instruction?.Id,
            callsign: instruction?.Callsign,
            text: pilotMessage,
            instructionId: instruction?.Id,
            readbackStatus: result.Status,
            readbackCorrectionStatus: LastReadbackCorrection.Status);

        if (LastReadbackCorrection.RequiresCorrection)
        {
            RecordEvent(
                AtcSessionEventType.ReadbackCorrectionGenerated,
                correlationId: instruction?.Id,
                callsign: instruction?.Callsign,
                text: LastReadbackCorrection.Text,
                instructionId: instruction?.Id,
                readbackStatus: result.Status,
                readbackCorrectionStatus: LastReadbackCorrection.Status);
        }

        if (result.Status == ReadbackStatus.Correct && PendingReadbackInstruction is not null)
        {
            var completed = PendingReadbackInstruction;
            PendingReadbackInstruction = null;
            _readbackDispatchCoordinator.ClearPendingInstruction(completed.Id);
            LastReadbackDispatch = _readbackDispatchCoordinator.TryDispatch(ReadbackTrigger.Automatic);
            if (completed.ClearanceApprovalId is { Length: > 0 } approvalId
                && completed.ClearanceScenario is { } scenario)
            {
                LastCompletedClearanceReadbackScenario = scenario;
                LastCompletedClearanceReadbackApprovalId = approvalId;
                LastCompletedClearanceReadbackAtUtc = _clearanceUtcNow();
            }
        }

        ReadbackHistory.Add(result);
        return result;
    }

    /// <summary>
    /// 四档复诵详细评估（移植自 StormATC ReadbackEvaluator，MIT）：返回逐项正确/错误/缺失与
    /// 确认要求，不改变既有 VerifyReadback 的状态机行为，供 Host 与演练台按严格度展示。
    /// </summary>
    public ReadbackEvaluation EvaluateReadback(string pilotMessage, ReadbackStrictness strictness = ReadbackStrictness.Standard)
    {
        var instruction = PendingReadbackInstruction;
        return instruction is null
            ? new ReadbackEvaluation { Status = ReadbackStatus.NoPendingInstruction }
            : _readbackEvaluator.Evaluate(instruction, pilotMessage ?? string.Empty, strictness);
    }

    /// <summary>
    /// Reviews an operational-clearance candidate against trusted host evidence and
    /// records the request and outcome in this session's append-only audit journal.
    /// The supplied airport ID must come from the host/simulator adapter, never from NLU.
    /// A successful result is only eligible for controller review; this method never
    /// issues a clearance or commands simulator/radio equipment.
    /// </summary>
    public async Task<ClearanceValidationResult> ReviewOperationalClearanceAsync(
        OperationalClearanceProposal proposal,
        string airportId,
        DateTimeOffset? nowUtc = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        var correlationId = Guid.NewGuid().ToString("N");
        var auditProposal = CreateAuditSafeProposal(proposal);
        RecordEvent(
            AtcSessionEventType.OperationalClearanceReviewRequested,
            correlationId: correlationId,
            callsign: auditProposal.Callsign,
            text: Msg("已收到运行许可审核申请；尚未发出许可。", "Operational clearance review requested; no clearance has been issued."),
            clearanceProposal: auditProposal);

        var context = new OperationalClearanceContext(
            SessionId,
            Aircraft.Callsign,
            airportId ?? string.Empty,
            ActiveStation,
            CurrentFlightPhase);

        ClearanceValidationResult result;
        try
        {
            result = await _operationalClearanceGate.ValidateAsync(
                proposal,
                context,
                nowUtc ?? _clearanceUtcNow(),
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            RecordEvent(
                AtcSessionEventType.OperationalClearanceReviewCancelled,
                correlationId: correlationId,
                callsign: auditProposal.Callsign,
                text: Msg("运行许可审核已取消；未发出许可。", "Operational clearance review cancelled; no clearance was issued."),
                clearanceProposal: auditProposal);
            throw;
        }
        catch (Exception)
        {
            result = new ClearanceValidationResult(
                ClearanceValidationStatus.Rejected,
                Array.AsReadOnly(new[] { ClearanceValidationFailure.EvidenceProviderFailure }),
                null);
        }

        // The host/provider may be asynchronous. Never accept a positive result if
        // the live session identity, controller position or flight phase changed meanwhile.
        if (ActiveStation != context.ActiveStation
            || CurrentFlightPhase != context.CurrentFlightPhase
            || !string.Equals(Aircraft.Callsign, context.Callsign, StringComparison.OrdinalIgnoreCase))
        {
            result = result with
            {
                Status = ClearanceValidationStatus.Rejected,
                Failures = Array.AsReadOnly(
                    result.Failures
                        .Append(ClearanceValidationFailure.ContextMismatch)
                        .Distinct()
                        .ToArray())
            };
        }

        var resultText = result.CanPresentForControllerReview
            ? Msg("安全审核通过，可提交管制员复核；尚未发出许可。",
                "Safety review passed and may be presented for controller review; no clearance has been issued.")
            : Msg($"安全审核未通过：{string.Join("、", result.Failures)}；未发出许可。",
                $"Safety review failed: {string.Join(", ", result.Failures)}; no clearance was issued.");

        RecordEvent(
            AtcSessionEventType.OperationalClearanceReviewCompleted,
            correlationId: correlationId,
            callsign: auditProposal.Callsign,
            text: resultText,
            clearanceProposal: auditProposal,
            clearanceValidation: result);

        return result;
    }

    /// <summary>
    /// Trusted Host entry, serialized with other session actions by the Host.
    /// Review is not approval: only a separately consumed, exact controller
    /// decision can authorize formatting. No simulator command is executed here.
    /// Currently the operational gate supports pushback, taxi, takeoff and landing.
    /// Other scenarios stay in the conservative public template path.
    /// </summary>
    public async Task<AtcPhraseologyResult> GenerateApprovedPhraseologyAsync(
        AtcPhraseologyTemplateRequest request,
        OperationalClearanceProposal proposal,
        string airportId,
        CancellationToken cancellationToken = default,
        Func<bool>? isCurrentSession = null,
        bool bindPendingReadback = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(proposal);
        var formatter = new AtcPhraseologyTemplateService();
        AtcPhraseologyResult Denied() => formatter.Generate(request);
        cancellationToken.ThrowIfCancellationRequested();
        var scenario = proposal.Intent switch
        {
            AtcIntent.RequestDepartureClearance => AtcPhraseologyScenario.ClearanceInstruction,
            AtcIntent.RequestPushback => AtcPhraseologyScenario.PushbackInstruction,
            AtcIntent.RequestTaxi => AtcPhraseologyScenario.TaxiInstruction,
            AtcIntent.RequestTakeoff => AtcPhraseologyScenario.TakeoffInstruction,
            AtcIntent.RequestLanding => AtcPhraseologyScenario.LandingInstruction,
            AtcIntent.ControllerDescent => AtcPhraseologyScenario.CenterInstruction,
            _ => AtcPhraseologyScenario.Unknown
        };
        var identityRevision = _phraseologyIdentityRevision;
        var runtimeRevision = _clearanceRuntimeRevision;
        var language = PhraseologyLanguage;
        var plan = _activeFlightPlan;
        var state = new OperationalClearanceContext(SessionId, Aircraft.Callsign,
            airportId, ActiveStation, CurrentFlightPhase);
        var sequence = _nextEventSequence;
        bool Current() => (isCurrentSession?.Invoke() ?? true)
            && identityRevision == _phraseologyIdentityRevision
            && runtimeRevision == _clearanceRuntimeRevision
            && language == PhraseologyLanguage
            && ReferenceEquals(plan, _activeFlightPlan)
            && string.Equals(Aircraft.Callsign, state.Callsign, StringComparison.OrdinalIgnoreCase)
            && ActiveStation == state.ActiveStation && CurrentFlightPhase == state.CurrentFlightPhase
            && !HasHostHandoffDialogue && PendingHandoffId is null && PendingReadbackInstruction is null
            && ActiveReadbackPlaybackId is null;

        if (_phraseologyClearanceAuthority is null || scenario == AtcPhraseologyScenario.Unknown
            || !Current() || request.Scenario != scenario
            || request.ClearanceContext is not { } fields || fields.Scenario != scenario
            || fields.ValidationFailures is { Count: > 0 }
            || request.Request is not { } pilot || pilot.Intent != proposal.Intent
            || pilot.Station != state.ActiveStation || pilot.UntrustedFields is not { Count: 0 }
            || !string.Equals(pilot.Callsign, state.Callsign, StringComparison.OrdinalIgnoreCase)
            || proposal.SessionId != SessionId || proposal.RequestedByStation != state.ActiveStation
            || !string.Equals(proposal.Callsign, state.Callsign, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(proposal.AirportId, airportId, StringComparison.OrdinalIgnoreCase))
            return Denied();

        lock (_consumedPhraseologyProposals)
            if (_consumedPhraseologyProposals.Contains(proposal.ProposalId)) return Denied();

        if (scenario == AtcPhraseologyScenario.ClearanceInstruction)
        {
            if (plan is null || proposal.DepartureClearance is not { IsValid: true } departure
                || departure.PlanVersion != plan.PreviewVersion
                || !string.Equals(departure.Destination, plan.Plan.DestinationIcao, StringComparison.Ordinal)
                || !departure.Matches(fields)
                || request.RouteResolution is null || !plan.RouteSyntaxValid
                || !string.Equals(departure.Route, string.Join(" ", plan.Plan.RouteTokens), StringComparison.Ordinal))
                return Denied();
        }
        else if (scenario == AtcPhraseologyScenario.CenterInstruction)
        {
            if (!bindPendingReadback || language != AtcPhraseologyLanguage.Chinese
                || plan is null || !plan.RouteSyntaxValid
                || proposal.DescentClearance is not { IsValid: true } descent
                || descent.PlanVersion != plan.PreviewVersion || !descent.Matches(fields)
                || !descent.MatchesRoute(request.RouteResolution, request.CurrentSegmentIndex)
                || state.ActiveStation != AtcStation.Center || state.CurrentFlightPhase != FlightPhase.Cruise)
                return Denied();
        }
        else if (scenario is AtcPhraseologyScenario.TakeoffInstruction or AtcPhraseologyScenario.LandingInstruction)
        {
            if (!string.Equals(fields.Runway?.Trim(), proposal.Runway?.Trim(), StringComparison.OrdinalIgnoreCase))
                return Denied();
        }
        else if (string.IsNullOrWhiteSpace(fields.GroundRouteId)
            || !string.Equals(fields.GroundRouteId, proposal.GroundRouteId, StringComparison.Ordinal))
            return Denied();

        if (request.RouteResolution is null && request.CurrentSegmentIndex is not null)
            return Denied();
        if (request.RouteResolution is { } resolved)
        {
            if (!RealAtcRouteResolver.IsVerifiedForBroadcast(resolved)
                || request.CurrentSegmentIndex is not int index || index < 0 || index >= resolved.Segments.Count)
                return Denied();
            var endpoint = scenario is AtcPhraseologyScenario.LandingInstruction or AtcPhraseologyScenario.CenterInstruction
                ? resolved.DestinationAirportId : resolved.OriginAirportId;
            var kind = resolved.Segments[index].UnitKind;
            if (!string.Equals(endpoint, airportId, StringComparison.OrdinalIgnoreCase)
                || (state.ActiveStation == AtcStation.ClearanceDelivery && kind != AtcAirspaceUnitKind.ClearanceDelivery)
                || (state.ActiveStation == AtcStation.Tower && kind != AtcAirspaceUnitKind.Tower)
                || (state.ActiveStation == AtcStation.Ground && kind != AtcAirspaceUnitKind.Ground)
                || state.ActiveStation == AtcStation.Apron)
                return Denied();
            // A repeated station type at the opposite airport is not the same seat.
            // Derive departure/arrival occurrence from the verified chain, not fixed indices.
            var matching = Enumerable.Range(0, resolved.Segments.Count)
                .Where(i => resolved.Segments[i].UnitKind == kind);
            var expected = scenario == AtcPhraseologyScenario.LandingInstruction
                ? matching.Last() : matching.First();
            if (scenario != AtcPhraseologyScenario.CenterInstruction && index != expected) return Denied();
        }

        // Copy only fields relevant to this scenario; a pushback approval never
        // carries taxi/hold-short/runway authorization into the result.
        var bound = new AtcPhraseologyClearanceContext
        {
            Status = ClearanceValidationStatus.ValidatedForControllerReview,
            Scenario = scenario,
            ValidationFailures = Array.Empty<ClearanceValidationFailure>(),
            Destination = scenario == AtcPhraseologyScenario.ClearanceInstruction ? fields.Destination : null,
            RouteOrDepartureProcedure = scenario == AtcPhraseologyScenario.ClearanceInstruction ? fields.RouteOrDepartureProcedure : null,
            InitialAltitudeFeet = scenario == AtcPhraseologyScenario.ClearanceInstruction ? fields.InitialAltitudeFeet : null,
            Squawk = scenario == AtcPhraseologyScenario.ClearanceInstruction ? fields.Squawk : null,
            AssignedAltitudeFeet = scenario == AtcPhraseologyScenario.CenterInstruction ? fields.AssignedAltitudeFeet : null,
            AltitudeInstruction = scenario == AtcPhraseologyScenario.CenterInstruction
                ? fields.AltitudeInstruction : AtcPhraseologyAltitudeInstruction.None,
            GroundRouteId = scenario == AtcPhraseologyScenario.CenterInstruction ? null : fields.GroundRouteId,
            Stand = scenario == AtcPhraseologyScenario.PushbackInstruction ? fields.Stand : null,
            TaxiRoute = scenario == AtcPhraseologyScenario.TaxiInstruction ? fields.TaxiRoute : null,
            HoldShortPoint = scenario == AtcPhraseologyScenario.TaxiInstruction ? fields.HoldShortPoint : null,
            Runway = scenario is AtcPhraseologyScenario.PushbackInstruction or AtcPhraseologyScenario.CenterInstruction ? null : fields.Runway,
            WindDirectionDegrees = scenario is AtcPhraseologyScenario.TakeoffInstruction or AtcPhraseologyScenario.LandingInstruction
                ? fields.WindDirectionDegrees : null,
            WindSpeedKnots = scenario is AtcPhraseologyScenario.TakeoffInstruction or AtcPhraseologyScenario.LandingInstruction
                ? fields.WindSpeedKnots : null
        };
        var candidate = request with
        {
            Request = pilot with { UntrustedFields = Array.Empty<AtcParsedField>() },
            ClearanceContext = bound,
            HandoffCondition = null,
            ReadbackCase = null
        };
        // Check formatting before consuming approval. This internal result is
        // never returned to the Host or to a speech/device path.
        if (formatter.FormatPreview(candidate).Status != AtcPhraseologyStatus.Ready)
            return Denied();

        var review = await ReviewOperationalClearanceAsync(proposal, airportId,
            cancellationToken: cancellationToken);
        var reviewedAt = _clearanceUtcNow();
        if (!Current() || _nextEventSequence != sequence + 2
            || !review.CanPresentForControllerReview || review.Failures.Count != 0
            || review.EvidenceSnapshot is not { } evidence
            || review.EvidenceSnapshotId != evidence.SnapshotId
            || !_operationalClearanceGate.IsEvidenceFresh(evidence, reviewedAt, proposal.Intent))
            return Denied();

        var approvalRequest = new AtcPhraseologyApprovalRequest(proposal, state,
            review, candidate, plan?.PreviewVersion, reviewedAt);
        AtcPhraseologyApprovalDecision? decision;
        try
        {
            decision = _phraseologyClearanceAuthority.ConsumeApproval(approvalRequest);
        }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Denied();
        }
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clearanceUtcNow();
        if (decision is null || !ReferenceEquals(decision.Request, approvalRequest)
            || !AtcPhraseologyApprovalAudit.IsValidApprovalId(decision.ApprovalId)
            || decision.ApprovedAtUtc.Offset != TimeSpan.Zero || decision.ExpiresAtUtc.Offset != TimeSpan.Zero
            || decision.ApprovedAtUtc < reviewedAt || decision.ApprovedAtUtc > now
            || decision.ExpiresAtUtc <= now
            || !_operationalClearanceGate.IsEvidenceFresh(evidence, now, proposal.Intent)
            || !Current() || _nextEventSequence != sequence + 2)
            return Denied();

        lock (_consumedPhraseologyProposals)
        {
            if (_consumedPhraseologyProposals.Contains(proposal.ProposalId)
                || _consumedPhraseologyApprovals.Contains(decision.ApprovalId))
                return Denied();
            _consumedPhraseologyProposals.Add(proposal.ProposalId);
            _consumedPhraseologyApprovals.Add(decision.ApprovalId);
        }
        var result = formatter.FormatVerifiedClearance(candidate);
        if (result.Status != AtcPhraseologyStatus.Ready || !result.SafetyNote.IsClearanceAuthorized)
            return Denied();
        // All validation and formatting are complete. On the Host thread, commit
        // pending readback and authorization audit synchronously, without an await.
        // Recheck both approval and evidence at this last boundary.
        ReadbackInstruction? instruction = null;
        if (bindPendingReadback)
        {
            instruction = ClearanceReadbackFields.FromAuthorized(result, decision.ApprovalId);
            if (instruction is null || !ClearanceReadbackFields.IsValid(instruction))
                return Denied();
            ValidateReadbackInstruction(instruction);
        }
        var commitAt = _clearanceUtcNow();
        if (!Current() || _nextEventSequence != sequence + 2
            || decision.ExpiresAtUtc <= commitAt
            || !_operationalClearanceGate.IsEvidenceFresh(evidence, commitAt, proposal.Intent))
            return Denied();
        if (instruction is not null)
            AssignPendingReadbackInstruction(instruction);
        RecordEvent(
            AtcSessionEventType.OperationalClearancePhraseologyAuthorized,
            correlationId: decision.ApprovalId,
            callsign: state.Callsign,
            text: result.Text,
            clearanceProposal: CreateAuditSafeProposal(proposal),
            clearanceValidation: review,
            phraseologyApproval: new AtcPhraseologyApprovalAudit(
                decision.ApprovalId, scenario, decision.ApprovedAtUtc,
                decision.ExpiresAtUtc, plan?.PreviewVersion));
        return result with
        {
            ClearanceApprovalId = decision.ApprovalId,
            ClearanceProposalId = proposal.ProposalId,
            ClearanceEvidenceSnapshotId = evidence.SnapshotId,
            ClearanceExpiresAtUtc = decision.ExpiresAtUtc
        };
    }

    public AtcResponse ProcessPilotMessage(string message)
    {
        if (_hostHandoff?.HasPendingHostHandoff == true)
            return RecordHostHandoffDialogue(message, _hostHandoff.ProcessHostReadback(message));
        if (PendingReadbackInstruction?.ClearanceApprovalId is not null)
            return ProcessClearanceReadback(message);
        var request = PreparePilotRequest(message);
        var correlationId = Guid.NewGuid().ToString("N");
        RecordEvent(
            AtcSessionEventType.PilotMessageReceived,
            correlationId: correlationId,
            callsign: request.Callsign,
            text: message);
        var response = _engine.Generate(request, Aircraft, PhraseologyLanguage);
        History.Add(response);
        RecordEvent(
            AtcSessionEventType.ControllerResponseGenerated,
            correlationId: correlationId,
            callsign: response.Callsign,
            text: response.Text,
            toStation: response.Station);
        return response;
    }

    /// <summary>
    /// Processes a pilot message with an optional AI intent provider. AI is consulted only
    /// when deterministic parsing cannot identify the intent and found no untrusted fields.
    /// The provider is bounded by a timeout; failures fall back to deterministic processing,
    /// and only a validated intent can reach the response engine. Candidate fields and
    /// clearances are never applied by this method.
    /// </summary>
    public async Task<AiIntentCandidateProcessingResult> ProcessPilotMessageWithAiCandidateAsync(
        string message,
        IAiIntentCandidateProvider provider,
        TimeSpan? providerTimeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(provider);

        var timeout = providerTimeout ?? AiIntentCandidateGate.DefaultProviderTimeout;
        if (timeout <= TimeSpan.Zero || timeout > AiIntentCandidateGate.MaximumProviderTimeout)
            throw new ArgumentOutOfRangeException(
                nameof(providerTimeout),
                "AI candidate timeout must be greater than zero and at most 30 seconds.");

        cancellationToken.ThrowIfCancellationRequested();
        var handoffRevision = HostHandoffRevision;
        if (HasHostHandoffDialogue)
            return new() { Response = ProcessPilotMessage(message) };
        if (PendingReadbackInstruction?.ClearanceApprovalId is not null)
            return ProcessClearanceReadbackWithAi(message);
        var request = PreparePilotRequest(message);
        var providerId = AiIntentCandidateGate.NormalizeProviderId(provider.ProviderId);
        var correlationId = Guid.NewGuid().ToString("N");
        RecordEvent(
            AtcSessionEventType.PilotMessageReceived,
            correlationId: correlationId,
            callsign: request.Callsign,
            text: message);

        var aiConsulted = request.Intent == AtcIntent.Unknown
            && request.UntrustedFields.Count == 0;
        AiIntentCandidateEvaluation evaluation;

        if (!aiConsulted)
        {
            evaluation = AiIntentCandidateGate.Evaluate(request, null, providerId);
        }
        else
        {
            var context = new AiIntentCandidateContext
            {
                PilotMessage = message,
                AircraftCallsign = Aircraft.Callsign,
                ActiveStation = ActiveStation,
                CurrentFlightPhase = CurrentFlightPhase,
                Language = PhraseologyLanguage
            };

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);
            try
            {
                var pending = provider.TryGetCandidateAsync(context, timeoutCts.Token);
                ObserveAbandoned(pending);
                var candidate = await pending
                    .WaitAsync(timeoutCts.Token)
                    .ConfigureAwait(false);
                evaluation = AiIntentCandidateGate.Evaluate(request, candidate, providerId);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                evaluation = AiIntentCandidateGate.ProviderTimedOut(providerId);
            }
            catch (Exception)
            {
                evaluation = AiIntentCandidateGate.ProviderFailed(providerId);
            }
        }

        if (HostHandoffRevision != handoffRevision || HasHostHandoffDialogue)
        {
            var rejected = DeferredHandoffMessage();
            History.Add(rejected);
            RecordEvent(AtcSessionEventType.ControllerResponseGenerated, correlationId: correlationId,
                callsign: rejected.Callsign, text: rejected.Text, toStation: rejected.Station);
            return new() { Response = rejected };
        }
        if (PendingReadbackInstruction?.ClearanceApprovalId is not null)
            return ProcessClearanceReadbackWithAi(message);
        return CompletePilotMessage(request, message, correlationId, evaluation, aiConsulted);
    }

    /// <summary>
    /// Processes a message with a provider outcome that was obtained outside the manager lock.
    /// The outcome is still validated here; a provider failure or timeout falls back to the
    /// deterministic request. The method never calls an external provider.
    /// </summary>
    internal AiIntentCandidateProcessingResult ProcessPilotMessageWithAiCandidate(
        string message,
        AiIntentCandidate? candidate,
        string? providerId,
        AiIntentCandidateStatus? providerFailureStatus = null, long? expectedHandoffRevision = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (HasHostHandoffDialogue || (expectedHandoffRevision is { } revision && revision != HostHandoffRevision))
            return new() { Response = RecordHostHandoffDialogue(message, DeferredHandoffMessage()) };
        if (PendingReadbackInstruction?.ClearanceApprovalId is not null)
            return ProcessClearanceReadbackWithAi(message);
        if (providerFailureStatus is { } status
            && status is not (AiIntentCandidateStatus.ProviderFailed
                or AiIntentCandidateStatus.ProviderTimedOut))
            throw new ArgumentOutOfRangeException(
                nameof(providerFailureStatus),
                "Only provider failure or timeout can be supplied as a provider outcome.");

        var request = PreparePilotRequest(message);
        var correlationId = Guid.NewGuid().ToString("N");
        RecordEvent(
            AtcSessionEventType.PilotMessageReceived,
            correlationId: correlationId,
            callsign: request.Callsign,
            text: message);

        var aiConsulted = request.Intent == AtcIntent.Unknown
            && request.UntrustedFields.Count == 0;
        AiIntentCandidateEvaluation evaluation;

        if (!aiConsulted)
            evaluation = AiIntentCandidateGate.Evaluate(request, null, providerId);
        else if (providerFailureStatus == AiIntentCandidateStatus.ProviderFailed)
            evaluation = AiIntentCandidateGate.ProviderFailed(providerId);
        else if (providerFailureStatus == AiIntentCandidateStatus.ProviderTimedOut)
            evaluation = AiIntentCandidateGate.ProviderTimedOut(providerId);
        else
            evaluation = AiIntentCandidateGate.Evaluate(request, candidate, providerId);

        return CompletePilotMessage(request, message, correlationId, evaluation, aiConsulted);
    }

    /// <summary>
    /// A provider that ignores cancellation may fault after the timeout;
    /// observe that fault so it never surfaces as an unobserved exception
    /// or leaks into a later message. The late result is discarded.
    /// </summary>
    internal static void ObserveAbandoned(Task<AiIntentCandidate?> pending) =>
        _ = pending.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted
                | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    private AiIntentCandidateProcessingResult CompletePilotMessage(
        AtcRequest request,
        string message,
        string correlationId,
        AiIntentCandidateEvaluation evaluation,
        bool aiConsulted)
    {
        // Audit every AI-path outcome: accepted, rejected, timed out,
        // degraded, not needed and untrusted-input alike (V01).
        {
            RecordEvent(
                AtcSessionEventType.AiIntentCandidateEvaluated,
                correlationId: correlationId,
                callsign: request.Callsign,
                text: AiIntentCandidateGate.Describe(evaluation, PhraseologyLanguage),
                aiIntentCandidateEvaluation: evaluation);
        }

        var effectiveRequest = AiIntentCandidateGate.Apply(request, evaluation);
        var response = _engine.Generate(effectiveRequest, Aircraft, PhraseologyLanguage);
        History.Add(response);
        RecordEvent(
            AtcSessionEventType.ControllerResponseGenerated,
            correlationId: correlationId,
            callsign: response.Callsign,
            text: response.Text,
            toStation: response.Station);

        return new AiIntentCandidateProcessingResult
        {
            Evaluation = evaluation,
            EffectiveRequest = effectiveRequest,
            Response = response
        };
    }

    private AtcResponse DeferredHandoffMessage() => new()
    {
        Callsign = Aircraft.Callsign, Station = ActiveStation, Language = PhraseologyLanguage,
        HandoffReadbackStatus = ReadbackStatus.NoPendingInstruction,
        Text = "AI 候选等待期间移交上下文已变化，旧通话未作为移交复诵或许可处理，请重新发送。"
    };

    private AtcResponse RecordHostHandoffDialogue(string message, AtcResponse response)
    {
        var correlation = Guid.NewGuid().ToString("N");
        RecordEvent(AtcSessionEventType.PilotMessageReceived, correlationId: correlation,
            callsign: Aircraft.Callsign, text: message);
        History.Add(response);
        RecordEvent(AtcSessionEventType.ControllerResponseGenerated, correlationId: correlation,
            callsign: response.Callsign, text: response.Text, toStation: response.Station);
        return response;
    }

    private AiIntentCandidateProcessingResult ProcessClearanceReadbackWithAi(string message) =>
        new() { EffectiveRequest = PreparePilotRequest(message), Response = ProcessClearanceReadback(message) };

    private AtcResponse ProcessClearanceReadback(string message)
    {
        var correlation = Guid.NewGuid().ToString("N");
        RecordEvent(AtcSessionEventType.PilotMessageReceived, correlationId: correlation,
            callsign: Aircraft.Callsign, text: message);
        var verification = VerifyReadback(message);
        var response = new AtcResponse
        {
            Callsign = Aircraft.Callsign, Station = ActiveStation, Language = PhraseologyLanguage,
            ClearanceReadbackStatus = verification.Status,
            RequiresOperationalValidation = verification.Status != ReadbackStatus.Correct,
            Text = LastReadbackCorrection?.Text ?? Msg("复诵失败，请重新复诵。", "Readback failed; read back again.")
        };
        History.Add(response);
        RecordEvent(AtcSessionEventType.ControllerResponseGenerated, correlationId: correlation,
            callsign: response.Callsign, text: response.Text, toStation: response.Station);
        return response;
    }

    private void CancelAuthorizedReadback(string reason)
    {
        if (PendingReadbackInstruction is not { ClearanceApprovalId: not null } instruction)
            return;
        if (_activeReadbackPlayback is { } active && active.InstructionId == instruction.Id)
            CancelReadbackPlayback(active.PlaybackId, reason);
        PendingReadbackInstruction = null;
        _readbackDispatchCoordinator.ClearPendingInstruction(instruction.Id);
        LastReadbackDispatch = null;
        LastReadbackCorrection = null;
        RecordEvent(AtcSessionEventType.ReadbackInstructionCancelled, correlationId: instruction.Id,
            callsign: instruction.Callsign, text: reason, instructionId: instruction.Id);
    }

    private AtcRequest PreparePilotRequest(string message)
    {
        var request = _parser.Parse(message, Aircraft);

        if (request.Intent == AtcIntent.Unknown && request.UntrustedFields.Count == 0)
            request = ApplyEnglishPilotIntentFallback(request, message);

        if (AirlineCallsignCatalog.TryNormalizeCallsign(request.Callsign, out var requestCallsignKey)
            && AirlineCallsignCatalog.TryNormalizeCallsign(Aircraft.Callsign, out var aircraftCallsignKey)
            && string.Equals(requestCallsignKey, aircraftCallsignKey, StringComparison.Ordinal))
        {
            request = request with { Callsign = Aircraft.Callsign };
        }

        if (request.Station == AtcStation.Unknown && ActiveStation != AtcStation.Unknown)
            request = request with { Station = ActiveStation };

        return request;
    }

    /// <summary>
    /// 英文输入确定性回退（移植自 StormATC EnglishPilotIntentParser，MIT）：仅当既有解析器未识别意图
    /// 且没有冲突字段时启用，只写入 AtcRequest 已有字段，不改动解析器与应答引擎。
    /// </summary>
    private AtcRequest ApplyEnglishPilotIntentFallback(AtcRequest request, string message)
    {
        if (!LooksLatinOnly(message)) return request;
        EnglishPilotIntentResult result;
        try { result = _englishPilotIntentParser.Parse(message, Aircraft.Callsign, null); }
        catch { return request; }

        var entities = result.Entities;
        var intent = MapEnglishPilotIntent(result.Type);
        var updated = request with
        {
            Intent = intent == AtcIntent.Unknown ? request.Intent : intent,
            ReportedAltitudeFeet = request.ReportedAltitudeFeet ?? entities.AltitudeFeet,
            ReportedHeadingDegrees = request.ReportedHeadingDegrees ?? entities.HeadingDegrees,
            ReportedRunway = request.ReportedRunway ?? entities.Runway,
            ReportedRoute = request.ReportedRoute ?? (entities.Taxiways.Count > 0 ? string.Join(" ", entities.Taxiways) : null),
            Confidence = Math.Max(request.Confidence, result.Confidence),
        };

        if ((string.IsNullOrWhiteSpace(updated.Callsign) || updated.Callsign == "未知呼号")
            && !string.IsNullOrWhiteSpace(result.Callsign))
        {
            var callsign = AirlineCallsignCatalog.TryNormalizeCallsign(result.Callsign, out var normalized)
                ? normalized : result.Callsign;
            updated = updated with { Callsign = callsign };
        }
        return updated;
    }

    private static bool LooksLatinOnly(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        bool hasLatin = false;
        foreach (var c in text)
        {
            if (c is >= '\u4e00' and <= '\u9fff') return false;
            if ((c is >= 'a' and <= 'z') || (c is >= 'A' and <= 'Z')) hasLatin = true;
        }
        return hasLatin;
    }

    private static AtcIntent MapEnglishPilotIntent(EnglishPilotIntentType type) => type switch
    {
        EnglishPilotIntentType.GoAround => AtcIntent.GoAround,
        EnglishPilotIntentType.RequestPushback => AtcIntent.RequestPushback,
        EnglishPilotIntentType.RequestTaxi or EnglishPilotIntentType.RequestTaxiToStand
            or EnglishPilotIntentType.RequestProgressiveTaxi => AtcIntent.RequestTaxi,
        EnglishPilotIntentType.ReadyForDeparture => AtcIntent.ReadyForDeparture,
        EnglishPilotIntentType.CheckIn or EnglishPilotIntentType.InitialCall => AtcIntent.CheckIn,
        _ => AtcIntent.Unknown,
    };

    private static bool IsValidRunway(string runway)
    {
        var value = runway.Trim().ToUpperInvariant();
        if (value.Length == 0)
            return false;

        var hasSuffix = value[^1] is 'L' or 'R' or 'C';
        var number = hasSuffix ? value[..^1] : value;
        return number.Length is 1 or 2
            && number.All(char.IsDigit)
            && int.TryParse(number, out var runwayNumber)
            && runwayNumber is >= 1 and <= 36;
    }

    private void RefreshExpectedNextStation()
    {
        var requiredStation = _flightPhaseStateMachine.GetRequiredControllerStation(CurrentFlightPhase);
        ExpectedNextStation = requiredStation == AtcStation.Unknown || requiredStation == ActiveStation
            ? null
            : requiredStation;

        if (PendingHandoffStation is not null && PendingHandoffStation != ExpectedNextStation)
        {
            var cancelledStation = PendingHandoffStation.Value;
            var cancelledFrequency = PendingHandoffFrequency;
            var cancelledHandoffId = PendingHandoffId;
            HandoffHistory.Add(new ControllerHandoffRecord(
                ActiveStation,
                cancelledStation,
                ControllerHandoffStatus.CancelledByPhaseChange,
                DateTimeOffset.UtcNow,
                cancelledFrequency?.FrequencyMHz,
                cancelledFrequency?.RadioUnit));
            RecordEvent(
                AtcSessionEventType.ControllerHandoffCancelled,
                correlationId: cancelledHandoffId,
                fromStation: ActiveStation,
                toStation: cancelledStation,
                handoffStatus: ControllerHandoffStatus.CancelledByPhaseChange,
                frequencyMHz: cancelledFrequency?.FrequencyMHz,
                radioUnit: cancelledFrequency?.RadioUnit,
                text: Msg("飞行阶段变化导致待交接目标过期，已取消交接。", "Flight phase change made the pending handoff target stale; handoff cancelled."));

            PendingHandoffStation = null;
            PendingHandoffFrequency = null;
            PendingHandoffStartedAt = null;
            PendingHandoffId = null;
            _handoffTransferAuthorized = false;
        }
    }

    private ControllerHandoffResult HandoffResult(ControllerHandoffStatus status, string message)
    {
        var eventType = status switch
        {
            ControllerHandoffStatus.PendingRadioVerification => AtcSessionEventType.ControllerHandoffStarted,
            ControllerHandoffStatus.CancelledByOperator
                or ControllerHandoffStatus.CancelledByPhaseChange
                or ControllerHandoffStatus.CancelledByIdentityChange
                => AtcSessionEventType.ControllerHandoffCancelled,
            ControllerHandoffStatus.Completed => AtcSessionEventType.ControllerHandoffCompleted,
            _ => AtcSessionEventType.ControllerHandoffRejected
        };

        RecordEvent(
            eventType,
            correlationId: PendingHandoffId,
            fromStation: ActiveStation,
            toStation: PendingHandoffStation,
            handoffStatus: status,
            frequencyMHz: PendingHandoffFrequency?.FrequencyMHz,
            radioUnit: PendingHandoffFrequency?.RadioUnit,
            text: message);

        return new ControllerHandoffResult
        {
            Status = status,
            ActiveStation = ActiveStation,
            ExpectedNextStation = ExpectedNextStation,
            PendingStation = PendingHandoffStation,
            TargetFrequencyMHz = PendingHandoffFrequency?.FrequencyMHz,
            RadioUnit = PendingHandoffFrequency?.RadioUnit,
            Message = message
        };
    }

    private void RecordReadbackDispatchResult(ReadbackDispatchResult result)
    {
        if (result.Status == ReadbackDispatchStatus.NoPendingInstruction)
            return;

        var eventType = result.Status switch
        {
            ReadbackDispatchStatus.ReadyToSpeak => AtcSessionEventType.ReadbackDispatched,
            ReadbackDispatchStatus.AwaitingManualAction => AtcSessionEventType.ReadbackAwaitingTrigger,
            _ => AtcSessionEventType.ReadbackDispatchRejected
        };

        RecordEvent(
            eventType,
            correlationId: result.InstructionId,
            callsign: PendingReadbackInstruction?.Callsign,
            text: result.IsReadyToSpeak ? result.Text : result.Message,
            instructionId: result.InstructionId,
            readbackMode: result.Mode,
            readbackTrigger: result.Trigger,
            readbackDispatchStatus: result.Status);
    }

    private static OperationalClearanceProposal CreateAuditSafeProposal(
        OperationalClearanceProposal proposal) =>
        proposal with
        {
            ProposalId = LimitAuditValue(proposal.ProposalId, 64) ?? string.Empty,
            SessionId = LimitAuditValue(proposal.SessionId, 64) ?? string.Empty,
            Callsign = LimitAuditValue(proposal.Callsign, 64) ?? string.Empty,
            AirportId = LimitAuditValue(proposal.AirportId, 64) ?? string.Empty,
            Intent = Enum.IsDefined(proposal.Intent) ? proposal.Intent : AtcIntent.Unknown,
            RequestedByStation = Enum.IsDefined(proposal.RequestedByStation)
                ? proposal.RequestedByStation
                : AtcStation.Unknown,
            Runway = LimitAuditValue(proposal.Runway, 16),
            GroundRouteId = LimitAuditValue(proposal.GroundRouteId, 64)
        };

    private static string? LimitAuditValue(string? value, int maximumLength) =>
        value is null || value.Length <= maximumLength
            ? value
            : value[..maximumLength];

    private ActiveReadbackPlayback? RequireActivePlayback(
        string playbackId,
        out ReadbackPlaybackResult? rejection)
    {
        if (string.IsNullOrWhiteSpace(playbackId))
            throw new ArgumentException("A playback ID is required.", nameof(playbackId));

        var normalized = playbackId.Trim();
        var active = _activeReadbackPlayback;
        if (active is not null && string.Equals(active.PlaybackId, normalized, StringComparison.Ordinal))
        {
            rejection = null;
            return active;
        }

        var language = active?.Language ?? PhraseologyLanguage;
        rejection = PlaybackRejected(
            ReadbackPlaybackOperationStatus.PlaybackNotFound,
            language,
            PlaybackMessage(language,
                "未找到与该播报编号匹配的活动播报。",
                "No active readback playback matches that playback ID."),
            normalized,
            active?.InstructionId,
            active?.Text ?? string.Empty);
        return null;
    }

    private ReadbackPlaybackResult PlaybackRejected(
        ReadbackPlaybackOperationStatus status,
        AtcPhraseologyLanguage language,
        string message,
        string? playbackId = null,
        string? instructionId = null,
        string text = "")
    {
        var result = new ReadbackPlaybackResult
        {
            PlaybackId = playbackId,
            InstructionId = instructionId,
            Language = language,
            Status = status,
            Message = message,
            Text = text
        };
        LastReadbackPlayback = result;
        return result;
    }

    private ReadbackPlaybackResult PlaybackAccepted(
        ReadbackPlaybackOperationStatus status,
        string message,
        ActiveReadbackPlayback active)
    {
        var result = new ReadbackPlaybackResult
        {
            PlaybackId = active.PlaybackId,
            InstructionId = active.InstructionId,
            Language = active.Language,
            Status = status,
            Message = message,
            Text = active.Text
        };
        LastReadbackPlayback = result;
        return result;
    }

    private void InvalidateIdentityBoundOperations(string previousCallsign, string newCallsign)
    {
        if (_activeReadbackPlayback is { } activePlayback)
        {
            var cancellation = PlaybackMessage(activePlayback.Language,
                "航空器身份已变化，旧复诵播报已取消。",
                "The aircraft identity changed; the previous readback playback was cancelled.");
            RecordEvent(
                AtcSessionEventType.ReadbackPlaybackCancelled,
                correlationId: activePlayback.PlaybackId,
                callsign: activePlayback.Callsign,
                text: cancellation,
                instructionId: activePlayback.InstructionId,
                readbackPlaybackStatus: ReadbackPlaybackStatus.Cancelled);
            _activeReadbackPlayback = null;
            LastReadbackPlaybackStatus = ReadbackPlaybackStatus.Cancelled;
            PlaybackAccepted(ReadbackPlaybackOperationStatus.Cancelled, cancellation, activePlayback);
        }

        if (PendingReadbackInstruction is { } instruction)
        {
            _readbackDispatchCoordinator.ClearPendingInstruction(instruction.Id);
            PendingReadbackInstruction = null;
            LastReadbackDispatch = null;
            LastReadbackCorrection = null;
            RecordEvent(
                AtcSessionEventType.ReadbackInstructionCancelled,
                correlationId: instruction.Id,
                callsign: previousCallsign,
                text: Msg("航空器身份已变化，旧待复诵指令已取消。",
                    "The aircraft identity changed; the previous pending readback instruction was cancelled."),
                instructionId: instruction.Id);
        }

        if (PendingHandoffStation is { } targetStation)
        {
            var frequency = PendingHandoffFrequency;
            var handoffId = PendingHandoffId;
            var reason = Msg("航空器身份已变化，旧席位交接已取消。",
                "The aircraft identity changed; the previous controller handoff was cancelled.");
            HandoffHistory.Add(new ControllerHandoffRecord(
                ActiveStation,
                targetStation,
                ControllerHandoffStatus.CancelledByIdentityChange,
                DateTimeOffset.UtcNow,
                frequency?.FrequencyMHz,
                frequency?.RadioUnit));
            RecordEvent(
                AtcSessionEventType.ControllerHandoffCancelled,
                correlationId: handoffId,
                callsign: previousCallsign,
                fromStation: ActiveStation,
                toStation: targetStation,
                handoffStatus: ControllerHandoffStatus.CancelledByIdentityChange,
                frequencyMHz: frequency?.FrequencyMHz,
                radioUnit: frequency?.RadioUnit,
                text: reason);
            PendingHandoffStation = null;
            PendingHandoffFrequency = null;
            PendingHandoffStartedAt = null;
            PendingHandoffId = null;
            _handoffTransferAuthorized = false;
        }
    }

    private void CancelActivePlaybackForReplacement()
    {
        if (_activeReadbackPlayback is not { } active)
            return;

        var cancellation = PlaybackMessage(active.Language,
            "被新的待复诵指令替换。",
            "Superseded by a new readback instruction.");
        RecordEvent(
            AtcSessionEventType.ReadbackPlaybackCancelled,
            correlationId: active.PlaybackId,
            callsign: active.Callsign,
            text: cancellation,
            instructionId: active.InstructionId,
            readbackPlaybackStatus: ReadbackPlaybackStatus.Cancelled);

        _activeReadbackPlayback = null;
        LastReadbackPlaybackStatus = ReadbackPlaybackStatus.Cancelled;
        PlaybackAccepted(
            ReadbackPlaybackOperationStatus.Cancelled,
            cancellation,
            active);
    }

    // Session-generated text follows the current phraseology language;
    // switching language never rewrites earlier history or events.
    private string Msg(string chinese, string english) =>
        PhraseologyLanguage == AtcPhraseologyLanguage.English ? english : chinese;

    private static string PlaybackMessage(
        AtcPhraseologyLanguage language, string chinese, string english) =>
        language == AtcPhraseologyLanguage.English ? english : chinese;

    private static string NormalizePlaybackReason(string? reason, string fallback)
    {
        var value = reason?.Trim();
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return value.Length <= 256 ? value : value[..256];
    }

    private sealed record ActiveReadbackPlayback(
        string PlaybackId,
        string InstructionId,
        string Callsign,
        string Text,
        AtcPhraseologyLanguage Language);

    private void RecordEvent(
        AtcSessionEventType type,
        string? correlationId = null,
        string? callsign = null,
        string? text = null,
        string? instructionId = null,
        ReadbackMode? readbackMode = null,
        ReadbackTrigger? readbackTrigger = null,
        ReadbackDispatchStatus? readbackDispatchStatus = null,
        ReadbackStatus? readbackStatus = null,
        ReadbackCorrectionStatus? readbackCorrectionStatus = null,
        ReadbackPlaybackStatus? readbackPlaybackStatus = null,
        FlightPhaseTransitionStatus? phaseTransitionStatus = null,
        FlightPhase? previousFlightPhase = null,
        FlightPhase? currentFlightPhase = null,
        ControllerHandoffStatus? handoffStatus = null,
        AtcStation? fromStation = null,
        AtcStation? toStation = null,
        decimal? frequencyMHz = null,
        RadioUnit? radioUnit = null,
        OperationalClearanceProposal? clearanceProposal = null,
        ClearanceValidationResult? clearanceValidation = null,
        AiIntentCandidateEvaluation? aiIntentCandidateEvaluation = null,
        AtcPhraseologyApprovalAudit? phraseologyApproval = null)
    {
        var timestamp = DateTimeOffset.UtcNow;
        if (timestamp < _lastEventTimestamp)
            timestamp = _lastEventTimestamp;
        _lastEventTimestamp = timestamp;

        var item = new AtcSessionEvent
        {
            SessionId = SessionId,
            Sequence = _nextEventSequence++,
            Timestamp = timestamp,
            Type = type,
            CorrelationId = correlationId,
            Callsign = callsign,
            Text = text,
            InstructionId = instructionId,
            ReadbackMode = readbackMode,
            ReadbackTrigger = readbackTrigger,
            ReadbackDispatchStatus = readbackDispatchStatus,
            ReadbackStatus = readbackStatus,
            ReadbackCorrectionStatus = readbackCorrectionStatus,
            ReadbackPlaybackStatus = readbackPlaybackStatus,
            PhaseTransitionStatus = phaseTransitionStatus,
            PreviousFlightPhase = previousFlightPhase,
            CurrentFlightPhase = currentFlightPhase,
            HandoffStatus = handoffStatus,
            FromStation = fromStation,
            ToStation = toStation,
            FrequencyMHz = frequencyMHz,
            RadioUnit = radioUnit,
            ClearanceProposal = clearanceProposal,
            ClearanceValidation = clearanceValidation,
            AiIntentCandidateEvaluation = aiIntentCandidateEvaluation,
            PhraseologyApproval = phraseologyApproval
        };
        _eventJournal.Add(item);
        PersistEvent(item);
    }

    // Local history is best-effort: storage failures must never interrupt ATC control.
    private void PersistEvent(AtcSessionEvent item)
    {
        if (_eventJournalSink is null
            || EventJournalPersistenceStatus == AtcSessionEventJournalPersistenceStatus.Degraded)
            return;

        try
        {
            if (_eventJournalSink.TryAppend(item, out var errorCode))
                return;

            EventJournalPersistenceStatus = AtcSessionEventJournalPersistenceStatus.Degraded;
            EventJournalPersistenceErrorCode = string.IsNullOrWhiteSpace(errorCode)
                ? "APPEND_REJECTED"
                : errorCode;
        }
        catch (Exception)
        {
            EventJournalPersistenceStatus = AtcSessionEventJournalPersistenceStatus.Degraded;
            EventJournalPersistenceErrorCode = "SINK_EXCEPTION";
        }
    }
}
