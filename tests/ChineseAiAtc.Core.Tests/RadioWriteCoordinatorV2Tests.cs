using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Status = ChineseAiAtc.Core.Models.RadioOperationLifecycleStatus;
using Kind = ChineseAiAtc.Core.Models.RadioOperationKind;
using Result = ChineseAiAtc.Core.Services.RadioWriteResolution;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed partial class RadioWriteCoordinatorV2Tests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
    private const Kind Swap = Kind.ActivateStandby;
    private const Kind Tune = Kind.TuneStandby;
    private const RadioCapabilitySupport Yes = RadioCapabilitySupport.Supported;

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Adapter : IRadioControllerV2
    {
        public int Calls;
        public Status Response = Status.Unknown;
        public Task<RadioOperationReceipt>? Delayed;

        private Task<RadioOperationReceipt> Send(HandoffOperationContext c, string id, Kind kind)
        {
            Interlocked.Increment(ref Calls);
            return Delayed ?? Task.FromResult(Receipt(c, id, Response, kind));
        }

        public Task<RadioOperationReceipt> ActivateStandbyAsync(HandoffOperationContext c, string id,
            CancellationToken token) => Send(c, id, Swap);
        public Task<RadioOperationReceipt> TuneStandbyAsync(HandoffOperationContext c, string id,
            CancellationToken token) => Send(c, id, Tune);
        public Task<RadioOperationReceipt> ReadOperationReceiptAsync(HandoffOperationContext c,
            string id, CancellationToken token) => throw new NotSupportedException();
        public Task<RadioCapabilitySnapshot> ReadCapabilitiesAsync(RadioUnit unit,
            CancellationToken token) => throw new NotSupportedException();
        public Task<RadioObservation> ReadObservationAsync(HandoffOperationContext c,
            CancellationToken token) => throw new NotSupportedException();
    }

    private readonly Clock clock = new();
    private readonly Adapter adapter = new();
    private readonly RadioWriteCoordinatorV2 coordinator;

    public RadioWriteCoordinatorV2Tests() => coordinator = new(adapter, 7, 9, clock);

    private static HandoffOperationContext Request(string id = "H1", RadioUnit unit = RadioUnit.COM1,
        long generation = 7, long epoch = 9, long baseline = 100, string session = "S1") =>
        new(session, id, "A", "B", AtcStation.Ground, AtcStation.Tower,
            "P", "C", "F", null, null, "APT", null, FlightPhase.Climb, 4,
            generation, baseline, null, null, 0, null, null, 0,
            unit, 121.775m, 119.275m, 118.275m, 25m, Start, epoch);

    private static RadioOperationReceipt Receipt(HandoffOperationContext c, string id,
        Status status, Kind kind = Swap, long sequence = 103) =>
        new(id, c.HandoffId, c.RadioUnit, c.RadioConnectionGeneration, kind, status,
            c.TargetFrequencyMHz, Start, status == Status.ObservedApplied ? Start : null,
            status == Status.ObservedApplied ? sequence : null);

    private static RadioCommandSettlement Proof(HandoffOperationContext c, string id = "OP1",
        Kind kind = Swap, long sequence = 104) =>
        new(c, id, kind, c.RadioConnectionGeneration, c.ControlEpoch, sequence, Start);

    private static RadioObservation Read(HandoffOperationContext c, long sequence = 105,
        decimal? active = 118.275m, decimal? standby = 121.775m) =>
        new(c.RadioUnit, RadioAvailabilityStatus.Available, active, standby, 25m,
            c.RadioConnectionGeneration, sequence, Start);

    private Task<bool> Dispatch(HandoffOperationContext c, string id = "OP1", Kind kind = Swap,
        long? sequence = null, decimal? standby = null, decimal spacing = 25m, CancellationToken cancellation = default)
    {
        var caps = new RadioCapabilitySnapshot(c.RadioUnit, RadioAvailabilityStatus.Available,
            c.RadioConnectionGeneration, c.RadioObservationSequenceBaseline + 1, Start,
            new(Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes), spacing);
        return coordinator.TryDispatchAsync(c, id, kind, caps,
            Read(c, sequence ?? c.RadioObservationSequenceBaseline + 2, c.ExpectedActiveFrequencyMHz,
                standby ?? (kind == Swap ? c.TargetFrequencyMHz : c.ExpectedStandbyFrequencyMHz)), cancellation);
    }

    [TestMethod]
    public void PhraseologyHandoff_OnlyCurrentOwnerMayFormatExactVerifiedRoute()
    {
        var data = Path.Combine(Path.GetDirectoryName(typeof(RadioWriteCoordinatorV2Tests).Assembly.Location)!, "data");
        var frequencyPlan = FrequencyPlanJson.Deserialize(File.ReadAllText(Path.Combine(data, "frequency-plan.json")));
        var airspace = RealAtcAirspaceJson.Deserialize(File.ReadAllText(Path.Combine(data, "real-atc-airspace.json")));
        var resolved = RealAtcRouteResolver.Resolve(airspace, "CN-APT-0017", "CN-APT-0074", frequencyPlan);
        Assert.IsTrue(resolved.IsAvailable);
        var current = resolved.Segments[1];
        var next = resolved.Segments[2];
        var owner = new RadioHandoffSessionV2(coordinator, AtcStation.Ground, current.SegmentId,
            new AircraftSnapshot { Callsign = "CCA1501" });
        Assert.IsTrue(owner.Transition(FlightPhase.Unknown, FlightPhase.Parked));
        Assert.IsTrue(owner.Transition(FlightPhase.Parked, FlightPhase.Taxi));
        Assert.IsTrue(owner.Transition(FlightPhase.Taxi, FlightPhase.Takeoff));
        var approved = new RadioRouteV2("P", "C", frequencyPlan.PlanVersion, resolved.RouteId!, 1,
            current.SegmentId, next.SegmentId, AtcStation.Tower, RadioUnit.COM1,
            current.FrequencyMHz, next.FrequencyMHz, next.SpacingKHz);
        owner.SetRoute(approved);
        var context = owner.Begin(approved, 7, 9, 100, next.FrequencyMHz);
        Assert.IsNotNull(context);
        var request = new AtcPhraseologyTemplateRequest
        {
            Request = new AtcRequest { Callsign = "CCA1501", Station = AtcStation.Ground },
            Scenario = AtcPhraseologyScenario.Handoff, RouteResolution = resolved,
            CurrentSegmentIndex = 1,
            HandoffCondition = AtcPhraseologyHandoffCondition.AfterLanding
        };
        var result = owner.GenerateHandoffPhraseology(context!, request);
        Assert.AreEqual(AtcPhraseologyStatus.Ready, result.Status);
        Assert.AreEqual(AtcPhraseologyHandoffCondition.Immediate, result.HandoffCondition);
        var line = result.Lines.Single(x => x.Kind == AtcPhraseologyLineKind.Handoff);
        Assert.AreEqual(current.UnitId, line.ControllerUnitId);
        Assert.AreEqual(current.FrequencyMHz, line.FrequencyMHz);
        Assert.AreEqual(next.FrequencyMHz, result.NextFrequencyMHz);
        Assert.IsFalse(owner.GenerateHandoffPhraseology(context!, request with
        { Request = request.Request with { Callsign = "CCA1502" } }).Lines.Any(x => x.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsFalse(owner.GenerateHandoffPhraseology(context!, request with
        { RouteResolution = resolved with { } }).Lines.Any(x => x.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsTrue(owner.ChangeControl(7, 10));
        Assert.IsFalse(owner.GenerateHandoffPhraseology(context!, request).Lines.Any(x => x.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.AreEqual(0, adapter.Calls);
    }

    [TestMethod]
    public void PhraseologyHandoff_TowerToDepartureAfterClimbIsImmediate()
    {
        var data = Path.Combine(Path.GetDirectoryName(typeof(RadioWriteCoordinatorV2Tests).Assembly.Location)!, "data");
        var frequencyPlan = FrequencyPlanJson.Deserialize(File.ReadAllText(Path.Combine(data, "frequency-plan.json")));
        var airspace = RealAtcAirspaceJson.Deserialize(File.ReadAllText(Path.Combine(data, "real-atc-airspace.json")));
        var resolved = RealAtcRouteResolver.Resolve(airspace, "CN-APT-0017", "CN-APT-0074", frequencyPlan);
        Assert.IsTrue(resolved.IsAvailable);
        const int index = 2;
        var current = resolved.Segments[index];
        var next = resolved.Segments[index + 1];
        Assert.AreEqual(AtcAirspaceUnitKind.Tower, current.UnitKind);
        Assert.AreEqual(AtcAirspaceUnitKind.Departure, next.UnitKind);

        var owner = new RadioHandoffSessionV2(coordinator, AtcStation.Tower, current.SegmentId,
            new AircraftSnapshot { Callsign = "CCA1501" });
        Assert.IsTrue(owner.Transition(FlightPhase.Unknown, FlightPhase.Parked));
        Assert.IsTrue(owner.Transition(FlightPhase.Parked, FlightPhase.Taxi));
        Assert.IsTrue(owner.Transition(FlightPhase.Taxi, FlightPhase.Takeoff));
        Assert.IsTrue(owner.Transition(FlightPhase.Takeoff, FlightPhase.Climb));
        var approved = new RadioRouteV2("P", "C", frequencyPlan.PlanVersion, resolved.RouteId!, index,
            current.SegmentId, next.SegmentId, AtcStation.Departure, RadioUnit.COM1,
            current.FrequencyMHz, next.FrequencyMHz, next.SpacingKHz);
        owner.SetRoute(approved);
        var context = owner.Begin(approved, 7, 9, 100, next.FrequencyMHz);
        Assert.IsNotNull(context);

        var result = owner.GenerateHandoffPhraseology(context!, new AtcPhraseologyTemplateRequest
        {
            Request = new AtcRequest { Callsign = "CCA1501", Station = AtcStation.Tower },
            RouteResolution = resolved,
            CurrentSegmentIndex = index,
            HandoffCondition = AtcPhraseologyHandoffCondition.AfterTakeoff
        });

        Assert.AreEqual(AtcPhraseologyStatus.Ready, result.Status);
        Assert.AreEqual(AtcPhraseologyHandoffCondition.Immediate, result.HandoffCondition);
        Assert.IsTrue(result.Lines.Any(x => x.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsFalse(result.Text.Contains("起飞后联系", StringComparison.Ordinal));
        Assert.AreEqual(0, adapter.Calls);
    }

    [DataTestMethod]
    [DataRow(Status.Unknown)]
    [DataRow(Status.TimedOut)]
    [DataRow(Status.Cancelled)]
    [DataRow(Status.Rejected)]
    public async Task TerminalDoesNotFreeRadioOrAllowLateSuccess(Status status)
    {
        var c = Request();
        adapter.Response = status;
        Assert.IsTrue(await Dispatch(c));
        var next = Request("H2", baseline: 105, session: "S2");
        Assert.IsFalse(await Dispatch(next, "OP2"));
        Assert.IsFalse(await Dispatch(next, "OP2", Tune));
        Assert.IsFalse(coordinator.TryRecordReceipt(Receipt(c, "OP1", Status.ObservedApplied)));
        Assert.AreEqual(1, adapter.Calls);
        Assert.AreEqual(Result.ReleasedUnconfirmed, coordinator.Reconcile(Proof(c), Read(c)));
        Assert.IsFalse(await Dispatch(Request(baseline: 105), "RETRY"));
        Assert.IsFalse(await Dispatch(next, "OP1"));
        Assert.IsFalse(await Dispatch(Request("STALE"), "OP2"));
        Assert.IsTrue(await Dispatch(next, "OP2"));
        Assert.AreEqual(Result.StillBlocked, coordinator.Reconcile(Proof(c), Read(c)));
        Assert.IsTrue(coordinator.IsBlocked(c.RadioUnit));
        Assert.AreEqual(2, adapter.Calls);
    }

    [TestMethod]
    public async Task ConcurrentRequestsShareOneWriterButOtherRadioCanProceed()
    {
        var requests = Enumerable.Range(0, 32)
            .Select(i => Task.Run(() => Dispatch(Request($"H{i}"), $"OP{i}"))).ToArray();
        var sent = await Task.WhenAll(requests);
        Assert.AreEqual(1, sent.Count(x => x));
        Assert.IsTrue(await Dispatch(Request("OTHER", RadioUnit.COM2), "OTHER"));
        Assert.AreEqual(2, adapter.Calls);
    }

    [TestMethod]
    public async Task SubmittedRequiresCorrelatedTerminalThenSettlementAndLaterRead()
    {
        var c = Request();
        adapter.Response = Status.Submitted;
        Assert.IsTrue(await Dispatch(c));
        Assert.IsFalse(coordinator.TryRecordReceipt(Receipt(c, "WRONG", Status.Unknown)));
        Assert.AreEqual(Result.StillBlocked, coordinator.Reconcile(Proof(c), Read(c)));
        Assert.IsTrue(coordinator.TryRecordReceipt(Receipt(c, "OP1", Status.ObservedApplied)));
        Assert.IsFalse(coordinator.TryRecordReceipt(Receipt(c, "OP1", Status.Unknown)));
        Assert.AreEqual(Result.StillBlocked, coordinator.Reconcile(Proof(c, sequence: 103), Read(c)));
        Assert.AreEqual(Result.Verified, coordinator.Reconcile(Proof(c), Read(c)));
        Assert.AreEqual(Result.StillBlocked, coordinator.Reconcile(Proof(c), Read(c)));
        Assert.IsFalse(coordinator.IsBlocked(c.RadioUnit));
    }

    [TestMethod]
    public async Task MismatchedProofAndPartialOrStaleReadCannotRelease()
    {
        var c = Request();
        Assert.IsTrue(await Dispatch(c));
        var proof = Proof(c);
        foreach (var invalid in new[] { proof with { Request = Request(session: "OTHER") },
            proof with { OperationId = "OTHER" }, proof with { Kind = Tune },
            proof with { ConnectionGeneration = 8 }, proof with { ControlEpoch = 10 },
            proof with { Sequence = 102 }, proof with { SettledAtUtc = Start.AddSeconds(-1) } })
            Assert.AreEqual(Result.StillBlocked, coordinator.Reconcile(invalid, Read(c)));
        foreach (var invalid in new[] { Read(c, 104), Read(c, active: null), Read(c, standby: null),
            Read(Request(generation: 8)), Read(Request(unit: RadioUnit.COM2)) })
            Assert.AreEqual(Result.StillBlocked, coordinator.Reconcile(proof, invalid));
        clock.Now = Start.AddSeconds(11);
        Assert.AreEqual(Result.StillBlocked, coordinator.Reconcile(proof, Read(c)));
        Assert.IsTrue(coordinator.IsBlocked(c.RadioUnit));
    }

    [DataTestMethod]
    [DataRow(8L, 9L)]
    [DataRow(7L, 10L)]
    public async Task ReconnectOrPilotTakeoverQuarantinesOutstandingWrite(long generation, long epoch)
    {
        var c = Request();
        var delayed = new TaskCompletionSource<RadioOperationReceipt>(TaskCreationOptions.RunContinuationsAsynchronously);
        adapter.Delayed = delayed.Task;
        var first = Dispatch(c);
        adapter.Delayed = null;
        Assert.IsTrue(coordinator.AdvanceControl(generation, epoch));
        Assert.IsFalse(coordinator.AdvanceControl(7, 9));
        var next = Request("H2", generation: generation, epoch: epoch, baseline: 105);
        var proof = Proof(c) with { ConnectionGeneration = generation, ControlEpoch = epoch };
        Assert.AreEqual(Result.StillBlocked, coordinator.Reconcile(proof, Read(next)));
        Assert.IsFalse(await Dispatch(next, "OP2"));
        delayed.SetResult(Receipt(c, "OP1", Status.ObservedApplied));
        Assert.IsTrue(await first);
        Assert.AreEqual(Result.StillBlocked, coordinator.Reconcile(Proof(c), Read(c)));
        Assert.IsFalse(await Dispatch(next, "OP2"));
        Assert.AreEqual(Result.ReleasedUnconfirmed, coordinator.Reconcile(proof, Read(next)));
        Assert.IsFalse(await Dispatch(Request("OLD", baseline: 105), "OP2"));
        Assert.IsTrue(await Dispatch(next, "OP2"));
        Assert.IsFalse(coordinator.TryRecordReceipt(Receipt(c, "OP1", Status.ObservedApplied)));
        Assert.AreEqual(2, adapter.Calls);
    }

    [TestMethod]
    public async Task AdapterFailureLeavesRadioBlockedUntilIndependentEvidence()
    {
        var c = Request();
        adapter.Delayed = Task.FromException<RadioOperationReceipt>(new IOException());
        await Assert.ThrowsExceptionAsync<IOException>(() => Dispatch(c));
        Assert.IsFalse(await Dispatch(Request("H2"), "OP2"));
        Assert.AreEqual(Result.ReleasedUnconfirmed, coordinator.Reconcile(Proof(c), Read(c)));
    }

    [TestMethod]
    public async Task VerifiedTuneAllowsOnlyOneFreshSwap()
    {
        var c = Request();
        adapter.Response = Status.ObservedApplied;
        Assert.IsTrue(await Dispatch(c, kind: Tune));
        Assert.IsFalse(await Dispatch(c, "OP2"));
        Assert.AreEqual(Result.Verified, coordinator.Reconcile(Proof(c, kind: Tune),
            Read(c, active: c.ExpectedActiveFrequencyMHz, standby: c.TargetFrequencyMHz)));
        Assert.IsFalse(await Dispatch(c, "OP2", Tune, 106));
        Assert.IsFalse(await Dispatch(c, "OP2", sequence: 105));
        adapter.Response = Status.Submitted;
        Assert.IsTrue(await Dispatch(c, "OP2", sequence: 106));
        Assert.IsTrue(coordinator.TryRecordReceipt(Receipt(c, "OP2", Status.ObservedApplied, sequence: 107)));
        Assert.AreEqual(Result.Verified, coordinator.Reconcile(Proof(c, "OP2", sequence: 108), Read(c, 109)));
        Assert.IsFalse(await Dispatch(c, "OP3", sequence: 110));
        Assert.AreEqual(2, adapter.Calls);
    }

    [TestMethod]
    public async Task CancelAfterReceiptRevokesSuccessWithoutReleasingDevice()
    {
        var c = Request();
        using var cancel = new CancellationTokenSource();
        adapter.Response = Status.ObservedApplied;
        Assert.IsTrue(await Dispatch(c, cancellation: cancel.Token));
        cancel.Cancel();
        Assert.IsFalse(await Dispatch(Request("H2"), "OP2"));
        Assert.AreEqual(Result.ReleasedUnconfirmed, coordinator.Reconcile(Proof(c), Read(c)));
        Assert.AreEqual(1, adapter.Calls);
    }

    [TestMethod]
    public async Task CancelBeforeDispatchDoesNotConsumeOperation()
    {
        var c = Request();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(
            () => Dispatch(c, cancellation: new CancellationToken(true)));
        Assert.AreEqual(0, adapter.Calls);
        Assert.IsTrue(await Dispatch(c));
    }

    [TestMethod]
    public async Task ManualChangeOrSpacingMismatchCannotAuthorizeOrConfirmSwap()
    {
        var c = Request();
        Assert.IsFalse(await Dispatch(c, standby: 119.275m));
        Assert.IsFalse(await Dispatch(c, spacing: 8.33m));
        Assert.AreEqual(0, adapter.Calls);
        adapter.Response = Status.ObservedApplied;
        Assert.IsTrue(await Dispatch(c));
        Assert.AreEqual(Result.ReleasedUnconfirmed, coordinator.Reconcile(Proof(c), Read(c, standby: 119.275m)));
    }

    private static readonly RadioRouteV2 Route = new("P", "C", "F", "R", 0, "A", "B",
        AtcStation.Tower, RadioUnit.COM1, 121.775m, 118.275m, 25m);

    private RadioHandoffSessionV2 OfflineSession()
    {
        var s = new RadioHandoffSessionV2(coordinator, AtcStation.Ground, "A",
            new AircraftSnapshot { Callsign = "CCA1234" });
        Assert.IsTrue(s.Transition(FlightPhase.Unknown, FlightPhase.Parked));
        Assert.IsTrue(s.Transition(FlightPhase.Parked, FlightPhase.Taxi));
        Assert.IsTrue(s.Transition(FlightPhase.Taxi, FlightPhase.Takeoff));
        s.SetRoute(Route);
        return s;
    }

    private async Task<bool> SessionSwap(RadioHandoffSessionV2 s, HandoffOperationContext c,
        Action interrupt, long epoch = 9, long generation = 7)
    {
        var at = c.StartedAtUtc;
        var baseline = c.RadioObservationSequenceBaseline;
        var operation = "swap-" + c.HandoffId;
        clock.Now = at;
        var delayed = new TaskCompletionSource<RadioOperationReceipt>(TaskCreationOptions.RunContinuationsAsynchronously);
        adapter.Delayed = delayed.Task;
        var caps = new RadioCapabilitySnapshot(c.RadioUnit, RadioAvailabilityStatus.Available,
            7, baseline + 1, at, new(Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes, Yes), 25m);
        var before = new RadioObservation(c.RadioUnit, RadioAvailabilityStatus.Available,
            c.ExpectedActiveFrequencyMHz, c.TargetFrequencyMHz, 25m, 7, baseline + 2, at);
        var task = s.DispatchAsync(c, operation, Swap, caps, before);
        Assert.IsTrue(coordinator.IsBlocked(c.RadioUnit));
        interrupt();
        delayed.SetResult(new RadioOperationReceipt(operation, c.HandoffId, c.RadioUnit, 7, Swap,
            Status.ObservedApplied, c.TargetFrequencyMHz, at, at, baseline + 3));
        Assert.IsTrue(await task);
        var proof = new RadioCommandSettlement(c, operation, Swap, generation, epoch, baseline + 4, at);
        var after = new RadioObservation(c.RadioUnit, RadioAvailabilityStatus.Available,
            c.TargetFrequencyMHz, c.ExpectedActiveFrequencyMHz, 25m, generation, baseline + 5, at);
        var committed = s.TryComplete(proof, after);
        Assert.IsFalse(coordinator.IsBlocked(c.RadioUnit));
        Assert.IsFalse(s.TryComplete(proof, after));
        return committed;
    }

    [TestMethod]
    public async Task OfflineSession_VerifiedSwapChangesStationAndEmitsOneNotice()
    {
        var s = OfflineSession();
        var c = s.Begin(Route, 7, 9, 100, Route.TargetMHz)!;
        Assert.IsTrue(await SessionSwap(s, c, () => { }));
        Assert.AreEqual(AtcStation.Tower, s.ActiveStation);
        Assert.AreEqual("B", s.PositionId);
        Assert.AreEqual(c.HandoffId, s.TakeNotice()!.HandoffId);
        Assert.IsNull(s.TakeNotice());
    }

    [TestMethod]
    public async Task OfflineSession_ReplanAndRestoreCannotResurrectOldRequest()
    {
        var s = OfflineSession();
        var c = s.Begin(Route, 7, 9, 100, Route.TargetMHz)!;
        HandoffOperationContext? retry = null;
        Assert.IsFalse(await SessionSwap(s, c, () =>
        {
            s.SetRoute(Route with { PlanVersion = "P2" });
            Assert.IsNull(s.Begin(Route, 7, 9, 100, Route.TargetMHz));
            s.SetRoute(Route);
            retry = s.Begin(Route, 7, 9, 100, Route.TargetMHz);
        }));
        Assert.IsNotNull(retry);
        Assert.AreNotEqual(c.HandoffId, retry.HandoffId);
        Assert.AreEqual(AtcStation.Ground, s.ActiveStation);
        Assert.IsNull(s.TakeNotice());
    }

    [TestMethod]
    public async Task OfflineSession_ChangedPhaseRejectsLateSwap()
    {
        var s = OfflineSession();
        var c = s.Begin(Route, 7, 9, 100, Route.TargetMHz)!;
        Assert.IsFalse(await SessionSwap(s, c, () =>
            Assert.IsTrue(s.Transition(FlightPhase.Takeoff, FlightPhase.Climb))));
        Assert.AreEqual(AtcStation.Ground, s.ActiveStation);
        Assert.IsNull(s.TakeNotice());
    }

    [TestMethod]
    public async Task OfflineSession_ManualTakeoverRejectsLateSwap()
    {
        var s = OfflineSession();
        var c = s.Begin(Route, 7, 9, 100, Route.TargetMHz)!;
        Assert.IsFalse(await SessionSwap(s, c, () => Assert.IsTrue(s.ChangeControl(7, 10)), 10));
        Assert.AreEqual(AtcStation.Ground, s.ActiveStation);
        Assert.IsNull(s.TakeNotice());
    }

    [TestMethod]
    public async Task OfflineSession_ReconnectFencesPreviousGeneration()
    {
        var s = OfflineSession();
        var c = s.Begin(Route, 7, 9, 100, Route.TargetMHz)!;
        Assert.IsFalse(await SessionSwap(s, c, () => Assert.IsTrue(s.ChangeControl(8, 9)), 9, 8));
        Assert.AreEqual(AtcStation.Ground, s.ActiveStation);
        Assert.IsNull(s.TakeNotice());
    }

    [TestMethod]
    public async Task OfflineSession_ProtectedReadbackCancelsAndBlocks()
    {
        var s = OfflineSession();
        var c = s.Begin(Route, 7, 9, 100, Route.TargetMHz)!;
        Assert.IsFalse(await SessionSwap(s, c, () =>
            s.RequireReadback(new ReadbackInstruction { Callsign = "CCA1234", Runway = "36" })));
        Assert.IsNull(s.Begin(Route, 7, 9, 105, Route.TargetMHz));
        Assert.AreEqual(AtcStation.Ground, s.ActiveStation);
        Assert.IsNull(s.TakeNotice());
    }

    [TestMethod]
    public async Task OfflineSession_ForeignReadbackCannotRevokeCurrentHandoff()
    {
        var s = OfflineSession();
        var c = s.Begin(Route, 7, 9, 100, Route.TargetMHz)!;
        Assert.IsTrue(await SessionSwap(s, c, () =>
            Assert.ThrowsException<ArgumentException>(() => s.RequireReadback(
                new ReadbackInstruction { Callsign = "CES5678", Runway = "36" }))));
        Assert.AreEqual(AtcStation.Tower, s.ActiveStation);
        Assert.AreEqual(c.HandoffId, s.TakeNotice()!.HandoffId);
    }
}
