using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostFlightAutomationTests
{
    private DateTimeOffset _now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
    private string _directory = string.Empty;

    [TestInitialize]
    public void SetUp()
    {
        _directory = Path.Combine(
            Path.GetTempPath(), "atc-automation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private HostFlightAutomationCoordinator Coordinator(
        HostSessionWorkspace workspace,
        HostFlightAutomationOptions? options = null,
        FrequencyPlanCatalog? catalog = null,
        FlightIdentityJournalFileStore? identityStore = null) =>
        new(workspace, options, catalog, identityStore, () => _now);

    private AircraftSnapshot Snapshot(
        bool onGround = true, double groundSpeed = 0, double verticalSpeed = 0) => new()
        {
            Callsign = "CCA1234",
            AltitudeFeet = 100,
            GroundSpeedKnots = groundSpeed,
            IndicatedAirspeedKnots = groundSpeed,
            VerticalSpeedFpm = verticalSpeed,
            IsOnGround = onGround,
            Timestamp = _now
        };

    private static FrequencyPlanCatalog Catalog(bool includeClearance = false) => new(new FrequencyPlan
    {
        Cities = [new FrequencyCity { Id = "city-1", Name = "示例市", RegionId = "r1" }],
        Airports =
        [
            new FrequencyAirport
            {
                Id = "airport-1",
                Name = "示例机场",
                CityId = "city-1",
                AirportRecordId = "REC-1",
                Positions = new AirportFrequencyPositions
                {
                    ClearanceDelivery = includeClearance ? new FrequencyPosition
                    {
                        Id = "apt-del",
                        DisplayName = "放行",
                        Enabled = true,
                        Frequency = new FrequencyAssignment { FrequencyMHz = 121.900m }
                    } : null,
                    Ground = new FrequencyPosition
                    {
                        Id = "apt-gnd",
                        DisplayName = "地面",
                        Enabled = true,
                        Frequency = new FrequencyAssignment { FrequencyMHz = 121.700m }
                    },
                    Tower = new FrequencyPosition
                    {
                        Id = "apt-twr",
                        DisplayName = "塔台",
                        Enabled = true,
                        Frequency = new FrequencyAssignment { FrequencyMHz = 118.100m }
                    }
                }
            }
        ]
    });

    private HostSessionWorkspace WorkspaceWithParked()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("sim:user", "CCA1234", AtcStation.Ground);
        workspace.TransitionFlightPhase("sim:user", FlightPhase.Unknown, FlightPhase.Parked);
        return workspace;
    }

    [TestMethod]
    public void ApplyTelemetryPhase_AppliesAfterDebounceThroughTransitionPath()
    {
        var workspace = WorkspaceWithParked();
        var coordinator = Coordinator(workspace);
        var taxiing = Snapshot(groundSpeed: 12);

        var first = coordinator.ApplyTelemetryPhase("sim:user", taxiing);
        _now = _now.AddSeconds(1);
        var second = coordinator.ApplyTelemetryPhase(
            "sim:user", Snapshot(groundSpeed: 12));
        _now = _now.AddSeconds(1);
        var third = coordinator.ApplyTelemetryPhase(
            "sim:user", Snapshot(groundSpeed: 12));

        Assert.AreEqual(AutomaticPhaseApplicationStatus.Debouncing, first.Status);
        Assert.AreEqual(AutomaticPhaseApplicationStatus.Debouncing, second.Status);
        Assert.AreEqual(AutomaticPhaseApplicationStatus.Applied, third.Status);
        Assert.AreEqual(
            FlightPhase.Taxi, workspace.GetSummary("sim:user")!.CurrentFlightPhase);
        Assert.IsTrue(coordinator.AuditEvents.Any(entry => entry.Kind == "PhaseApplied"));
    }

    [TestMethod]
    public void ApplyTelemetryPhase_StaleTelemetryOnlyRecords()
    {
        var workspace = WorkspaceWithParked();
        var coordinator = Coordinator(workspace);
        var stale = Snapshot(groundSpeed: 12) with { Timestamp = _now.AddMinutes(-5) };

        var result = coordinator.ApplyTelemetryPhase("sim:user", stale);

        Assert.AreEqual(AutomaticPhaseApplicationStatus.InferenceRejected, result.Status);
        Assert.AreEqual(
            FlightPhase.Parked, workspace.GetSummary("sim:user")!.CurrentFlightPhase);
        Assert.IsTrue(coordinator.AuditEvents.Any(entry => entry.Kind == "PhaseRejected"));
    }

    [TestMethod]
    public void ApplyTelemetryPhase_UntrustedAndDisabledAndMissing()
    {
        var workspace = WorkspaceWithParked();
        var coordinator = Coordinator(workspace);

        Assert.AreEqual(
            AutomaticPhaseApplicationStatus.UntrustedSource,
            coordinator.ApplyTelemetryPhase(
                "sim:user", Snapshot(groundSpeed: 12),
                AircraftObservationTrust.Untrusted).Status);
        Assert.AreEqual(
            AutomaticPhaseApplicationStatus.SessionNotFound,
            coordinator.ApplyTelemetryPhase("missing", Snapshot()).Status);

        coordinator.SetAutoPhaseEnabled(false);
        Assert.AreEqual(
            AutomaticPhaseApplicationStatus.Disabled,
            coordinator.ApplyTelemetryPhase("sim:user", Snapshot(groundSpeed: 12)).Status);
        Assert.AreEqual(
            FlightPhase.Parked, workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void ManualChange_HoldsOffAutomationUntilHoldExpires()
    {
        var workspace = WorkspaceWithParked();
        var coordinator = Coordinator(workspace, new HostFlightAutomationOptions
        {
            ManualOverrideHoldDuration = TimeSpan.FromMinutes(5),
            InferenceOptions = new TelemetryFlightPhaseOptions
            {
                RequiredConsecutiveSamples = 1
            }
        });

        var manual = coordinator.TransitionFlightPhaseManually(
            "sim:user", FlightPhase.Parked, FlightPhase.Pushback);
        Assert.IsTrue(manual.IsAccepted);

        var held = coordinator.ApplyTelemetryPhase("sim:user", Snapshot(groundSpeed: 12));
        Assert.AreEqual(AutomaticPhaseApplicationStatus.ManualOverrideHold, held.Status);
        Assert.AreEqual(
            FlightPhase.Pushback, workspace.GetSummary("sim:user")!.CurrentFlightPhase);

        _now = _now.AddMinutes(6);
        var applied = coordinator.ApplyTelemetryPhase(
            "sim:user", Snapshot(groundSpeed: 12) with { Timestamp = _now });
        Assert.AreEqual(AutomaticPhaseApplicationStatus.Applied, applied.Status);
        Assert.AreEqual(
            FlightPhase.Taxi, workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void Admit_TrustedStoppedAircraftGetsParkedAndGroundStation()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(workspace, catalog: Catalog());

        var result = coordinator.Admit(new TrafficAdmissionCandidate
        {
            AircraftKey = "sim:user",
            Callsign = "CCA1234",
            Trust = AircraftObservationTrust.TrustedSimulator,
            Snapshot = Snapshot(),
            AirportRecordId = "REC-1"
        });

        Assert.AreEqual(TrafficAdmissionStatus.Admitted, result.Status);
        var summary = workspace.GetSummary("sim:user")!;
        Assert.AreEqual(FlightPhase.Parked, summary.CurrentFlightPhase);
        Assert.AreEqual(AtcStation.Ground, summary.ActiveStation);
        Assert.IsFalse(string.IsNullOrEmpty(result.FlightId));
    }

    [TestMethod]
    public void Admit_UntrustedSourceCreatesNothing()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(workspace);

        var result = coordinator.Admit(new TrafficAdmissionCandidate
        {
            AircraftKey = "sim:user",
            Callsign = "CCA1234",
            Trust = AircraftObservationTrust.Untrusted,
            Snapshot = Snapshot()
        });

        Assert.AreEqual(TrafficAdmissionStatus.RejectedUntrustedSource, result.Status);
        Assert.AreEqual(0, workspace.Sessions.Count);
        Assert.IsTrue(coordinator.AuditEvents.Any(
            entry => entry.Kind == "AdmissionRejected"));
    }

    [TestMethod]
    public void Admit_DuplicateAmbiguousAndCapacityRejected()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(workspace, new HostFlightAutomationOptions
        {
            MaxAutoAdmittedSessions = 1
        });
        TrafficAdmissionCandidate Candidate(string key, string callsign) => new()
        {
            AircraftKey = key,
            Callsign = callsign,
            Trust = AircraftObservationTrust.TrustedSimulator,
            Snapshot = Snapshot()
        };

        Assert.AreEqual(
            TrafficAdmissionStatus.Admitted,
            coordinator.Admit(Candidate("a", "CCA1234")).Status);
        Assert.AreEqual(
            TrafficAdmissionStatus.AlreadyAdmitted,
            coordinator.Admit(Candidate("a", "CCA1234")).Status);
        Assert.AreEqual(
            TrafficAdmissionStatus.RejectedAmbiguousCallsign,
            coordinator.Admit(Candidate("b", "CCA 1234")).Status);
        Assert.AreEqual(
            TrafficAdmissionStatus.RejectedCapacityReached,
            coordinator.Admit(Candidate("b", "CES5678")).Status);
        Assert.AreEqual(1, workspace.Sessions.Count);
    }

    [TestMethod]
    public void Admit_AirborneWithoutTrustedPhaseStaysUnassigned()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(workspace, catalog: Catalog());

        var result = coordinator.Admit(new TrafficAdmissionCandidate
        {
            AircraftKey = "sim:traffic:x:1",
            Callsign = "CES5678",
            Trust = AircraftObservationTrust.TrustedSimulator,
            Snapshot = Snapshot(onGround: false, groundSpeed: 250, verticalSpeed: 0),
            AirportRecordId = "REC-1"
        });

        Assert.AreEqual(TrafficAdmissionStatus.Admitted, result.Status);
        Assert.AreEqual(
            InitialStationAssignmentStatus.UnassignedUnknownPhase,
            result.StationAssignment!.Status);
        var summary = workspace.GetSummary("sim:traffic:x:1")!;
        Assert.AreEqual(FlightPhase.Unknown, summary.CurrentFlightPhase);
        Assert.AreEqual(AtcStation.Unknown, summary.ActiveStation);
    }

    [TestMethod]
    public void AdmitTrafficTarget_IncompleteSnapshotIsUntrusted()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(workspace);
        var target = new BridgeTrafficTarget(
            1, 7, 1, "CCA1234", null, null, null,
            0, 0, 100, 0, 0, true, 0, 0, 0, 0, 0);
        var incomplete = new BridgeTrafficObservation(
            Guid.NewGuid(), 1, 1, 1, 1000, 0, 0, 1, 1, 1, 0, 0, 0,
            false, false, false, false, "partial", [target], 0);

        var result = coordinator.AdmitTrafficTarget(incomplete, target);

        Assert.AreEqual(TrafficAdmissionStatus.RejectedUntrustedSource, result.Status);
        Assert.AreEqual(0, workspace.Sessions.Count);
    }

    [TestMethod]
    public void AssignInitialStation_AssignsOnceAndNeverOverwrites()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("sim:user", "CCA1234", (AtcStation?)null);
        var coordinator = Coordinator(workspace, catalog: Catalog());

        var unknownAirport = coordinator.AssignInitialStation(
            "sim:user", FlightPhase.Taxi, null);
        Assert.AreEqual(
            InitialStationAssignmentStatus.UnassignedNoTrustedAirport,
            unknownAirport.Status);
        Assert.AreEqual(
            AtcStation.Unknown, workspace.GetSummary("sim:user")!.ActiveStation);

        var assigned = coordinator.AssignInitialStation(
            "sim:user", FlightPhase.Taxi, "REC-1");
        Assert.IsTrue(assigned.IsAssigned);
        Assert.AreEqual(
            AtcStation.Ground, workspace.GetSummary("sim:user")!.ActiveStation);

        coordinator.AssignInitialStation("sim:user", FlightPhase.Takeoff, "REC-1");
        Assert.AreEqual(
            AtcStation.Ground, workspace.GetSummary("sim:user")!.ActiveStation);
    }

    [TestMethod]
    public void RecoverSession_RestoresSameFlightAndSessionId()
    {
        var identityPath = Path.Combine(_directory, "identities.jsonl");
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(
            workspace,
            catalog: Catalog(),
            identityStore: new FlightIdentityJournalFileStore(identityPath));
        var admitted = coordinator.Admit(new TrafficAdmissionCandidate
        {
            AircraftKey = "sim:user",
            Callsign = "CCA1234",
            Trust = AircraftObservationTrust.TrustedSimulator,
            Snapshot = Snapshot(),
            AirportRecordId = "REC-1"
        });
        Assert.AreEqual(TrafficAdmissionStatus.Admitted, admitted.Status);
        var sessionId = workspace.GetSummary("sim:user")!.SessionId;

        // Simulate a process restart: fresh workspace and coordinator.
        var workspace2 = new HostSessionWorkspace();
        var coordinator2 = Coordinator(
            workspace2,
            catalog: Catalog(),
            identityStore: new FlightIdentityJournalFileStore(identityPath));
        var recovered = coordinator2.RecoverSession("sim:user");

        Assert.AreEqual(FlightSessionRecoveryStatus.Recovered, recovered.Status);
        Assert.AreEqual(admitted.FlightId, recovered.Identity!.FlightId);
        var summary = workspace2.GetSummary("sim:user")!;
        Assert.AreEqual(sessionId, summary.SessionId);
        Assert.AreEqual(FlightPhase.Parked, summary.CurrentFlightPhase);
        Assert.AreEqual(AtcStation.Ground, summary.ActiveStation);

        var again = coordinator2.RecoverSession("sim:user");
        Assert.AreEqual(FlightSessionRecoveryStatus.AlreadyLive, again.Status);
    }

    [TestMethod]
    public void RecoverSession_CorruptIdentityFailsClosed()
    {
        var identityPath = Path.Combine(_directory, "identities.jsonl");
        File.WriteAllText(identityPath, "not json\n");
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(
            workspace, identityStore: new FlightIdentityJournalFileStore(identityPath));

        var result = coordinator.RecoverSession("sim:user");

        Assert.AreEqual(FlightSessionRecoveryStatus.CorruptIdentity, result.Status);
        Assert.AreEqual(0, workspace.Sessions.Count);
    }

    [TestMethod]
    public void RecoverSession_ConflictingLiveSessionFailsClosed()
    {
        var identityPath = Path.Combine(_directory, "identities.jsonl");
        var store = new FlightIdentityJournalFileStore(identityPath);
        Assert.IsTrue(store.TryAppend(new FlightIdentityRecord
        {
            FlightId = "flight-1",
            AircraftKey = "sim:user",
            SessionId = "session-old",
            Callsign = "CCA1234",
            Phase = FlightPhase.Taxi,
            Station = AtcStation.Ground,
            UpdatedAt = _now
        }, out _));

        var workspace = WorkspaceWithParked();
        var coordinator = Coordinator(workspace, identityStore: store);
        var result = coordinator.RecoverSession("sim:user");

        Assert.AreEqual(FlightSessionRecoveryStatus.IdentityConflict, result.Status);
        Assert.AreEqual(
            FlightPhase.Parked, workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void RecoveredSession_EventDedupeReconnects()
    {
        var identityPath = Path.Combine(_directory, "identities.jsonl");
        var processedPath = Path.Combine(_directory, "processed.jsonl");

        var manager = new AtcSessionManager(
            new AtcProcessedEventJournalFileStore(processedPath));
        var workspace = new HostSessionWorkspace(manager);
        var coordinator = Coordinator(
            workspace,
            catalog: Catalog(),
            identityStore: new FlightIdentityJournalFileStore(identityPath));
        coordinator.Admit(new TrafficAdmissionCandidate
        {
            AircraftKey = "sim:user",
            Callsign = "CCA1234",
            Trust = AircraftObservationTrust.TrustedSimulator,
            Snapshot = Snapshot(),
            AirportRecordId = "REC-1"
        });
        var first = workspace.SendPilotMessageByAircraftKey(
            "sim:user", "CCA1234，报告高度3000英尺。", eventId: "evt-1");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, first.Status);
        coordinator.PersistIdentity("sim:user", "REC-1");

        // Restart with the same durable stores; replaying the event must be
        // recognised as a duplicate for the restored session, not reprocessed.
        var manager2 = new AtcSessionManager(
            new AtcProcessedEventJournalFileStore(processedPath));
        var workspace2 = new HostSessionWorkspace(manager2);
        var coordinator2 = Coordinator(
            workspace2,
            catalog: Catalog(),
            identityStore: new FlightIdentityJournalFileStore(identityPath));
        Assert.AreEqual(
            FlightSessionRecoveryStatus.Recovered,
            coordinator2.RecoverSession("sim:user").Status);

        var replay = workspace2.SendPilotMessageByAircraftKey(
            "sim:user", "CCA1234，报告高度3000英尺。", eventId: "evt-1");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.DuplicateEvent, replay.Status);
    }

    [TestMethod]
    public void BridgeTelemetryParser_MissingIasStaysUnknownNeverZero()
    {
        var json = "{\"lat\":30,\"lon\":120,\"altitudeFt\":100," +
            "\"groundSpeedKt\":180,\"verticalFpm\":0,\"onGround\":false," +
            "\"aglFt\":5000,\"headingDeg\":90}";
        Assert.IsTrue(BridgeTelemetrySnapshotParser.TryParse(
            json, "CCA1234", _now, out var snapshot, out _));
        Assert.IsNull(snapshot.IndicatedAirspeedKnots);
        Assert.AreEqual(180, snapshot.GroundSpeedKnots);
    }

    [TestMethod]
    public void BridgeTelemetryLiveParserUsesFreshDistinctIasOnly()
    {
        const string json = """
            {"type":"telemetry","source":"MSFS2024_SIMCONNECT","generation":1,"seq":2,"flightSequence":1,
            "aircraft":"Synthetic","paused":false,"lat":30,"lon":120,"altitudeFt":1000,
            "groundSpeedKt":180,"verticalFpm":0,"onGround":false,"headingDeg":90,
            "iasAvailable":true,"iasKt":145,"iasAgeSeconds":0}
            """;
        var telemetry = new BridgeTelemetryObservation(Guid.NewGuid(), 1, 2, json);
        Assert.IsTrue(BridgeTelemetrySnapshotParser.TryParseLive(telemetry, "CCA1234", _now, out var snapshot, out _));
        Assert.AreEqual(145d, snapshot.IndicatedAirspeedKnots!.Value);
        Assert.AreEqual(180, snapshot.GroundSpeedKnots);
        Assert.IsTrue(BridgeTelemetrySnapshotParser.TryParseLive(telemetry with { Json = json.Replace("\"iasAgeSeconds\":0", "\"iasAgeSeconds\":3") },
            "CCA1234", _now, out var stale, out _));
        Assert.IsNull(stale.IndicatedAirspeedKnots);
        Assert.IsTrue(BridgeTelemetrySnapshotParser.TryParse(json, "CCA1234", _now, out var raw, out _));
        Assert.IsNull(raw.IndicatedAirspeedKnots);
    }

    private BridgeTelemetryObservation Telemetry(
        string callsign = "CCA1234", double groundSpeed = 0, ulong sequence = 1,
        Guid? process = null, bool paused = false) => new(
        process ?? Guid.Parse("11111111-1111-1111-1111-111111111111"), 1, sequence,
        "{\"flightSequence\":" + sequence + ",\"callsign\":\"" + callsign +
        "\",\"lat\":30,\"lon\":120,\"altitudeFt\":100,\"groundSpeedKt\":" +
        groundSpeed.ToString(System.Globalization.CultureInfo.InvariantCulture) +
        ",\"verticalFpm\":0,\"onGround\":true,\"aglFt\":0,\"headingDeg\":90" +
        (paused ? ",\"paused\":true" : "") + "}");

    [TestMethod]
    public void StaleOwnshipTelemetryCannotCreateOrChangeAnAutomaticSession()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(workspace);
        var stale = Telemetry() with
        {
            ReceivedAtTimestamp = System.Diagnostics.Stopwatch.GetTimestamp()
                - 3 * System.Diagnostics.Stopwatch.Frequency
        };
        Assert.IsFalse(coordinator.ObserveUserTelemetry(stale, AtcStation.Ground).SessionActive);
        Assert.IsNull(workspace.GetSummary("sim:user"));
    }

    [TestMethod]
    public void AutomaticallyAdmittedOwnshipWaitsForCurrentAirportThenSelectsClearanceExactlyOnce()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(workspace, catalog: Catalog(includeClearance: true));
        Assert.IsTrue(coordinator.ObserveUserTelemetry(Telemetry()).SessionActive);
        Assert.AreEqual(AtcStation.Unknown, workspace.GetSummary("sim:user")!.ActiveStation);
        var airport = HostCurrentAirportObservation.Empty("test fixture", _now) with
        {
            State = HostCurrentAirportState.Identified,
            AirportRecordId = "REC-1"
        };
        Assert.IsNull(coordinator.TryCompleteOwnshipInitialStation(Telemetry(sequence: 2), airport));
        Assert.IsNull(coordinator.TryCompleteOwnshipInitialStation(Telemetry(paused: true), airport));
        Assert.IsNull(coordinator.TryCompleteOwnshipInitialStation(Telemetry(),
            airport with { EvaluatedAtUtc = _now.AddSeconds(-3) }));
        Assert.IsNull(coordinator.TryCompleteOwnshipInitialStation(Telemetry(),
            airport with { State = HostCurrentAirportState.Ambiguous }));
        Assert.IsNull(coordinator.TryCompleteOwnshipInitialStation(Telemetry(),
            airport with { AirportRecordId = "UNKNOWN" }));
        var assignment = coordinator.TryCompleteOwnshipInitialStation(Telemetry(), airport);
        Assert.IsNotNull(assignment);
        Assert.AreEqual(AtcStation.ClearanceDelivery, assignment.Station);
        Assert.AreEqual(AtcStation.ClearanceDelivery, workspace.GetSummary("sim:user")!.ActiveStation);
        Assert.IsNull(coordinator.TryCompleteOwnshipInitialStation(Telemetry(), airport));
        Assert.IsTrue(coordinator.ObserveUserTelemetry(Telemetry(sequence: 2), AtcStation.Ground).SessionActive);
        Assert.IsNull(coordinator.TryCompleteOwnshipInitialStation(Telemetry(sequence: 2), airport));
        Assert.AreEqual(AtcStation.Ground, workspace.GetSummary("sim:user")!.ActiveStation);
    }

    [TestMethod]
    public void ObserveUserTelemetry_EntryPathAdmitsAppliesPhaseAndCreatesFreshSessionAfterDisconnect()
    {
        var identityPath = Path.Combine(_directory, "identities.jsonl");
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(
            workspace, catalog: Catalog(),
            identityStore: new FlightIdentityJournalFileStore(identityPath),
            options: new HostFlightAutomationOptions
            {
                InferenceOptions = new TelemetryFlightPhaseOptions
                {
                    RequiredConsecutiveSamples = 1
                }
            });

        var first = coordinator.ObserveUserTelemetry(
            Telemetry(), AtcStation.Ground, "REC-1");
        Assert.IsTrue(first.SessionActive);
        Assert.IsTrue(first.SessionChanged);
        var summary = workspace.GetSummary("sim:user")!;
        Assert.AreEqual(FlightPhase.Parked, summary.CurrentFlightPhase);
        Assert.AreEqual(AtcStation.Ground, summary.ActiveStation);
        var sessionId = summary.SessionId;

        // First admission is not a recovery: no SessionRestored event.
        var manager = new AtcSessionManager();
        var probe = new HostSessionWorkspace(manager);
        var probeCoordinator = Coordinator(probe, catalog: Catalog());
        probeCoordinator.Admit(new TrafficAdmissionCandidate
        {
            AircraftKey = "sim:user",
            Callsign = "CCA1234",
            Trust = AircraftObservationTrust.TrustedSimulator,
            Snapshot = Snapshot(),
            TrustedPhase = FlightPhase.Taxi,
            AirportRecordId = "REC-1"
        });
        Assert.IsTrue(manager.TryGetSession("sim:user", out var session));
        Assert.IsFalse(session!.EventJournal.Any(
            entry => entry.Type == AtcSessionEventType.SessionRestored));
        Assert.IsTrue(session.EventJournal.Any(
            entry => entry.Type == AtcSessionEventType.InitialFlightStateAssigned));
        Assert.AreEqual(
            FlightPhase.Taxi, probe.GetSummary("sim:user")!.CurrentFlightPhase);

        // Telemetry through the entry drives automatic phase application.
        _now = _now.AddSeconds(1);
        var taxi = coordinator.ObserveUserTelemetry(
            Telemetry(groundSpeed: 12), AtcStation.Ground, "REC-1");
        Assert.AreEqual(
            AutomaticPhaseApplicationStatus.Applied, taxi.PhaseResult!.Status);
        Assert.AreEqual(
            FlightPhase.Taxi, workspace.GetSummary("sim:user")!.CurrentFlightPhase);

        // Manual change through the coordinator holds off automation.
        var manual = coordinator.TransitionFlightPhaseManually(
            "sim:user", FlightPhase.Taxi, FlightPhase.Takeoff);
        Assert.IsTrue(manual.IsAccepted);
        _now = _now.AddSeconds(1);
        var held = coordinator.ObserveUserTelemetry(
            Telemetry(groundSpeed: 0), AtcStation.Ground, "REC-1");
        Assert.AreEqual(
            AutomaticPhaseApplicationStatus.ManualOverrideHold,
            held.PhaseResult!.Status);

        // Disconnect + reconnect: the same callsign starts a fresh session
        // and never revives the old SessionId or its history.
        coordinator.ClearAutoAdmittedSessions();
        Assert.AreEqual(0, workspace.Sessions.Count);
        var workspace2 = new HostSessionWorkspace();
        var coordinator2 = Coordinator(
            workspace2, catalog: Catalog(),
            identityStore: new FlightIdentityJournalFileStore(identityPath));
        var restarted = coordinator2.ObserveUserTelemetry(
            Telemetry(), AtcStation.Ground, "REC-1");
        Assert.IsTrue(restarted.SessionActive);
        var fresh = workspace2.GetSummary("sim:user")!;
        Assert.AreNotEqual(sessionId, fresh.SessionId);
        Assert.AreEqual(FlightPhase.Parked, fresh.CurrentFlightPhase);
    }

    [TestMethod]
    public void ObserveUserTelemetry_FlightSequenceAndProcessChangeCreateFreshSessions()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(
            workspace, catalog: Catalog(),
            options: new HostFlightAutomationOptions
            {
                InferenceOptions = new TelemetryFlightPhaseOptions
                {
                    RequiredConsecutiveSamples = 1
                }
            });
        var process = Guid.Parse("22222222-2222-2222-2222-222222222222");

        Assert.IsTrue(coordinator.ObserveUserTelemetry(
            Telemetry(sequence: 1, process: process), AtcStation.Ground, "REC-1").SessionChanged);
        var first = workspace.GetSummary("sim:user")!.SessionId;

        Assert.IsTrue(coordinator.ObserveUserTelemetry(
            Telemetry(sequence: 2, process: process), AtcStation.Ground, "REC-1").SessionChanged);
        var second = workspace.GetSummary("sim:user")!.SessionId;
        Assert.AreNotEqual(first, second);

        Assert.IsTrue(coordinator.ObserveUserTelemetry(
            Telemetry(sequence: 1, process: Guid.Parse("33333333-3333-3333-3333-333333333333")),
            AtcStation.Ground, "REC-1").SessionChanged);
        var third = workspace.GetSummary("sim:user")!.SessionId;
        Assert.AreNotEqual(second, third);
    }

    [TestMethod]
    public void ObserveUserTelemetry_PausedOrMalformedChangesNothing()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(workspace);

        Assert.IsFalse(coordinator.ObserveUserTelemetry(
            Telemetry(paused: true)).SessionActive);
        Assert.IsFalse(coordinator.ObserveUserTelemetry(
            new BridgeTelemetryObservation(Guid.NewGuid(), 1, 1, "not json"))
            .SessionActive);
        Assert.AreEqual(0, workspace.Sessions.Count);
    }

    [TestMethod]
    public void ObserveTraffic_CompleteSnapshotAdmitsAndRemovesAbsent()
    {
        var workspace = new HostSessionWorkspace();
        var coordinator = Coordinator(workspace);
        var process = Guid.NewGuid();
        BridgeTrafficTarget Target(ulong token, string callsign) => new(
            (uint)token, token, (uint)token, callsign, null, null, null,
            30, 120, 100, 0, 0, true, 90, 90, 0, 0, 0);
        BridgeTrafficObservation SnapshotOf(params BridgeTrafficTarget[] targets) => new(
            process, 1, 1, 1, 1000, 0, 0, targets.Length, targets.Length,
            targets.Length, 0, 0, 0, true, true, false, false, "complete",
            targets, 0);

        var first = coordinator.ObserveTraffic(
            SnapshotOf(Target(7, "CCA1234"), Target(8, "CES5678")));
        Assert.AreEqual(2, first.AdmittedCount);
        Assert.AreEqual(2, workspace.Sessions.Count);

        var incomplete = coordinator.ObserveTraffic(
            SnapshotOf(Target(7, "CCA1234")) with { IsComplete = false });
        Assert.AreEqual(0, incomplete.RemovedCount);
        Assert.AreEqual(2, workspace.Sessions.Count);

        var second = coordinator.ObserveTraffic(SnapshotOf(Target(7, "CCA1234")));
        Assert.AreEqual(1, second.RemovedCount);
        Assert.AreEqual(1, workspace.Sessions.Count);
    }
}
