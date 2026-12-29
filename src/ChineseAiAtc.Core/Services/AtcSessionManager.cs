using System.Security.Cryptography;
using System.Text;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Owner of multiple independent aircraft ATC sessions.
/// Routing by a caller-supplied stable aircraft key is authoritative. Callsign routing is
/// allowed only when exactly one registered aircraft matches, so two aircraft with the same
/// callsign can never receive each other's messages.
/// The manager serializes its own operations; callers must not mutate returned sessions
/// concurrently outside the manager.
/// Aircraft keys are trimmed and matched case-sensitively. Callsign matching ignores whitespace
/// and case, and equates recognized Chinese/English/ICAO aliases for the same catalogued airline
/// and flight number. IATA-only prefixes are not used as voice-callsign aliases. Event-ID
/// idempotency always covers at most the most recent 4096 IDs in memory; when constructed with
/// an optional durable store, recent IDs are loaded and new IDs are appended. Persistence
/// failures degrade to in-memory idempotency rather than stopping message routing.
/// </summary>
public sealed class AtcSessionManager
{
    private const int MaximumRememberedEvents = 4096;
    private const int MaximumEventIdLength = 128;
    private const int MaximumSessionIdLength = 128;
    private const int MessageHashLength = 64;

    private readonly IAtcProcessedEventStore? _processedEventStore;
    private AtcProcessedEventPersistenceStatus _processedEventPersistenceStatus;
    private string? _processedEventPersistenceErrorCode;

    private readonly Dictionary<string, AtcSession> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ProcessedEvent> _processedEvents = new(StringComparer.Ordinal);
    private readonly Queue<string> _eventOrder = new();
    private readonly AtcIntentParser _parser = new();
    private readonly object _gate = new();
    private readonly SemaphoreSlim _messageGate = new(1, 1);

    public AtcSessionManager(IAtcProcessedEventStore? processedEventStore = null)
    {
        _processedEventStore = processedEventStore;
        LoadProcessedEvents();
    }

    /// <summary>
    /// Configured durable event-ID store's load/append health. Persistence errors never
    /// stop routing; the manager continues with in-memory idempotency.
    /// </summary>
    public AtcProcessedEventPersistenceStatus ProcessedEventPersistenceStatus
    {
        get
        {
            lock (_gate)
                return _processedEventPersistenceStatus;
        }
    }

    public string? ProcessedEventPersistenceErrorCode
    {
        get
        {
            lock (_gate)
                return _processedEventPersistenceErrorCode;
        }
    }

    /// <summary>
    /// Language for manager-level routing/registration diagnostics. Chinese
    /// by default; switching affects only text generated afterwards.
    /// </summary>
    public AtcPhraseologyLanguage PhraseologyLanguage { get; private set; } =
        AtcPhraseologyLanguage.Chinese;

    private string Msg(string chinese, string english) =>
        PhraseologyLanguage == AtcPhraseologyLanguage.English ? english : chinese;

    private static string Msg(
        AtcPhraseologyLanguage language, string chinese, string english) =>
        language == AtcPhraseologyLanguage.English ? english : chinese;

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
                        ActiveFlightPlanVersion = session.ActiveFlightPlan?.PreviewVersion ?? 0,
                        ActiveFlightPlanOrigin = session.ActiveFlightPlan?.Plan.OriginIcao,
                        ActiveFlightPlanDestination = session.ActiveFlightPlan?.Plan.DestinationIcao,
                        ActiveFlightPlanOriginRecordId = session.ActiveFlightPlan?.Plan.OriginAirportRecordId,
                        ActiveFlightPlanDestinationRecordId = session.ActiveFlightPlan?.Plan.DestinationAirportRecordId,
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
    /// Sessions currently registered with this manager. The Host uses these IDs as the
    /// protected active set during local call-history retention cleanup; copying the IDs
    /// does not expose or mutate the sessions.
    /// </summary>
    public IReadOnlyList<string> GetRegisteredSessionIds()
    {
        lock (_gate)
        {
            return _sessions.Values
                .Select(session => session.SessionId)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(sessionId => sessionId, StringComparer.Ordinal)
                .ToArray();
        }
    }

    /// <summary>
    /// Transitions the phase of one registered aircraft while coordinating with message
    /// processing. The caller must pass the phase it observed so stale Host/UI actions are
    /// rejected instead of silently moving the session from an unexpected state.
    /// A missing aircraft key is reported as <see cref="FlightPhaseTransitionStatus.AircraftNotFound"/>.
    /// </summary>
    public FlightPhaseTransitionResult TryTransitionFlightPhase(
        string aircraftKey,
        FlightPhase expectedCurrentPhase,
        FlightPhase nextPhase)
    {
        var key = NormalizeAircraftKey(aircraftKey);
        _messageGate.Wait();
        try
        {
            lock (_gate)
            {
                if (!_sessions.TryGetValue(key, out var session))
                    return new FlightPhaseTransitionResult
                    {
                        PreviousPhase = FlightPhase.Unknown,
                        RequestedPhase = nextPhase,
                        Status = FlightPhaseTransitionStatus.AircraftNotFound,
                        Message = Msg(
                            "未找到指定的航空器会话，未变更飞行阶段。",
                            "The specified aircraft session was not found; flight phase was not changed.")
                    };

                return session.TryTransitionFlightPhase(expectedCurrentPhase, nextPhase);
            }
        }
        finally
        {
            _messageGate.Release();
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
            PhraseologyLanguage = language;
            foreach (var session in _sessions.Values)
                session.SetPhraseologyLanguage(language);
        }
    }

    private bool _clearanceConfigured;
    private OperationalClearanceGate? _clearanceGate;
    private IAtcPhraseologyClearanceAuthority? _clearanceAuthority;
    private Func<DateTimeOffset>? _clearanceClock;

    // Host composition runs on the workspace thread. Registration uses the same
    // dependencies even for manager sessions admitted after composition.
    public void ConfigureClearanceRuntime(OperationalClearanceGate? gate,
        IAtcPhraseologyClearanceAuthority? authority, Func<DateTimeOffset>? utcNow = null)
    {
        lock (_gate)
        {
            _clearanceConfigured = true;
            _clearanceGate = gate;
            _clearanceAuthority = authority;
            _clearanceClock = utcNow;
            foreach (var session in _sessions.Values)
                session.ConfigureClearanceRuntime(gate, authority, utcNow);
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
                    Msg("该航空器标识已注册，原会话保持不变。", "This aircraft key is already registered; the original session is unchanged."));

            if (_sessions.Values.Any(existing => ReferenceEquals(existing, session)))
                return RegistrationResult(
                    AtcSessionRegistrationStatus.SessionAlreadyRegistered,
                    key,
                    Msg("该会话已注册到其他航空器标识，未重复注册。", "This session is already registered under another aircraft key; not registered again."));

            if (_clearanceConfigured)
                session.ConfigureClearanceRuntime(_clearanceGate, _clearanceAuthority, _clearanceClock);
            _sessions.Add(key, session);
            return RegistrationResult(
                AtcSessionRegistrationStatus.Registered,
                key,
                Msg("航空器会话已注册。", "Aircraft session registered."));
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
    /// bounded in-memory event cache, extended with the optional durable store supplied
    /// to the constructor. A persistence failure degrades to in-memory idempotency.
    /// </summary>
    public AtcPilotMessageRoutingResult ProcessPilotMessage(
        string aircraftKey,
        string message,
        string? eventId = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        var key = NormalizeAircraftKey(aircraftKey);
        var normalizedEventId = NormalizeEventId(eventId);

        _messageGate.Wait();
        try
        {
            lock (_gate)
            {
                var failure = ResolveAircraftKeyTarget(
                    key,
                    message,
                    normalizedEventId,
                    out var session,
                    out _);
                return failure ?? ProcessSessionMessage(session, key, message, normalizedEventId);
            }
        }
        finally
        {
            _messageGate.Release();
        }
    }

    /// <summary>
    /// Routes by stable aircraft key and consults an AI intent provider only when the
    /// deterministic parser cannot identify an intent. The provider is called outside the
    /// manager state lock; validation and final session processing happen under that lock.
    /// </summary>
    public async Task<AtcPilotMessageRoutingResult> ProcessPilotMessageWithAiCandidateAsync(
        string aircraftKey,
        string message,
        IAiIntentCandidateProvider provider,
        string? eventId = null,
        TimeSpan? providerTimeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(provider);
        var key = NormalizeAircraftKey(aircraftKey);
        var normalizedEventId = NormalizeEventId(eventId);
        var timeout = NormalizeProviderTimeout(providerTimeout);
        var providerId = AiIntentCandidateGate.NormalizeProviderId(provider.ProviderId);

        await _messageGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            AtcSession? session = null;
            var needsAi = false;
            long handoffRevision = 0;
            AiIntentCandidateContext? context = null;

            lock (_gate)
            {
                var failure = ResolveAircraftKeyTarget(
                    key,
                    message,
                    normalizedEventId,
                    out var resolved,
                    out var parsed);
                if (failure is not null)
                    return failure;

                session = resolved;
                handoffRevision = session.HostHandoffRevision;
                if (session.HasHostHandoffDialogue || session.PendingReadbackInstruction?.ClearanceApprovalId is not null)
                    return ProcessSessionMessage(session, key, message, normalizedEventId);
                needsAi = parsed.Intent == AtcIntent.Unknown
                    && parsed.UntrustedFields.Count == 0;
                if (needsAi)
                    context = CreateProviderContext(session, message);
            }

            var call = needsAi
                ? await AskProviderAsync(provider, context!, timeout, cancellationToken).ConfigureAwait(false)
                : ProviderCallResult.Empty;

            cancellationToken.ThrowIfCancellationRequested();
            lock (_gate)
            {
                if (!_sessions.TryGetValue(key, out var current)
                    || !ReferenceEquals(current, session))
                    return RouteResult(
                        AtcPilotMessageRoutingStatus.AircraftNotFound,
                        normalizedEventId,
                        Msg("AI 处理期间航空器会话已被移除，未处理该通话。", "The aircraft session was removed during AI processing; the call was not processed."),
                        aircraftKey: key);

                if (session!.HostHandoffRevision != handoffRevision || session.HasHostHandoffDialogue)
                {
                    // A pre-Begin deferred message must not become a readback for a new request,
                    // even if Begin and cancellation both happened during the provider await.
                    if (normalizedEventId is not null) RememberEvent(normalizedEventId, session.SessionId, message);
                    return RouteResult(AtcPilotMessageRoutingStatus.HandoffContextChanged, normalizedEventId,
                        "AI 候选等待期间移交上下文已变化，旧通话未处理，请重新发送。", aircraftKey: key);
                }
                if (session.PendingReadbackInstruction?.ClearanceApprovalId is not null)
                    return ProcessSessionMessage(session, key, message, normalizedEventId);
                var processed = session.ProcessPilotMessageWithAiCandidate(
                    message,
                    call.Candidate,
                    providerId,
                    call.FailureStatus, handoffRevision);
                if (normalizedEventId is not null)
                    RememberEvent(normalizedEventId, session.SessionId, message);

                return AiProcessedResult(session, key, message, normalizedEventId, processed);
            }
        }
        finally
        {
            _messageGate.Release();
        }
    }

    /// <summary>
    /// Routes by spoken callsign and applies the same provider boundary and fallback rules
    /// as the aircraft-key overload. Ambiguous or unusable callsigns never call the provider.
    /// </summary>
    public async Task<AtcPilotMessageRoutingResult> ProcessPilotMessageByCallsignWithAiCandidateAsync(
        string message,
        IAiIntentCandidateProvider provider,
        string? eventId = null,
        TimeSpan? providerTimeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(provider);
        var normalizedEventId = NormalizeEventId(eventId);
        var timeout = NormalizeProviderTimeout(providerTimeout);
        var providerId = AiIntentCandidateGate.NormalizeProviderId(provider.ProviderId);

        await _messageGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            AtcSession? session = null;
            string targetKey = string.Empty;
            var needsAi = false;
            long handoffRevision = 0;
            AiIntentCandidateContext? context = null;

            lock (_gate)
            {
                var failure = ResolveCallsignTarget(
                    message,
                    normalizedEventId,
                    out var resolved,
                    out targetKey,
                    out var parsed);
                if (failure is not null)
                    return failure;

                session = resolved;
                handoffRevision = session.HostHandoffRevision;
                if (session.HasHostHandoffDialogue || session.PendingReadbackInstruction?.ClearanceApprovalId is not null)
                    return ProcessSessionMessage(session, targetKey, message, normalizedEventId);
                needsAi = parsed.Intent == AtcIntent.Unknown
                    && parsed.UntrustedFields.Count == 0;
                if (needsAi)
                    context = CreateProviderContext(session, message);
            }

            var call = needsAi
                ? await AskProviderAsync(provider, context!, timeout, cancellationToken).ConfigureAwait(false)
                : ProviderCallResult.Empty;

            cancellationToken.ThrowIfCancellationRequested();
            lock (_gate)
            {
                if (!_sessions.TryGetValue(targetKey, out var current)
                    || !ReferenceEquals(current, session))
                    return RouteResult(
                        AtcPilotMessageRoutingStatus.AircraftNotFound,
                        normalizedEventId,
                        Msg("AI 处理期间航空器会话已被移除，未处理该通话。", "The aircraft session was removed during AI processing; the call was not processed."));

                if (session!.HostHandoffRevision != handoffRevision || session.HasHostHandoffDialogue)
                {
                    // A pre-Begin deferred message must not become a readback for a new request,
                    // even if Begin and cancellation both happened during the provider await.
                    if (normalizedEventId is not null) RememberEvent(normalizedEventId, session.SessionId, message);
                    return RouteResult(AtcPilotMessageRoutingStatus.HandoffContextChanged, normalizedEventId,
                        "AI 候选等待期间移交上下文已变化，旧通话未处理，请重新发送。", aircraftKey: targetKey);
                }
                if (session.PendingReadbackInstruction?.ClearanceApprovalId is not null)
                    return ProcessSessionMessage(session, targetKey, message, normalizedEventId);
                var processed = session.ProcessPilotMessageWithAiCandidate(
                    message,
                    call.Candidate,
                    providerId,
                    call.FailureStatus, handoffRevision);
                if (normalizedEventId is not null)
                    RememberEvent(normalizedEventId, session.SessionId, message);

                return AiProcessedResult(session, targetKey, message, normalizedEventId, processed);
            }
        }
        finally
        {
            _messageGate.Release();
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

        _messageGate.Wait();
        try
        {
            lock (_gate)
            {
                var failure = ResolveCallsignTarget(
                    message,
                    normalizedEventId,
                    out var session,
                    out var targetKey,
                    out _);
                return failure ?? ProcessSessionMessage(session, targetKey, message, normalizedEventId);
            }
        }
        finally
        {
            _messageGate.Release();
        }
    }

    private AtcPilotMessageRoutingResult? ResolveAircraftKeyTarget(
        string key,
        string message,
        string? normalizedEventId,
        out AtcSession session,
        out AtcRequest parsed)
    {
        session = null!;
        parsed = null!;

        if (!_sessions.TryGetValue(key, out var found))
            return RouteResult(
                AtcPilotMessageRoutingStatus.AircraftNotFound,
                normalizedEventId,
                Msg("未找到指定的航空器会话，未处理该通话。", "The specified aircraft session was not found; the call was not processed."),
                aircraftKey: key);

        var replay = CheckEventReplay(found, key, message, normalizedEventId);
        if (replay is not null)
            return replay;

        parsed = _parser.Parse(message, null);
        if (parsed.UntrustedFields.Contains(AtcParsedField.Callsign))
            return RouteResult(
                AtcPilotMessageRoutingStatus.CallsignNotUsable,
                normalizedEventId,
                Msg("通话中存在冲突或无法唯一识别的呼号，未处理该通话，请重新清晰报告。", "The call contains a conflicting or ambiguous callsign; it was not processed. Report again clearly."),
                aircraftKey: key,
                callsign: null);

        if (!IsUnknownCallsign(parsed.Callsign)
            && !string.Equals(
                NormalizeCallsign(parsed.Callsign),
                NormalizeCallsign(found.Aircraft.Callsign),
                StringComparison.Ordinal))
            return RouteResult(
                AtcPilotMessageRoutingStatus.CallsignMismatch,
                normalizedEventId,
                Msg(found.PhraseologyLanguage, $"通话呼号 {parsed.Callsign} 与指定航空器会话的呼号 {found.Aircraft.Callsign} 不一致，未处理该通话。", $"Call callsign {parsed.Callsign} does not match the specified session callsign {found.Aircraft.Callsign}; the call was not processed."),
                aircraftKey: key,
                callsign: parsed.Callsign);

        session = found;
        return null;
    }

    private AtcPilotMessageRoutingResult? ResolveCallsignTarget(
        string message,
        string? normalizedEventId,
        out AtcSession session,
        out string targetKey,
        out AtcRequest parsed)
    {
        session = null!;
        targetKey = string.Empty;
        parsed = _parser.Parse(message, null);

        if (parsed.UntrustedFields.Contains(AtcParsedField.Callsign)
            || IsUnknownCallsign(parsed.Callsign))
            return RouteResult(
                AtcPilotMessageRoutingStatus.CallsignNotUsable,
                normalizedEventId,
                Msg("通话中未能确定唯一呼号，未处理该通话，请重新清晰报告。", "No unique callsign could be determined from the call; it was not processed. Report again clearly."),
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
                Msg($"未找到呼号为 {parsed.Callsign} 的已注册航空器会话。", $"No registered aircraft session was found for callsign {parsed.Callsign}."),
                callsign: parsed.Callsign);

        if (matches.Length > 1)
            return RouteResult(
                AtcPilotMessageRoutingStatus.AmbiguousCallsign,
                normalizedEventId,
                Msg($"呼号 {parsed.Callsign} 对应多架航空器，无法确定通信对象，未处理该通话。", $"Callsign {parsed.Callsign} matches multiple aircraft; the addressee cannot be determined and the call was not processed."),
                callsign: parsed.Callsign,
                matchingAircraftKeys: matches.Select(pair => pair.Key).ToArray());

        var target = matches[0];
        var replay = CheckEventReplay(target.Value, target.Key, message, normalizedEventId);
        if (replay is not null)
            return replay;

        session = target.Value;
        targetKey = target.Key;
        return null;
    }

    private static AiIntentCandidateContext CreateProviderContext(
        AtcSession session,
        string message) =>
        new()
        {
            PilotMessage = message,
            AircraftCallsign = session.Aircraft.Callsign,
            ActiveStation = session.ActiveStation,
            CurrentFlightPhase = session.CurrentFlightPhase,
            Language = session.PhraseologyLanguage
        };

    private static async Task<ProviderCallResult> AskProviderAsync(
        IAiIntentCandidateProvider provider,
        AiIntentCandidateContext context,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);
        try
        {
            var pending = provider.TryGetCandidateAsync(context, timeoutCts.Token);
            AtcSession.ObserveAbandoned(pending);
            var candidate = await pending
                .WaitAsync(timeoutCts.Token)
                .ConfigureAwait(false);
            return new ProviderCallResult(candidate, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new ProviderCallResult(null, AiIntentCandidateStatus.ProviderTimedOut);
        }
        catch (Exception)
        {
            return new ProviderCallResult(null, AiIntentCandidateStatus.ProviderFailed);
        }
    }

    private static TimeSpan NormalizeProviderTimeout(TimeSpan? providerTimeout)
    {
        var timeout = providerTimeout ?? AiIntentCandidateGate.DefaultProviderTimeout;
        if (timeout <= TimeSpan.Zero || timeout > AiIntentCandidateGate.MaximumProviderTimeout)
            throw new ArgumentOutOfRangeException(
                nameof(providerTimeout),
                "AI candidate timeout must be greater than zero and at most 30 seconds.");
        return timeout;
    }

    private static AtcPilotMessageRoutingResult AiProcessedResult(
        AtcSession session,
        string aircraftKey,
        string message,
        string? eventId,
        AiIntentCandidateProcessingResult processed) =>
        new()
        {
            Status = AtcPilotMessageRoutingStatus.Processed,
            EventId = eventId,
            AircraftKey = aircraftKey,
            Callsign = processed.Response.Callsign,
            Response = processed.Response,
            Message = processed.Response.Text,
            AiIntentCandidateEvaluation = processed.Evaluation
        };

    private AtcPilotMessageRoutingResult? CheckEventReplay(
        AtcSession session,
        string aircraftKey,
        string message,
        string? eventId)
    {
        if (eventId is null || !_processedEvents.TryGetValue(eventId, out var processed))
            return null;

        if (string.Equals(processed.SessionId, session.SessionId, StringComparison.Ordinal)
            && string.Equals(processed.MessageHash, ComputeMessageHash(message), StringComparison.Ordinal))
            return RouteResult(
                AtcPilotMessageRoutingStatus.DuplicateEvent,
                eventId,
                Msg(session.PhraseologyLanguage, "检测到重复事件，未重复处理该通话。", "Duplicate event detected; the call was not processed again."),
                aircraftKey: aircraftKey,
                callsign: session.Aircraft.Callsign);

        return RouteResult(
            AtcPilotMessageRoutingStatus.EventConflict,
            eventId,
            Msg(session.PhraseologyLanguage, "该事件标识已用于其他通话，未处理本次请求。", "This event ID was already used for another call; this request was not processed."),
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
        var messageHash = ComputeMessageHash(message);
        AddProcessedEventInMemory(eventId, sessionId, messageHash);
        if (_processedEventStore is null || _processedEventPersistenceStatus != AtcProcessedEventPersistenceStatus.Healthy)
            return;

        var record = new AtcProcessedEventRecord
        {
            EventId = eventId,
            SessionId = sessionId,
            MessageHash = messageHash,
            RecordedAtUtc = DateTimeOffset.UtcNow
        };
        if (!_processedEventStore.TryAppend(record, out var errorCode))
        {
            _processedEventPersistenceStatus = AtcProcessedEventPersistenceStatus.Degraded;
            _processedEventPersistenceErrorCode = string.IsNullOrWhiteSpace(errorCode)
                ? "APPEND_FAILED"
                : errorCode;
        }
    }

    private void AddProcessedEventInMemory(string eventId, string sessionId, string messageHash)
    {
        _processedEvents[eventId] = new ProcessedEvent(sessionId, messageHash);
        _eventOrder.Enqueue(eventId);
        while (_eventOrder.Count > MaximumRememberedEvents)
            _processedEvents.Remove(_eventOrder.Dequeue());
    }

    private void LoadProcessedEvents()
    {
        if (_processedEventStore is null)
        {
            _processedEventPersistenceStatus = AtcProcessedEventPersistenceStatus.NotConfigured;
            return;
        }

        if (!_processedEventStore.TryLoad(out var records, out var errorCode))
        {
            _processedEventPersistenceStatus = AtcProcessedEventPersistenceStatus.Degraded;
            _processedEventPersistenceErrorCode = string.IsNullOrWhiteSpace(errorCode)
                ? "LOAD_FAILED"
                : errorCode;
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in records)
        {
            if (!IsValidProcessedRecord(record) || !seen.Add(record.EventId))
            {
                _processedEventPersistenceStatus = AtcProcessedEventPersistenceStatus.Degraded;
                _processedEventPersistenceErrorCode = "INVALID_STORE_RECORD";
                return;
            }
        }

        foreach (var record in records)
            AddProcessedEventInMemory(record.EventId, record.SessionId, record.MessageHash);

        _processedEventPersistenceStatus = AtcProcessedEventPersistenceStatus.Healthy;
        _processedEventPersistenceErrorCode = null;
    }

    private static bool IsValidProcessedRecord(AtcProcessedEventRecord record) =>
        !string.IsNullOrWhiteSpace(record.EventId)
        && record.EventId.Length <= MaximumEventIdLength
        && !string.IsNullOrWhiteSpace(record.SessionId)
        && record.SessionId.Length <= MaximumSessionIdLength
        && record.MessageHash.Length == MessageHashLength
        && record.MessageHash.All(Uri.IsHexDigit);

    private static string ComputeMessageHash(string message) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(message)));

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

    private sealed record ProcessedEvent(string SessionId, string MessageHash);
    private sealed record ProviderCallResult(
        AiIntentCandidate? Candidate,
        AiIntentCandidateStatus? FailureStatus)
    {
        public static ProviderCallResult Empty { get; } = new(null, null);
    }
}
