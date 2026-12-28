using System.Diagnostics;
using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class LiveBridgeRadioControllerV2Tests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = HostOperationalClearanceDataSourceTests.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeTransport : IBridgeRadioV2Transport
    {
        private readonly Clock clock;
        public FakeTransport(Clock clock) => this.clock = clock;
        public Guid ProcessInstance { get; } = Guid.NewGuid();
        public bool IsConnected { get; set; } = true;
        public long ConnectionGeneration { get; set; } = 1;
        public long ControlEpoch { get; set; } = 1;
        public long BridgeGeneration { get; set; } = 7;
        public int Active1Khz { get; set; } = 118000;
        public int Standby1Khz { get; set; } = 118025;
        public int Active2Khz { get; set; } = 121900;
        public int Standby2Khz { get; set; } = 121925;
        public long Sequence1 { get; set; } = 100;
        public long Sequence2 { get; set; } = 100;
        public bool? Available { get; set; } = true;
        public int? Status { get; set; } = 0;
        public int? SpacingMode { get; set; } = 0;
        public bool? StandbyCommandMapped { get; set; } = true;
        public bool? SwapCommandMapped { get; set; } = true;
        public bool? CommandInputAvailable { get; set; } = true;
        public bool? SettlementSupported { get; set; } = true;
        public RadioUnit? TransmitRadio { get; set; } = RadioUnit.COM1;
        public bool AdvanceOnRead { get; set; } = true;
        public bool StaleTelemetry { get; set; }
        public bool FutureTelemetry { get; set; }
        public bool MismatchedAcceptedGeneration { get; set; }
        public bool HaveTelemetry { get; set; } = true;
        public bool AckTimeout { get; set; }
        public bool NoSettlement { get; set; }
        public bool StaleSettlement { get; set; }
        public bool DisconnectAfterSubmit { get; set; }
        public bool ChangeGenerationBeforeSend { get; set; }
        public bool SettlementThrowsTimeout { get; set; }
        public bool SettlementCancelled { get; set; }
        public int Writes { get; private set; }
        public readonly List<BridgeRadioCommandKind> Kinds = [];
        public ulong NextId { get; private set; } = 1;
        private readonly Dictionary<ulong, BridgeRadioSettlement> settlements = [];
        private long outerSequence;

        public BridgeTelemetryObservation? LatestTelemetry
        {
            get
            {
                if (!HaveTelemetry) return null;
                if (AdvanceOnRead)
                {
                    Sequence1++;
                    Sequence2++;
                }
                outerSequence++;
                var received = StaleTelemetry
                    ? Stopwatch.GetTimestamp() - Stopwatch.Frequency * 3
                    : FutureTelemetry ? Stopwatch.GetTimestamp() + Stopwatch.Frequency * 30
                    : Stopwatch.GetTimestamp();
                return new BridgeTelemetryObservation(ProcessInstance, (ulong)BridgeGeneration,
                    (ulong)outerSequence, Json()) { ReceivedAtTimestamp = received };
            }
        }

        private static string? Bool(bool? value) => value is null ? "null" : value.Value ? "true" : "false";
        private static string? Int(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "null";

        private string Json()
        {
            return $"{{\"type\":\"telemetry\",\"generation\":{BridgeGeneration}," +
                $"\"com1Khz\":{Active1Khz},\"com1StandbyKhz\":{Standby1Khz}," +
                $"\"com2Khz\":{Active2Khz},\"com2StandbyKhz\":{Standby2Khz}," +
                $"\"transmitRadio\":{(TransmitRadio is null ? "null" : (((int)TransmitRadio.Value) + 1).ToString(CultureInfo.InvariantCulture))}," +
                $"\"com1Available\":{Bool(Available)},\"com2Available\":{Bool(Available)}," +
                $"\"com1Status\":{Int(Status)},\"com2Status\":{Int(Status)}," +
                $"\"com1SpacingMode\":{Int(SpacingMode)},\"com2SpacingMode\":{Int(SpacingMode)}," +
                $"\"com1StandbyCommandMapped\":{Bool(StandbyCommandMapped)},\"com2StandbyCommandMapped\":{Bool(StandbyCommandMapped)}," +
                $"\"com1SwapCommandMapped\":{Bool(SwapCommandMapped)},\"com2SwapCommandMapped\":{Bool(SwapCommandMapped)}," +
                $"\"com1RadioSequence\":{Sequence1},\"com2RadioSequence\":{Sequence2}," +
                $"\"radioCommandInputAvailable\":{Bool(CommandInputAvailable)}," +
                $"\"radioSettlementSupported\":{Bool(SettlementSupported)}}}";
        }

        public Task<BridgeRadioCommandResult> SendRadioCommandAsync(BridgeRadioTransportBinding binding, BridgeRadioCommandKind kind,
            RadioUnit unit, int expectedActiveKhz, int? expectedStandbyKhz, int? targetKhz,
            CancellationToken cancellationToken = default)
        {
            if (ChangeGenerationBeforeSend) BridgeGeneration++;
            if (binding.ProcessInstance != ProcessInstance || binding.ConnectionGeneration != ConnectionGeneration
                || binding.ControlEpoch != ControlEpoch || binding.RawGeneration != (ulong)BridgeGeneration)
                return Task.FromResult(BridgeRadioCommandResult.Local("control_changed_before_write"));
            Kinds.Add(kind);
            Writes++;
            if (AckTimeout)
                return Task.FromResult(BridgeRadioCommandResult.Local("host_ack_timeout"));
            if (!IsConnected)
                return Task.FromResult(BridgeRadioCommandResult.Local("not_connected"));

            if (kind == BridgeRadioCommandKind.Standby)
            {
                if (targetKhz is not int target) return Task.FromResult(BridgeRadioCommandResult.Local("target_missing"));
                if (unit == RadioUnit.COM1) Standby1Khz = target; else Standby2Khz = target;
            }
            else if (kind == BridgeRadioCommandKind.Swap)
            {
                if (unit == RadioUnit.COM1) (Active1Khz, Standby1Khz) = (Standby1Khz, Active1Khz);
                else (Active2Khz, Standby2Khz) = (Standby2Khz, Active2Khz);
            }
            Sequence1 += 2;
            Sequence2 += 2;
            var id = NextId++;
            if (!NoSettlement)
            {
                var use = unit == RadioUnit.COM1 ? Sequence1 : Sequence2;
                var active = unit == RadioUnit.COM1 ? Active1Khz : Active2Khz;
                var standby = unit == RadioUnit.COM1 ? Standby1Khz : Standby2Khz;
                var settlement = new BridgeRadioSettlement(id, (ulong)BridgeGeneration, kind, unit,
                    StaleSettlement ? (ulong)(use + 1000) : (ulong)(use - 1), clock.Now,
                    active, standby);
                settlements[id] = settlement;
            }
            if (DisconnectAfterSubmit) IsConnected = false;
            return Task.FromResult(new BridgeRadioCommandResult(id,
                (ulong)(BridgeGeneration + (MismatchedAcceptedGeneration ? 1 : 0)),
                true, "submitted_wait_for_readback"));
        }

        public Task<BridgeRadioSettlement?> WaitForRadioSettlementAsync(BridgeRadioTransportBinding binding, ulong id,
            CancellationToken cancellationToken = default)
        {
            if (SettlementThrowsTimeout)
                return Task.FromException<BridgeRadioSettlement?>(new TimeoutException());
            if (SettlementCancelled)
                return Task.FromException<BridgeRadioSettlement?>(
                    new OperationCanceledException(cancellationToken));
            return Task.FromResult(settlements.TryGetValue(id, out var settlement)
                ? (BridgeRadioSettlement?)settlement : null);
        }
    }

    private static HandoffOperationContext Context(Clock clock, long baseline = 0,
        decimal expectedActive = 118.000m, decimal? expectedStandby = 118.025m,
        decimal target = 118.050m, long generation = 1, long epoch = 1)
    {
        return new HandoffOperationContext(
            "session", "handoff", "src", "dst", AtcStation.Tower, AtcStation.Approach,
            "plan-1", "coverage-1", "frequency-1", "route-1", 0, "CN-APT-0017",
            "AIRSPACE/route-1/0", FlightPhase.Climb, 1, generation, baseline,
            "contact", 1, 1, "availability", 1, 1, RadioUnit.COM1,
            expectedActive, expectedStandby, target, 25m, clock.Now, epoch);
    }

    [TestMethod]
    public async Task StrictTelemetryCapabilitiesAndInitialObservationAreReadOnly()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock);
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var observation = await controller.ReadInitialObservationAsync(RadioUnit.COM1, default);
        Assert.IsNotNull(observation);
        Assert.AreEqual(RadioAvailabilityStatus.Available, observation.Availability);
        Assert.AreEqual(118.000m, observation.ActiveFrequencyMHz);
        Assert.AreEqual(118.025m, observation.StandbyFrequencyMHz);
        Assert.AreEqual(25m, observation.SpacingKHz);
        Assert.AreEqual(1, observation.ConnectionGeneration);
        var capabilities = await controller.ReadCapabilitiesAsync(RadioUnit.COM1);
        Assert.IsTrue(capabilities.CanSafelyExecuteStandbyHandoff, capabilities.ToString());
        Assert.AreEqual(0, transport.Writes);
    }

    [TestMethod]
    public async Task MissingOrNonStandardTelemetryFailsClosed()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { Available = null };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var observation = await controller.ReadInitialObservationAsync(RadioUnit.COM1, default);
        Assert.AreEqual(RadioAvailabilityStatus.Unknown, observation!.Availability);
        var capabilities = await controller.ReadCapabilitiesAsync(RadioUnit.COM1);
        Assert.IsFalse(capabilities.CanSafelyExecuteStandbyHandoff);

        transport.Available = true;
        transport.SpacingMode = 1;
        capabilities = await controller.ReadCapabilitiesAsync(RadioUnit.COM1);
        Assert.IsFalse(capabilities.CanSafelyExecuteStandbyHandoff);
        var receipt = await controller.TuneStandbyAsync(Context(clock), "op-1");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, receipt.Status);
        Assert.AreEqual(0, transport.Writes);

        transport.SpacingMode = 0;
        transport.StandbyCommandMapped = null;
        capabilities = await controller.ReadCapabilitiesAsync(RadioUnit.COM1);
        Assert.IsFalse(capabilities.CanSafelyExecuteStandbyHandoff);
    }

    [TestMethod]
    public async Task StaleOrDisconnectedTelemetryFailsClosedWithoutWriting()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { StaleTelemetry = true };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        Assert.AreEqual(RadioAvailabilityStatus.Unknown,
            (await controller.ReadInitialObservationAsync(RadioUnit.COM1, default))!.Availability);
        var receipt = await controller.TuneStandbyAsync(Context(clock), "stale-op");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, receipt.Status);
        Assert.AreEqual(0, transport.Writes);

        transport.StaleTelemetry = false;
        transport.IsConnected = false;
        receipt = await controller.TuneStandbyAsync(Context(clock), "offline-op");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, receipt.Status);
        Assert.AreEqual(0, transport.Writes);
    }

    [TestMethod]
    public async Task TuneStandbyThenSwapRequireSettlementAndExactPostState()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var tune = Context(clock, baseline: 99);
        var receipt = await controller.TuneStandbyAsync(tune, "op-tune");
        Assert.AreEqual(RadioOperationLifecycleStatus.Submitted, receipt.Status);
        Assert.AreEqual(118.050m, receipt.RequestedFrequencyMHz);
        var applied = await controller.ReadOperationReceiptAsync(tune, "op-tune");
        Assert.AreEqual(RadioOperationLifecycleStatus.ObservedApplied, applied.Status);
        Assert.AreEqual(118.000m, transport.Active1Khz / 1000m);
        Assert.AreEqual(118.050m, transport.Standby1Khz / 1000m);
        Assert.AreEqual(1, transport.Writes);

        var swap = tune; // The real Host never replaces this immutable context.
        var swapReceipt = await controller.ActivateStandbyAsync(swap, "op-swap");
        Assert.AreEqual(RadioOperationLifecycleStatus.Submitted, swapReceipt.Status);
        var swapApplied = await controller.ReadOperationReceiptAsync(swap, "op-swap");
        Assert.AreEqual(RadioOperationLifecycleStatus.ObservedApplied, swapApplied.Status);
        Assert.AreEqual(118.050m, transport.Active1Khz / 1000m);
        Assert.AreEqual(118.000m, transport.Standby1Khz / 1000m);
        Assert.AreEqual(2, transport.Writes);
        CollectionAssert.AreEqual(new[] { BridgeRadioCommandKind.Standby, BridgeRadioCommandKind.Swap },
            transport.Kinds);
    }

    [TestMethod]
    public async Task ProductionControllerAndV2CoordinatorCompleteBothStagesOnOneImmutableRequest()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock);
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var writes = new RadioWriteCoordinatorV2(controller, 1, 1, clock);
        var context = Context(clock, baseline: 99);
        foreach (var kind in new[] { RadioOperationKind.TuneStandby, RadioOperationKind.ActivateStandby })
        {
            var id = kind.ToString();
            var caps = await controller.ReadCapabilitiesAsync(context.RadioUnit);
            var before = await controller.ReadObservationAsync(context);
            Assert.IsTrue(await writes.TryDispatchAsync(context, id, kind, caps, before));
            var receipt = await controller.ReadOperationReceiptAsync(context, id);
            Assert.AreEqual(RadioOperationLifecycleStatus.ObservedApplied, receipt.Status);
            Assert.IsTrue(writes.TryRecordReceipt(receipt));
            var proof = await controller.ReadSettlementAsync(context, id, kind, default);
            Assert.IsNotNull(proof);
            var after = await controller.ReadObservationAsync(context);
            Assert.IsTrue(receipt.ObservationSequence < proof.Sequence);
            Assert.IsTrue(proof.Sequence < after.ObservationSequence);
            Assert.AreEqual(RadioWriteResolution.Verified, writes.Reconcile(proof, after));
            Assert.IsFalse(writes.IsBlocked(context.RadioUnit));
        }

        Assert.AreEqual(118050, transport.Active1Khz);
        Assert.AreEqual(118000, transport.Standby1Khz);
        CollectionAssert.AreEqual(new[] { BridgeRadioCommandKind.Standby, BridgeRadioCommandKind.Swap },
            transport.Kinds);
    }

    [TestMethod]
    public async Task ReadReceiptAndSettlementQueriesDoNotResend()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var context = Context(clock, baseline: 99);
        await controller.TuneStandbyAsync(context, "op-readonly");
        for (var i = 0; i < 3; i++)
        {
            var receipt = await controller.ReadOperationReceiptAsync(context, "op-readonly");
            Assert.AreEqual(RadioOperationLifecycleStatus.ObservedApplied, receipt.Status);
            var settlement = await controller.ReadSettlementAsync(context, "op-readonly",
                RadioOperationKind.TuneStandby, default);
            Assert.IsNotNull(settlement);
            Assert.AreEqual("op-readonly", settlement.OperationId);
        }
        Assert.AreEqual(1, transport.Writes);
    }

    [TestMethod]
    public async Task WrongExpectationBaselineGenerationAndEpochAreRejected()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var wrongFrequency = await controller.TuneStandbyAsync(
            Context(clock, baseline: 99, expectedActive: 118.025m), "op-freq");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, wrongFrequency.Status);
        var wrongBaseline = await controller.TuneStandbyAsync(
            Context(clock, baseline: 100), "op-baseline");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, wrongBaseline.Status);
        var wrongGeneration = await controller.TuneStandbyAsync(
            Context(clock, baseline: 99, generation: 2), "op-generation");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, wrongGeneration.Status);
        var wrongEpoch = await controller.TuneStandbyAsync(
            Context(clock, baseline: 99, epoch: 2), "op-epoch");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, wrongEpoch.Status);
        Assert.AreEqual(0, transport.Writes);
    }

    [TestMethod]
    public async Task RawGenerationChangeAtDeviceBoundaryRejectsOldCommandWithoutWriting()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false, ChangeGenerationBeforeSend = true };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var rejected = await controller.TuneStandbyAsync(Context(clock, baseline: 99), "old-command");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, rejected.Status);
        Assert.AreEqual("control_changed_before_write", rejected.Message);
        Assert.AreEqual(0, transport.Writes);
    }

    [TestMethod]
    public async Task ManualActiveChangeAfterObservationRejectsCommand()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        transport.Active1Khz = 118075;
        var receipt = await controller.TuneStandbyAsync(Context(clock, baseline: 99), "op-manual");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, receipt.Status);
        Assert.AreEqual(0, transport.Writes);
    }

    [TestMethod]
    public async Task AckTimeoutRemainsUnknownAndIsNeverReplayed()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false, AckTimeout = true };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var receipt = await controller.TuneStandbyAsync(Context(clock, baseline: 99), "op-timeout");
        Assert.AreEqual(RadioOperationLifecycleStatus.Unknown, receipt.Status);
        Assert.AreEqual("host_ack_timeout", receipt.Message);
        var again = await controller.ReadOperationReceiptAsync(Context(clock, baseline: 99), "op-timeout");
        Assert.AreEqual(RadioOperationLifecycleStatus.Unknown, again.Status);
        Assert.AreEqual(1, transport.Writes);
        Assert.IsNull(await controller.ReadSettlementAsync(Context(clock, baseline: 99), "op-timeout",
            RadioOperationKind.TuneStandby, default));
    }

    [TestMethod]
    public async Task MissingOrStaleSettlementNeverBecomesObservedApplied()
    {
        foreach (var stale in new[] { false, true })
        {
            var clock = new Clock();
            var transport = new FakeTransport(clock)
            { AdvanceOnRead = false, NoSettlement = !stale, StaleSettlement = stale };
            var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
            var context = Context(clock, baseline: 99);
            var receipt = await controller.TuneStandbyAsync(context, "op-unsettled");
            Assert.AreEqual(RadioOperationLifecycleStatus.Submitted, receipt.Status);
            var later = await controller.ReadOperationReceiptAsync(context, "op-unsettled");
            Assert.AreEqual(RadioOperationLifecycleStatus.Unknown, later.Status);
            Assert.IsNull(await controller.ReadSettlementAsync(context, "op-unsettled",
                RadioOperationKind.TuneStandby, default));
            Assert.AreEqual(1, transport.Writes);
        }
    }

    [TestMethod]
    public async Task DisconnectAfterSubmitDoesNotCompleteOrReplay()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false, DisconnectAfterSubmit = true };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var context = Context(clock, baseline: 99);
        var receipt = await controller.TuneStandbyAsync(context, "op-disconnect");
        Assert.AreEqual(RadioOperationLifecycleStatus.Submitted, receipt.Status);
        var later = await controller.ReadOperationReceiptAsync(context, "op-disconnect");
        Assert.AreNotEqual(RadioOperationLifecycleStatus.ObservedApplied, later.Status);
        Assert.IsNull(await controller.ReadSettlementAsync(context, "op-disconnect",
            RadioOperationKind.TuneStandby, default));
        Assert.AreEqual(1, transport.Writes);
    }

    [TestMethod]
    public async Task SettlementTimeoutAndCancellationRemainUnknownAndNeverReplay()
    {
        var clock = new Clock();
        var timeoutTransport = new FakeTransport(clock)
        { AdvanceOnRead = false, SettlementThrowsTimeout = true };
        var timeoutController = new LiveBridgeRadioControllerV2(timeoutTransport, clock: clock);
        var context = Context(clock, baseline: 99);
        await timeoutController.TuneStandbyAsync(context, "op-settle-timeout");
        var timedOut = await timeoutController.ReadOperationReceiptAsync(context, "op-settle-timeout");
        Assert.AreEqual(RadioOperationLifecycleStatus.Unknown, timedOut.Status);
        Assert.AreEqual("settlement_timeout", timedOut.Message);
        Assert.AreEqual(RadioOperationLifecycleStatus.Unknown,
            (await timeoutController.ReadOperationReceiptAsync(context, "op-settle-timeout")).Status);
        Assert.IsNull(await timeoutController.ReadSettlementAsync(context, "op-settle-timeout",
            RadioOperationKind.TuneStandby, default));
        Assert.AreEqual(1, timeoutTransport.Writes);

        var cancelTransport = new FakeTransport(clock)
        { AdvanceOnRead = false, SettlementCancelled = true };
        var cancelController = new LiveBridgeRadioControllerV2(cancelTransport, clock: clock);
        var cancelContext = Context(clock, baseline: 99);
        await cancelController.TuneStandbyAsync(cancelContext, "op-settle-cancel");
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            cancelController.ReadOperationReceiptAsync(cancelContext, "op-settle-cancel"));
        var afterCancel = await cancelController.ReadOperationReceiptAsync(cancelContext, "op-settle-cancel");
        Assert.AreEqual(RadioOperationLifecycleStatus.Unknown, afterCancel.Status);
        Assert.AreEqual("settlement_cancelled", afterCancel.Message);
        Assert.IsNull(await cancelController.ReadSettlementAsync(cancelContext, "op-settle-cancel",
            RadioOperationKind.TuneStandby, default));
        Assert.AreEqual(1, cancelTransport.Writes);
    }

    [TestMethod]
    public async Task GenerationChangeCannotReleaseUncertainPendingOrReplayOldCommand()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false, AckTimeout = true };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var oldContext = Context(clock, baseline: 99, generation: 1, epoch: 1);
        var oldReceipt = await controller.TuneStandbyAsync(oldContext, "op-old");
        Assert.AreEqual(RadioOperationLifecycleStatus.Unknown, oldReceipt.Status);
        Assert.AreEqual(1, transport.Writes);

        transport.AckTimeout = false;
        transport.ConnectionGeneration = 2;
        transport.ControlEpoch = 2;
        var newContext = Context(clock, baseline: 99, generation: 2, epoch: 2);
        var newReceipt = await controller.TuneStandbyAsync(newContext, "op-new");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, newReceipt.Status);
        Assert.AreEqual("request_pending", newReceipt.Message);
        Assert.AreEqual(1, transport.Writes);
        Assert.AreEqual(RadioOperationLifecycleStatus.Unknown,
            (await controller.ReadOperationReceiptAsync(oldContext, "op-old")).Status);
        Assert.AreEqual(RadioOperationLifecycleStatus.Unknown,
            (await controller.ReadOperationReceiptAsync(newContext, "op-old")).Status);
        Assert.AreEqual(1, transport.Writes);
    }

    [TestMethod]
    public async Task MismatchedAcceptedReceiptBecomesUnknownAndKeepsRadioPending()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock)
        { AdvanceOnRead = false, MismatchedAcceptedGeneration = true };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var context = Context(clock, baseline: 99);
        var receipt = await controller.TuneStandbyAsync(context, "op-mismatch");
        Assert.AreEqual(RadioOperationLifecycleStatus.Unknown, receipt.Status);
        Assert.AreEqual(1, transport.Writes);
        var second = await controller.TuneStandbyAsync(context, "op-second");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, second.Status);
        Assert.AreEqual("request_pending", second.Message);
        Assert.AreEqual(1, transport.Writes);
    }

    [TestMethod]
    public async Task FutureTimestampTelemetryFailsClosedWithoutWriting()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false, FutureTelemetry = true };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        Assert.AreEqual(RadioAvailabilityStatus.Unknown,
            (await controller.ReadInitialObservationAsync(RadioUnit.COM1, default))!.Availability);
        var receipt = await controller.TuneStandbyAsync(Context(clock, baseline: 99), "op-future");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, receipt.Status);
        Assert.AreEqual(0, transport.Writes);
    }

    [TestMethod]
    public async Task PendingOperationOnSameRadioRejectsSecondCommandWithoutWriting()
    {
        var clock = new Clock();
        var transport = new FakeTransport(clock) { AdvanceOnRead = false, NoSettlement = true };
        var controller = new LiveBridgeRadioControllerV2(transport, clock: clock);
        var first = await controller.TuneStandbyAsync(Context(clock, baseline: 99), "op-first");
        Assert.AreEqual(RadioOperationLifecycleStatus.Submitted, first.Status);
        var second = await controller.TuneStandbyAsync(
            Context(clock, baseline: 99, expectedStandby: 118.050m, target: 118.075m), "op-second");
        Assert.AreEqual(RadioOperationLifecycleStatus.Rejected, second.Status);
        Assert.AreEqual("request_pending", second.Message);
        Assert.AreEqual(1, transport.Writes);
    }
}
