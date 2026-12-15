using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class RadioAdapterExceptionHandlingTests
{
    private static AtcSession CreateSessionAtTakeoffPhase()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked).IsAccepted);
        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi).IsAccepted);
        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff).IsAccepted);
        return session;
    }

    private static FrequencyPlanCatalog CreateCatalog() =>
        new(FrequencyPlanJson.Deserialize(FrequencyPlanJsonAndValidationTestsAccessor.SamplePlan));

    [TestMethod]
    public async Task PrepareHandoff_ReadStateThrows_LeavesLogicalControllerUnchanged()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new ThrowingRadioController(121.775m) { ThrowOnRead = true };
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.RadioUnavailable, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);
        Assert.AreEqual(0, radio.TuneStandbyCallCount);
    }

    [TestMethod]
    public async Task PrepareHandoff_TuneStandbyThrows_LeavesLogicalControllerUnchanged()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new ThrowingRadioController(121.775m) { ThrowOnTune = true };
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.RadioTuneFailed, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);
        Assert.AreEqual(0, radio.ActivateStandbyCallCount);
    }

    [TestMethod]
    public async Task PrepareHandoff_ActivateStandbyThrows_DoesNotCompleteLogicalHandoff()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new ThrowingRadioController(121.775m) { ThrowOnActivate = true };
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.RadioTuneFailed, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);
        Assert.AreEqual(118.275m, radio.State.StandbyFrequencyMHz);
        Assert.AreEqual(121.775m, radio.State.ActiveFrequencyMHz);
    }

    [TestMethod]
    public async Task VerifyPendingHandoff_ReadStateThrows_KeepsPendingTargetAndActiveController()
    {
        var session = CreateSessionAtTakeoffPhase();
        var begin = session.TryBeginControllerHandoff(AtcStation.Tower, new FrequencyAssignment
        {
            FrequencyMHz = 118.275m,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        });
        Assert.AreEqual(ControllerHandoffStatus.PendingRadioVerification, begin.Status);

        var radio = new ThrowingRadioController(121.775m) { ThrowOnRead = true };
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.VerifyPendingHandoffAsync(session);

        Assert.AreEqual(ControllerHandoffStatus.RadioUnavailable, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);
    }

    private sealed class ThrowingRadioController : IRadioController
    {
        public RadioState State { get; private set; }
        public bool ThrowOnRead { get; init; }
        public bool ThrowOnTune { get; init; }
        public bool ThrowOnActivate { get; init; }
        public int TuneStandbyCallCount { get; private set; }
        public int ActivateStandbyCallCount { get; private set; }

        public ThrowingRadioController(decimal activeFrequencyMHz)
        {
            State = new RadioState
            {
                RadioUnit = RadioUnit.COM1,
                IsAvailable = true,
                ActiveFrequencyMHz = activeFrequencyMHz,
                ObservedAt = DateTimeOffset.UtcNow
            };
        }

        public Task<RadioState> ReadStateAsync(
            RadioUnit radioUnit,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ThrowOnRead)
                throw new InvalidOperationException("simulated adapter read exception");

            State = State with { RadioUnit = radioUnit, ObservedAt = DateTimeOffset.UtcNow };
            return Task.FromResult(State);
        }

        public Task<RadioOperationResult> TuneStandbyAsync(
            RadioUnit radioUnit,
            decimal frequencyMHz,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TuneStandbyCallCount++;
            if (ThrowOnTune)
                throw new InvalidOperationException("simulated adapter tune exception");

            State = State with
            {
                RadioUnit = radioUnit,
                StandbyFrequencyMHz = frequencyMHz,
                ObservedAt = DateTimeOffset.UtcNow
            };
            return Task.FromResult(new RadioOperationResult
            {
                Status = RadioOperationStatus.Succeeded,
                RadioUnit = radioUnit,
                RequestedFrequencyMHz = frequencyMHz,
                Message = "standby tuned"
            });
        }

        public Task<RadioOperationResult> ActivateStandbyAsync(
            RadioUnit radioUnit,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ActivateStandbyCallCount++;
            if (ThrowOnActivate)
                throw new InvalidOperationException("simulated adapter activate exception");

            State = State with
            {
                RadioUnit = radioUnit,
                ActiveFrequencyMHz = State.StandbyFrequencyMHz,
                StandbyFrequencyMHz = State.ActiveFrequencyMHz,
                ObservedAt = DateTimeOffset.UtcNow
            };
            return Task.FromResult(new RadioOperationResult
            {
                Status = RadioOperationStatus.Succeeded,
                RadioUnit = radioUnit,
                RequestedFrequencyMHz = State.ActiveFrequencyMHz,
                Message = "standby activated"
            });
        }
    }
}
