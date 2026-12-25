using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class HandoffTransferModeTests
{
    private static AtcSession CreateSessionAtTakeoffPhase()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);
        session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff);
        return session;
    }

    private static FrequencyAssignment CreateFrequency() => new()
    {
        FrequencyMHz = 118.025m,
        SpacingKHz = 25m,
        Enabled = true,
        RadioUnit = RadioUnit.COM1
    };

    private static RadioState CreateRadioState(DateTimeOffset? observedAt = null) => new()
    {
        RadioUnit = RadioUnit.COM1,
        IsAvailable = true,
        ActiveFrequencyMHz = 118.025m,
        StandbyFrequencyMHz = null,
        ObservedAt = observedAt ?? DateTimeOffset.UtcNow
    };

    [DataTestMethod]
    [DataRow(ReadbackMode.Automatic, FrequencyTransferMode.Automatic)]
    [DataRow(ReadbackMode.Automatic, FrequencyTransferMode.Manual)]
    [DataRow(ReadbackMode.ManualClick, FrequencyTransferMode.Automatic)]
    [DataRow(ReadbackMode.ManualClick, FrequencyTransferMode.Manual)]
    [DataRow(ReadbackMode.PushToTalk, FrequencyTransferMode.Automatic)]
    [DataRow(ReadbackMode.PushToTalk, FrequencyTransferMode.Manual)]
    public void SixReadbackAndTransferModeCombinations_AreIndependent(
        ReadbackMode readbackMode, FrequencyTransferMode transferMode)
    {
        var session = CreateSessionAtTakeoffPhase();

        session.ConfigureReadbackMode(readbackMode);
        session.ConfigureFrequencyTransferMode(transferMode);

        Assert.AreEqual(readbackMode, session.ReadbackMode);
        Assert.AreEqual(transferMode, session.FrequencyTransferMode);
    }

    [TestMethod]
    public void ChangingOneMode_DoesNotAlterTheOtherConfiguration()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureReadbackMode(ReadbackMode.PushToTalk);
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);

        session.ConfigureReadbackMode(ReadbackMode.Automatic);
        Assert.AreEqual(ReadbackMode.Automatic, session.ReadbackMode);
        Assert.AreEqual(FrequencyTransferMode.Manual, session.FrequencyTransferMode);

        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Automatic);
        Assert.AreEqual(ReadbackMode.Automatic, session.ReadbackMode);
        Assert.AreEqual(FrequencyTransferMode.Automatic, session.FrequencyTransferMode);
    }

    [TestMethod]
    public void InvalidTransferMode_IsRejectedWithoutChangingCurrentMode()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);

        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => session.ConfigureFrequencyTransferMode((FrequencyTransferMode)99));
        Assert.AreEqual(FrequencyTransferMode.Manual, session.FrequencyTransferMode);
    }

    [DataTestMethod]
    [DataRow(HandoffTransferTrigger.ManualClick)]
    [DataRow(HandoffTransferTrigger.ManualShortcut)]
    [DataRow(HandoffTransferTrigger.CockpitManualTune)]
    public void ManualMode_AcceptsConfiguredManualAuthorizationTriggers(HandoffTransferTrigger trigger)
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        var result = session.AuthorizeManualHandoffTransfer(trigger);

        Assert.AreEqual(HandoffTransferAuthorizationStatus.Authorized, result.Status);
        Assert.IsTrue(session.IsHandoffTransferAuthorized);
    }

    [TestMethod]
    public void AutomaticMode_AllowsConfirmationAfterMatchingRadio()
    {
        var session = CreateSessionAtTakeoffPhase();

        var handoff = session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        Assert.AreEqual(ControllerHandoffStatus.PendingRadioVerification, handoff.Status);
        Assert.AreEqual(FrequencyTransferMode.Automatic, session.FrequencyTransferMode);
        Assert.IsTrue(session.IsHandoffTransferAuthorized);

        var confirmed = session.TryConfirmControllerHandoff(AtcStation.Tower, CreateRadioState());

        Assert.AreEqual(ControllerHandoffStatus.Completed, confirmed.Status);
        Assert.AreEqual(AtcStation.Tower, session.ActiveStation);
    }

    [TestMethod]
    public void ManualMode_RequiresAuthorizationBeforeHandoffConfirmation()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);

        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        Assert.IsFalse(session.IsHandoffTransferAuthorized);

        var blocked = session.TryConfirmControllerHandoff(AtcStation.Tower, CreateRadioState());
        Assert.AreEqual(ControllerHandoffStatus.AwaitingManualTransferAuthorization, blocked.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);

        var authorization = session.AuthorizeManualHandoffTransfer(HandoffTransferTrigger.ManualClick);
        Assert.AreEqual(HandoffTransferAuthorizationStatus.Authorized, authorization.Status);
        Assert.IsTrue(authorization.IsAuthorized);
        Assert.IsTrue(session.IsHandoffTransferAuthorized);

        var confirmed = session.TryConfirmControllerHandoff(AtcStation.Tower, CreateRadioState());
        Assert.AreEqual(ControllerHandoffStatus.Completed, confirmed.Status);
        Assert.AreEqual(AtcStation.Tower, session.ActiveStation);
    }

    [TestMethod]
    public void ManualMode_RejectsAutomaticTrigger()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        var result = session.AuthorizeManualHandoffTransfer(HandoffTransferTrigger.Automatic);

        Assert.AreEqual(HandoffTransferAuthorizationStatus.WrongTrigger, result.Status);
        Assert.IsFalse(session.IsHandoffTransferAuthorized);
    }

    [TestMethod]
    public void AutomaticMode_RejectsManualTrigger()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        var result = session.AuthorizeManualHandoffTransfer(HandoffTransferTrigger.ManualShortcut);

        Assert.AreEqual(HandoffTransferAuthorizationStatus.WrongTrigger, result.Status);
        Assert.IsTrue(session.IsHandoffTransferAuthorized);
    }

    [TestMethod]
    public void AuthorizeManualTransfer_WithoutPendingHandoff_IsRejected()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);

        var result = session.AuthorizeManualHandoffTransfer(HandoffTransferTrigger.ManualClick);

        Assert.AreEqual(HandoffTransferAuthorizationStatus.NoPendingHandoff, result.Status);
        Assert.IsFalse(session.IsHandoffTransferAuthorized);
    }

    [TestMethod]
    public void DuplicateManualAuthorization_IsBlocked()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        var first = session.AuthorizeManualHandoffTransfer(HandoffTransferTrigger.ManualClick);
        var second = session.AuthorizeManualHandoffTransfer(HandoffTransferTrigger.ManualClick);

        Assert.AreEqual(HandoffTransferAuthorizationStatus.Authorized, first.Status);
        Assert.AreEqual(HandoffTransferAuthorizationStatus.AlreadyAuthorized, second.Status);
    }

    [TestMethod]
    public void TransferModeChange_WhileHandoffPending_IsRejected()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());

        Assert.ThrowsException<InvalidOperationException>(
            () => session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Automatic));
        Assert.AreEqual(FrequencyTransferMode.Manual, session.FrequencyTransferMode);
    }

    [TestMethod]
    public void Cancel_ClearsManualAuthorization()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        session.AuthorizeManualHandoffTransfer(HandoffTransferTrigger.ManualClick);

        session.CancelControllerHandoff();

        Assert.IsFalse(session.IsHandoffTransferAuthorized);
        Assert.IsNull(session.PendingHandoffStation);
    }

    [TestMethod]
    public void PhaseChange_ClearsManualAuthorization()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        session.AuthorizeManualHandoffTransfer(HandoffTransferTrigger.ManualClick);

        session.TryTransitionFlightPhase(FlightPhase.Takeoff, FlightPhase.Climb);

        Assert.IsFalse(session.IsHandoffTransferAuthorized);
        Assert.IsNull(session.PendingHandoffStation);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }

    [TestMethod]
    public void ModeChange_WithoutPendingHandoff_ResetsAuthorization()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.TryBeginControllerHandoff(AtcStation.Tower, CreateFrequency());
        session.AuthorizeManualHandoffTransfer(HandoffTransferTrigger.Automatic);
        session.CancelControllerHandoff();

        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);

        Assert.AreEqual(FrequencyTransferMode.Manual, session.FrequencyTransferMode);
        Assert.IsFalse(session.IsHandoffTransferAuthorized);
    }
}
