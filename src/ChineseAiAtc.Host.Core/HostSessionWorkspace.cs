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
