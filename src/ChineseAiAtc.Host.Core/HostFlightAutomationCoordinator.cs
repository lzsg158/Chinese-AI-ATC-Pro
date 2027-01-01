using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// R01.04 host automation: automatic telemetry flight-phase application,
/// automatic traffic admission, trusted initial-station assignment and
/// cross-process flight identity persistence/recovery. Also the production
/// auto-linkage trigger for registered runway-conflict contexts (R04.07)
/// and registered voice-guidance/autopilot-linkage contexts (PC-10:
/// R04.08/V07/R04.09): complete trusted telemetry/traffic snapshots re-run
/// the existing gated coordinators; this class invents no vector, evidence
/// or clearance of its own.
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
    private readonly FlightDataRecorder _recorder = new();
    private readonly LandingReviewService _landingReview = new();
    private double _recorderEpochSeconds;
    private bool _recorderEpochSet;
    private readonly List<FlightAutomationAuditEvent> _audit = [];
    private Guid? _userProcessInstance;
    private ulong? _userFlightSequence;
    private readonly HostRunwayConflictCoordinator? _runwayConflict;
    private readonly Dictionary<string, HostRunwayConflictUpdate> _runwayConflictContexts =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, HostRunwayConflictResult> _lastRunwayConflictResults =
        new(StringComparer.Ordinal);
    private readonly HostVoiceRadarGuidanceCoordinator? _voiceGuidance;
    private readonly HostAutopilotLinkageCoordinator? _autopilotLinkage;
    private readonly HostPilotTakeoverCoordinator? _pilotTakeover;
    private readonly Dictionary<string, HostGuidanceLinkageContext> _guidanceContexts =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, HostGuidanceLinkageAutoResult> _lastGuidanceResults =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _queuedGuidanceFingerprints =
        new(StringComparer.Ordinal);

    public HostFlightAutomationCoordinator(
        HostSessionWorkspace workspace,
        HostFlightAutomationOptions? options = null,
        FrequencyPlanCatalog? frequencyPlan = null,
        FlightIdentityJournalFileStore? identityStore = null,
        Func<DateTimeOffset>? clock = null,
        HostRunwayConflictCoordinator? runwayConflict = null,
        HostVoiceRadarGuidanceCoordinator? voiceGuidance = null,
        HostAutopilotLinkageCoordinator? autopilotLinkage = null,
        HostPilotTakeoverCoordinator? pilotTakeover = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _options = options ?? new HostFlightAutomationOptions();
        _options.Validate();
        _stationResolver = new InitialStationAssignmentService(frequencyPlan);
        _identityStore = identityStore;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _runwayConflict = runwayConflict;
        _voiceGuidance = voiceGuidance;
        _autopilotLinkage = autopilotLinkage;
        _pilotTakeover = pilotTakeover;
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
    /// Airport identification is asynchronous, so a fresh automatic ownship
    /// session may exist before its airport is known. Complete the initial
    /// assignment only with current evidence for that same flight, using the
    /// existing phase/frequency resolver. Never retune a radio or overwrite a
    /// station already chosen by the pilot or by a completed handoff.
    /// </summary>
    public InitialStationAssignment? TryCompleteOwnshipInitialStation(
        BridgeTelemetryObservation? telemetry, HostCurrentAirportObservation? airport)
    {
        const string key = BridgeUserAircraftSessionTracker.AircraftKey;
        if (telemetry is null || telemetry.CurrentAgeSeconds is not (>= 0 and <= 2)
            || telemetry.ProcessInstance != _userProcessInstance
            || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var sequence)
            || sequence != _userFlightSequence
            || airport is not { IsIdentified: true, AirportRecordId: { Length: > 0 } recordId }
            || (_clock() - airport.EvaluatedAtUtc).TotalSeconds is not (>= 0 and <= 2)
            || _workspace.GetSummary(key) is not { ActiveStation: AtcStation.Unknown } summary
            || !BridgeTelemetryIdentity.TryReadCallsign(telemetry.Json, out var callsign)
            || !string.Equals(NormalizeCallsign(summary.Callsign), NormalizeCallsign(callsign),
                StringComparison.Ordinal)
            || !BridgeTelemetrySnapshotParser.TryParseLive(telemetry, callsign, _clock(),
                out _, out _)
            || !_states.TryGetValue(key, out var state) || !state.AutoAdmitted)
            return null;

        var assignment = _stationResolver.Resolve(
            summary.CurrentFlightPhase, recordId, _workspace.PhraseologyLanguage);
        if (!assignment.IsAssigned || !_workspace.TryAssignInitialStation(key, assignment.Station))
            return null;
        state.AirportRecordId = recordId;
        PersistIdentity(key, recordId);
        Audit(key, "StationAssigned", assignment.Message);
        return assignment;
    }

    /// <summary>
    /// Real product entry for user-aircraft Bridge telemetry (R01.04):
    /// validates identity, auto-admits a fresh session after a disconnect,
    /// flight-sequence change or Bridge process change, then feeds the
    /// sample to automatic phase application. Identity changes replace the
    /// session without reusing its history; malformed or paused telemetry
    /// changes nothing.
    /// </summary>
    public HostUserTelemetryObservationResult ObserveUserTelemetry(
        BridgeTelemetryObservation? telemetry,
        AtcStation? operatorInitialStation = null,
        string? airportRecordId = null)
    {
        const string key = BridgeUserAircraftSessionTracker.AircraftKey;
        if (telemetry is null || telemetry.CurrentAgeSeconds is not (>= 0 and <= 2)
            || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var sequence)
            || !BridgeTelemetryIdentity.TryReadCallsign(telemetry.Json, out var callsign)
            || !BridgeTelemetrySnapshotParser.TryParseLive(
                telemetry, callsign, _clock(), out var snapshot, out var aglFeet))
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
            // The old flight's guidance context must not carry over to the
            // fresh session under the same key.
            _guidanceContexts.Remove(key);
            _lastGuidanceResults.Remove(key);
            _queuedGuidanceFingerprints.Remove(key);
            _recorder.Clear();
            _recorderEpochSet = false;
            live = null;
            changed = true;
            Audit(key, "IdentityChanged", "本机飞行身份变化，已移除旧会话。");
        }

        _userProcessInstance = telemetry.ProcessInstance;
        _userFlightSequence = sequence;

        if (live is null)
        {
            // Always admit a fresh session. Automatically recovering a
            // persisted callsign here reused the old SessionId after a
            // disconnect, flight reload or Bridge process change and made
            // the event journal fail with SEQUENCE_MISMATCH. Cross-process
            // flight identity remains unresolved; manual RecoverSession is
            // an explicit operator path only.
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

        RecordTelemetrySample(snapshot);
        var phaseResult = ApplyTelemetryPhase(
            key, snapshot, AircraftObservationTrust.TrustedSimulator,
            new TelemetryFlightPhaseContext { HeightAboveGroundFeet = aglFeet });

        // PC-10 automatic linkage: a valid trusted ownship telemetry
        // snapshot re-runs the registered guidance context for this
        // session through the gated voice/linkage coordinators.
        HostGuidanceLinkageAutoResult? guidanceResult = null;
        if (_guidanceContexts.TryGetValue(key, out var guidanceContext))
            guidanceResult = RunGuidanceLinkage(key, guidanceContext);

        return new HostUserTelemetryObservationResult
        {
            SessionActive = true,
            SessionChanged = changed,
            Callsign = callsign,
            PhaseResult = phaseResult,
            GuidanceLinkageResult = guidanceResult,
            Message = phaseResult.Message
        };
    }

    /// <summary>User-aircraft flight data recorder fed from the same validated
    /// Bridge telemetry used for phase automation (ported OpenFrequency black
    /// box). G-force, flap and engine fields stay at their documented defaults
    /// because the Bridge snapshot does not carry them.</summary>
    public FlightDataRecorder Recorder => _recorder;

    public FlightRecorderReport? RecorderReport => _recorder.LastReport;

    /// <summary>Quick landing review over the recorder's latest touchdown
    /// capture (ported OpenFrequency flight analyzer/rating). Null when no
    /// landing has been captured for the current flight yet.</summary>
    public LandingReview? ReviewLastLanding() =>
        _recorder.Landing is { } landing
            ? _landingReview.GenerateQuickReview(landing)
            : null;

    private void RecordTelemetrySample(AircraftSnapshot snapshot)
    {
        double now = snapshot.Timestamp.ToUnixTimeMilliseconds() / 1000.0;
        if (!_recorderEpochSet)
        {
            _recorderEpochSeconds = now;
            _recorderEpochSet = true;
        }

        _recorder.OnTelemetry(new FlightRecorderSample
        {
            TimestampSeconds = now - _recorderEpochSeconds,
            Latitude = snapshot.Latitude,
            Longitude = snapshot.Longitude,
            AltitudeFeet = snapshot.AltitudeFeet,
            AirspeedKnots = snapshot.IndicatedAirspeedKnots ?? snapshot.GroundSpeedKnots,
            HeadingDegrees = snapshot.HeadingDegrees,
            VerticalSpeedFpm = snapshot.VerticalSpeedFpm,
            IsOnGround = snapshot.IsOnGround
        });
    }

    /// <summary>
    /// Registers the runway-conflict context for one live session (R04.07
    /// production linkage). The operator/host supplies airport, runway,
    /// operation and trusted occupancy/approach evidence; nothing is
    /// invented from traffic positions. From then on every complete
    /// Bridge traffic snapshot observed through
    /// <see cref="ObserveTraffic"/> automatically re-runs the gated
    /// conflict check for this session and stores the result for
    /// <see cref="LastRunwayConflictResult"/>. Registration alone runs no
    /// check and issues no clearance. Evidence freshness rules are
    /// unchanged: a stale context rejects fail-closed until the host
    /// re-registers fresh evidence. Returns false when no conflict
    /// coordinator is wired or the session does not exist.
    /// </summary>
    public bool RegisterRunwayConflictContext(
        string aircraftKey, HostRunwayConflictUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);
        var key = aircraftKey.Trim();
        if (_runwayConflict is null || _workspace.GetSummary(key) is null)
            return false;
        _runwayConflictContexts[key] = update;
        Audit(key, "RunwayConflictContextRegistered",
            "已登记跑道冲突上下文，后续完整交通快照将自动判定。");
        return true;
    }

    /// <summary>Stops automatic conflict checks for one session.</summary>
    public bool ClearRunwayConflictContext(string aircraftKey)
    {
        var key = aircraftKey.Trim();
        _lastRunwayConflictResults.Remove(key);
        return _runwayConflictContexts.Remove(key);
    }

    /// <summary>Latest automatic conflict result for a session, if any.</summary>
    public HostRunwayConflictResult? LastRunwayConflictResult(string aircraftKey) =>
        _lastRunwayConflictResults.TryGetValue(aircraftKey.Trim(), out var result)
            ? result
            : null;

    /// <summary>
    /// Registers the voice-guidance/autopilot-linkage context for one live
    /// session (PC-10 production linkage, mirroring
    /// <see cref="RegisterRunwayConflictContext"/>). The host's trusted
    /// source supplies the R04.05 vector and its evidence observation
    /// time; nothing is invented from telemetry. From then on every
    /// complete trusted traffic snapshot (<see cref="ObserveTraffic"/>)
    /// and, for the ownship session, every valid user telemetry snapshot
    /// (<see cref="ObserveUserTelemetry"/>) automatically re-runs the
    /// existing gated voice and linkage coordinators and stores the
    /// result for <see cref="LastGuidanceLinkageResult"/>. Registration
    /// alone queues no guidance and prepares no linkage command. The
    /// snapshot is only a trigger: it never refreshes the evidence
    /// observation time, so expired or untrusted evidence rejects
    /// fail-closed, clears the context and requires re-registration.
    /// Re-registering replaces the context; an identical vector
    /// fingerprint (vector + observation time) already queued is not
    /// re-queued. Returns false when the voice/linkage coordinators are
    /// not wired or the session does not exist.
    /// </summary>
    public bool RegisterGuidanceLinkageContext(
        string aircraftKey, HostGuidanceLinkageContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var key = aircraftKey.Trim();
        if (_voiceGuidance is null || _autopilotLinkage is null
            || key.Length == 0 || _workspace.GetSummary(key) is null)
            return false;
        _guidanceContexts[key] = context;
        Audit(key, "GuidanceLinkageContextRegistered",
            "已登记语音引导/自动驾驶联动上下文，后续完整可信快照将自动重跑。");
        return true;
    }

    /// <summary>
    /// Stops automatic guidance/linkage re-runs for one session and drops
    /// its queued-vector fingerprint, so a later explicit re-registration
    /// is treated as a new issuance.
    /// </summary>
    public bool ClearGuidanceLinkageContext(string aircraftKey)
    {
        var key = aircraftKey.Trim();
        _lastGuidanceResults.Remove(key);
        _queuedGuidanceFingerprints.Remove(key);
        return _guidanceContexts.Remove(key);
    }

    /// <summary>Whether a guidance/linkage context is registered for a session.</summary>
    public bool HasGuidanceLinkageContext(string aircraftKey) =>
        _guidanceContexts.ContainsKey(aircraftKey.Trim());

    /// <summary>Latest automatic guidance/linkage result for a session, if any.</summary>
    public HostGuidanceLinkageAutoResult? LastGuidanceLinkageResult(string aircraftKey) =>
        _lastGuidanceResults.TryGetValue(aircraftKey.Trim(), out var result)
            ? result
            : null;

    // One automatic PC-10 re-run through the existing gated coordinators.
    // Returns null when the session is gone (context cleaned up, not
    // counted as a check, mirroring the runway-conflict loop).
    private HostGuidanceLinkageAutoResult? RunGuidanceLinkage(
        string key, HostGuidanceLinkageContext context)
    {
        var summary = _workspace.GetSummary(key);
        if (summary is null)
        {
            _guidanceContexts.Remove(key);
            _lastGuidanceResults.Remove(key);
            _queuedGuidanceFingerprints.Remove(key);
            return null;
        }

        // Pilot takeover stops automation (R04.09); manual voice guidance
        // and manual linkage actions remain available through their own
        // coordinators. The context is kept so a released takeover can
        // resume on the next snapshot, subject to evidence freshness.
        if ((_pilotTakeover?.IsTakeoverActive(key) ?? false)
            || _voiceGuidance!.IsPilotTakeoverActive(key)
            || _autopilotLinkage!.IsPilotTakeoverActive(key))
        {
            var stopped = new HostGuidanceLinkageAutoResult
            {
                Status = HostGuidanceLinkageAutoStatus.StoppedByPilotTakeover,
                AircraftKey = key,
                Message = "飞行员接管中，自动语音引导与自动驾驶联动已停止；"
                    + "手动功能保留，不覆盖人工决定。"
            };
            _lastGuidanceResults[key] = stopped;
            Audit(key, "GuidanceLinkageAutoStopped", stopped.Message);
            return stopped;
        }

        var fingerprint = GuidanceFingerprint(context);
        var deduplicated = _queuedGuidanceFingerprints.TryGetValue(key, out var queued)
            && string.Equals(queued, fingerprint, StringComparison.Ordinal);
        HostVoiceRadarGuidanceResult? voice = null;
        if (!deduplicated)
        {
            voice = _voiceGuidance.ObserveVoiceGuidance(key,
                new HostVoiceRadarGuidanceUpdate
                {
                    Vector = context.Vector,
                    ObservedAtUtc = context.ObservedAtUtc
                }, context.Trust);
            if (voice.IsQueued)
                _queuedGuidanceFingerprints[key] = fingerprint;
        }

        // Linkage re-evaluates on every snapshot even when voice was
        // deduplicated; it stays off unless the pilot explicitly enabled
        // it, and a prepared command is never executed.
        var linkage = _autopilotLinkage.EvaluateLinkage(key,
            new HostAutopilotLinkageUpdate
            {
                Vector = context.Vector,
                ObservedAtUtc = context.ObservedAtUtc
            }, context.Trust);

        var voiceNote = deduplicated
            ? "相同向量指纹已入队，语音引导去重未重复入队。"
            : voice!.Message;
        var message = $"{voiceNote} {linkage.Message}";

        if (HasContextDefect(context, summary.Callsign, voice, linkage))
        {
            // The defect is in the registered context itself (expired or
            // untrusted evidence, missing/illegal vector, callsign
            // mismatch): fail closed, clear it and require the host to
            // re-register. The queued fingerprint is kept so identical
            // stale evidence cannot re-queue by mere re-registration;
            // fresh evidence has a new observation time and fingerprint.
            _guidanceContexts.Remove(key);
            var cleared = new HostGuidanceLinkageAutoResult
            {
                Status = HostGuidanceLinkageAutoStatus.EvidenceRejectedContextCleared,
                AircraftKey = key,
                VoiceResult = voice,
                LinkageResult = linkage,
                VoiceDeduplicated = deduplicated,
                ContextCleared = true,
                Message = message + " 上下文证据已失效并清除，须由宿主重新登记新鲜证据。"
            };
            _lastGuidanceResults[key] = cleared;
            Audit(key, "GuidanceLinkageAutoRejected", cleared.Message);
            return cleared;
        }

        var completed = deduplicated || voice!.IsQueued;
        var result = new HostGuidanceLinkageAutoResult
        {
            Status = completed
                ? HostGuidanceLinkageAutoStatus.Completed
                : HostGuidanceLinkageAutoStatus.Rejected,
            AircraftKey = key,
            VoiceResult = voice,
            LinkageResult = linkage,
            VoiceDeduplicated = deduplicated,
            Message = message
        };
        _lastGuidanceResults[key] = result;
        Audit(key, "GuidanceLinkageAutoCheck", result.Message);
        return result;
    }

    private bool HasContextDefect(
        HostGuidanceLinkageContext context, string sessionCallsign,
        HostVoiceRadarGuidanceResult? voice, HostAutopilotLinkageResult linkage)
    {
        if (!IsTrusted(context.Trust) || context.Vector is null)
            return true;
        // Freshness ceiling, checked here as well as in the coordinators:
        // when voice is deduplicated and linkage is switched off, neither
        // gate re-validates evidence age, so an expired context would
        // otherwise linger instead of failing closed. The ceiling is the
        // shared default evidence max age; a coordinator configured
        // stricter still rejects first, and a looser one only means the
        // host re-registers sooner (the fail-closed direction).
        var now = _clock();
        if (context.ObservedAtUtc is not { } observed
            || observed.Offset != TimeSpan.Zero
            || observed > now
            || now - observed > new VoiceRadarGuidanceOptions().EvidenceMaxAge)
            return true;
        if (!string.Equals(
                context.Vector.Callsign?.Trim(), sessionCallsign,
                StringComparison.Ordinal))
            return true;
        // Evidence-binding rejections from either Core gate. An illegal
        // vector is rejected by both gates with validator codes; treat
        // voice+linkage both rejecting (outside takeover, handled above)
        // as a context defect too, while a lone voice queue rejection
        // keeps the context for the next snapshot.
        string[] evidenceCodes =
        [
            "EVIDENCE_EXPIRED", "OBSERVED_TIME_MISSING", "OBSERVED_TIME_NOT_UTC",
            "OBSERVED_TIME_IN_FUTURE", "SOURCE_UNTRUSTED", "MISSING_VECTOR"
        ];
        var voiceCodes = voice?.CoreResult?.Issues.Select(issue => issue.Code)
            ?? Enumerable.Empty<string>();
        var linkageCodes = linkage.CoreResult?.Issues.Select(issue => issue.Code)
            ?? Enumerable.Empty<string>();
        if (voiceCodes.Concat(linkageCodes).Any(evidenceCodes.Contains))
            return true;
        return voice is { IsQueued: false }
            && linkage.Status == HostAutopilotLinkageStatus.Rejected;
    }

    // Fingerprint of the exact issuance: vector content plus evidence
    // observation time. The same registered context re-run on successive
    // snapshots deduplicates; fresh evidence (new observation time) or a
    // changed vector is a new issuance and queues again.
    private static string GuidanceFingerprint(HostGuidanceLinkageContext context)
    {
        static string Number(double? value) => value is { } number
            ? number.ToString("R", CultureInfo.InvariantCulture)
            : "null";
        var observed = context.ObservedAtUtc is { } at
            ? $"{at.UtcTicks}/{at.Offset.Ticks}"
            : "null";
        if (context.Vector is not { } vector)
            return $"no-vector|{observed}";
        var components = vector.Components is null
            ? "null"
            : string.Join(",", vector.Components.Select(component =>
                component is null
                    ? "null"
                    : $"{(int)component.Kind}:{Number(component.Value)}"));
        return string.Join("|",
            vector.Callsign?.Trim() ?? "null",
            Number(vector.CurrentHeadingDegrees),
            Number(vector.CurrentAltitudeMeters),
            Number(vector.CurrentSpeedKnots),
            components, observed);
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

        // R04.02 source separation before admission: duplicate stable
        // keys (same token twice) or an ownship-key collision are lane
        // confusion; those targets are rejected, never merged into an
        // existing session. Kind stays Unknown: the Bridge provides no
        // trustworthy AI/multiplayer classification.
        var separation = TrafficSourceSeparation.ValidateSeparation(
            traffic.Targets.Select(target => (TrafficClassificationEvidence?)new
                TrafficClassificationEvidence
                {
                    StableKey = BridgeTrafficSessionTracker.CreateSessionKey(
                        traffic.ProcessInstance, target.TrafficToken),
                    Lane = TrafficSourceLane.SimulatorTraffic,
                    ClaimedKind = TrafficObjectKind.Unknown,
                    Source = TrafficClassificationSources.SimulatorBridge,
                    Callsign = target.Callsign
                }).ToArray());
        var separationIssues = separation.Issues.Count;
        if (separationIssues > 0)
            Audit("sim:traffic", "TrafficSeparationViolation",
                string.Join("；", separation.Issues.Select(issue => issue.Message)));

        var admitted = 0;
        var rejected = 0;
        var activeKeys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < traffic.Targets.Count; i++)
        {
            var target = traffic.Targets[i];
            if (target.TrafficToken == 0
                || i >= separation.Targets.Count
                || !separation.Targets[i].CanEstablishSession)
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

        // R04.07 automatic linkage: a complete traffic snapshot is the
        // production trigger that re-runs registered runway-conflict
        // contexts through the same gated coordinator (session, trust
        // and pilot-takeover gates unchanged). Results are stored and
        // audited; a check changes no session state and is never a
        // takeoff/landing clearance.
        var conflictChecks = 0;
        if (_runwayConflict is not null)
        {
            foreach (var (key, context) in _runwayConflictContexts.ToArray())
            {
                if (_workspace.GetSummary(key) is null)
                {
                    _runwayConflictContexts.Remove(key);
                    _lastRunwayConflictResults.Remove(key);
                    continue;
                }
                var result = _runwayConflict.ObserveRunwayConflict(key, context);
                _lastRunwayConflictResults[key] = result;
                conflictChecks++;
                Audit(key, "RunwayConflictAutoCheck", result.Message);
            }
        }

        // PC-10 automatic linkage: a complete traffic snapshot re-runs
        // every registered guidance context through the same gated voice
        // and linkage coordinators (session, trust, callsign-binding and
        // pilot-takeover gates unchanged; identical vector fingerprints
        // are not re-queued). Incomplete snapshots returned earlier and
        // never reach here.
        var guidanceChecks = 0;
        if (_voiceGuidance is not null && _autopilotLinkage is not null)
        {
            foreach (var (key, context) in _guidanceContexts.ToArray())
            {
                if (RunGuidanceLinkage(key, context) is not null)
                    guidanceChecks++;
            }
        }

        return new HostTrafficObservationResult
        {
            AdmittedCount = admitted,
            RemovedCount = removed,
            RejectedCount = rejected,
            SeparationIssueCount = separationIssues,
            RunwayConflictCheckCount = conflictChecks,
            GuidanceLinkageCheckCount = guidanceChecks,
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
        // Disconnect invalidates registered conflict contexts: their
        // evidence belongs to the old Bridge process/flight.
        _runwayConflictContexts.Clear();
        _lastRunwayConflictResults.Clear();
        // Same for guidance/linkage contexts and queued fingerprints.
        _guidanceContexts.Clear();
        _lastGuidanceResults.Clear();
        _queuedGuidanceFingerprints.Clear();
        return removed;
    }

    /// <summary>Drops automation state for a session the operator removed.</summary>
    public void ForgetSession(string aircraftKey)
    {
        var key = aircraftKey.Trim();
        _states.Remove(key);
        _runwayConflictContexts.Remove(key);
        _lastRunwayConflictResults.Remove(key);
        _guidanceContexts.Remove(key);
        _lastGuidanceResults.Remove(key);
        _queuedGuidanceFingerprints.Remove(key);
    }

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
