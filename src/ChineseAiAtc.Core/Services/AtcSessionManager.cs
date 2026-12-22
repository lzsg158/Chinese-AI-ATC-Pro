using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// In-memory owner of multiple independent aircraft ATC sessions.
/// Routing by a caller-supplied stable aircraft key is authoritative. Callsign routing is
/// allowed only when exactly one registered aircraft matches, so two aircraft with the same
/// callsign can never receive each other's messages.
/// The manager serializes its own operations; callers must not mutate returned sessions
/// concurrently outside the manager.
/// Aircraft keys are trimmed and matched case-sensitively. Callsign matching ignores whitespace
/// and case, and equates recognized Chinese/English/ICAO aliases for the same catalogued airline
/// and flight number. IATA-only prefixes are not used as voice-callsign aliases. Event-ID
/// idempotency is in memory only, covers at most the most recent 4096 IDs, and does not survive
/// a process restart.
/// </summary>
public sealed class AtcSessionManager
{
    private const int MaximumRememberedEvents = 4096;
    private const int MaximumEventIdLength = 128;

    private readonly Dictionary<string, AtcSession> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ProcessedEvent> _processedEvents = new(StringComparer.Ordinal);
    private readonly Queue<string> _eventOrder = new();
    private readonly AtcIntentParser _parser = new();
    private readonly object _gate = new();

    public int Count
    {
        get
        {
            lock (_gate)
                return _sessions.Count;
        }
    }

    public IReadOnlyList<string> AircraftKeys
    {
        get
        {
            lock (_gate)
                return _sessions.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray();
        }
    }

    public IReadOnlyList<AtcSession> Sessions
    {
        get
        {
            lock (_gate)
                return _sessions
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => pair.Value)
                    .ToArray();
        }
    }

    /// <summary>
    /// Returns immutable, key-ordered summaries while holding the manager lock.
    /// Hosts may bind these values to UI without exposing mutable session collections.
    /// </summary>
    public IReadOnlyList<AtcSessionSummary> GetSessionSummaries()
    {
        lock (_gate)
        {
            return _sessions
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair =>
                {
                    var session = pair.Value;
                    var historyCount = session.History.Count;
                    return new AtcSessionSummary
                    {
                        AircraftKey = pair.Key,
                        SessionId = session.SessionId,
                        Callsign = session.Aircraft.Callsign,
                        ActiveStation = session.ActiveStation,
                        PhraseologyLanguage = session.PhraseologyLanguage,
                        CurrentFlightPhase = session.CurrentFlightPhase,
                        ExpectedNextStation = session.ExpectedNextStation,
                        PendingHandoffStation = session.PendingHandoffStation,
                        HasPendingReadback = session.PendingReadbackInstruction is not null,
                        HistoryCount = historyCount,
                        LastControllerResponse = historyCount == 0 ? null : session.History[^1].Text,
                        EventJournalCount = session.EventJournal.Count,
                        EventJournalPersistenceStatus = session.EventJournalPersistenceStatus,
                        EventJournalPersistenceErrorCode = session.EventJournalPersistenceErrorCode
                    };
                })
                .ToArray();
        }
    }

    /// <summary>
    /// Switches every currently registered session to one deterministic phraseology language.
    /// Existing history is not rewritten. New sessions use the language configured on the
    /// session or workspace that creates them; this method does not persist a global setting.
    /// </summary>
    public void SetPhraseologyLanguage(AtcPhraseologyLanguage language)
    {
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language));

        lock (_gate)
        {
            foreach (var session in _sessions.Values)
                session.SetPhraseologyLanguage(language);
        }
    }

    public AtcSessionRegistrationResult RegisterSession(string aircraftKey, AtcSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var key = NormalizeAircraftKey(aircraftKey);

        lock (_gate)
        {
            if (_sessions.ContainsKey(key))
                return RegistrationResult(
                    AtcSessionRegistrationStatus.AircraftKeyAlreadyRegistered,
                    key,
                    "该航空器标识已注册，原会话保持不变。");

            if (_sessions.Values.Any(existing => ReferenceEquals(existing, session)))
                return RegistrationResult(
                    AtcSessionRegistrationStatus.SessionAlreadyRegistered,
                    key,
                    "该会话已注册到其他航空器标识，未重复注册。");

            _sessions.Add(key, session);
            return RegistrationResult(
                AtcSessionRegistrationStatus.Registered,
                key,
                "航空器会话已注册。");
        }
    }

    public bool TryUnregisterSession(string aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey))
            return false;

        lock (_gate)
            return _sessions.Remove(aircraftKey.Trim());
    }

    public bool TryGetSession(string aircraftKey, out AtcSession? session)
    {
        session = null;
        if (string.IsNullOrWhiteSpace(aircraftKey))
            return false;

        lock (_gate)
            return _sessions.TryGetValue(aircraftKey.Trim(), out session);
    }

    /// <summary>
    /// Routes by stable flight/aircraft key. If the message contains a callsign, it must match
    /// the target session. A missing callsign may fall back to the session's own callsign.
    /// A supplied event ID makes the operation idempotent within this manager instance's
    /// bounded in-memory event cache; it is not durable across restarts.
    /// </summary>
    public AtcPilotMessageRoutingResult ProcessPilotMessage(
        string aircraftKey,
        string message,
        string? eventId = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        var key = NormalizeAircraftKey(aircraftKey);
        var normalizedEventId = NormalizeEventId(eventId);

        lock (_gate)
        {
            if (!_sessions.TryGetValue(key, out var session))
                return RouteResult(
                    AtcPilotMessageRoutingStatus.AircraftNotFound,
                    normalizedEventId,
                    "未找到指定的航空器会话，未处理该通话。",
                    aircraftKey: key);

            var replay = CheckEventReplay(session, key, message, normalizedEventId);
            if (replay is not null)
                return replay;

            var parsed = _parser.Parse(message, null);
            if (parsed.UntrustedFields.Contains(AtcParsedField.Callsign))
                return RouteResult(
                    AtcPilotMessageRoutingStatus.CallsignNotUsable,
                    normalizedEventId,
                    "通话中存在冲突或无法唯一识别的呼号，未处理该通话，请重新清晰报告。",
                    aircraftKey: key,
                    callsign: null);

            if (!IsUnknownCallsign(parsed.Callsign)
                && !string.Equals(
                    NormalizeCallsign(parsed.Callsign),
                    NormalizeCallsign(session.Aircraft.Callsign),
                    StringComparison.Ordinal))
                return RouteResult(
                    AtcPilotMessageRoutingStatus.CallsignMismatch,
                    normalizedEventId,
                    $"通话呼号 {parsed.Callsign} 与指定航空器会话的呼号 {session.Aircraft.Callsign} 不一致，未处理该通话。",
                    aircraftKey: key,
                    callsign: parsed.Callsign);

            return ProcessSessionMessage(session, key, message, normalizedEventId);
        }
    }

    /// <summary>
    /// Routes a radio message by its spoken callsign. If no callsign can be determined,
    /// or more than one aircraft has that callsign, no session is modified.
    /// </summary>
    public AtcPilotMessageRoutingResult ProcessPilotMessageByCallsign(
        string message,
        string? eventId = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        var normalizedEventId = NormalizeEventId(eventId);

        lock (_gate)
        {
            var parsed = _parser.Parse(message, null);
            if (parsed.UntrustedFields.Contains(AtcParsedField.Callsign)
                || IsUnknownCallsign(parsed.Callsign))
                return RouteResult(
                    AtcPilotMessageRoutingStatus.CallsignNotUsable,
                    normalizedEventId,
                    "通话中未能确定唯一呼号，未处理该通话，请重新清晰报告。",
                    callsign: IsUnknownCallsign(parsed.Callsign) ? null : parsed.Callsign);

            var normalizedCallsign = NormalizeCallsign(parsed.Callsign);
            var matches = _sessions
                .Where(pair => string.Equals(
                    NormalizeCallsign(pair.Value.Aircraft.Callsign),
                    normalizedCallsign,
                    StringComparison.Ordinal))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToArray();

            if (matches.Length == 0)
                return RouteResult(
                    AtcPilotMessageRoutingStatus.AircraftNotFound,
                    normalizedEventId,
                    $"未找到呼号为 {parsed.Callsign} 的已注册航空器会话。",
                    callsign: parsed.Callsign);

            if (matches.Length > 1)
                return RouteResult(
                    AtcPilotMessageRoutingStatus.AmbiguousCallsign,
                    normalizedEventId,
                    $"呼号 {parsed.Callsign} 对应多架航空器，无法确定通信对象，未处理该通话。",
                    callsign: parsed.Callsign,
                    matchingAircraftKeys: matches.Select(pair => pair.Key).ToArray());

            var target = matches[0];
            var replay = CheckEventReplay(target.Value, target.Key, message, normalizedEventId);
            if (replay is not null)
                return replay;

            return ProcessSessionMessage(
                target.Value,
                target.Key,
                message,
                normalizedEventId);
        }
    }

    private AtcPilotMessageRoutingResult? CheckEventReplay(
        AtcSession session,
        string aircraftKey,
        string message,
        string? eventId)
    {
        if (eventId is null || !_processedEvents.TryGetValue(eventId, out var processed))
            return null;

        if (string.Equals(processed.SessionId, session.SessionId, StringComparison.Ordinal)
            && string.Equals(processed.Message, message, StringComparison.Ordinal))
            return RouteResult(
                AtcPilotMessageRoutingStatus.DuplicateEvent,
                eventId,
                "检测到重复事件，未重复处理该通话。",
                aircraftKey: aircraftKey,
                callsign: session.Aircraft.Callsign);

        return RouteResult(
            AtcPilotMessageRoutingStatus.EventConflict,
            eventId,
            "该事件标识已用于其他通话，未处理本次请求。",
            aircraftKey: aircraftKey,
            callsign: session.Aircraft.Callsign);
    }

    private AtcPilotMessageRoutingResult ProcessSessionMessage(
        AtcSession session,
        string aircraftKey,
        string message,
        string? eventId)
    {
        var response = session.ProcessPilotMessage(message);
        if (eventId is not null)
            RememberEvent(eventId, session.SessionId, message);

        return new AtcPilotMessageRoutingResult
        {
            Status = AtcPilotMessageRoutingStatus.Processed,
            EventId = eventId,
            AircraftKey = aircraftKey,
            Callsign = response.Callsign,
            Response = response,
            Message = response.Text
        };
    }

    private void RememberEvent(string eventId, string sessionId, string message)
    {
        _processedEvents.Add(eventId, new ProcessedEvent(sessionId, message));
        _eventOrder.Enqueue(eventId);
        while (_eventOrder.Count > MaximumRememberedEvents)
            _processedEvents.Remove(_eventOrder.Dequeue());
    }

    private static string NormalizeAircraftKey(string aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey))
            throw new ArgumentException("A non-empty aircraft key is required.", nameof(aircraftKey));

        return aircraftKey.Trim();
    }

    private static string? NormalizeEventId(string? eventId)
    {
        if (eventId is null)
            return null;

        if (string.IsNullOrWhiteSpace(eventId) || eventId.Length > MaximumEventIdLength)
            throw new ArgumentException(
                $"An event ID must contain 1 to {MaximumEventIdLength} non-whitespace characters.",
                nameof(eventId));

        return eventId;
    }

    private static bool IsUnknownCallsign(string? callsign) =>
        string.IsNullOrWhiteSpace(callsign)
        || string.Equals(callsign.Trim(), "未知呼号", StringComparison.Ordinal);

    private static string NormalizeCallsign(string? callsign)
    {
        if (AirlineCallsignCatalog.TryNormalizeCallsign(callsign, out var canonical))
            return canonical;

        return string.Concat((callsign ?? string.Empty)
                .Where(character => !char.IsWhiteSpace(character)))
            .ToUpperInvariant();
    }

    private static AtcSessionRegistrationResult RegistrationResult(
        AtcSessionRegistrationStatus status,
        string aircraftKey,
        string message) =>
        new()
        {
            Status = status,
            AircraftKey = aircraftKey,
            Message = message
        };

    private static AtcPilotMessageRoutingResult RouteResult(
        AtcPilotMessageRoutingStatus status,
        string? eventId,
        string message,
        string? aircraftKey = null,
        string? callsign = null,
        IReadOnlyList<string>? matchingAircraftKeys = null) =>
        new()
        {
            Status = status,
            EventId = eventId,
            AircraftKey = aircraftKey,
            Callsign = callsign,
            Message = message,
            MatchingAircraftKeys = matchingAircraftKeys ?? Array.Empty<string>()
        };

    private sealed record ProcessedEvent(string SessionId, string Message);
}
