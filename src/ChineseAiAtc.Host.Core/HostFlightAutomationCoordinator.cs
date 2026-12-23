using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// R01.04 host automation: automatic telemetry flight-phase application,
/// automatic traffic admission, trusted initial-station assignment and
/// cross-process flight identity persistence/recovery.
///
/// Safety rules, in order: the pilot/operator has the highest control
/// authority (a manual phase change holds off automation, and automation
/// can be switched off); only trusted observations admit sessions or move
/// phases; inference suggestions are applied through the normal session
/// transition path and rejections only record an audit event; unknown
/// phase/airport evidence leaves the station unassigned instead of guessing;
/// identity recovery fails closed on corruption or conflict.
///
/// Use on the host UI thread, like <see cref="HostSessionWorkspace"/>.
/// </summary>
public sealed class HostFlightAutomationCoordinator
{
    private const int MaxAuditEvents = 512;

    private readonly HostSessionWorkspace _workspace;
    private readonly HostFlightAutomationOptions _options;
    private readonly InitialStationAssignmentService _stationResolver;
    private readonly FlightIdentityJournalFileStore? _identityStore;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Dictionary<string, AircraftAutomationState> _states =
        new(StringComparer.Ordinal);
    private readonly List<FlightAutomationAuditEvent> _audit = [];
    private Guid? _userProcessInstance;
    private ulong? _userFlightSequence;

    public HostFlightAutomationCoordinator(
        HostSessionWorkspace workspace,
        HostFlightAutomationOptions? options = null,
        FrequencyPlanCatalog? frequencyPlan = null,
        FlightIdentityJournalFileStore? identityStore = null,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _options = options ?? new HostFlightAutomationOptions();
        _options.Validate();
        _stationResolver = new InitialStationAssignmentService(frequencyPlan);
        _identityStore = identityStore;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        AutoPhaseEnabled = _options.AutoPhaseEnabled;
    }

    /// <summary>Master switch; turning it off stops all automatic phase changes.</summary>
    public bool AutoPhaseEnabled { get; private set; }

    /// <summary>Bounded audit trail of automation decisions, oldest first.</summary>
    public IReadOnlyList<FlightAutomationAuditEvent> AuditEvents => _audit.ToArray();

    public int AutoAdmittedCount => _states.Values.Count(state => state.AutoAdmitted);

    /// <summary>
    /// Switches automatic phase application globally or for one aircraft.
    /// Re-enabling clears any manual-override hold for the affected scope.
    /// </summary>
    public void SetAutoPhaseEnabled(bool enabled, string? aircraftKey = null)
    {
        if (aircraftKey is null)
        {
            AutoPhaseEnabled = enabled;
            if (enabled)
            {
                foreach (var existing in _states.Values)
                    existing.ManualHoldUntil = null;
            }

            return;
        }

        var state = StateFor(aircraftKey.Trim());
        state.AutoPhaseOverride = enabled;
        if (enabled)
        {
            state.ManualHoldUntil = null;
            state.Inference.Reset();
        }
    }

    /// <summary>
    /// Operator/pilot manual phase change through the normal transition path.
    /// An accepted manual change holds off automation for the configured
    /// duration so automation never immediately overrides the human.
    /// </summary>
    public FlightPhaseTransitionResult TransitionFlightPhaseManually(
        string aircraftKey,
        FlightPhase expectedCurrentPhase,
        FlightPhase nextPhase)
    {
        var key = aircraftKey.Trim();
        var result = _workspace.TransitionFlightPhase(key, expectedCurrentPhase, nextPhase);
        if (result.IsAccepted)
        {
            var state = StateFor(key);
            state.Inference.Reset();
            state.ManualHoldUntil = _options.ManualOverrideHoldDuration > TimeSpan.Zero
                ? _clock() + _options.ManualOverrideHoldDuration
                : null;
            Audit(key, "ManualHold", result.Message);
            PersistIdentity(key, state.AirportRecordId);
        }

        return result;
    }

    /// <summary>
    /// Feeds one telemetry snapshot to phase inference and applies a
    /// confirmed suggestion through the session transition path. Rejected,
    /// stale, insufficient or illegal inference only records an audit event.
    /// </summary>
    public AutomaticPhaseApplicationResult ApplyTelemetryPhase(
        string aircraftKey,
        AircraftSnapshot snapshot,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator,
        TelemetryFlightPhaseContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var key = aircraftKey.Trim();
        var summary = _workspace.GetSummary(key);
        if (summary is null)
        {
            return PhaseResult(
                AutomaticPhaseApplicationStatus.SessionNotFound, key,
                FlightPhase.Unknown, FlightPhase.Unknown,
                "未找到航空器会话，自动阶段未应用。");
        }

        var current = summary.CurrentFlightPhase;
        var state = StateFor(key);

        if (!IsTrusted(trust))
        {
            Audit(key, "PhaseRejected", "遥测来源不可信，自动阶段未应用。");
            return PhaseResult(
                AutomaticPhaseApplicationStatus.UntrustedSource, key, current, current,
                "遥测来源不可信，自动阶段未应用。");
        }

        if (!(state.AutoPhaseOverride ?? AutoPhaseEnabled))
        {
            return PhaseResult(
                AutomaticPhaseApplicationStatus.Disabled, key, current, current,
                "自动阶段应用已关闭，保持当前阶段。");
        }

        var now = _clock();
        if (state.ManualHoldUntil is { } holdUntil && now < holdUntil)
        {
            Audit(key, "ManualHold", $"手动覆盖保持中，自动阶段暂停至 {holdUntil:HH:mm:ss}。");
            return PhaseResult(
                AutomaticPhaseApplicationStatus.ManualOverrideHold, key, current, current,
                "手动切换后自动阶段保持暂停，不覆盖人工决定。",
                manualHoldUntil: holdUntil);
        }

        state.ManualHoldUntil = null;
        var inference = state.Inference.Infer(
            current, snapshot, context, _workspace.PhraseologyLanguage);

        if (!inference.ShouldTransition)
        {
            var status = inference.Status switch
            {
                TelemetryPhaseInferenceStatus.NoChange =>
                    AutomaticPhaseApplicationStatus.NoChange,
                TelemetryPhaseInferenceStatus.Debouncing =>
                    AutomaticPhaseApplicationStatus.Debouncing,
                _ => AutomaticPhaseApplicationStatus.InferenceRejected
            };
            if (status == AutomaticPhaseApplicationStatus.InferenceRejected)
                Audit(key, "PhaseRejected", inference.Message);
            return PhaseResult(status, key, current, current, inference.Message, inference);
        }

        var transition = _workspace.TransitionFlightPhase(
            key, current, inference.InferredPhase);
        if (!transition.IsAccepted)
        {
            Audit(key, "PhaseRejected", transition.Message);
            return PhaseResult(
                AutomaticPhaseApplicationStatus.TransitionRejected, key,
                current, _workspace.GetSummary(key)?.CurrentFlightPhase ?? current,
                transition.Message, inference, transition);
        }

        Audit(key, "PhaseApplied", transition.Message);
        PersistIdentity(key, state.AirportRecordId);
        return PhaseResult(
            AutomaticPhaseApplicationStatus.Applied, key, current, inference.InferredPhase,
            transition.Message, inference, transition);
    }

    /// <summary>
    /// Automatically admits one aircraft from trusted telemetry. Untrusted
    /// sources, invalid/ambiguous callsigns, duplicate keys and capacity
    /// overflow are rejected with an audit event and create nothing.
    /// </summary>
    public TrafficAdmissionResult Admit(TrafficAdmissionCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var key = candidate.AircraftKey?.Trim() ?? string.Empty;

        TrafficAdmissionResult Reject(TrafficAdmissionStatus status, string message)
        {
            Audit(key, "AdmissionRejected", message);
            return new TrafficAdmissionResult
            {
                Status = status,
                AircraftKey = key,
                Callsign = candidate.Callsign,
                Message = message
            };
        }

        if (key.Length == 0)
            return Reject(TrafficAdmissionStatus.RejectedInvalidCandidate,
                "航空器标识为空，不能自动准入。");

        if (!IsTrusted(candidate.Trust))
            return Reject(TrafficAdmissionStatus.RejectedUntrustedSource,
                "观测来源不可信，不自动建会话。");

        var callsign = candidate.Callsign?.Trim();
        if (string.IsNullOrWhiteSpace(callsign)
            || callsign.Length > 32
            || string.Equals(callsign, "未知呼号", StringComparison.Ordinal)
            || !callsign.All(character => character is >= ' ' and <= '~'))
            return Reject(TrafficAdmissionStatus.RejectedInvalidCallsign,
                "呼号无效或不可信，不自动建会话。");

        var existing = _workspace.GetSummary(key);
        if (existing is not null)
        {
            if (_states.TryGetValue(key, out var owned) && owned.AutoAdmitted
                && string.Equals(
                    NormalizeCallsign(existing.Callsign),
                    NormalizeCallsign(callsign),
                    StringComparison.Ordinal))
            {
                return new TrafficAdmissionResult
                {
                    Status = TrafficAdmissionStatus.AlreadyAdmitted,
                    AircraftKey = key,
                    Callsign = existing.Callsign,
                    FlightId = owned.FlightId,
                    Phase = existing.CurrentFlightPhase,
                    Message = "该航空器已自动准入，会话保持不变。"
                };
            }

            return Reject(TrafficAdmissionStatus.RejectedDuplicateKey,
                "航空器标识已被占用，不覆盖现有会话。");
        }

        var normalized = NormalizeCallsign(callsign);
        if (_workspace.Sessions.Any(summary =>
                string.Equals(
                    NormalizeCallsign(summary.Callsign), normalized, StringComparison.Ordinal)))
            return Reject(TrafficAdmissionStatus.RejectedAmbiguousCallsign,
                "已有同呼号会话，自动准入会造成歧义，已拒绝。");

        if (AutoAdmittedCount >= _options.MaxAutoAdmittedSessions)
            return Reject(TrafficAdmissionStatus.RejectedCapacityReached,
                "自动准入会话数已达上限，已拒绝新准入。");

        var phase = candidate.TrustedPhase is { } trusted && Enum.IsDefined(trusted)
            ? trusted
            : DeriveConservativePhase(candidate.Snapshot);
        var assignment = _stationResolver.Resolve(
            phase, candidate.AirportRecordId, _workspace.PhraseologyLanguage);
        var station = assignment.IsAssigned
            ? assignment.Station
            : candidate.OperatorInitialStation is { } operatorStation
                && operatorStation != AtcStation.Unknown
                && Enum.IsDefined(operatorStation)
                    ? operatorStation
                    : (AtcStation?)null;

        // First admission sets the trusted initial phase directly and the
        // registration result is checked; a rejected initial state creates
        // nothing. This is not a recovery and never records SessionRestored.
        var registration = phase != FlightPhase.Unknown
            ? _workspace.AddAircraftWithInitialState(key, callsign, phase, station)
            : _workspace.AddAircraft(key, callsign, station);
        if (!registration.IsRegistered)
            return Reject(TrafficAdmissionStatus.RejectedDuplicateKey, registration.Message);

        var state = StateFor(key);
        state.AutoAdmitted = true;
        state.FlightId ??= Guid.NewGuid().ToString("N");
        state.AirportRecordId = candidate.AirportRecordId?.Trim();
        Audit(key, "Admitted",
            $"已自动准入 {callsign}，阶段 {phase}，{assignment.Message}");
        if (!assignment.IsAssigned)
            Audit(key, "StationUnassigned", assignment.Message);
        PersistIdentity(key, state.AirportRecordId);

        return new TrafficAdmissionResult
        {
            Status = TrafficAdmissionStatus.Admitted,
            AircraftKey = key,
            Callsign = callsign,
            FlightId = state.FlightId,
            Phase = _workspace.GetSummary(key)?.CurrentFlightPhase ?? phase,
            StationAssignment = assignment,
            Message = $"已自动准入 {callsign}。{assignment.Message}"
        };
    }

    /// <summary>
    /// Builds an admission candidate from one target of a complete Bridge
    /// traffic snapshot. Incomplete snapshots are untrusted by construction.
    /// </summary>
    public TrafficAdmissionResult AdmitTrafficTarget(
        BridgeTrafficObservation traffic,
        BridgeTrafficTarget target,
        string? airportRecordId = null)
    {
        ArgumentNullException.ThrowIfNull(traffic);
        ArgumentNullException.ThrowIfNull(target);

        var inSnapshot = traffic.IsComplete
            && target.TrafficToken != 0
            && traffic.Targets.Any(candidate =>
                candidate.TrafficToken == target.TrafficToken
                && candidate.ObjectId == target.ObjectId);

        return Admit(new TrafficAdmissionCandidate
        {
            AircraftKey = BridgeTrafficSessionTracker.CreateSessionKey(
                traffic.ProcessInstance, target.TrafficToken),
            Callsign = target.Callsign,
            Trust = inSnapshot
                ? AircraftObservationTrust.TrustedSimulator
                : AircraftObservationTrust.Untrusted,
            Snapshot = new AircraftSnapshot
            {
                Callsign = target.Callsign ?? string.Empty,
                Latitude = target.Latitude,
                Longitude = target.Longitude,
                AltitudeFeet = target.AltitudeFt,
                GroundSpeedKnots = target.GroundSpeedKnots,
                HeadingDegrees = target.HeadingDegreesTrue,
                VerticalSpeedFpm = target.VerticalSpeedFpm,
                IsOnGround = target.OnGround,
                Timestamp = _clock()
            },
            AirportRecordId = airportRecordId,
            HeightAboveGroundFeet = double.IsFinite(target.AglFt) ? target.AglFt : null
        });
    }

    /// <summary>
    /// Resolves and assigns the trusted initial station for an existing
    /// unassigned session. Unassigned results keep the station unknown.
    /// </summary>
    public InitialStationAssignment AssignInitialStation(
        string aircraftKey,
        FlightPhase phase,
        string? airportRecordId)
    {
        var key = aircraftKey.Trim();
        var assignment = _stationResolver.Resolve(
            phase, airportRecordId, _workspace.PhraseologyLanguage);
        if (assignment.IsAssigned
            && _workspace.TryAssignInitialStation(key, assignment.Station))
        {
            Audit(key, "StationAssigned", assignment.Message);
            var state = StateFor(key);
            state.AirportRecordId = airportRecordId?.Trim();
            PersistIdentity(key, state.AirportRecordId);
        }
        else if (!assignment.IsAssigned)
        {
            Audit(key, "StationUnassigned", assignment.Message);
        }

        return assignment;
    }

    /// <summary>
    /// Real product entry for user-aircraft Bridge telemetry (R01.04):
    /// validates identity, recovers the persisted session after a restart
    /// when the callsign matches, otherwise auto-admits, then feeds the
    /// sample to automatic phase application. Identity changes replace the
    /// session; malformed or paused telemetry changes nothing.
    /// </summary>
    public HostUserTelemetryObservationResult ObserveUserTelemetry(
        BridgeTelemetryObservation? telemetry,
        AtcStation? operatorInitialStation = null,
        string? airportRecordId = null)
    {
        const string key = BridgeUserAircraftSessionTracker.AircraftKey;
        if (telemetry is null
            || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var sequence)
            || !BridgeTelemetryIdentity.TryReadCallsign(telemetry.Json, out var callsign)
            || !BridgeTelemetrySnapshotParser.TryParse(
                telemetry.Json, callsign, _clock(), out var snapshot, out var aglFeet))
        {
            return new HostUserTelemetryObservationResult
            {
                SessionActive = _workspace.GetSummary(key) is not null,
                Callsign = _workspace.GetSummary(key)?.Callsign,
                Message = "本机遥测无效或已暂停，未改变会话与阶段。"
            };
        }

        var changed = false;
        var identityChanged = _userProcessInstance is { } process
            && (process != telemetry.ProcessInstance || _userFlightSequence != sequence);
        var live = _workspace.GetSummary(key);
        if (live is not null
            && (identityChanged
                || !string.Equals(
                    NormalizeCallsign(live.Callsign), NormalizeCallsign(callsign),
                    StringComparison.Ordinal)))
        {
            PersistIdentity(key);
            _workspace.RemoveAircraft(key);
            _states.Remove(key);
            live = null;
            changed = true;
            Audit(key, "IdentityChanged", "本机飞行身份变化，已移除旧会话。");
        }

        _userProcessInstance = telemetry.ProcessInstance;
        _userFlightSequence = sequence;

        if (live is null)
        {
            // Restart recovery only when the persisted identity is the same
            // callsign; a different callsign is a new flight, admitted fresh.
            var recovered = false;
            if (_identityStore is not null)
            {
                var lookup = _identityStore.LookupByAircraftKey(
                    key, _workspace.PhraseologyLanguage);
                if (lookup.Status == FlightIdentityLookupStatus.Found
                    && string.Equals(
                        NormalizeCallsign(lookup.Record!.Callsign),
                        NormalizeCallsign(callsign), StringComparison.Ordinal))
                {
                    recovered = RecoverSession(key).IsRecovered;
                    changed |= recovered;
                }
            }

            if (!recovered)
            {
                var admission = Admit(new TrafficAdmissionCandidate
                {
                    AircraftKey = key,
                    Callsign = callsign,
                    Trust = AircraftObservationTrust.TrustedSimulator,
                    Snapshot = snapshot,
                    AirportRecordId = airportRecordId,
                    HeightAboveGroundFeet = aglFeet,
                    OperatorInitialStation = operatorInitialStation
                });
                if (admission.Status is not (TrafficAdmissionStatus.Admitted
                    or TrafficAdmissionStatus.AlreadyAdmitted))
                {
                    return new HostUserTelemetryObservationResult
                    {
                        Message = admission.Message
                    };
                }

                changed = true;
            }
        }

        var phaseResult = ApplyTelemetryPhase(
            key, snapshot, AircraftObservationTrust.TrustedSimulator,
            new TelemetryFlightPhaseContext { HeightAboveGroundFeet = aglFeet });
        return new HostUserTelemetryObservationResult
        {
            SessionActive = true,
            SessionChanged = changed,
            Callsign = callsign,
            PhaseResult = phaseResult,
            Message = phaseResult.Message
        };
    }

    /// <summary>
    /// Real product entry for a complete Bridge traffic snapshot (R01.04):
    /// auto-admits every target, feeds each sample to automatic phase
    /// application, and removes auto-admitted traffic sessions absent from
    /// the complete snapshot. Incomplete snapshots change nothing.
    /// </summary>
    public HostTrafficObservationResult ObserveTraffic(
        BridgeTrafficObservation? traffic,
        string? airportRecordId = null)
    {
        if (traffic is null || !traffic.IsComplete)
        {
            return new HostTrafficObservationResult
            {
                Message = "交通快照不完整，未准入也未移除任何会话。"
            };
        }

        var admitted = 0;
        var rejected = 0;
        var activeKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in traffic.Targets)
        {
            if (target.TrafficToken == 0)
            {
                rejected++;
                continue;
            }

            var key = BridgeTrafficSessionTracker.CreateSessionKey(
                traffic.ProcessInstance, target.TrafficToken);
            activeKeys.Add(key);
            var admission = AdmitTrafficTarget(traffic, target, airportRecordId);
            if (admission.Status is TrafficAdmissionStatus.Admitted
                or TrafficAdmissionStatus.AlreadyAdmitted)
            {
                admitted++;
                ApplyTelemetryPhase(
                    key,
                    new AircraftSnapshot
                    {
                        Callsign = target.Callsign ?? string.Empty,
                        Latitude = target.Latitude,
                        Longitude = target.Longitude,
                        AltitudeFeet = target.AltitudeFt,
                        GroundSpeedKnots = target.GroundSpeedKnots,
                        HeadingDegrees = target.HeadingDegreesTrue,
                        VerticalSpeedFpm = target.VerticalSpeedFpm,
                        IsOnGround = target.OnGround,
                        Timestamp = _clock()
                    },
                    AircraftObservationTrust.TrustedSimulator,
                    new TelemetryFlightPhaseContext
                    {
                        HeightAboveGroundFeet =
                            double.IsFinite(target.AglFt) ? target.AglFt : null
                    });
            }
            else
            {
                rejected++;
            }
        }

        var removed = 0;
        foreach (var pair in _states.ToArray())
        {
            if (!pair.Value.AutoAdmitted
                || !pair.Key.StartsWith(
                    BridgeTrafficSessionTracker.AircraftKeyPrefix, StringComparison.Ordinal)
                || activeKeys.Contains(pair.Key))
                continue;

            if (_workspace.RemoveAircraft(pair.Key))
                removed++;
            _states.Remove(pair.Key);
        }

        return new HostTrafficObservationResult
        {
            AdmittedCount = admitted,
            RemovedCount = removed,
            RejectedCount = rejected,
            Message = $"完整交通快照：准入 {admitted}，移除缺席 {removed}，拒绝 {rejected}。"
        };
    }

    /// <summary>
    /// Removes every auto-admitted session (Bridge disconnect or process
    /// change), persisting identities first so a reconnect can recover the
    /// same flight. Operator-created sessions are untouched.
    /// </summary>
    public int ClearAutoAdmittedSessions()
    {
        var removed = 0;
        foreach (var pair in _states.ToArray())
        {
            if (!pair.Value.AutoAdmitted)
                continue;

            PersistIdentity(pair.Key);
            if (_workspace.RemoveAircraft(pair.Key))
                removed++;
            _states.Remove(pair.Key);
        }

        _userProcessInstance = null;
        _userFlightSequence = null;
        return removed;
    }

    /// <summary>Drops automation state for a session the operator removed.</summary>
    public void ForgetSession(string aircraftKey) =>
        _states.Remove(aircraftKey.Trim());

    /// <summary>
    /// Persists the current identity (flight id, session id, callsign, phase,
    /// station) so a restart can restore the same flight. Returns false when
    /// no identity store is configured or the session does not exist.
    /// </summary>
    public bool PersistIdentity(string aircraftKey, string? airportRecordId = null)
    {
        if (_identityStore is null)
            return false;

        var key = aircraftKey.Trim();
        var summary = _workspace.GetSummary(key);
        if (summary is null)
            return false;

        var state = StateFor(key);
        state.FlightId ??= Guid.NewGuid().ToString("N");
        if (airportRecordId is not null)
            state.AirportRecordId = airportRecordId.Trim();

        var record = new FlightIdentityRecord
        {
            FlightId = state.FlightId,
            AircraftKey = key,
            SessionId = summary.SessionId,
            Callsign = summary.Callsign,
            Phase = summary.CurrentFlightPhase,
            Station = summary.ActiveStation,
            AirportRecordId = state.AirportRecordId,
            UpdatedAt = _clock()
        };
        return _identityStore.TryAppend(record, out _);
    }

    /// <summary>
    /// Restores the persisted flight session for one aircraft key after a
    /// restart, keeping the same flight id and session id (so durable event
    /// dedupe reconnects). Corruption, conflict or a conflicting live
    /// session fails closed and creates nothing.
    /// </summary>
    public FlightSessionRecoveryResult RecoverSession(string aircraftKey)
    {
        var key = aircraftKey.Trim();

        FlightSessionRecoveryResult Reject(
            FlightSessionRecoveryStatus status, string message,
            FlightIdentityRecord? identity = null)
        {
            Audit(key, "RecoveryRejected", message);
            return new FlightSessionRecoveryResult
            {
                Status = status,
                AircraftKey = key,
                Identity = identity,
                Message = message
            };
        }

        if (_identityStore is null)
            return Reject(FlightSessionRecoveryStatus.NotFound,
                "未配置飞行身份存储，无可恢复会话。");

        var lookup = _identityStore.LookupByAircraftKey(key, _workspace.PhraseologyLanguage);
        switch (lookup.Status)
        {
            case FlightIdentityLookupStatus.NotFound:
                return Reject(FlightSessionRecoveryStatus.NotFound, lookup.Message);
            case FlightIdentityLookupStatus.Corrupt:
                return Reject(FlightSessionRecoveryStatus.CorruptIdentity, lookup.Message);
            case FlightIdentityLookupStatus.Conflict:
                return Reject(FlightSessionRecoveryStatus.IdentityConflict, lookup.Message);
        }

        var identity = lookup.Record!;
        var live = _workspace.GetSummary(key);
        if (live is not null)
        {
            if (string.Equals(live.SessionId, identity.SessionId, StringComparison.Ordinal))
            {
                return new FlightSessionRecoveryResult
                {
                    Status = FlightSessionRecoveryStatus.AlreadyLive,
                    AircraftKey = key,
                    Identity = identity,
                    Message = "同一飞行会话已在运行，未重复恢复。"
                };
            }

            return Reject(FlightSessionRecoveryStatus.IdentityConflict,
                "已有不同会话占用该航空器标识，身份冲突，已拒绝恢复。", identity);
        }

        if (_workspace.Sessions.Any(summary =>
                string.Equals(summary.SessionId, identity.SessionId, StringComparison.Ordinal)))
            return Reject(FlightSessionRecoveryStatus.IdentityConflict,
                "持久化会话 ID 已被其他航空器占用，身份冲突，已拒绝恢复。", identity);

        var registration = _workspace.RestoreAircraft(identity);
        if (!registration.IsRegistered)
            return Reject(FlightSessionRecoveryStatus.RegistrationRejected,
                registration.Message, identity);

        var state = StateFor(key);
        state.FlightId = identity.FlightId;
        state.AirportRecordId = identity.AirportRecordId;
        state.Inference.Reset();
        Audit(key, "Recovered",
            $"已恢复同一飞行 {identity.FlightId}（{identity.Callsign}，阶段 {identity.Phase}，席位 {identity.Station}）。");
        return new FlightSessionRecoveryResult
        {
            Status = FlightSessionRecoveryStatus.Recovered,
            AircraftKey = key,
            Identity = identity,
            Message = $"已恢复同一飞行会话 {identity.Callsign}，会话 ID 不变。"
        };
    }

    private static FlightPhase DeriveConservativePhase(AircraftSnapshot? snapshot)
    {
        // Only a stopped aircraft on the ground is unambiguous. Anything
        // else stays Unknown until trusted phase evidence or inference
        // through legal transitions establishes it.
        if (snapshot is { IsOnGround: true }
            && double.IsFinite(snapshot.GroundSpeedKnots)
            && snapshot.GroundSpeedKnots <= 1.0)
            return FlightPhase.Parked;

        return FlightPhase.Unknown;
    }

    private static bool IsTrusted(AircraftObservationTrust trust) =>
        trust is AircraftObservationTrust.TrustedSimulator
            or AircraftObservationTrust.OperatorConfirmed;

    private static string NormalizeCallsign(string callsign) =>
        string.Concat(callsign.Where(character => !char.IsWhiteSpace(character)))
            .ToUpperInvariant();

    private AircraftAutomationState StateFor(string key)
    {
        if (!_states.TryGetValue(key, out var state))
        {
            state = new AircraftAutomationState(
                new TelemetryFlightPhaseInferenceService(_options.InferenceOptions, _clock));
            _states[key] = state;
        }

        return state;
    }

    private void Audit(string key, string kind, string message)
    {
        _audit.Add(new FlightAutomationAuditEvent
        {
            Timestamp = _clock(),
            AircraftKey = key,
            Kind = kind,
            Message = message
        });
        if (_audit.Count > MaxAuditEvents)
            _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
    }

    private static AutomaticPhaseApplicationResult PhaseResult(
        AutomaticPhaseApplicationStatus status,
        string key,
        FlightPhase previous,
        FlightPhase current,
        string message,
        TelemetryFlightPhaseInference? inference = null,
        FlightPhaseTransitionResult? transition = null,
        DateTimeOffset? manualHoldUntil = null) => new()
        {
            Status = status,
            AircraftKey = key,
            PreviousPhase = previous,
            CurrentPhase = current,
            Inference = inference,
            Transition = transition,
            ManualHoldUntil = manualHoldUntil,
            Message = message
        };

    private sealed class AircraftAutomationState(TelemetryFlightPhaseInferenceService inference)
    {
        public TelemetryFlightPhaseInferenceService Inference { get; } = inference;
        public bool? AutoPhaseOverride { get; set; }
        public DateTimeOffset? ManualHoldUntil { get; set; }
        public bool AutoAdmitted { get; set; }
        public string? FlightId { get; set; }
        public string? AirportRecordId { get; set; }
    }
}
