using System.Diagnostics;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAutomaticDescentTests
{
    private sealed class Fixture
    {
        public readonly AtcSessionManager Manager = new();
        public readonly HostSessionWorkspace Workspace;
        public readonly ActiveFlightPlan Plan;
        public readonly HostDialogueWorkspace Dialogue;
        public HostOperationalClearanceInputs Inputs;
        public readonly DateTimeOffset Now = HostOperationalClearanceDataSourceTests.Now;
        public Fixture(bool trust = true, string trustedSource = "test-descent-corridor")
        {
            HostSessionWorkspace? workspace = null;
            var source = new HostOperationalClearanceDataSource(sessionId =>
                Inputs with { Session = workspace!.GetClearanceSessionSnapshotBySessionId(sessionId) },
                new HostOperationalClearancePolicy
                {
                    TrustRadioObservation = true, TrustDescentClearanceSource = trust,
                    TrustedDescentClearanceSource = trust ? trustedSource : null,
                    DescentTrafficSeparation = new TrafficSeparationPolicy(100000,5000,1000,30,50,5,5,3,1)
                }, () => Now);
            Workspace = workspace = new HostSessionWorkspace(Manager, clearanceRuntime:
                new HostOperationalClearanceRuntime(source, source,
                    new DeterministicAtcPhraseologyClearanceAuthority(() => Now), () => Now));
            Assert.IsTrue(Workspace.AddAircraftWithInitialState("user", "CCA1234",
                FlightPhase.Cruise, AtcStation.Center).IsRegistered);
            var id = Workspace.GetSummary("user")!.SessionId;
            var setup = HostOperationalClearanceDataSourceTests.Inputs(id, "CCA1234");
            var activation = Workspace.ActivateFlightPlan("user", new FlightPlanActivationRequest
            {
                PreviewVersion = 1, PilotConfirmed = true, Callsign = "CCA1234",
                Plan = setup.Session!.ActiveFlightPlan!.Plan with
                {
                    RouteAnalysis = new SimBriefRouteParseResult { IsSyntaxValid = true },
                    Navlog = [
                        new() { Identifier = "TESTA", LatitudeDegrees = 0, LongitudeDegrees = 0 },
                        new() { Identifier = "TOD", LatitudeDegrees = 0, LongitudeDegrees = 2 },
                        new() { Identifier = "TESTB", LatitudeDegrees = 0, LongitudeDegrees = 3 }
                    ]
                }
            });
            Assert.IsTrue(activation.IsAccepted, activation.Message);
            Plan = Workspace.GetActiveFlightPlan("user")!;
            var route = RealAtcRouteResolver.Resolve(setup.AirspacePlan,
                setup.OriginAirportRecordId, setup.DestinationAirportRecordId, setup.FrequencyPlan);
            Assert.IsTrue(route.IsAvailable);
            var index = Enumerable.Range(0, route.Segments.Count)
                .Last(i => route.Segments[i].UnitKind == AtcAirspaceUnitKind.AreaControl);
            var process = Guid.NewGuid();
            Inputs = setup with
            {
                CurrentAirport = null, Ground = null,
                Telemetry = new BridgeTelemetryObservation(process, 1, 1,
                    """{"type":"telemetry","source":"MSFS2024_SIMCONNECT","seq":1,"generation":1,"elapsedSeconds":10,"callsign":"CCA1234","flightSequence":1,"lat":0,"lon":1.98,"altitudeFt":33000,"groundSpeedKt":360,"verticalFpm":0,"headingDeg":90,"trackDeg":90,"onGround":false,"paused":false,"simRate":1}"""),
                Traffic = new BridgeTrafficObservation(process,1,2,1,100000,9.9,10.1,
                    1,1,0,1,0,0,true,true,false,false,"complete",[],Stopwatch.GetTimestamp()),
                Radio = setup.Radio! with
                {
                    Com1 = setup.Radio!.Com1 with { ActiveFrequencyMHz = route.Segments[index].FrequencyMHz }
                },
                DescentClearance = new HostDescentClearanceObservation(trustedSource, id,
                    process, 1, 1, Now.AddSeconds(-1),
                    new DescentClearanceValues(1, route.RouteId!, index, 26000),
                    25000)
            };
            Dialogue = new HostDialogueWorkspace(Workspace);
        }
        public AtcSession Session
        {
            get { Assert.IsTrue(Manager.TryGetSession("user", out var session)); return session!; }
        }
        public Task<HostClearanceAttempt> Issue() => Dialogue.TryAutomaticDescentAsync("user", Plan, () => true);
    }

    [TestMethod]
    public async Task ControllerOriginUsesLiveEvidenceWithoutFabricatingPilotCallThenVerifiesReadback()
    {
        var f = new Fixture();
        var result = await f.Issue();
        Assert.AreEqual(HostClearanceAttemptStatus.Generated, result.Status, result.Message);
        StringAssert.Contains(result.Phraseology!.Text, "下降至26000英尺");
        Assert.IsTrue(result.Phraseology.SafetyNote.IsClearanceAuthorized);
        Assert.AreEqual(26000, f.Session.PendingReadbackInstruction!.AltitudeFeet);
        var dispatch = f.Session.DispatchAuthorizedReadback(f.Session.PendingReadbackInstruction!.Id, ReadbackTrigger.Automatic);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, dispatch.Status, dispatch.Message);
        StringAssert.Contains(dispatch.Text, "下降至26000英尺");
        Assert.AreEqual(0, f.Session.EventJournal.Count(e => e.Type == AtcSessionEventType.PilotMessageReceived));
        Assert.AreEqual(1, f.Session.EventJournal.Count(e => e.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized));
        Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, (await f.Issue()).Status);
        var wrong = await f.Dialogue.SendAsync("user", "CCA1234，保持高度26000英尺", false);
        Assert.AreEqual(ReadbackStatus.Incorrect, wrong.Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNotNull(f.Session.PendingReadbackInstruction);
        var correct = await f.Dialogue.SendAsync("user", "CCA1234，下降至26000英尺", false);
        Assert.AreEqual(ReadbackStatus.Correct, correct.Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNull(f.Session.PendingReadbackInstruction);
        Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, (await f.Issue()).Status);
    }

    [TestMethod]
    public async Task NoTrustNoSourceWrongHeightConflictAndChangedFlightFailClosed()
    {
        var f = new Fixture(trust: false);
        Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, (await f.Issue()).Status);
        f = new Fixture();
        var original = f.Inputs;
        var observation = original.DescentClearance!;
        async Task Denied(HostOperationalClearanceInputs data)
        {
            f.Inputs = data;
            Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, (await f.Issue()).Status);
            Assert.IsNull(f.Session.PendingReadbackInstruction);
        }
        await Denied(original with { DescentClearance = null });
        await Denied(original with { DescentClearance = observation with { MinimumSafeAltitudeFeet = 27000 } });
        var conflict = new BridgeTrafficTarget(42,42,2,"TEST42",null,null,null,
            0,1.99,29000,360,0,false,270,270,0,10.0,0.1);
        await Denied(original with { Traffic = original.Traffic! with
        {
            ExpectedCount = 2, ReceivedCount = 2, TargetCount = 1, Targets = [conflict]
        } });
        await Denied(original with { Traffic = null });
        await Denied(original with { Traffic = original.Traffic! with { IsComplete = false } });
        await Denied(original with { Traffic = original.Traffic! with { Generation = 2 } });
        await Denied(original with { Telemetry = original.Telemetry! with
            { Json = original.Telemetry!.Json.Replace("\"simRate\":1", "\"simRate\":2") } });
        await Denied(original with { DescentClearance = observation with { FlightSequence = 2 } });
        await Denied(original with { DescentClearance = observation with { ObservedAtUtc = f.Now.AddSeconds(-10) } });
        await Denied(original with { Radio = original.Radio! with { Com1 = original.Radio!.Com1 with { ActiveFrequencyMHz = 118m } } });
        Assert.AreEqual(0, f.Session.EventJournal.Count(e => e.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized));
    }
    [TestMethod]
    public async Task ReviewedCorridorSourceBindsExactPlanRoutePositionAndEvidence()
    {
        var f = new Fixture(trustedSource: HostReviewedDescentCorridorSource.SourceName);
        var input = f.Inputs;
        var session = f.Workspace.GetClearanceSessionSnapshotBySessionId(
            f.Workspace.GetSummary("user")!.SessionId)!;
        var route = RealAtcRouteResolver.Resolve(input.AirspacePlan, input.OriginAirportRecordId,
            input.DestinationAirportRecordId, input.FrequencyPlan);
        var original = input.DescentClearance!;
        var index = original.Values.SegmentIndex;
        var hash = HostReviewedDescentCorridorSource.ComputePlanSha256(f.Plan)!;
        var reviewed = new HostReviewedDescentCorridor(hash, route.RouteId!, index,
            route.Segments[index].SegmentId, 26000, 25000, 0, 1.98, 2,
            "terrain-fixture", "procedure-fixture", f.Now.AddMinutes(-1), f.Now.AddHours(1));
        var source = new HostReviewedDescentCorridorSource([reviewed]);
        var observed = source.Capture(session, input.Telemetry, route, f.Now);
        Assert.IsNotNull(observed);
        Assert.AreEqual(original.Values, observed.Values);
        Assert.AreEqual(original.ProcessInstance, observed.ProcessInstance);
        Assert.AreEqual(original.FlightSequence, observed.FlightSequence);
        StringAssert.Contains(observed.EvidenceDetail!, "terrain=terrain-fixture");
        Assert.IsNull(source.Capture(session, input.Telemetry, route, reviewed.ExpiresAtUtc));
        Assert.IsNull(new HostReviewedDescentCorridorSource([]).Capture(session, input.Telemetry, route, f.Now));
        Assert.IsNull(new HostReviewedDescentCorridorSource([reviewed, reviewed])
            .Capture(session, input.Telemetry, route, f.Now));
        Assert.IsNull(new HostReviewedDescentCorridorSource([reviewed with { EntryLatitude = 10 }])
            .Capture(session, input.Telemetry, route, f.Now));
        Assert.IsNull(new HostReviewedDescentCorridorSource([reviewed with { SegmentId = "wrong-segment" }])
            .Capture(session, input.Telemetry, route, f.Now));
        var changed = f.Plan with { Plan = f.Plan.Plan with { Star = "CHANGED" } };
        Assert.IsNull(source.Capture(session with { ActiveFlightPlan = changed }, input.Telemetry, route, f.Now));
        Assert.ThrowsException<ArgumentException>(() =>
            new HostReviewedDescentCorridorSource([reviewed with { MinimumSafeAltitudeFeet = 27000 }]));
        // The direct producer is not an authority. Its candidate must still go
        // through the existing traffic, radio, independent gate and readback chain.
        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json")));
        var host = new HostOperationalClearanceHostSource(f.Workspace, catalog, input.AirspacePlan,
            input.FrequencyPlan,
            airportRecordIdsByIcao: new Dictionary<string, string>
            {
                ["ZBAA"] = input.OriginAirportRecordId!, ["ZSSS"] = input.DestinationAirportRecordId!
            },
            telemetry: () => input.Telemetry, traffic: () => input.Traffic,
            radio: () => input.Radio, utcNow: () => f.Now, sessionAllowed: _ => true,
            reviewedDescentCorridors: source);
        var captured = host.CaptureBySessionId(session.SessionId);
        Assert.IsNotNull(captured);
        Assert.AreEqual(observed.Values, captured.DescentClearance!.Values);
        Assert.AreSame(input.Telemetry, captured.Telemetry);
        f.Inputs = captured;
        Assert.AreEqual(HostClearanceAttemptStatus.Generated, (await f.Issue()).Status);
    }

}
