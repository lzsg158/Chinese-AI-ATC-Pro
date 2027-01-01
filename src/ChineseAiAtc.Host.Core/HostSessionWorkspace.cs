using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Read-only proof that the selected session accepted a readback for an
/// authorized clearance. It is not speech or equipment evidence.
/// </summary>
public sealed record HostClearanceReadback(
    string SessionId,
    AtcPhraseologyScenario Scenario,
    string ApprovalId,
    DateTimeOffset VerifiedAtUtc);

/// <summary>
/// UI-facing workspace over the multi-aircraft session manager. It exposes copied
/// session summaries and keeps all routing operations serialized through one manager.
/// Call its members on one thread, normally the desktop UI thread, because Refresh
/// mutates the bound ObservableCollection.
/// </summary>
public sealed class HostSessionWorkspace
{
    /// <summary>
    /// Raised after a session is registered, restored, or accepted a phase transition.
    /// Host-side announcement coordinators use this to follow flight phases without
    /// reaching into the session manager. Subscribers should contain their own failures;
    /// an exception here propagates to the operator action.
    /// </summary>
    public event Action<string, FlightPhase>? FlightPhaseChanged;

    /// <summary>
    /// Raised after a flight plan activation is accepted, so dependent workspaces can
    /// re-synchronize their destination and other plan-bound state.
    /// </summary>
    public event Action<string, string?>? FlightPlanChanged;

    private readonly AtcSessionManager _manager;
    private int _candidateMessagesInFlight;
    internal bool HasPendingCandidateMessage => Volatile.Read(ref _candidateMessagesInFlight) != 0;
    public HostRadioHandoffWorkspace? RadioHandoffs { get; private set; }
    public HostSpeechWorkspace? Speech { get; private set; }
    internal void AttachSpeechWorkspace(HostSpeechWorkspace speech)
    {
        if (Speech is not null) throw new InvalidOperationException("语音工作区已挂载。");
        Speech = speech;
    }

    internal bool BlocksSpeechHandoff(string key) => Speech?.BlocksHandoff(key) == true;
    internal void AttachHandoffWorkspace(HostRadioHandoffWorkspace workspace)
    {
        if (RadioHandoffs is not null) throw new InvalidOperationException("移交工作区已挂载。");
        RadioHandoffs = workspace;
    }
    private readonly AtcIntentParser _recognizedFieldParser = new();
    private readonly IAtcSessionEventJournalSink? _eventJournalSink;
    private HostOperationalClearanceRuntime? _clearanceRuntime;
    // Weak keys: do not retain retired responses or session histories.
    private readonly ConditionalWeakTable<AtcResponse, object> _clearanceAttempts = new();
    private AtcPhraseologyLanguage _phraseologyLanguage;

    /// <summary>
    /// Creates a UI workspace. The optional event-journal sink and phraseology language
    /// are used only for sessions created after construction; pre-existing manager sessions
    /// keep their own persistence and language configuration unless the host calls
    /// SetPhraseologyLanguage explicitly.
    /// </summary>
    public HostSessionWorkspace(
        AtcSessionManager? manager = null,
        IAtcSessionEventJournalSink? eventJournalSink = null,
        AtcPhraseologyLanguage phraseologyLanguage = AtcPhraseologyLanguage.Chinese,
        HostOperationalClearanceRuntime? clearanceRuntime = null)
    {
        if (!Enum.IsDefined(phraseologyLanguage))
            throw new ArgumentOutOfRangeException(nameof(phraseologyLanguage));

        _manager = manager ?? new AtcSessionManager();
        _eventJournalSink = eventJournalSink;
        _clearanceRuntime = clearanceRuntime;
        _manager.ConfigureClearanceRuntime(clearanceRuntime?.Gate, clearanceRuntime?.Authority, clearanceRuntime?.UtcNow);
        _phraseologyLanguage = phraseologyLanguage;
        Refresh();
    }

    /// <summary>One-time composition after the source has been bound to this workspace.</summary>
    internal bool AttachClearanceRuntime(HostOperationalClearanceRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        if (_clearanceRuntime is not null)
            return false;
        _manager.ConfigureClearanceRuntime(runtime.Gate, runtime.Authority, runtime.UtcNow);
        _clearanceRuntime = runtime;
        Refresh();
        return true;
    }

    public AtcPhraseologyLanguage PhraseologyLanguage => _phraseologyLanguage;

    /// <summary>
    /// Session IDs currently live in this workspace. The Host passes this set to history
    /// retention so an active recording file is never selected for deletion.
    /// </summary>
    public IReadOnlyCollection<string> ActiveSessionIds => _manager.GetRegisteredSessionIds();

    /// <summary>
    /// Read-only recognized fields from the most recent pilot message
    /// (R01.03 display only; routing and session semantics are unchanged).
    /// </summary>
    public AtcRequest? LastRecognizedRequest { get; private set; }

    /// <summary>One-line read-only summary of the last recognized fields.</summary>
    public string LastRecognizedSummary =>
        LastRecognizedRequest is { } request
            ? FormatRecognizedRequest(request)
            : "已识别：暂无最近请求。";

    public static string FormatRecognizedRequest(AtcRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string Value(object? value, string suffix = "") =>
            value is null ? "未识别" : $"{value}{suffix}";
        var untrusted = request.UntrustedFields.Count == 0
            ? "无"
            : string.Join("、", request.UntrustedFields);
        return $"已识别：呼号 {request.Callsign}；航司 {Value(request.ReportedAirline)}；" +
            $"意图 {request.Intent}；跑道 {Value(request.ReportedRunway)}；" +
            $"航路 {Value(request.ReportedRoute)}；" +
            $"高度 {Value(request.ReportedAltitudeFeet, " 英尺")}；" +
            $"航向 {Value(request.ReportedHeadingDegrees, " 度")}；" +
            $"速度 {Value(request.ReportedSpeedKnots, " 节")}；不可信字段：{untrusted}。";
    }

    private void CaptureRecognizedRequest(string message) =>
        LastRecognizedRequest = _recognizedFieldParser.Parse(message);

    /// <summary>
    /// Switches every registered session to the selected deterministic phraseology language.
    /// This changes future replies and readback/correction text only; stored history is not rewritten.
    /// </summary>
    public void SetPhraseologyLanguage(AtcPhraseologyLanguage language)
    {
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language));

        _manager.SetPhraseologyLanguage(language);
        _phraseologyLanguage = language;
        Refresh();
    }

    /// <summary>Key-ordered immutable session summaries for UI binding.</summary>
    public ObservableCollection<AtcSessionSummary> Sessions { get; } = [];

    /// <summary>
    /// Creates an offline/preview aircraft session for a host-supplied stable key.
    /// Simulator-backed session creation must supply the same stable key once available.
    /// </summary>
    public AtcSessionRegistrationResult AddAircraft(
        string aircraftKey,
        string callsign,
        AtcStation initialStation)
    {
        if (string.IsNullOrWhiteSpace(callsign)
            || string.Equals(callsign.Trim(), "未知呼号", StringComparison.Ordinal))
            throw new ArgumentException("必须提供有效呼号。", nameof(callsign));

        if (initialStation == AtcStation.Unknown || !Enum.IsDefined(initialStation))
            throw new ArgumentOutOfRangeException(nameof(initialStation), "必须指定有效的初始管制席位。");

        var session = new AtcSession(
            new AircraftSnapshot { Callsign = callsign.Trim() },
            eventJournalSink: _eventJournalSink,
            operationalClearanceGate: _clearanceRuntime?.Gate,
            phraseologyLanguage: _phraseologyLanguage,
            phraseologyClearanceAuthority: _clearanceRuntime?.Authority);
        session.SetActiveStation(initialStation);
        var result = _manager.RegisterSession(aircraftKey, session);
        if (result.IsRegistered)
            Refresh();

        return result;
    }

    /// <summary>
    /// Creates a session whose initial station may stay unassigned
    /// (<see cref="AtcStation.Unknown"/>) when no trusted station evidence
    /// exists yet (R01.04 automatic admission). The station can be assigned
    /// later through <see cref="TryAssignInitialStation"/>; it is never guessed.
    /// </summary>
    public AtcSessionRegistrationResult AddAircraft(
        string aircraftKey,
        string callsign,
        AtcStation? initialStation)
    {
        if (initialStation is { } station && station != AtcStation.Unknown)
            return AddAircraft(aircraftKey, callsign, station);

        if (string.IsNullOrWhiteSpace(callsign)
            || string.Equals(callsign.Trim(), "未知呼号", StringComparison.Ordinal))
            throw new ArgumentException("必须提供有效呼号。", nameof(callsign));

        var session = new AtcSession(
            new AircraftSnapshot { Callsign = callsign.Trim() },
            eventJournalSink: _eventJournalSink,
            operationalClearanceGate: _clearanceRuntime?.Gate,
            phraseologyLanguage: _phraseologyLanguage,
            phraseologyClearanceAuthority: _clearanceRuntime?.Authority);
        var result = _manager.RegisterSession(aircraftKey, session);
        if (result.IsRegistered)
            Refresh();

        return result;
    }

    /// <summary>
    /// Assigns the initial controller station to a session that is still
    /// unassigned. Returns false when the session is missing or already has
    /// a station, so an existing assignment is never overwritten.
    /// </summary>
    public bool TryAssignInitialStation(string aircraftKey, AtcStation station)
    {
        if (station == AtcStation.Unknown || !Enum.IsDefined(station))
            return false;

        if (!_manager.TryGetSession(aircraftKey, out var session) || session is null)
            return false;

        if (session.ActiveStation != AtcStation.Unknown)
            return false;

        session.SetActiveStation(station);
        Refresh();
        return true;
    }

    /// <summary>
    /// Activates an accepted, explicitly pilot-confirmed flight plan in the
    /// session under the stable aircraft key. No session is created implicitly.
    /// </summary>
    public FlightPlanActivationResult ActivateFlightPlan(string aircraftKey,
        FlightPlanActivationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(aircraftKey)
            || !_manager.TryGetSession(aircraftKey.Trim(), out var session) || session is null)
            return new() { Message = "未找到航空器会话，飞行计划未激活。" };
        var result = session.TryActivateFlightPlan(request);
        if (result.IsAccepted)
        {
            Refresh();
            FlightPlanChanged?.Invoke(
                aircraftKey.Trim(), result.ActivePlan?.Plan.DestinationIcao);
        }
        return result;
    }

    /// <summary>
    /// Creates a first-admission session carrying a trusted initial phase
    /// (R01.04). The initial-state result is checked before registration:
    /// when it is rejected nothing is registered and the rejection is
    /// returned instead of a half-created session. This never records a
    /// SessionRestored event; recovery uses <see cref="RestoreAircraft"/>.
    /// </summary>
    public AtcSessionRegistrationResult AddAircraftWithInitialState(
        string aircraftKey,
        string callsign,
        FlightPhase initialPhase,
        AtcStation? initialStation)
    {
        if (string.IsNullOrWhiteSpace(callsign)
            || string.Equals(callsign.Trim(), "未知呼号", StringComparison.Ordinal))
            throw new ArgumentException("必须提供有效呼号。", nameof(callsign));

        var station = initialStation ?? AtcStation.Unknown;
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = callsign.Trim() },
            eventJournalSink: _eventJournalSink,
            operationalClearanceGate: _clearanceRuntime?.Gate,
            phraseologyLanguage: _phraseologyLanguage,
            phraseologyClearanceAuthority: _clearanceRuntime?.Authority);
        if (!session.TrySetInitialFlightState(initialPhase, station))
        {
            return new AtcSessionRegistrationResult
            {
                Status = AtcSessionRegistrationStatus.AircraftKeyAlreadyRegistered,
                AircraftKey = aircraftKey?.Trim() ?? string.Empty,
                Message = "初始飞行状态无效或会话非全新，未注册会话。"
            };
        }

        var result = _manager.RegisterSession(aircraftKey, session);
        if (result.IsRegistered)
        {
            Refresh();
            FlightPhaseChanged?.Invoke(aircraftKey.Trim(), initialPhase);
        }

        return result;
    }

    /// <summary>
    /// Recreates a session for the same flight after a restart, keeping the
    /// persisted session id, phase and station (R01.04). The caller must
    /// have validated the identity record; a duplicate key is rejected by
    /// the manager without replacing the live session.
    /// </summary>
    public AtcSessionRegistrationResult RestoreAircraft(FlightIdentityRecord identity)
    {
        ArgumentNullException.ThrowIfNull(identity);

        var session = new AtcSession(
            new AircraftSnapshot { Callsign = identity.Callsign.Trim() },
            eventJournalSink: _eventJournalSink,
            operationalClearanceGate: _clearanceRuntime?.Gate,
            phraseologyLanguage: _phraseologyLanguage,
            phraseologyClearanceAuthority: _clearanceRuntime?.Authority,
            restoredSessionId: identity.SessionId);
        if (!session.TryRestoreFlightState(identity.Phase, identity.Station))
            throw new InvalidOperationException("恢复飞行状态失败，未注册会话。");

        var result = _manager.RegisterSession(identity.AircraftKey, session);
        if (result.IsRegistered)
        {
            Refresh();
            FlightPhaseChanged?.Invoke(identity.AircraftKey.Trim(), identity.Phase);
        }

        return result;
    }

    /// <summary>Returns the summary for one aircraft key, or null when absent.</summary>
    /// <summary>
    /// Host-internal access to the live session for tightly scoped readback
    /// control. Callers must not retain the session reference across removal.
    /// </summary>
    internal bool TryGetSession(string aircraftKey, out AtcSession? session) =>
        _manager.TryGetSession(aircraftKey, out session);

    /// <summary>
    /// Returns the confirmed active flight plan of one registered session, if
    /// any. The plan is read-only here; its OFP coordinates remain unvalidated
    /// navigation identity, and consumers must not present them as verified.
    /// </summary>
    public ActiveFlightPlan? GetActiveFlightPlan(string aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey))
            return null;

        return _manager.TryGetSession(aircraftKey.Trim(), out var session)
            ? session?.ActiveFlightPlan
            : null;
    }

    public AtcSessionSummary? GetSummary(string aircraftKey) =>
        Sessions.FirstOrDefault(summary =>
            string.Equals(summary.AircraftKey, aircraftKey?.Trim(), StringComparison.Ordinal));

    /// <summary>
    /// Captures the read-only identity, phase, station and confirmed active plan of
    /// one live session for a trusted clearance data source. No plan is guessed from
    /// an ICAO code and no retired session reference is retained by callers.
    /// </summary>
    public HostClearanceSessionSnapshot? GetClearanceSessionSnapshot(string aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey)
            || !_manager.TryGetSession(aircraftKey.Trim(), out var session)
            || session is null)
            return null;

        var plan = session.ActiveFlightPlan;
        return new HostClearanceSessionSnapshot(
            aircraftKey.Trim(),
            session.SessionId,
            session.Aircraft.Callsign,
            session.ActiveStation,
            session.CurrentFlightPhase,
            plan?.PreviewVersion,
            plan);
    }

    /// <summary>
    /// Finds the live session by its exact session id. The lookup never falls back
    /// to a callsign, airport or older session with the same aircraft key.
    /// </summary>
    public HostClearanceSessionSnapshot? GetClearanceSessionSnapshotBySessionId(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return null;

        foreach (var summary in Sessions)
        {
            if (!string.Equals(summary.SessionId, sessionId, StringComparison.Ordinal))
                continue;

            return GetClearanceSessionSnapshot(summary.AircraftKey);
        }

        return null;
    }

    /// <summary>
    /// Returns the most recent completed controller handoff for capture in the
    /// operator-started flight record. The record carries only the session's
    /// actually observed handoff values; no frequency is inferred.
    /// </summary>
    /// <summary>
    /// Returns the most recent authorized clearance readback verified in the
    /// exact live session. Never infers a scenario from callsign or free text.
    /// </summary>
    public HostClearanceReadback? GetLastCompletedClearanceReadback(string aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey)
            || !_manager.TryGetSession(aircraftKey.Trim(), out var session)
            || session is null
            || session.LastCompletedClearanceReadbackScenario is not { } scenario
            || session.LastCompletedClearanceReadbackApprovalId is not { Length: > 0 } approvalId
            || session.LastCompletedClearanceReadbackAtUtc is not { } verifiedAtUtc)
            return null;

        return new HostClearanceReadback(
            session.SessionId, scenario, approvalId, verifiedAtUtc);
    }

    public ControllerHandoffRecord? GetLatestCompletedHandoff(string aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey)
            || !_manager.TryGetSession(aircraftKey.Trim(), out var session) || session is null)
            return null;

        return session.HandoffHistory.LastOrDefault(
            record => record.Status == ControllerHandoffStatus.Completed);
    }

    public bool RemoveAircraft(string aircraftKey)
    {
        var removed = _manager.TryUnregisterSession(aircraftKey);
        if (removed)
            Refresh();

        return removed;
    }

    /// <summary>
    /// Applies an operator-driven flight-phase transition through the manager so it is
    /// serialized with pilot messages. Use the selected summary's current phase as
    /// <paramref name="expectedCurrentPhase"/> so a stale UI action is rejected.
    /// </summary>
    public FlightPhaseTransitionResult TransitionFlightPhase(
        string aircraftKey,
        FlightPhase expectedCurrentPhase,
        FlightPhase nextPhase)
    {
        var result = _manager.TryTransitionFlightPhase(
            aircraftKey,
            expectedCurrentPhase,
            nextPhase);
        Refresh();
        if (result.IsAccepted)
            FlightPhaseChanged?.Invoke(aircraftKey.Trim(), nextPhase);
        return result;
    }

    /// <summary>Detailed four-level readback evaluation over the session's pending
    /// instruction using the ported evaluator; the existing VerifyReadback state
    /// machine is untouched. Returns null when the aircraft session is unknown.</summary>
    public ReadbackEvaluation? EvaluateReadback(string aircraftKey, string pilotMessage,
        ReadbackStrictness strictness = ReadbackStrictness.Standard)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey)) return null;
        return _manager.TryGetSession(aircraftKey.Trim(), out var session) && session is not null
            ? session.EvaluateReadback(pilotMessage, strictness)
            : null;
    }

    public AtcPilotMessageRoutingResult SendPilotMessageByAircraftKey(
        string aircraftKey,
        string message,
        string? eventId = null)
    {
        CaptureRecognizedRequest(message);
        var result = _manager.ProcessPilotMessage(aircraftKey, message, eventId);
        Refresh();
        return result;
    }

    public AtcPilotMessageRoutingResult SendPilotMessageByCallsign(
        string message,
        string? eventId = null)
    {
        CaptureRecognizedRequest(message);
        var result = _manager.ProcessPilotMessageByCallsign(message, eventId);
        Refresh();
        return result;
    }

    /// <summary>
    /// Sends a message by stable aircraft key with an optional AI candidate provider.
    /// The provider is consulted only for an otherwise unknown intent and never owns session state.
    /// Call from the UI thread; Refresh resumes on the caller's context.
    /// </summary>
    public async Task<AtcPilotMessageRoutingResult> SendPilotMessageByAircraftKeyWithAiCandidateAsync(
        string aircraftKey,
        string message,
        IAiIntentCandidateProvider provider,
        string? eventId = null,
        TimeSpan? providerTimeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        CaptureRecognizedRequest(message);
        Interlocked.Increment(ref _candidateMessagesInFlight);
        try
        {
            var result = await _manager.ProcessPilotMessageWithAiCandidateAsync(
                aircraftKey,
                message, provider, eventId, providerTimeout, cancellationToken);
            Refresh();
            return result;
        }
        finally { Interlocked.Decrement(ref _candidateMessagesInFlight); }
    }

    /// <summary>
    /// Sends a message by unique callsign with an optional AI candidate provider.
    /// Ambiguous or unusable callsigns do not invoke the provider.
    /// </summary>
    public async Task<AtcPilotMessageRoutingResult> SendPilotMessageByCallsignWithAiCandidateAsync(
        string message,
        IAiIntentCandidateProvider provider,
        string? eventId = null,
        TimeSpan? providerTimeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        CaptureRecognizedRequest(message);
        Interlocked.Increment(ref _candidateMessagesInFlight);
        try
        {
            var result = await _manager.ProcessPilotMessageByCallsignWithAiCandidateAsync(
                message, provider, eventId, providerTimeout, cancellationToken);
            Refresh();
            return result;
        }
        finally { Interlocked.Decrement(ref _candidateMessagesInFlight); }
    }

    /// <summary>
    /// Attempts authorized text generation for the actual most recent, deterministically
    /// routed pilot request. Use on the workspace UI thread. This is not a speech or
    /// equipment dispatch API; the default desktop runtime remains fail-closed.
    /// </summary>
    public async Task<HostClearanceAttempt> GenerateCurrentClearancePhraseologyAsync(
        AtcPilotMessageRoutingResult routed,
        CancellationToken cancellationToken = default,
        Func<bool>? isCurrentHostSelection = null)
    {
        ArgumentNullException.ThrowIfNull(routed);
        cancellationToken.ThrowIfCancellationRequested();
        if (!routed.IsProcessed || routed.Response is not { } response
            || routed.AircraftKey is not { } key)
            return new(HostClearanceAttemptStatus.NotApplicable);

        if (response.ClearanceReadbackStatus is not null || response.HandoffReadbackStatus is not null)
            return new(HostClearanceAttemptStatus.NotApplicable);

        var scenario = response.RecognizedIntent switch
        {
            AtcIntent.RequestDepartureClearance => AtcPhraseologyScenario.ClearanceInstruction,
            AtcIntent.RequestPushback => AtcPhraseologyScenario.PushbackInstruction,
            AtcIntent.RequestTaxi => AtcPhraseologyScenario.TaxiInstruction,
            AtcIntent.RequestTakeoff => AtcPhraseologyScenario.TakeoffInstruction,
            AtcIntent.RequestLanding => AtcPhraseologyScenario.LandingInstruction,
            _ => AtcPhraseologyScenario.Unknown
        };
        // The new deterministic template layer currently provides Chinese wording.
        if (scenario == AtcPhraseologyScenario.Unknown
            || response.Language != AtcPhraseologyLanguage.Chinese)
            return new(HostClearanceAttemptStatus.NotApplicable);

        if (!_manager.TryGetSession(key, out var session) || session is null
            || session.History.Count == 0 || !ReferenceEquals(session.History[^1], response)
            || session.EventJournal.LastOrDefault() is not
                { Type: AtcSessionEventType.ControllerResponseGenerated } reply
            || reply.CorrelationId is null)
            return new(HostClearanceAttemptStatus.SessionChanged);
        var pilotEvent = session.EventJournal.LastOrDefault(item =>
            item.Type == AtcSessionEventType.PilotMessageReceived
            && item.CorrelationId == reply.CorrelationId);
        if (pilotEvent?.Text is not { } raw)
            return new(HostClearanceAttemptStatus.SessionChanged);

        // Re-parse the actual recorded call; do not use AI output as a clearance request.
        var parsed = _recognizedFieldParser.Parse(raw, session.Aircraft);
        if (parsed.Intent != response.RecognizedIntent || parsed.UntrustedFields.Count != 0
            || !string.Equals(response.Callsign, session.Aircraft.Callsign,
                StringComparison.OrdinalIgnoreCase))
            return new(HostClearanceAttemptStatus.NotApplicable);

        if (scenario == AtcPhraseologyScenario.ClearanceInstruction)
        {
            if (session.ActiveStation != AtcStation.ClearanceDelivery)
                return new(HostClearanceAttemptStatus.WrongClearanceStation);
            if (session.CurrentFlightPhase != FlightPhase.Parked)
                return new(HostClearanceAttemptStatus.WrongClearancePhase);
            if (session.ActiveFlightPlan is null)
                return new(HostClearanceAttemptStatus.FlightPlanRequired);
        }

        if (response.Station != session.ActiveStation)
            return new(HostClearanceAttemptStatus.NotApplicable);

        if (_clearanceRuntime is not { } runtime)
            return new(HostClearanceAttemptStatus.RuntimeUnavailable);

        if (_clearanceAttempts.TryGetValue(response, out _))
            return new(HostClearanceAttemptStatus.AlreadyAttempted);
        _clearanceAttempts.Add(response, new object());

        var plan = session.ActiveFlightPlan;
        var context = new HostClearanceInstructionContext(key, session.SessionId,
            session.Aircraft.Callsign, session.ActiveStation, session.CurrentFlightPhase,
            plan?.PreviewVersion, parsed.Intent);
        bool CurrentContext() => (isCurrentHostSelection?.Invoke() ?? true)
            && ReferenceEquals(runtime, _clearanceRuntime)
            && _manager.TryGetSession(key, out var current)
            && ReferenceEquals(current, session)
            && session.History.Count > 0 && ReferenceEquals(session.History[^1], response)
            && string.Equals(context.Callsign, session.Aircraft.Callsign, StringComparison.OrdinalIgnoreCase)
            && context.Station == session.ActiveStation && context.Phase == session.CurrentFlightPhase
            && session.PhraseologyLanguage == AtcPhraseologyLanguage.Chinese
            && ReferenceEquals(plan, session.ActiveFlightPlan);
        bool Current() => CurrentContext()
            && session.PendingReadbackInstruction is null && session.ActiveReadbackPlaybackId is null
            && session.PendingHandoffId is null;

        HostClearanceInstructionCandidate? candidate;
        try
        {
            if (!Current())
                return new(HostClearanceAttemptStatus.SessionChanged);
            candidate = runtime.Instructions.GetCandidate(context);
        }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new(HostClearanceAttemptStatus.CandidateUnavailable);
        }

        if (!Current() || !ReferenceEquals(session.EventJournal.LastOrDefault(), reply))
            return new(HostClearanceAttemptStatus.SessionChanged);
        if (candidate is null || !ReferenceEquals(candidate.Context, context)
            || candidate.Fields is not { } fields || fields.Scenario != scenario
            || string.IsNullOrWhiteSpace(candidate.AirportId))
            return new(scenario == AtcPhraseologyScenario.ClearanceInstruction
                ? HostClearanceAttemptStatus.DepartureClearanceDataUnavailable : HostClearanceAttemptStatus.CandidateUnavailable);

        var proposal = new OperationalClearanceProposal
        {
            SessionId = context.SessionId, Callsign = context.Callsign,
            AirportId = candidate.AirportId, Intent = context.Intent,
            RequestedByStation = context.Station,
            Runway = fields.Runway, GroundRouteId = fields.GroundRouteId,
            DepartureClearance = scenario == AtcPhraseologyScenario.ClearanceInstruction
                && context.ActivePlanVersion is long version && fields.Destination is { } destination
                && fields.RouteOrDepartureProcedure is { } route && fields.InitialAltitudeFeet is int altitude
                && fields.Squawk is { } code
                ? new DepartureClearanceValues(version, destination, route, altitude, code) : null
        };
        if (runtime.Instructions is HostOperationalClearanceDataSource productionSource)
            productionSource.BindCandidate(proposal, candidate);
        var request = new AtcPhraseologyTemplateRequest
        {
            Request = parsed with { Callsign = context.Callsign, Station = context.Station },
            Scenario = scenario, ClearanceContext = fields,
            RouteResolution = candidate.RouteResolution,
            CurrentSegmentIndex = candidate.CurrentSegmentIndex
        };

        try
        {
            var result = await session.GenerateApprovedPhraseologyAsync(
                request, proposal, candidate.AirportId, cancellationToken, Current, bindPendingReadback: true);
            if (!CurrentContext())
                return new(HostClearanceAttemptStatus.SessionChanged);
            return result.SafetyNote.IsClearanceAuthorized
                && result.ClearanceApprovalId is { } approvalId
                && session.PendingReadbackInstruction?.ClearanceApprovalId == approvalId
                ? new(HostClearanceAttemptStatus.Generated, result)
                : new(HostClearanceAttemptStatus.Rejected);
        }
        finally
        {
            Refresh();
        }
    }

    /// <summary>Controller-origin landing proposal, not a fabricated pilot call.
    /// The actual final runway is observed from the simulator and must agree
    /// with the independent instruction/evidence source before authorization.</summary>
    internal async Task<HostClearanceAttempt> GenerateAutomaticLandingAsync(string key,
        ActiveFlightPlan plan, SimulatorFinalRunway runway, Func<bool> finalStillCurrent,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!_manager.TryGetSession(key,out var session) || session is null
            || _clearanceRuntime is not { } runtime)
            return new(HostClearanceAttemptStatus.RuntimeUnavailable);
        bool SameContext() => finalStillCurrent() && ReferenceEquals(runtime,_clearanceRuntime)
            && _manager.TryGetSession(key,out var current) && ReferenceEquals(current,session)
            && ReferenceEquals(session.ActiveFlightPlan,plan)
            && session.ActiveStation==AtcStation.Tower && session.CurrentFlightPhase==FlightPhase.Approach
            && session.PhraseologyLanguage==AtcPhraseologyLanguage.Chinese
            && session.PendingHandoffId is null
            && !HasPendingCandidateMessage
            && session.LastCompletedClearanceReadbackScenario!=AtcPhraseologyScenario.LandingInstruction
            && plan.Plan.DestinationIcao==runway.Airport && plan.Plan.PlannedArrivalRunway==runway.Runway;
        bool Current() => SameContext() && session.PendingReadbackInstruction is null
            && session.ActiveReadbackPlaybackId is null;
        if (!Current()) return new(HostClearanceAttemptStatus.NotApplicable);
        var context = new HostClearanceInstructionContext(key,session.SessionId,session.Aircraft.Callsign,
            AtcStation.Tower,FlightPhase.Approach,plan.PreviewVersion,AtcIntent.RequestLanding);
        HostClearanceInstructionCandidate? candidate;
        try { candidate=runtime.Instructions.GetCandidate(context); }
        catch (Exception) { token.ThrowIfCancellationRequested(); return new(HostClearanceAttemptStatus.CandidateUnavailable); }
        if (!Current() || candidate is null || !ReferenceEquals(candidate.Context,context)
            || candidate.Fields is not { Scenario: AtcPhraseologyScenario.LandingInstruction } fields
            || fields.Runway!=runway.Runway || string.IsNullOrWhiteSpace(candidate.AirportId))
            return new(HostClearanceAttemptStatus.CandidateUnavailable);
        var proposal=new OperationalClearanceProposal
        {
            SessionId=context.SessionId,Callsign=context.Callsign,AirportId=candidate.AirportId,
            Intent=AtcIntent.RequestLanding,RequestedByStation=AtcStation.Tower,
            Runway=fields.Runway,GroundRouteId=fields.GroundRouteId
        };
        if (runtime.Instructions is HostOperationalClearanceDataSource productionSource)
            productionSource.BindCandidate(proposal,candidate);
        // AtcRequest here is the formatter's existing clearance-category
        // contract, with no pilot text/history/event. Review is controller-origin.
        var request=new AtcPhraseologyTemplateRequest
        {
            Request=new AtcRequest { Callsign=context.Callsign,Station=AtcStation.Tower,Intent=AtcIntent.RequestLanding },
            Scenario=AtcPhraseologyScenario.LandingInstruction,ClearanceContext=fields,
            RouteResolution=candidate.RouteResolution,CurrentSegmentIndex=candidate.CurrentSegmentIndex
        };
        try
        {
            var result=await session.GenerateApprovedPhraseologyAsync(request,proposal,candidate.AirportId,
                token,Current,bindPendingReadback:true);
            return SameContext() && result.SafetyNote.IsClearanceAuthorized
                && result.ClearanceApprovalId is { } approval
                && session.PendingReadbackInstruction?.ClearanceApprovalId==approval
                ? new(HostClearanceAttemptStatus.Generated,result) : new(HostClearanceAttemptStatus.Rejected);
        }
        finally { Refresh(); }
    }

    /// <summary>Controller-origin descent. The TOD only triggers review, never grants.
    /// The independent source owns the exact target and route segment; no pilot
    /// text or aircraft control command is fabricated.</summary>
    internal async Task<HostClearanceAttempt> GenerateAutomaticDescentAsync(string key,
        ActiveFlightPlan plan, Func<bool> todStillCurrent, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!_manager.TryGetSession(key, out var session) || session is null
            || _clearanceRuntime is not { } runtime)
            return new(HostClearanceAttemptStatus.RuntimeUnavailable);
        bool SameContext() => todStillCurrent() && ReferenceEquals(runtime, _clearanceRuntime)
            && _manager.TryGetSession(key, out var current) && ReferenceEquals(current, session)
            && ReferenceEquals(session.ActiveFlightPlan, plan)
            && session.ActiveStation == AtcStation.Center && session.CurrentFlightPhase == FlightPhase.Cruise
            && session.PhraseologyLanguage == AtcPhraseologyLanguage.Chinese
            && session.PendingHandoffId is null && !HasPendingCandidateMessage
            && session.LastCompletedClearanceReadbackScenario != AtcPhraseologyScenario.CenterInstruction;
        bool Current() => SameContext() && session.PendingReadbackInstruction is null
            && session.ActiveReadbackPlaybackId is null;
        if (!Current()) return new(HostClearanceAttemptStatus.NotApplicable);
        var context = new HostClearanceInstructionContext(key, session.SessionId, session.Aircraft.Callsign,
            AtcStation.Center, FlightPhase.Cruise, plan.PreviewVersion, AtcIntent.ControllerDescent);
        HostClearanceInstructionCandidate? candidate;
        try { candidate = runtime.Instructions.GetCandidate(context); }
        catch (Exception) { token.ThrowIfCancellationRequested(); return new(HostClearanceAttemptStatus.CandidateUnavailable); }
        if (!Current() || candidate is null || !ReferenceEquals(candidate.Context, context)
            || candidate.Fields is not { Scenario: AtcPhraseologyScenario.CenterInstruction,
                AltitudeInstruction: AtcPhraseologyAltitudeInstruction.Descend, AssignedAltitudeFeet: int target } fields
            || candidate.RouteResolution is not { RouteId: { } routeId } route
            || candidate.CurrentSegmentIndex is not int index || string.IsNullOrWhiteSpace(candidate.AirportId))
            return new(HostClearanceAttemptStatus.CandidateUnavailable);
        var values = new DescentClearanceValues(plan.PreviewVersion, routeId, index, target);
        if (!values.IsValid || !values.MatchesRoute(route, index))
            return new(HostClearanceAttemptStatus.CandidateUnavailable);
        var proposal = new OperationalClearanceProposal
        {
            SessionId = context.SessionId, Callsign = context.Callsign, AirportId = candidate.AirportId,
            Intent = AtcIntent.ControllerDescent, RequestedByStation = AtcStation.Center, DescentClearance = values
        };
        if (runtime.Instructions is HostOperationalClearanceDataSource productionSource)
            productionSource.BindCandidate(proposal, candidate);
        var request = new AtcPhraseologyTemplateRequest
        {
            Request = new AtcRequest { Callsign = context.Callsign, Station = AtcStation.Center, Intent = AtcIntent.ControllerDescent },
            Scenario = AtcPhraseologyScenario.CenterInstruction, ClearanceContext = fields,
            RouteResolution = route, CurrentSegmentIndex = index
        };
        try
        {
            var result = await session.GenerateApprovedPhraseologyAsync(request, proposal, candidate.AirportId,
                token, Current, bindPendingReadback: true);
            return SameContext() && result.SafetyNote.IsClearanceAuthorized
                && result.ClearanceApprovalId is { } approval
                && session.PendingReadbackInstruction?.ClearanceApprovalId == approval
                ? new(HostClearanceAttemptStatus.Generated, result) : new(HostClearanceAttemptStatus.Rejected);
        }
        finally { Refresh(); }
    }

    public void Refresh()
    {
        RadioHandoffs?.Refresh();
        var summaries = _manager.GetSessionSummaries();
        // Reconcile in place instead of Clear()+Add: clearing the bound
        // collection drops the UI selection even when the same session is
        // re-added (flight-plan activation lost the selected aircraft).
        // Unchanged summaries keep their instance identity; changed ones are
        // replaced at the same index; order follows the manager.
        for (var i = Sessions.Count - 1; i >= 0; i--)
        {
            if (summaries.All(summary => summary.AircraftKey != Sessions[i].AircraftKey))
                Sessions.RemoveAt(i);
        }
        for (var i = 0; i < summaries.Count; i++)
        {
            var summary = summaries[i];
            var existing = -1;
            for (var j = 0; j < Sessions.Count; j++)
            {
                if (Sessions[j].AircraftKey == summary.AircraftKey)
                {
                    existing = j;
                    break;
                }
            }
            if (existing < 0)
            {
                Sessions.Insert(Math.Min(i, Sessions.Count), summary);
            }
            else
            {
                if (existing != i)
                    Sessions.Move(existing, i);
                if (!Sessions[i].Equals(summary))
                    Sessions[i] = summary;
            }
        }
    }
}
