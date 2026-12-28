using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FlightPhaseStateMachineTests
{
    private readonly FlightPhaseStateMachine _machine = new();

    [TestMethod]
    public void TryTransition_UnknownToParked_IsAccepted()
    {
        var result = _machine.TryTransition(FlightPhase.Unknown, FlightPhase.Unknown, FlightPhase.Parked);
        Assert.AreEqual(FlightPhaseTransitionStatus.Accepted, result.Status);
        Assert.IsTrue(result.IsAccepted);
    }

    [TestMethod]
    public void TryTransition_ParkedToPushback_IsAccepted()
    {
        var result = _machine.TryTransition(FlightPhase.Parked, FlightPhase.Parked, FlightPhase.Pushback);
        Assert.AreEqual(FlightPhaseTransitionStatus.Accepted, result.Status);
    }

    [TestMethod]
    public void TryTransition_ParkedDirectlyToCruise_IsRejected()
    {
        var result = _machine.TryTransition(FlightPhase.Parked, FlightPhase.Parked, FlightPhase.Cruise);
        Assert.AreEqual(FlightPhaseTransitionStatus.InvalidTransition, result.Status);
        Assert.IsFalse(result.IsAccepted);
    }

    [TestMethod]
    public void TryTransition_StaleExpectedPhase_IsRejected()
    {
        var result = _machine.TryTransition(FlightPhase.Taxi, FlightPhase.Parked, FlightPhase.Takeoff);
        Assert.AreEqual(FlightPhaseTransitionStatus.StaleState, result.Status);
    }

    [TestMethod]
    public void TryTransition_SamePhase_IsRejectedAsNoChange()
    {
        var result = _machine.TryTransition(FlightPhase.Approach, FlightPhase.Approach, FlightPhase.Approach);
        Assert.AreEqual(FlightPhaseTransitionStatus.NoChange, result.Status);
    }

    [TestMethod]
    public void TryTransition_UnknownTarget_IsRejected()
    {
        var result = _machine.TryTransition(FlightPhase.Parked, FlightPhase.Parked, FlightPhase.Unknown);
        Assert.AreEqual(FlightPhaseTransitionStatus.UnknownTarget, result.Status);
    }

    [DataTestMethod]
    [DataRow(FlightPhase.Parked, AtcStation.Ground)]
    [DataRow(FlightPhase.Pushback, AtcStation.Ground)]
    [DataRow(FlightPhase.Taxi, AtcStation.Ground)]
    [DataRow(FlightPhase.Takeoff, AtcStation.Tower)]
    [DataRow(FlightPhase.Climb, AtcStation.Departure)]
    [DataRow(FlightPhase.Cruise, AtcStation.Center)]
    [DataRow(FlightPhase.Descent, AtcStation.Center)]
    [DataRow(FlightPhase.Approach, AtcStation.Approach)]
    [DataRow(FlightPhase.Landing, AtcStation.Tower)]
    [DataRow(FlightPhase.GoAround, AtcStation.Approach)]
    public void GetRequiredControllerStation_ReturnsExpectedMapping(FlightPhase phase, AtcStation expectedStation)
    {
        Assert.AreEqual(expectedStation, _machine.GetRequiredControllerStation(phase));
    }
}

[TestClass]
public sealed class AtcSessionFlightPhaseTests
{
    [TestMethod]
    public void TryTransitionFlightPhase_AcceptedTransitionUpdatesStateAndHistory()
    {
        var session = new AtcSession();
        var result = session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);

        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(FlightPhase.Parked, session.CurrentFlightPhase);
        Assert.AreEqual(1, session.FlightPhaseHistory.Count);
        Assert.AreEqual(AtcStation.Ground, session.ExpectedNextStation);
    }

    [TestMethod]
    public void TryTransitionFlightPhase_InvalidTransitionDoesNotChangeState()
    {
        var session = new AtcSession();
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        var result = session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Cruise);

        Assert.AreEqual(FlightPhaseTransitionStatus.InvalidTransition, result.Status);
        Assert.AreEqual(FlightPhase.Parked, session.CurrentFlightPhase);
        Assert.AreEqual(1, session.FlightPhaseHistory.Count);
    }

    [TestMethod]
    public void TryTransitionFlightPhase_StaleTransitionDoesNotChangeState()
    {
        var session = new AtcSession();
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Pushback);
        var result = session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);

        Assert.AreEqual(FlightPhaseTransitionStatus.StaleState, result.Status);
        Assert.AreEqual(FlightPhase.Pushback, session.CurrentFlightPhase);
    }

    [TestMethod]
    public void ExpectedNextStation_IsClearedWhenActiveStationMatchesPhase()
    {
        var session = new AtcSession();
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.SetActiveStation(AtcStation.Ground);

        Assert.IsNull(session.ExpectedNextStation);
    }

    [TestMethod]
    public void ExpectedNextStation_ChangesWhenFlightPhaseRequiresAnotherController()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);
        session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff);

        Assert.AreEqual(AtcStation.Tower, session.ExpectedNextStation);
    }

    [TestMethod]
    public void SetActiveStation_CannotBypassHandoffAfterInitialStation()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);

        Assert.ThrowsException<InvalidOperationException>(() => session.SetActiveStation(AtcStation.Tower));
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }
}

[TestClass]
public sealed class AtcSessionControllerHandoffTests
{
    private static AtcSession CreateSessionAtTakeoffPhase()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Ground);
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);
        session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff);
        return session;
    }

    private static ReadbackInstruction CreatePendingInstruction() => new()
    {
        Callsign = "CCA1234",
        Runway = "36"
    };

    private static FrequencyAssignment CreateFrequency() => new()
    {
        FrequencyMHz = 118.025m,
        SpacingKHz = 25m,
        Enabled = true,
        RadioUnit = RadioUnit.COM1
    };

    private static RadioState CreateRadioState(
        decimal? activeFrequencyMHz = 118.025m,
        RadioUnit radioUnit = RadioUnit.COM1,
        bool isAvailable = true,
        DateTimeOffset? observedAt = null) => new()
    {
        RadioUnit = radioUnit,
        IsAvailable = isAvailable,
        ActiveFrequencyMHz = activeFrequencyMHz,
        StandbyFrequencyMHz = null,
        ObservedAt = observedAt ?? DateTimeOffset.UtcNow
    };

    [TestMethod]
    public void TryBeginControllerHandoff_BlocksWhileReadbackIsPending()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.SetPendingReadbackInstruction(CreatePendingInstruction());
        var result = session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        Assert.AreEqual(ControllerHandoffStatus.ReadbackPending, result.Status);
        Assert.IsNull(session.PendingHandoffStation);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }

    private static void StartPlaybackAndClearReadbackInstruction(AtcSession session)
    {
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(CreatePendingInstruction());
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak,
            session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick).Status);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Started,
            session.StartReadbackPlayback().Status);
        Assert.AreEqual(ReadbackStatus.Correct,
            session.VerifyReadback("CCA1234，跑道36号。").Status);
        Assert.IsNull(session.PendingReadbackInstruction);
        Assert.IsNotNull(session.ActiveReadbackPlaybackId);
    }

    [TestMethod]
    public void TryBeginControllerHandoff_BlocksWhileReadbackPlaybackIsActive()
    {
        var session = CreateSessionAtTakeoffPhase();
        StartPlaybackAndClearReadbackInstruction(session);

        var result = session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        Assert.AreEqual(ControllerHandoffStatus.ReadbackPending, result.Status);
        Assert.IsNull(session.PendingHandoffStation);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }

    [TestMethod]
    public void TryBeginControllerHandoff_AllowsAfterCorrectReadback()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.SetPendingReadbackInstruction(CreatePendingInstruction());

        var blocked = session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        Assert.AreEqual(ControllerHandoffStatus.ReadbackPending, blocked.Status);

        var readback = session.VerifyReadback("CCA1234，跑道36号。");
        Assert.AreEqual(ReadbackStatus.Correct, readback.Status);

        var handoff = session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        Assert.AreEqual(ControllerHandoffStatus.PendingRadioVerification, handoff.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }

    [TestMethod]
    public void TryBeginControllerHandoff_RejectsUnexpectedController()
    {
        var session = CreateSessionAtTakeoffPhase();
        var result = session.TryBeginControllerHandoff(AtcStation.Center, CreateFrequency());

        Assert.AreEqual(ControllerHandoffStatus.WrongTarget, result.Status);
        Assert.IsNull(session.PendingHandoffStation);
    }

    [TestMethod]
    public void TryBeginControllerHandoff_CreatesPendingHandoffWithoutChangingActiveStation()
    {
        var session = CreateSessionAtTakeoffPhase();
        var result = session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        Assert.AreEqual(ControllerHandoffStatus.PendingRadioVerification, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);
        Assert.AreEqual(AtcStation.Tower, session.ExpectedNextStation);
    }

    [TestMethod]
    public void TryBeginControllerHandoff_RejectsDuplicatePendingHandoff()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        var result = session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        Assert.AreEqual(ControllerHandoffStatus.AlreadyPending, result.Status);
    }

    [TestMethod]
    public void TryBeginControllerHandoff_RejectsWhenNoHandoffIsExpected()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        var result = session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        Assert.AreEqual(ControllerHandoffStatus.NoExpectedHandoff, result.Status);
    }

    [TestMethod]
    public void TryBeginControllerHandoff_RejectsAlreadyActiveStation()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        var result = session.TryBeginControllerHandoff(AtcStation.Ground, CreateFrequency());

        Assert.AreEqual(ControllerHandoffStatus.AlreadyActive, result.Status);
    }

    [TestMethod]
    public void TryConfirmControllerHandoff_WithoutPendingHandoff_IsRejected()
    {
        var session = new AtcSession();
        var result = session.TryConfirmControllerHandoff(AtcStation.Tower, CreateRadioState());

        Assert.AreEqual(ControllerHandoffStatus.NoPendingHandoff, result.Status);
    }

    [TestMethod]
    public void TryConfirmControllerHandoff_WithoutRadioVerification_DoesNotComplete()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        var result = session.TryConfirmControllerHandoff(AtcStation.Tower, CreateRadioState(activeFrequencyMHz: null));

        Assert.AreEqual(ControllerHandoffStatus.RadioNotVerified, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);
    }

    [TestMethod]
    public void TryConfirmControllerHandoff_WithVerifiedRadio_ChangesActiveStation()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        var result = session.TryConfirmControllerHandoff(AtcStation.Tower, CreateRadioState());

        Assert.AreEqual(ControllerHandoffStatus.Completed, result.Status);
        Assert.AreEqual(AtcStation.Tower, session.ActiveStation);
        Assert.IsNull(session.PendingHandoffStation);
        Assert.IsNull(session.ExpectedNextStation);
        Assert.AreEqual(2, session.HandoffHistory.Count);
    }

    [TestMethod]
    public void ConfirmedTowerHandoff_ClimbPhaseExpectsDeparture()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        session.TryConfirmControllerHandoff(AtcStation.Tower, CreateRadioState());

        var transition = session.TryTransitionFlightPhase(FlightPhase.Takeoff, FlightPhase.Climb);

        Assert.IsTrue(transition.IsAccepted);
        Assert.AreEqual(AtcStation.Tower, session.ActiveStation);
        Assert.AreEqual(AtcStation.Departure, session.ExpectedNextStation);
    }

    [TestMethod]
    public void TryConfirmControllerHandoff_WrongTargetDoesNotChangeActiveStation()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        var result = session.TryConfirmControllerHandoff(AtcStation.Departure, CreateRadioState());

        Assert.AreEqual(ControllerHandoffStatus.StaleTarget, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);
    }

    [TestMethod]
    public void PhaseChange_CancelsHandoffWhenTargetBecomesStale()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        var result = session.TryTransitionFlightPhase(FlightPhase.Takeoff, FlightPhase.Climb);

        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(AtcStation.Departure, session.ExpectedNextStation);
        Assert.IsNull(session.PendingHandoffStation);
        Assert.IsTrue(session.HandoffHistory.Any(
            item => item.Status == ControllerHandoffStatus.CancelledByPhaseChange));
    }

    [TestMethod]
    public void SetPendingReadbackInstruction_CannotBeAddedDuringPendingHandoff()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        Assert.ThrowsException<InvalidOperationException>(
            () => session.SetPendingReadbackInstruction(CreatePendingInstruction()));
    }
}
