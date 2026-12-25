using System.Collections.ObjectModel;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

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
    private readonly AtcIntentParser _recognizedFieldParser = new();
    private readonly IAtcSessionEventJournalSink? _eventJournalSink;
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
        AtcPhraseologyLanguage phraseologyLanguage = AtcPhraseologyLanguage.Chinese)
    {
        if (!Enum.IsDefined(phraseologyLanguage))
            throw new ArgumentOutOfRangeException(nameof(phraseologyLanguage));

        _manager = manager ?? new AtcSessionManager();
        _eventJournalSink = eventJournalSink;
        _phraseologyLanguage = phraseologyLanguage;
        Refresh();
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
            phraseologyLanguage: _phraseologyLanguage);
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
            phraseologyLanguage: _phraseologyLanguage);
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
            phraseologyLanguage: _phraseologyLanguage);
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
            phraseologyLanguage: _phraseologyLanguage,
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
    /// Returns the most recent completed controller handoff for capture in the
    /// operator-started flight record. The record carries only the session's
    /// actually observed handoff values; no frequency is inferred.
    /// </summary>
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
        var result = await _manager.ProcessPilotMessageWithAiCandidateAsync(
            aircraftKey,
            message,
            provider,
            eventId,
            providerTimeout,
            cancellationToken);
        Refresh();
        return result;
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
        var result = await _manager.ProcessPilotMessageByCallsignWithAiCandidateAsync(
            message,
            provider,
            eventId,
            providerTimeout,
            cancellationToken);
        Refresh();
        return result;
    }

    public void Refresh()
    {
        var summaries = _manager.GetSessionSummaries();
        Sessions.Clear();
        foreach (var summary in summaries)
            Sessions.Add(summary);
    }
}
