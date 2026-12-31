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
        public Fixture(bool trust = true)
        {
            HostSessionWorkspace? workspace = null;
            var source = new HostOperationalClearanceDataSource(sessionId =>
                Inputs with { Session = workspace!.GetClearanceSessionSnapshotBySessionId(sessionId) },
                new HostOperationalClearancePolicy
                {
                    TrustRadioObservation = true, TrustDescentClearanceSource = trust,
                    TrustedDescentClearanceSource = trust ? "test-descent-corridor" : null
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
                    """{"callsign":"CCA1234","flightSequence":1,"lat":0,"lon":1.98,"altitudeFt":33000,"groundSpeedKt":360,"verticalFpm":0,"headingDeg":90,"onGround":false,"paused":false}"""),
                Radio = setup.Radio! with
                {
                    Com1 = setup.Radio!.Com1 with { ActiveFrequencyMHz = route.Segments[index].FrequencyMHz }
                },
                DescentClearance = new HostDescentClearanceObservation("test-descent-corridor", id,
                    process, 1, 1, Now.AddSeconds(-1),
                    new DescentClearanceValues(1, route.RouteId!, index, 26000),
                    25000, TrafficSeparationStatus.Satisfied)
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
        await Denied(original with { DescentClearance = observation with { TrafficStatus = TrafficSeparationStatus.Conflict } });
        await Denied(original with { DescentClearance = observation with { FlightSequence = 2 } });
        await Denied(original with { DescentClearance = observation with { ObservedAtUtc = f.Now.AddSeconds(-10) } });
        await Denied(original with { Radio = original.Radio! with { Com1 = original.Radio!.Com1 with { ActiveFrequencyMHz = 118m } } });
        Assert.AreEqual(0, f.Session.EventJournal.Count(e => e.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized));
    }
}
