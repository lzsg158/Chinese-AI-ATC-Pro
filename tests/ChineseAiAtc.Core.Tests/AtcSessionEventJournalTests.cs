using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcSessionEventJournalTests
{
    private static ReadbackInstruction CreateInstruction() => new()
    {
        Id = "event-readback-001",
        Callsign = "CCA1234",
        Runway = "36",
        AltitudeFeet = 3000
    };

    private static FrequencyAssignment CreateFrequency() => new()
    {
        FrequencyMHz = 118.025m,
        SpacingKHz = 25m,
        Enabled = true,
        RadioUnit = RadioUnit.COM1
    };

    private static RadioState CreateRadioState() => new()
    {
        RadioUnit = RadioUnit.COM1,
        IsAvailable = true,
        ActiveFrequencyMHz = 118.025m,
        ObservedAt = DateTimeOffset.UtcNow
    };

    private static AtcSession CreateTakeoffSession()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);
        session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff);
        return session;
    }

    [TestMethod]
    public void EventJournal_UsesMonotonicSequenceUniqueIdsAndSessionId()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        session.ProcessPilotMessage("CCA1234，地面，申请滑行。");

        var events = session.EventJournal;

        Assert.IsTrue(events.Count >= 3);
        CollectionAssert.AreEqual(
            Enumerable.Range(1, events.Count).Select(x => (long)x).ToArray(),
            events.Select(x => x.Sequence).ToArray());
        Assert.AreEqual(events.Count, events.Select(x => x.EventId).Distinct().Count());
        Assert.IsTrue(events.All(x => x.SessionId == session.SessionId));
        Assert.IsTrue(events.Zip(events.Skip(1), (a, b) => b.Timestamp >= a.Timestamp).All(x => x));
    }

    [TestMethod]
    public void ProcessPilotMessage_RecordsInputAndResponseWithSharedCorrelation()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);

        session.ProcessPilotMessage("CCA1234，申请滑行。");

        var received = session.EventJournal.Single(x => x.Type == AtcSessionEventType.PilotMessageReceived);
        var response = session.EventJournal.Single(x => x.Type == AtcSessionEventType.ControllerResponseGenerated);

        Assert.AreEqual("CCA1234，申请滑行。", received.Text);
        Assert.IsFalse(string.IsNullOrWhiteSpace(received.CorrelationId));
        Assert.AreEqual(received.CorrelationId, response.CorrelationId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(response.Text));
        Assert.IsTrue(received.Sequence < response.Sequence);
    }

    [TestMethod]
    public void AutomaticReadback_RecordsInstructionAndDispatch()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        session.SetPendingReadbackInstruction(CreateInstruction());

        var events = session.EventJournal;
        var assigned = events.Single(x => x.Type == AtcSessionEventType.ReadbackInstructionAssigned);
        var dispatched = events.Single(x => x.Type == AtcSessionEventType.ReadbackDispatched);

        Assert.AreEqual("event-readback-001", assigned.InstructionId);
        Assert.AreEqual(assigned.CorrelationId, dispatched.CorrelationId);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, dispatched.ReadbackDispatchStatus);
        Assert.IsTrue(dispatched.Text!.Contains("CCA1234"));
        Assert.IsTrue(assigned.Sequence < dispatched.Sequence);
    }

    [TestMethod]
    public void ManualReadback_RecordsAwaitingTriggerThenDispatch()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(CreateInstruction());
        session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);

        var events = session.EventJournal;
        Assert.IsTrue(events.Any(x => x.Type == AtcSessionEventType.ReadbackAwaitingTrigger));
        Assert.IsTrue(events.Any(x => x.Type == AtcSessionEventType.ReadbackDispatched));
    }

    [TestMethod]
    public void IncorrectReadback_RecordsVerificationAndCorrection()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(CreateInstruction());

        session.VerifyReadback("CCA1234，跑道36号，保持高度4000英尺。");

        var events = session.EventJournal;
        var verified = events.Single(x => x.Type == AtcSessionEventType.ReadbackVerified);
        var correction = events.Single(x => x.Type == AtcSessionEventType.ReadbackCorrectionGenerated);

        Assert.AreEqual(ReadbackStatus.Incorrect, verified.ReadbackStatus);
        Assert.AreEqual(ReadbackCorrectionStatus.CorrectionRequired, correction.ReadbackCorrectionStatus);
        Assert.AreEqual(verified.CorrelationId, correction.CorrelationId);
        Assert.IsTrue(correction.Text!.Contains("应为3000英尺"));
        Assert.IsNotNull(session.PendingReadbackInstruction);
    }

    [TestMethod]
    public void CorrectReadback_RecordsVerificationAndClearsPendingInstruction()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(CreateInstruction());

        session.VerifyReadback("CCA1234，跑道36号，保持高度3000英尺。");

        var verified = session.EventJournal.Single(x => x.Type == AtcSessionEventType.ReadbackVerified);
        Assert.AreEqual(ReadbackStatus.Correct, verified.ReadbackStatus);
        Assert.IsFalse(session.EventJournal.Any(x => x.Type == AtcSessionEventType.ReadbackCorrectionGenerated));
        Assert.IsNull(session.PendingReadbackInstruction);
    }

    [TestMethod]
    public void FlightPhaseTransitions_RecordAcceptedAndRejectedEvents()
    {
        var session = new AtcSession();

        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Cruise);

        var events = session.EventJournal;
        Assert.IsTrue(events.Any(x =>
            x.Type == AtcSessionEventType.FlightPhaseChanged
            && x.CurrentFlightPhase == FlightPhase.Parked));
        Assert.IsTrue(events.Any(x =>
            x.Type == AtcSessionEventType.FlightPhaseTransitionRejected
            && x.PhaseTransitionStatus == FlightPhaseTransitionStatus.InvalidTransition));
    }

    [TestMethod]
    public void HandoffLifecycle_RecordsStartAndCompletionWithSameCorrelation()
    {
        var session = CreateTakeoffSession();

        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        session.TryConfirmControllerHandoff(AtcStation.Tower, CreateRadioState());

        var events = session.EventJournal;
        var started = events.Single(x => x.Type == AtcSessionEventType.ControllerHandoffStarted);
        var completed = events.Single(x => x.Type == AtcSessionEventType.ControllerHandoffCompleted);

        Assert.AreEqual(started.CorrelationId, completed.CorrelationId);
        Assert.AreEqual(AtcStation.Ground, started.FromStation);
        Assert.AreEqual(AtcStation.Tower, completed.ToStation);
        Assert.AreEqual(118.025m, completed.FrequencyMHz);
        Assert.IsTrue(started.Sequence < completed.Sequence);
    }

    [TestMethod]
    public void PhaseChangeCancellation_RecordsCancelledHandoff()
    {
        var session = CreateTakeoffSession();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        session.TryTransitionFlightPhase(FlightPhase.Takeoff, FlightPhase.Climb);

        var cancelled = session.EventJournal.Single(
            x => x.Type == AtcSessionEventType.ControllerHandoffCancelled);

        Assert.AreEqual(ControllerHandoffStatus.CancelledByPhaseChange, cancelled.HandoffStatus);
        Assert.AreEqual(AtcStation.Tower, cancelled.ToStation);
        Assert.IsFalse(string.IsNullOrWhiteSpace(cancelled.CorrelationId));
    }

    [TestMethod]
    public void EventJournal_IsReadOnlyToCallers()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);

        var events = session.EventJournal;
        Assert.ThrowsException<NotSupportedException>(() =>
            ((IList<AtcSessionEvent>)events).Add(new AtcSessionEvent()));
    }

    [TestMethod]
    public void Sessions_KeepIndependentEventSequencesAndIds()
    {
        var first = new AtcSession();
        var second = new AtcSession();
        first.SetActiveStation(AtcStation.Ground);
        second.SetActiveStation(AtcStation.Tower);

        Assert.AreNotEqual(first.SessionId, second.SessionId);
        Assert.AreEqual(1, first.EventJournal[0].Sequence);
        Assert.AreEqual(1, second.EventJournal[0].Sequence);
        Assert.AreNotEqual(first.EventJournal[0].EventId, second.EventJournal[0].EventId);
    }
}
