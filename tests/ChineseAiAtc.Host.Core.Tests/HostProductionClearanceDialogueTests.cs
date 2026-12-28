using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostProductionClearanceDialogueTests
{
    private static readonly DateTimeOffset Now = HostOperationalClearanceDataSourceTests.Now;
    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    private sealed class Dialogue
    {
        private readonly AtcSessionManager _manager = new();
        public HostSessionWorkspace Workspace { get; }
        public Dialogue() => Workspace = new HostSessionWorkspace(_manager);
        public AtcSession Session
        {
            get
            {
                Assert.IsTrue(_manager.TryGetSession("user", out var session));
                return session!;
            }
        }
        public bool StaleGround { get; set; }
        public bool Occupied { get; set; }
        public Action? OnGroundCapture { get; set; }
        public DateTimeOffset Clock { get; set; } = Now;
        public HostReadbackSnapshot Snapshot => new HostReadbackWorkspace(Workspace).GetSnapshot("user")!;

        public void Admit(FlightPhase phase, AtcStation station)
        {
            Assert.IsTrue(Workspace.AddAircraftWithInitialState("user", "CCA1234", phase, station).IsRegistered);
            var inputs = HostOperationalClearanceDataSourceTests.Inputs(
                Workspace.GetSummary("user")!.SessionId, "CCA1234");
            var activation = Workspace.ActivateFlightPlan("user", new FlightPlanActivationRequest
            {
                PreviewVersion = 1, PilotConfirmed = true, Callsign = "CCA1234",
                Plan = inputs.Session!.ActiveFlightPlan!.Plan
            });
            Assert.IsTrue(activation.IsAccepted, activation.Message);
        }

        public void Attach()
        {
            var setup = HostOperationalClearanceDataSourceTests.Inputs(
                Workspace.GetSummary("user")!.SessionId, "CCA1234");
            var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(Path.Combine(DataDirectory, "airport-catalog.json")));
            var facilitySession = new HostOperationalClearanceDataSourceTests.FacilitySession();
            var facility = facilitySession.Open();
            var process = facilitySession.Evidence.ProcessInstance;
            var source = new HostOperationalClearanceHostSource(Workspace, catalog,
                setup.AirspacePlan, setup.FrequencyPlan,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["ZBAA"] = "CN-APT-0017", ["ZSSS"] = "CN-APT-0074"
                },
                currentAirport: () => setup.CurrentAirport,
                telemetry: () => HostOperationalClearanceDataSourceTests.UserTelemetry(process),
                traffic: () =>
                {
                    var traffic = HostOperationalClearanceDataSourceTests.Traffic(process);
                    if (!Occupied) return traffic;
                    return traffic with
                    {
                        ExpectedCount = 2, ReceivedCount = 2, TargetCount = 1,
                        Targets = [new BridgeTrafficTarget(2, 1, 2, "TEST2", null, null, null,
                            30, 110, 0, 0, 0, true, 90, 90, 0, 10, 0)]
                    };
                },
                weather: () => HostOperationalClearanceDataSourceTests.Weather().Ambient,
                metar: () => HostOperationalClearanceDataSourceTests.Weather().Metar,
                radio: () => setup.Radio! with
                {
                    Com1 = setup.Radio!.Com1 with
                    {
                        ActiveFrequencyMHz = Workspace.GetSummary("user")!.ActiveStation == AtcStation.Tower
                            ? 118.975m : 119.975m
                    }
                },
                ground: id =>
                {
                    var summary = Workspace.GetSummary("user")!;
                    OnGroundCapture?.Invoke();
                    return setup.Ground! with
                    {
                        SessionId = id, Stand = "A1",
                        Runway = summary.CurrentFlightPhase == FlightPhase.Parked ? null : "09",
                        ObservedAtUtc = StaleGround ? Now.AddMinutes(-1) : Now.AddSeconds(-1)
                    };
                },
                facilityReceiver: _ => facility,
                facilityEvidence: _ => facilitySession.Evidence,
                utcNow: () => Clock);
            Assert.IsTrue(HostOperationalClearanceComposition.Attach(Workspace, source,
                HostOperationalClearanceDataSourceTests.RunwayPolicy(), () => Clock));
            Assert.IsFalse(HostOperationalClearanceComposition.Attach(Workspace, source,
                HostOperationalClearanceDataSourceTests.RunwayPolicy(), () => Clock));
        }

        public async Task<HostClearanceAttempt> Request(string text)
        {
            var routed = Workspace.SendPilotMessageByAircraftKey("user", "CCA1234，" + text);
            Assert.IsTrue(routed.IsProcessed, routed.Message);
            Assert.IsFalse(routed.Response!.Text.Contains("可以推出")
                || routed.Response.Text.Contains("可以起飞")
                || routed.Response.Text.Contains("沿A B滑行至"), routed.Response.Text);
            return await Workspace.GenerateCurrentClearancePhraseologyAsync(routed);
        }

        public async Task<AtcResponse> Readback(string text, ReadbackStatus status)
        {
            var routed = Workspace.SendPilotMessageByAircraftKey("user", "CCA1234，" + text);
            Assert.IsTrue(routed.IsProcessed, routed.Message);
            Assert.AreEqual(status, routed.Response!.ClearanceReadbackStatus);
            var attempt = await Workspace.GenerateCurrentClearancePhraseologyAsync(routed);
            Assert.AreEqual(HostClearanceAttemptStatus.NotApplicable, attempt.Status);
            Assert.IsNull(attempt.Phraseology);
            Assert.AreEqual(status != ReadbackStatus.Correct, Workspace.GetSummary("user")!.HasPendingReadback);
            Assert.IsTrue(Session.EventJournal.Any(item =>
                item.Type == AtcSessionEventType.ReadbackVerified && item.ReadbackStatus == status));
            return routed.Response;
        }

        public async Task Grant(string request, AtcPhraseologyScenario scenario, string words)
        {
            var before = Workspace.GetSummary("user")!;
            var result = await Request(request);
            Assert.AreEqual(HostClearanceAttemptStatus.Generated, result.Status, result.Message);
            StringAssert.Contains(result.Message, "等待复诵");
            Assert.IsTrue(result.Phraseology!.SafetyNote.IsClearanceAuthorized);
            StringAssert.Contains(result.Phraseology.Text, words);
            Assert.AreEqual(before.SessionId, Workspace.GetSummary("user")!.SessionId);
            Assert.IsTrue(Workspace.GetSummary("user")!.HasPendingReadback);
            Assert.AreEqual(result.Phraseology.ClearanceApprovalId, Snapshot.PendingInstruction!.ClearanceApprovalId);
            Assert.AreEqual(scenario, Snapshot.PendingInstruction.ClearanceScenario);
            Assert.IsNull(Snapshot.ActivePlaybackId);
            Assert.AreEqual(string.Empty, Snapshot.LastDispatch!.Text);
            Assert.AreEqual(1, Session.EventJournal.Count(item =>
                item.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized
                && item.PhraseologyApproval!.ApprovalId == result.Phraseology.ClearanceApprovalId));
        }

        public async Task Denied(string request)
        {
            var result = await Request(request);
            Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, result.Status);
            Assert.IsNull(result.Phraseology);
            Assert.IsFalse(Workspace.GetSummary("user")!.HasPendingReadback);
        }
    }

    [TestMethod]
    public async Task ActualProductionClearancePendingBlocksV2Handoff()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach();
        var handoffs = HostRadioHandoffWorkspaceTests.AttachGroundFixture(dialogue.Workspace);
        await dialogue.Grant("申请推出。", AtcPhraseologyScenario.PushbackInstruction, "可以推出");
        var approval = dialogue.Snapshot.PendingInstruction!.ClearanceApprovalId;
        var rejected = await handoffs.BeginAsync("user");
        Assert.AreEqual(HostHandoffStage.Failed, rejected.Stage);
        StringAssert.Contains(rejected.Message, "待复诵");
        Assert.AreEqual(approval, dialogue.Snapshot.PendingInstruction!.ClearanceApprovalId);
        Assert.IsNull(rejected.NewPhraseology);
        await dialogue.Readback("可以推出。", ReadbackStatus.Correct);
        Assert.IsNull(dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Golden_BeijingShanghai_PushbackTaxiTakeoffAndReadbacks()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach(); // Existing session receives the same production runtime.
        await dialogue.Grant("申请推出。", AtcPhraseologyScenario.PushbackInstruction, "可以推出");
        StringAssert.Contains((await dialogue.Readback("可以推出。", ReadbackStatus.Correct)).Text, "复诵正确");
        Assert.IsTrue(dialogue.Workspace.TransitionFlightPhase("user", FlightPhase.Parked, FlightPhase.Pushback).IsAccepted);
        await dialogue.Grant("申请滑行。", AtcPhraseologyScenario.TaxiInstruction, "沿A B滑行至A1等待");
        Assert.AreEqual("A B", dialogue.Snapshot.PendingInstruction!.TaxiRoute);
        Assert.AreEqual("A1", dialogue.Snapshot.PendingInstruction.HoldShortPoint);
        Assert.AreEqual("09", dialogue.Snapshot.PendingInstruction.Runway);
        await dialogue.Readback("沿AB滑行至A1等待，跑道09号。", ReadbackStatus.Incorrect);
        await dialogue.Readback("沿A B滑行至A2等待，跑道09号。", ReadbackStatus.Incorrect);
        await dialogue.Readback("沿A B滑行至A1等待。", ReadbackStatus.Incomplete);
        await dialogue.Readback("沿A B滑行至A1等待，跑道09号。", ReadbackStatus.Correct);
        // A test fixture represents the tower-admitted flight. No handoff or radio command is invoked.
        Assert.IsTrue(dialogue.Workspace.RemoveAircraft("user"));
        dialogue.Admit(FlightPhase.Taxi, AtcStation.Tower);
        await dialogue.Grant("申请起飞。", AtcPhraseologyScenario.TakeoffInstruction, "可以起飞");
        await dialogue.Readback("跑道09号，可以起飞。", ReadbackStatus.Correct);
        Assert.IsNull(dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Golden_FailClosed_StaleEvidenceOccupiedRunwayWrongReadbackAndPending()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach();
        dialogue.StaleGround = true;
        await dialogue.Denied("申请推出。");
        dialogue.StaleGround = false;
        await dialogue.Grant("申请推出。", AtcPhraseologyScenario.PushbackInstruction, "可以推出");
        var original = dialogue.Snapshot.PendingInstruction!.ClearanceApprovalId;
        await dialogue.Readback("可以起飞。", ReadbackStatus.Incorrect);
        await dialogue.Readback("收到。", ReadbackStatus.Incomplete);
        await dialogue.Readback("申请滑行。", ReadbackStatus.Incorrect);
        Assert.AreEqual(original, dialogue.Snapshot.PendingInstruction!.ClearanceApprovalId);
        await dialogue.Readback("可以推出。", ReadbackStatus.Correct);
        Assert.IsTrue(dialogue.Workspace.RemoveAircraft("user"));
        dialogue.Admit(FlightPhase.Taxi, AtcStation.Tower);
        dialogue.Occupied = true;
        await dialogue.Denied("申请起飞。");
    }

    [TestMethod]
    public async Task Golden_PhaseChangesDuringEvidenceCapture_NoGrant()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach();
        var calls = 0;
        dialogue.OnGroundCapture = () =>
        {
            if (++calls == 2)
                Assert.IsTrue(dialogue.Workspace.TransitionFlightPhase("user", FlightPhase.Parked, FlightPhase.Pushback).IsAccepted);
        };
        await dialogue.Denied("申请推出。");
        Assert.AreEqual(FlightPhase.Pushback, dialogue.Workspace.GetSummary("user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public async Task Golden_ExpiresDuringReviewAndExistingPendingBlockNewAuthorization()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach();
        var count = 0;
        dialogue.OnGroundCapture = () =>
        {
            if (++count == 2) dialogue.Clock = Now.AddSeconds(10);
        };
        await dialogue.Denied("申请推出。");
        Assert.IsFalse(dialogue.Session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized));

        dialogue.Clock = Now;
        dialogue.OnGroundCapture = null;
        var pending = new ReadbackInstruction { Callsign = "CCA1234", AltitudeFeet = 5000 };
        new HostReadbackWorkspace(dialogue.Workspace).SetPreviewInstruction("user", pending);
        var rejected = await dialogue.Request("申请推出。");
        Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, rejected.Status);
        Assert.IsNull(rejected.Phraseology);
        Assert.AreEqual(pending.Id, dialogue.Snapshot.PendingInstruction!.Id);
    }

    [TestMethod]
    public async Task DesktopComposition_ValidFilesAndMissingLiveInputsRemainFailClosed()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        Assert.IsTrue(HostOperationalClearanceComposition.TryAttachFromData(dialogue.Workspace, DataDirectory,
            out var detail, userLedgerPath: Path.Combine(DataDirectory, "nonexistent-user-ledger.json")), detail);
        await dialogue.Denied("申请推出。");
        var missing = new Dialogue();
        missing.Admit(FlightPhase.Parked, AtcStation.Ground);
        Assert.IsFalse(HostOperationalClearanceComposition.TryAttachFromData(missing.Workspace,
            Path.Combine(DataDirectory, "missing"), out _));
        var attempt = await missing.Request("申请推出。");
        Assert.AreEqual(HostClearanceAttemptStatus.RuntimeUnavailable, attempt.Status);
    }
}
