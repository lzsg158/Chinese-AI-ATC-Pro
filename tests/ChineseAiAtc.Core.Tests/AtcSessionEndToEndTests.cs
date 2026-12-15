using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcSessionEndToEndTests
{
    private static FrequencyPlanCatalog CreateCatalog() =>
        new(FrequencyPlanJson.Deserialize(FrequencyPlanJsonAndValidationTestsAccessor.SamplePlan));

    [TestMethod]
    public async Task FullWorkflow_PilotRequestReadbackCorrectionPhaseChangesAndVerifiedHandoffs()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Ground);

        var pilotRequest = session.ProcessPilotMessage("GND，CCA1234，申请滑行。");
        Assert.AreEqual(AtcIntent.RequestTaxi, pilotRequest.RecognizedIntent);
        Assert.AreEqual(AtcStation.Ground, pilotRequest.Station);
        Assert.AreEqual(1, session.History.Count);

        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked).IsAccepted);
        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi).IsAccepted);
        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff).IsAccepted);
        Assert.AreEqual(AtcStation.Tower, session.ExpectedNextStation);

        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        var instruction = new ReadbackInstruction
        {
            Id = "phase1-e2e-tower-clearance",
            Callsign = "CCA1234",
            Runway = "36",
            AltitudeFeet = 3000,
            HeadingDegrees = 270,
            SpeedKnots = 180
        };
        session.SetPendingReadbackInstruction(instruction);

        Assert.AreEqual(ReadbackDispatchStatus.AwaitingManualAction, session.LastReadbackDispatch!.Status);
        var dispatched = session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, dispatched.Status);
        Assert.AreEqual(ReadbackTrigger.ManualClick, dispatched.Trigger);

        var incorrect = session.VerifyReadback(
            "CCA1234，跑道18号，保持高度4000英尺，航向090度，速度150节。");
        Assert.AreEqual(ReadbackStatus.Incorrect, incorrect.Status);
        Assert.IsNotNull(session.PendingReadbackInstruction);
        Assert.AreEqual(ReadbackCorrectionStatus.CorrectionRequired, session.LastReadbackCorrection!.Status);
        StringAssert.Contains(session.LastReadbackCorrection.Text, "跑道复诵不正确");
        StringAssert.Contains(session.LastReadbackCorrection.Text, "应为3000英尺");

        var correct = session.VerifyReadback(
            "CCA1234，跑道36号，保持高度3,000英尺，航向270度，速度180节。");
        Assert.AreEqual(ReadbackStatus.Correct, correct.Status);
        Assert.IsNull(session.PendingReadbackInstruction);
        Assert.AreEqual(ReadbackCorrectionStatus.NoCorrectionRequired, session.LastReadbackCorrection!.Status);

        var radio = new WorkflowRadioController(RadioUnit.COM1, 121.775m);
        var handoffCoordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var towerHandoff = await handoffCoordinator.PrepareHandoffAsync(
            session,
            "POS-GND",
            "POS-TWR",
            automaticallyActivateStandby: true);
        Assert.AreEqual(ControllerHandoffStatus.Completed, towerHandoff.Status);
        Assert.AreEqual(AtcStation.Tower, session.ActiveStation);
        Assert.AreEqual(118.275m, radio.State.ActiveFrequencyMHz);

        var climb = session.TryTransitionFlightPhase(FlightPhase.Takeoff, FlightPhase.Climb);
        Assert.IsTrue(climb.IsAccepted);
        Assert.AreEqual(AtcStation.Departure, session.ExpectedNextStation);

        var departureHandoff = await handoffCoordinator.PrepareHandoffAsync(
            session,
            "POS-TWR",
            "POS-DEP",
            automaticallyActivateStandby: true);
        Assert.AreEqual(ControllerHandoffStatus.Completed, departureHandoff.Status);
        Assert.AreEqual(AtcStation.Departure, session.ActiveStation);
        Assert.IsNull(session.ExpectedNextStation);
        Assert.AreEqual(124.825m, radio.State.ActiveFrequencyMHz);

        Assert.AreEqual(4, session.FlightPhaseHistory.Count);
        Assert.AreEqual(4, session.HandoffHistory.Count);
        Assert.AreEqual(2, session.ReadbackHistory.Count);
        Assert.AreEqual(ReadbackStatus.Incorrect, session.ReadbackHistory[0].Status);
        Assert.AreEqual(ReadbackStatus.Correct, session.ReadbackHistory[1].Status);

        var events = session.EventJournal;
        Assert.IsTrue(events.Count > 0);
        CollectionAssert.AreEqual(
            Enumerable.Range(1, events.Count).Select(value => (long)value).ToArray(),
            events.Select(item => item.Sequence).ToArray());
        Assert.AreEqual(events.Count, events.Select(item => item.EventId).Distinct().Count());
        Assert.IsTrue(events.All(item => item.SessionId == session.SessionId));
        Assert.IsTrue(events.Zip(events.Skip(1), (left, right) => right.Timestamp >= left.Timestamp).All(value => value));

        var received = events.Single(item => item.Type == AtcSessionEventType.PilotMessageReceived);
        var response = events.Single(item => item.Type == AtcSessionEventType.ControllerResponseGenerated);
        Assert.AreEqual(received.CorrelationId, response.CorrelationId);
        Assert.IsTrue(received.Sequence < response.Sequence);

        var instructionEvents = events.Where(item => item.InstructionId == instruction.Id).ToArray();
        Assert.IsTrue(instructionEvents.Length >= 5);
        Assert.IsTrue(instructionEvents.All(item => item.CorrelationId == instruction.Id));
        Assert.IsTrue(instructionEvents.Any(item =>
            item.Type == AtcSessionEventType.ReadbackCorrectionGenerated
            && item.ReadbackCorrectionStatus == ReadbackCorrectionStatus.CorrectionRequired));
        Assert.AreEqual(2, instructionEvents.Count(item => item.Type == AtcSessionEventType.ReadbackVerified));

        var handoffStarts = events.Where(item => item.Type == AtcSessionEventType.ControllerHandoffStarted).ToArray();
        var handoffCompletions = events.Where(item => item.Type == AtcSessionEventType.ControllerHandoffCompleted).ToArray();
        Assert.AreEqual(2, handoffStarts.Length);
        Assert.AreEqual(2, handoffCompletions.Length);
        foreach (var start in handoffStarts)
        {
            var completion = handoffCompletions.Single(item => item.CorrelationId == start.CorrelationId);
            Assert.IsTrue(start.Sequence < completion.Sequence);
        }
    }

    [TestMethod]
    public void PhaseChangeDuringPendingHandoff_CancelsStaleTargetAndRejectsLateRadioConfirmation()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked).IsAccepted);
        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi).IsAccepted);
        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff).IsAccepted);

        var begin = session.TryBeginControllerHandoff(AtcStation.Tower, new FrequencyAssignment
        {
            FrequencyMHz = 118.025m,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        });
        Assert.AreEqual(ControllerHandoffStatus.PendingRadioVerification, begin.Status);
        var handoffId = session.PendingHandoffId;

        var phaseChange = session.TryTransitionFlightPhase(FlightPhase.Takeoff, FlightPhase.Climb);
        Assert.IsTrue(phaseChange.IsAccepted);
        Assert.IsNull(session.PendingHandoffStation);
        Assert.AreEqual(AtcStation.Departure, session.ExpectedNextStation);

        var lateConfirmation = session.TryConfirmControllerHandoff(AtcStation.Tower, new RadioState
        {
            RadioUnit = RadioUnit.COM1,
            IsAvailable = true,
            ActiveFrequencyMHz = 118.025m,
            ObservedAt = DateTimeOffset.UtcNow
        });

        Assert.AreEqual(ControllerHandoffStatus.NoPendingHandoff, lateConfirmation.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);

        var started = session.EventJournal.Single(item =>
            item.Type == AtcSessionEventType.ControllerHandoffStarted);
        var cancelled = session.EventJournal.Single(item =>
            item.Type == AtcSessionEventType.ControllerHandoffCancelled);
        Assert.AreEqual(handoffId, started.CorrelationId);
        Assert.AreEqual(started.CorrelationId, cancelled.CorrelationId);
        Assert.AreEqual(ControllerHandoffStatus.CancelledByPhaseChange, cancelled.HandoffStatus);
        Assert.IsFalse(session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.ControllerHandoffCompleted));
    }

    private sealed class WorkflowRadioController : IRadioController
    {
        public RadioState State { get; private set; }
        public int TuneStandbyCallCount { get; private set; }
        public int ActivateStandbyCallCount { get; private set; }

        public WorkflowRadioController(RadioUnit radioUnit, decimal activeFrequencyMHz)
        {
            State = new RadioState
            {
                RadioUnit = radioUnit,
                IsAvailable = true,
                ActiveFrequencyMHz = activeFrequencyMHz,
                ObservedAt = DateTimeOffset.UtcNow
            };
        }

        public Task<RadioState> ReadStateAsync(
            RadioUnit radioUnit,
            CancellationToken cancellationToken = default)
        {
            State = State with { RadioUnit = radioUnit, ObservedAt = DateTimeOffset.UtcNow };
            return Task.FromResult(State);
        }

        public Task<RadioOperationResult> TuneStandbyAsync(
            RadioUnit radioUnit,
            decimal frequencyMHz,
            CancellationToken cancellationToken = default)
        {
            TuneStandbyCallCount++;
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
                Message = "测试电台备用频率已调谐"
            });
        }

        public Task<RadioOperationResult> ActivateStandbyAsync(
            RadioUnit radioUnit,
            CancellationToken cancellationToken = default)
        {
            ActivateStandbyCallCount++;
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
                Message = "测试电台备用频率已激活"
            });
        }
    }
}
