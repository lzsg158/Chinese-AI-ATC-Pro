using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostRadioHandoffWorkspaceTests
{
    private static string Data => Path.Combine(AppContext.BaseDirectory, "data");
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = HostOperationalClearanceDataSourceTests.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    // Only the external radio/observation sources are synthetic; routing, V2,
    // clearance/message arbitration, receipt and settlement rules are production.
    private sealed class Radio(Clock clock, RealAtcRouteResolution route) : IHostRadioControllerV2
    {
        public HostHandoffControl Control = new(true, 1, 1);
        public decimal Active = route.Segments[0].FrequencyMHz;
        public decimal Standby = route.Segments[1].FrequencyMHz;
        private long sequence = 100;
        private RadioOperationReceipt? receipt;
        public readonly List<RadioOperationKind> Writes = [];
        public bool BadReceipt;
        public bool StaleSettlement;
        public TaskCompletionSource<RadioOperationReceipt>? Delay;
        public RadioOperationKind? DelayKind;
        public RadioOperationReceipt? DelayedReceipt;
        private RadioObservation Observe(RadioUnit unit) => new(unit, RadioAvailabilityStatus.Available,
            Active, Standby, 25m, Control.Generation, ++sequence, clock.Now);
        public Task<RadioObservation?> ReadInitialObservationAsync(RadioUnit unit, CancellationToken token) =>
            Task.FromResult<RadioObservation?>(Observe(unit));
        public Task<RadioObservation> ReadObservationAsync(HandoffOperationContext c, CancellationToken token = default) =>
            Task.FromResult(Observe(c.RadioUnit));
        public Task<RadioCapabilitySnapshot> ReadCapabilitiesAsync(RadioUnit unit, CancellationToken token = default)
        {
            const RadioCapabilitySupport y = RadioCapabilitySupport.Supported;
            return Task.FromResult(new RadioCapabilitySnapshot(unit, RadioAvailabilityStatus.Available,
                Control.Generation, ++sequence, clock.Now, new(y,y,y,y,y,y,y,y,y,y,y,y), 25m));
        }
        private Task<RadioOperationReceipt> Write(HandoffOperationContext c, string id, RadioOperationKind kind)
        {
            Writes.Add(kind);
            if (kind == RadioOperationKind.TuneStandby) Standby = c.TargetFrequencyMHz;
            else (Active, Standby) = (Standby, Active);
            receipt = new(BadReceipt ? "old-operation" : id, c.HandoffId, c.RadioUnit,
                c.RadioConnectionGeneration, kind, RadioOperationLifecycleStatus.ObservedApplied,
                c.TargetFrequencyMHz, clock.Now, clock.Now, ++sequence);
            if (Delay is not null && (DelayKind is null || kind == DelayKind))
            { DelayedReceipt = receipt; return Delay.Task; }
            return Task.FromResult(receipt!);
        }
        public Task<RadioOperationReceipt> TuneStandbyAsync(HandoffOperationContext c, string id, CancellationToken token = default) =>
            Write(c, id, RadioOperationKind.TuneStandby);
        public Task<RadioOperationReceipt> ActivateStandbyAsync(HandoffOperationContext c, string id, CancellationToken token = default) =>
            Write(c, id, RadioOperationKind.ActivateStandby);
        public Task<RadioOperationReceipt> ReadOperationReceiptAsync(HandoffOperationContext c, string id, CancellationToken token = default) =>
            Task.FromResult(receipt!);
        public Task<RadioCommandSettlement?> ReadSettlementAsync(HandoffOperationContext c, string id,
            RadioOperationKind kind, CancellationToken token) => Task.FromResult<RadioCommandSettlement?>(
                new(c, id, kind, Control.Generation, Control.Epoch, StaleSettlement ? 1 : ++sequence, clock.Now));
    }

    private sealed class DeferredCandidate : IAiIntentCandidateProvider
    {
        public string ProviderId => "test-deferred";
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<AiIntentCandidate?> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<AiIntentCandidate?> TryGetCandidateAsync(AiIntentCandidateContext context, CancellationToken token = default)
        {
            Entered.TrySetResult();
            return Completion.Task;
        }
    }

    private sealed class Fixture
    {
        public readonly AtcSessionManager Manager = new();
        public readonly HostSessionWorkspace Sessions;
        public readonly HostRadioHandoffWorkspace Handoffs;
        public readonly Clock Clock = new();
        public readonly Radio Radio;
        public readonly RealAtcRouteResolution Route;
        public readonly AtcAirspacePlan Airspace;
        public int Index;
        public bool StaleRoute;
        public bool WrongVersion;
        public bool OmitAvailability;
        private long availabilitySequence;
        public Fixture(FlightPhase phase = FlightPhase.Parked, AtcStation station = AtcStation.ClearanceDelivery, int index = 0)
        {
            Sessions = new(Manager);
            Assert.IsTrue(Sessions.AddAircraftWithInitialState("user", "CCA1234", phase, station).IsRegistered);
            var inputs = HostOperationalClearanceDataSourceTests.Inputs(Session.SessionId, "CCA1234");
            Airspace = inputs.AirspacePlan!;
            Route = RealAtcRouteResolver.Resolve(Airspace, "CN-APT-0017", "CN-APT-0074", inputs.FrequencyPlan);
            Assert.IsTrue(Route.IsAvailable);
            Activate(1);
            Index = index;
            Radio = new(Clock, Route) { Active = Route.Segments[index].FrequencyMHz };
            Handoffs = new(Sessions, Data, Radio, () => Radio.Control,
                snapshot => new(snapshot.SessionId, snapshot.ActivePlanVersion!.Value,
                    Route.RouteId!, Airspace.PlanVersion, WrongVersion ? "old" : inputs.FrequencyPlan!.PlanVersion, Index, Route.Segments[Index].SegmentId, snapshot.ActiveStation,
                    snapshot.CurrentFlightPhase, RadioUnit.COM1, StaleRoute ? Clock.Now.AddMinutes(-1) : Clock.Now,
                    new("test-availability", 1, 0), new("test-contact", 1, 0)),
                Availability, Clock, new Dictionary<string, string> { ["ZBAA"] = "CN-APT-0017", ["ZSSS"] = "CN-APT-0074" });
        }
        public AtcSession Session
        {
            get { Assert.IsTrue(Manager.TryGetSession("user", out var s)); return s!; }
        }
        public void Activate(long version)
        {
            var inputs = HostOperationalClearanceDataSourceTests.Inputs(Session.SessionId, "CCA1234");
            var result = Sessions.ActivateFlightPlan("user", new FlightPlanActivationRequest
            {
                PreviewVersion = version, PilotConfirmed = true, Callsign = "CCA1234",
                Plan = inputs.Session!.ActiveFlightPlan!.Plan
            });
            Assert.IsTrue(result.IsAccepted, result.Message);
        }
        private IReadOnlyList<HostHandoffAvailabilityInput> Availability(HandoffOperationContext c)
        {
            if (OmitAvailability) return [];
            ControllerAvailabilityObservation Observe(bool link) =>
                new(c.SessionId, c.PlanVersion, c.CoverageVersion, c.FrequencyPlanVersion, 1,
                    ++availabilitySequence, Clock.Now,
                    link ? ControllerAvailabilitySubjectKind.DirectedHandoffLink : ControllerAvailabilitySubjectKind.Position,
                    link ? c.DirectedHandoffLinkId! : c.TargetPositionId,
                    link ? c.SourcePositionId : null, link ? c.TargetPositionId : null,
                    ControllerAvailabilityStatus.Available, ControllerAvailabilityFailureKind.None,
                    "test-availability", Guid.NewGuid().ToString("N"), null);
            return [new(Observe(false)), new(Observe(true))];
        }
        public void Phase(FlightPhase next)
        {
            var result = Sessions.TransitionFlightPhase("user", Session.CurrentFlightPhase, next);
            Assert.IsTrue(result.IsAccepted, result.Message);
        }
        public Task<HostRadioHandoffStatus> Begin() => Handoffs.BeginAsync("user");
        public AtcPilotMessageRoutingResult Send(string message) => Sessions.SendPilotMessageByAircraftKey("user", message);
        public string Correct(HostRadioHandoffStatus status) =>
            $"CCA1234，联系{status.TargetName}，频率{status.Request!.TargetFrequencyMHz.ToString("0.000", CultureInfo.InvariantCulture)}。";
        public void Readback(HostRadioHandoffStatus status)
        {
            var result = Send(Correct(status));
            Assert.IsTrue(result.IsProcessed, result.Message);
            Assert.AreEqual(ReadbackStatus.Correct, result.Response!.HandoffReadbackStatus, result.Response.Text);
            Assert.IsNull(result.Response.ClearanceReadbackStatus);
            Assert.AreEqual(HostHandoffStage.Authorized, Handoffs.GetStatus("user").Stage);
        }
    }

    // Used by the actual 2-3 production-composition regression; only radio/observations are test sources.
    internal static HostRadioHandoffWorkspace AttachGroundFixture(HostSessionWorkspace sessions)
    {
        var snapshot = sessions.GetClearanceSessionSnapshot("user")!;
        var inputs = HostOperationalClearanceDataSourceTests.Inputs(snapshot.SessionId, snapshot.Callsign);
        var route = RealAtcRouteResolver.Resolve(inputs.AirspacePlan, "CN-APT-0017", "CN-APT-0074", inputs.FrequencyPlan);
        Assert.IsTrue(route.IsAvailable);
        var clock = new Clock();
        var radio = new Radio(clock, route) { Active = route.Segments[1].FrequencyMHz };
        return new(sessions, Data, radio, () => radio.Control,
            current => new(current.SessionId, current.ActivePlanVersion!.Value,
                route.RouteId!, inputs.AirspacePlan!.PlanVersion, inputs.FrequencyPlan!.PlanVersion,
                1, route.Segments[1].SegmentId, current.ActiveStation, current.CurrentFlightPhase,
                RadioUnit.COM1, clock.Now, new("test-availability", 1, 0)),
            _ => [], clock, new Dictionary<string, string> { ["ZBAA"] = "CN-APT-0017", ["ZSSS"] = "CN-APT-0074" });
    }

    [TestMethod]
    public async Task DefaultHostWithoutControllerFailsClosed()
    {
        var sessions = new HostSessionWorkspace(new AtcSessionManager());
        var handoffs = new HostRadioHandoffWorkspace(sessions, Data);
        var status = await handoffs.BeginAsync("user");
        Assert.AreEqual(HostHandoffStage.Unavailable, status.Stage);
        StringAssert.Contains(handoffs.GetStatus("user").Message, "尚未接入真实 COM");
        Assert.IsNull(status.Request);
        Assert.IsNull(status.NewPhraseology);
    }

    [TestMethod]
    public async Task Speech_V2PublishedTransferRequiresActualReadbackOutputBeforeRadioWrites()
    {
        // The synthetic radio's observations are injected; real 2-4 routing
        // and V2 verification/settlement remain unchanged.
        var f = new Fixture(FlightPhase.Cruise, AtcStation.Center, 4);
        var device = new OfflineHostSpeechDevice();
        var audio = new GlobalAudioManager();
        int id = 0;
        var speech = new HostSpeechWorkspace(f.Sessions, audio, device.Adapters,
            _ => new(RadioUnit.COM1, f.Radio.Active, f.Radio.Control.Generation),
            f.Clock, () => (++id).ToString());
        speech.Select("user");
        var messages = new HostDialogueWorkspace(f.Sessions, speech);
        HostDialogueResult? readback = null;
        speech.SubmitPilotMessageAsync = async (key, text, source) =>
            readback = await messages.SendAsync(key, text, false, source);
        var begin = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, begin.Stage, begin.Message);
        Assert.AreEqual(begin.NewPhraseology, audio.PendingRequests.Single().Text);
        var controller = speech.PumpOnceAsync();
        speech.Poll();
        var premature = await messages.SendAsync("user", f.Correct(begin), false);
        Assert.IsFalse(premature.Routing.IsProcessed);
        Assert.AreEqual(HostHandoffStage.Failed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
        Assert.AreEqual(0, f.Radio.Writes.Count);
        device.Finish(HostAudioTerminal.Completed);
        await controller;
        var pilot = speech.PumpOnceAsync();
        speech.Poll();
        Assert.AreEqual(HostHandoffStage.Failed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
        Assert.AreEqual(0, f.Radio.Writes.Count);
        device.Finish(HostAudioTerminal.Completed);
        await pilot;
        Assert.AreEqual(ReadbackStatus.Correct, readback!.Routing.Response!.HandoffReadbackStatus);
        Assert.IsFalse(speech.BlocksHandoff("user"));
        Assert.AreEqual(HostHandoffStage.Completed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
        CollectionAssert.AreEqual(new[] { RadioOperationKind.TuneStandby, RadioOperationKind.ActivateStandby }, f.Radio.Writes);
        Assert.AreEqual(1, device.MaximumConcurrent);
    }

    [TestMethod]
    public async Task Golden_EntireResolvedBeijingJinanShanghaiChain()
    {
        var f = new Fixture();
        var id = f.Session.SessionId;
        Assert.AreEqual(10, f.Route.Segments.Count);
        var passed = new List<string>();
        Guid? previousStamp = null;
        for (var i = 0; i < f.Route.Segments.Count - 1; i++)
        {
            switch (i)
            {
                case 1: f.Phase(FlightPhase.Taxi); f.Phase(FlightPhase.Takeoff); break;
                case 2: f.Phase(FlightPhase.Climb); break;
                case 3: f.Phase(FlightPhase.Cruise); break;
                case 5: f.Activate(2); Assert.IsTrue(f.Handoffs.RepublishReleasedRoute("user")); break;
                case 6: f.Phase(FlightPhase.Descent); f.Phase(FlightPhase.Approach); break;
                case 7: f.Phase(FlightPhase.Landing); break;
                case 8: f.Phase(FlightPhase.Taxi); break;
            }
            var source = f.Route.Segments[i];
            var target = f.Route.Segments[i + 1];
            var begin = await f.Begin();
            Assert.AreEqual(HostHandoffStage.AwaitingReadback, begin.Stage, begin.Message);
            if (i == 5) Assert.AreNotEqual(previousStamp, begin.RouteStamp);
            previousStamp = begin.RouteStamp;
            Assert.IsNotNull(begin.NewPhraseology);
            Assert.AreEqual(source.DisplayName, begin.SourceName);
            Assert.AreEqual(target.DisplayName, begin.TargetName);
            Assert.AreEqual(source.SegmentId, begin.Request!.SourcePositionId);
            Assert.AreEqual(target.SegmentId, begin.Request.TargetPositionId);
            Assert.AreEqual(source.FrequencyMHz, begin.Request.ExpectedActiveFrequencyMHz);
            Assert.AreEqual(target.FrequencyMHz, begin.Request.TargetFrequencyMHz);
            var sourcePlan = f.Airspace.Segments.Single(x => x.Id == source.SegmentId);
            var targetPlan = f.Airspace.Segments.Single(x => x.Id == target.SegmentId);
            Assert.AreEqual(f.Airspace.Frequencies.Single(x => x.Id == sourcePlan.FrequencyId).FrequencyMHz,
                begin.Request.ExpectedActiveFrequencyMHz);
            Assert.AreEqual(f.Airspace.Frequencies.Single(x => x.Id == targetPlan.FrequencyId).FrequencyMHz,
                begin.Request.TargetFrequencyMHz);
            StringAssert.Contains(begin.NewPhraseology, target.DisplayName);
            StringAssert.Contains(begin.NewPhraseology, target.FrequencyMHz.ToString("0.000", CultureInfo.InvariantCulture));
            StringAssert.Contains(begin.Describe(), source.DisplayName);
            Assert.AreEqual(i * 2, f.Radio.Writes.Count);
            f.Readback(begin);
            var result = await f.Handoffs.ExecuteAuthorizedAsync("user");
            Assert.AreEqual(HostHandoffStage.Completed, result.Stage, result.Message);
            Assert.AreEqual(target.FrequencyMHz, f.Radio.Active);
            Assert.AreEqual(begin.Request.TargetStation, f.Session.ActiveStation);
            Assert.AreEqual(id, f.Session.SessionId);
            Assert.IsNull(f.Session.PendingHandoffId);
            Assert.AreEqual((i + 1) * 2, f.Radio.Writes.Count);
            Assert.AreEqual(RadioOperationKind.TuneStandby, f.Radio.Writes[^2]);
            Assert.AreEqual(RadioOperationKind.ActivateStandby, f.Radio.Writes[^1]);
            passed.Add(target.DisplayName);
            f.Index++;
            Assert.AreEqual(ControllerContactStateV2.AwaitingResponse, f.Handoffs.GetContact("user")!.State);
            f.Clock.Now = f.Clock.Now.AddMilliseconds(1);
            var contact = new ControllerContactObservation(id, begin.Request.HandoffId, target.SegmentId,
                RadioUnit.COM1, 1, i + 1, f.Clock.Now, "test-contact", "contact-" + i,
                ControllerContactVerificationStatus.Verified);
            Assert.IsTrue(f.Handoffs.RecordContact("user", contact));
            Assert.AreEqual(ControllerContactStateV2.Confirmed, f.Handoffs.GetContact("user")!.State);
        }
        CollectionAssert.Contains(passed, "济南区调");
        CollectionAssert.Contains(passed, "上海区调");
        Assert.AreEqual(HostHandoffStage.Unavailable, (await f.Begin()).Stage);
    }

    [TestMethod]
    public async Task ReadbackExclusiveAndPendingClearanceBlocksBegin()
    {
        var f = new Fixture();
        f.Session.SetPendingReadbackInstruction(new ReadbackInstruction { Callsign = "CCA1234", Runway = "09" });
        Assert.AreEqual(HostHandoffStage.Failed, (await f.Begin()).Stage);
        Assert.AreEqual(ReadbackStatus.Correct, f.Session.VerifyReadback("CCA1234，跑道09号。").Status);
        var start = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, start.Stage, start.Message);
        var incomplete = f.Send("CCA1234");
        Assert.AreEqual(ReadbackStatus.Incomplete, incomplete.Response!.HandoffReadbackStatus);
        var request = f.Send("CCA1234，申请起飞。");
        Assert.AreEqual(ReadbackStatus.Incorrect, request.Response!.HandoffReadbackStatus);
        Assert.IsNull(request.Response.ClearanceReadbackStatus);
        var history = f.Session.History.Count;
        var ai = await f.Sessions.SendPilotMessageByAircraftKeyWithAiCandidateAsync("user",
            "CCA1234，我想改频。", new DemoAiIntentCandidateProvider());
        Assert.IsNotNull(ai.Response!.HandoffReadbackStatus);
        Assert.IsNull(ai.AiIntentCandidateEvaluation);
        Assert.AreEqual(history + 1, f.Session.History.Count);
        Assert.AreEqual(HostClearanceAttemptStatus.NotApplicable,
            (await f.Sessions.GenerateCurrentClearancePhraseologyAsync(request)).Status);
        Assert.IsNull(f.Session.PendingReadbackInstruction);
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, f.Handoffs.GetStatus("user").Stage);
        Assert.AreEqual(HostHandoffStage.Failed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
        Assert.AreEqual(0, f.Radio.Writes.Count);
        f.Readback(start);
        Assert.AreEqual(HostHandoffStage.Completed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
    }

    [TestMethod]
    public async Task StaleEvidenceRevocationAndOldReceiptNeverComplete()
    {
        var f = new Fixture { StaleRoute = true };
        Assert.AreEqual(HostHandoffStage.Unavailable, (await f.Begin()).Stage);
        f.StaleRoute = false;
        f.WrongVersion = true;
        Assert.AreEqual(HostHandoffStage.Unavailable, (await f.Begin()).Stage);
        f.WrongVersion = false;
        f.OmitAvailability = true;
        Assert.AreEqual(HostHandoffStage.Failed, (await f.Begin()).Stage);
        f.OmitAvailability = false;
        var first = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, first.Stage);
        f.Clock.Now = f.Clock.Now.AddMinutes(1);
        Assert.AreEqual(HostHandoffStage.Cancelled, f.Handoffs.GetStatus("user").Stage);
        var second = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, second.Stage);
        Assert.IsTrue(f.Handoffs.RevokeAvailability("user"));
        Assert.AreEqual(HostHandoffStage.Cancelled, f.Handoffs.GetStatus("user").Stage);
        var third = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, third.Stage);
        f.Readback(third);
        f.Radio.BadReceipt = true;
        Assert.AreNotEqual(HostHandoffStage.Completed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
        Assert.AreEqual(AtcStation.ClearanceDelivery, f.Session.ActiveStation);
        Assert.AreEqual(1, f.Radio.Writes.Count);
    }

    [TestMethod]
    public async Task ReconnectAndLateReceiptCannotAdvanceNewState()
    {
        var f = new Fixture();
        var first = await f.Begin();
        f.Readback(first);
        f.Radio.Delay = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var executing = f.Handoffs.ExecuteAuthorizedAsync("user");
        Assert.AreEqual(HostHandoffStage.VerifyingStandby, f.Handoffs.GetStatus("user").Stage);
        f.Radio.Control = new(false, 1, 1);
        f.Handoffs.Refresh();
        f.Radio.Control = new(true, 2, 2);
        f.Handoffs.Refresh();
        f.Radio.Delay.SetResult(f.Radio.DelayedReceipt!);
        var old = await executing;
        Assert.AreNotEqual(HostHandoffStage.Completed, old.Stage);
        Assert.AreEqual(AtcStation.ClearanceDelivery, f.Session.ActiveStation);
        f.Radio.Delay = null;
        await f.Handoffs.ReconcileOutstandingAsync();
        var current = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, current.Stage, current.Message);
        Assert.AreNotEqual(first.Request!.HandoffId, current.Request!.HandoffId);
        f.Readback(current);
        Assert.AreEqual(HostHandoffStage.Completed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
    }

    [TestMethod]
    public async Task AircraftRemovalAndPlanReplacementRevoke()
    {
        var f = new Fixture();
        var initial = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, initial.Stage);
        f.Activate(2);
        Assert.AreEqual(HostHandoffStage.Cancelled, f.Handoffs.GetStatus("user").Stage);
        var next = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, next.Stage, next.Message);
        Assert.AreNotEqual(initial.RouteStamp, next.RouteStamp);
        Assert.IsTrue(f.Sessions.RemoveAircraft("user"));
        Assert.AreNotEqual(HostHandoffStage.Completed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
        Assert.AreEqual(0, f.Radio.Writes.Count);
    }

    [TestMethod]
    public async Task IdentityAndControlEpochChangesRevokeAndLegacyConfirmationCannotBypass()
    {
        var f = new Fixture();
        // Pilot/AI text outside a V2 operation cannot create or authorize one.
        var unsolicited = await f.Sessions.SendPilotMessageByAircraftKeyWithAiCandidateAsync("user",
            $"CCA1234，联系{f.Route.Segments[1].DisplayName}，频率{f.Route.Segments[1].FrequencyMHz.ToString("0.000", CultureInfo.InvariantCulture)}。", new DemoAiIntentCandidateProvider());
        Assert.IsTrue(unsolicited.IsProcessed);
        Assert.IsNull(f.Session.PendingHandoffId);
        Assert.AreEqual(0, f.Radio.Writes.Count);
        var first = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, first.Stage);
        Assert.AreEqual(ControllerHandoffStatus.RadioNotVerified,
            f.Session.TryConfirmControllerHandoff(first.Request!.TargetStation,
                new RadioState { RadioUnit = RadioUnit.COM1, IsAvailable = true,
                    ActiveFrequencyMHz = first.Request.TargetFrequencyMHz, ObservedAt = f.Clock.Now }).Status);
        Assert.ThrowsException<InvalidOperationException>(() => f.Session.SetActiveStation(AtcStation.Ground));
        f.Radio.Control = new(true, 1, 2);
        Assert.AreEqual(HostHandoffStage.Cancelled, f.Handoffs.GetStatus("user").Stage);
        var next = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, next.Stage);
        f.Session.UpdateAircraft(f.Session.Aircraft with { Callsign = "CCA9999" });
        Assert.AreEqual(HostHandoffStage.Cancelled, f.Handoffs.GetStatus("user").Stage);
        Assert.IsNull(f.Session.PendingHandoffId);
        Assert.AreEqual(HostHandoffStage.Failed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
        Assert.AreEqual(0, f.Radio.Writes.Count);
    }

    [TestMethod]
    public async Task DeferredAiMessageCannotBecomeReadbackForLaterHandoff()
    {
        var f = new Fixture();
        const string oldMessage = "CCA1234，今天天气不错。";
        var provider = new DeferredCandidate();
        var old = f.Sessions.SendPilotMessageByAircraftKeyWithAiCandidateAsync("user", oldMessage, provider);
        await provider.Entered.Task;
        var rejected = await f.Begin();
        Assert.AreEqual(HostHandoffStage.Failed, rejected.Stage);
        StringAssert.Contains(rejected.Message, "AI 候选");
        provider.Completion.SetResult(null);
        Assert.IsTrue((await old).IsProcessed);
        // Even a direct manager caller outside the Host message queue cannot
        // relabel an earlier deferred message as V2 readback after Begin.
        provider = new DeferredCandidate();
        var deferred = f.Manager.ProcessPilotMessageWithAiCandidateAsync("user", oldMessage, provider, "pre-begin");
        await provider.Entered.Task;
        var begin = await f.Begin();
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, begin.Stage, begin.Message);
        var history = f.Session.History.Count;
        provider.Completion.SetResult(null);
        var stale = await deferred;
        Assert.AreEqual(AtcPilotMessageRoutingStatus.HandoffContextChanged, stale.Status);
        Assert.AreEqual(history, f.Session.History.Count);
        Assert.AreEqual(HostHandoffStage.AwaitingReadback, f.Handoffs.GetStatus("user").Stage);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.DuplicateEvent,
            f.Sessions.SendPilotMessageByAircraftKey("user", oldMessage, "pre-begin").Status);
        Assert.AreEqual(0, f.Radio.Writes.Count);
        f.Readback(begin);
        Assert.AreEqual(HostHandoffStage.Completed, (await f.Handoffs.ExecuteAuthorizedAsync("user")).Stage);
    }

    [TestMethod]
    public async Task ActivationRequiresIndependentFreshSettlementEvenWithAppliedReceipt()
    {
        var f = new Fixture();
        var begin = await f.Begin();
        f.Readback(begin);
        f.Radio.DelayKind = RadioOperationKind.ActivateStandby;
        f.Radio.Delay = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var executing = f.Handoffs.ExecuteAuthorizedAsync("user");
        Assert.AreEqual(HostHandoffStage.VerifyingActivation, f.Handoffs.GetStatus("user").Stage);
        f.Radio.StaleSettlement = true;
        f.Radio.Delay.SetResult(f.Radio.DelayedReceipt!);
        var result = await executing;
        Assert.AreNotEqual(HostHandoffStage.Completed, result.Stage);
        Assert.AreEqual(AtcStation.ClearanceDelivery, f.Session.ActiveStation);
        Assert.IsTrue(f.Handoffs.HasUnsettledWrite);
        f.Radio.StaleSettlement = false;
        Assert.IsTrue(await f.Handoffs.ReconcileOutstandingAsync());
        Assert.IsFalse(f.Handoffs.HasUnsettledWrite);
        Assert.AreEqual(AtcStation.ClearanceDelivery, f.Session.ActiveStation);
        Assert.AreEqual(2, f.Radio.Writes.Count);
    }

    [TestMethod]
    public async Task RouteStampPhaseAndSegmentChangesRevokeWithoutSkipping()
    {
        var f = new Fixture();
        var first = await f.Begin();
        Assert.IsTrue(f.Handoffs.CancelReleasedRoute("user", first.RouteStamp!.Value));
        Assert.AreEqual(HostHandoffStage.Cancelled, f.Handoffs.GetStatus("user").Stage);
        Assert.AreEqual(HostHandoffStage.Failed, (await f.Begin()).Stage);
        Assert.IsTrue(f.Handoffs.RepublishReleasedRoute("user"));
        var next = await f.Begin();
        Assert.AreNotEqual(first.RouteStamp, next.RouteStamp);
        Assert.IsTrue(f.Handoffs.RepublishReleasedRoute("user"));
        Assert.AreEqual(HostHandoffStage.Cancelled, f.Handoffs.GetStatus("user").Stage);
        var third = await f.Begin();
        f.Phase(FlightPhase.Pushback);
        Assert.AreEqual(HostHandoffStage.Cancelled, f.Handoffs.GetStatus("user").Stage);
        f.Index = 2;
        Assert.AreEqual(HostHandoffStage.Unavailable, (await f.Begin()).Stage);
        Assert.AreEqual(0, f.Radio.Writes.Count);
    }
}
