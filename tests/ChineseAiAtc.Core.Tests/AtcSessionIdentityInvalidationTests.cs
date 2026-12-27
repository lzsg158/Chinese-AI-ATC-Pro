using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcSessionIdentityInvalidationTests
{
    [TestMethod]
    public void UnknownSessionIdentityCannotAcceptReadbackInstruction()
    {
        var session = new AtcSession();
        Assert.ThrowsException<InvalidOperationException>(() => session.SetPendingReadbackInstruction(
            new ReadbackInstruction { Callsign = "CCA1234", Runway = "36" }));
        Assert.IsNull(session.PendingReadbackInstruction);
        Assert.AreEqual(0, session.EventJournal.Count);
    }

    [TestMethod]
    public void ForeignReadbackCannotReplaceCurrentInstructionOrPlayback()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "current-instruction",
            Callsign = "CCA1234",
            Runway = "36"
        });
        var playback = session.StartReadbackPlayback();
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Started, playback.Status);
        var eventCount = session.EventJournal.Count;

        Assert.ThrowsException<ArgumentException>(() => session.SetPendingReadbackInstruction(
            new ReadbackInstruction { Callsign = "CES5678", Runway = "18" }));

        Assert.AreEqual("current-instruction", session.PendingReadbackInstruction!.Id);
        Assert.AreEqual(playback.PlaybackId, session.ActiveReadbackPlaybackId);
        Assert.AreEqual(eventCount, session.EventJournal.Count);
    }

    [TestMethod]
    public void NormalizedMatchingReadbackCallsignIsAccepted()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Callsign = " cca1234 ",
            Runway = "36"
        });
        Assert.IsNotNull(session.PendingReadbackInstruction);
        Assert.AreEqual(ReadbackStatus.Correct, session.VerifyReadback("CCA1234，跑道36号。").Status);
    }

    [TestMethod]
    public void CallsignChangeCancelsPendingReadbackPlaybackAndInstruction()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Tower);
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "identity-readback-001",
            Callsign = "CCA1234",
            Runway = "36"
        });
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak,
            session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick).Status);
        var playback = session.StartReadbackPlayback();
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Started, playback.Status);

        session.UpdateAircraft(new AircraftSnapshot { Callsign = "MU5678" });

        Assert.IsNull(session.PendingReadbackInstruction);
        Assert.IsNull(session.ActiveReadbackPlaybackId);
        Assert.IsNull(session.LastReadbackDispatch);
        Assert.AreEqual(ReadbackPlaybackStatus.Cancelled, session.LastReadbackPlaybackStatus);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.PlaybackNotFound,
            session.CompleteReadbackPlayback(playback.PlaybackId!).Status);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.NoDispatchedText,
            session.StartReadbackPlayback().Status);

        var playbackCancelled = session.EventJournal.Single(item =>
            item.Type == AtcSessionEventType.ReadbackPlaybackCancelled);
        Assert.AreEqual(playback.PlaybackId, playbackCancelled.CorrelationId);
        Assert.AreEqual("CCA1234", playbackCancelled.Callsign);
        var instructionCancelled = session.EventJournal.Single(item =>
            item.Type == AtcSessionEventType.ReadbackInstructionCancelled);
        Assert.AreEqual("identity-readback-001", instructionCancelled.InstructionId);
        Assert.AreEqual("CCA1234", instructionCancelled.Callsign);
    }

    [TestMethod]
    public void CallsignChangeCancelsPendingHandoffAndTransferAuthorization()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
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
        Assert.IsTrue(session.IsHandoffTransferAuthorized);

        session.UpdateAircraft(new AircraftSnapshot { Callsign = "MU5678" });

        Assert.IsNull(session.PendingHandoffStation);
        Assert.IsNull(session.PendingHandoffFrequency);
        Assert.IsNull(session.PendingHandoffId);
        Assert.IsFalse(session.IsHandoffTransferAuthorized);
        var late = session.TryConfirmControllerHandoff(AtcStation.Tower, new RadioState
        {
            RadioUnit = RadioUnit.COM1,
            IsAvailable = true,
            ActiveFrequencyMHz = 118.025m,
            ObservedAt = DateTimeOffset.UtcNow
        });
        Assert.AreEqual(ControllerHandoffStatus.NoPendingHandoff, late.Status);
        var cancelled = session.EventJournal.Single(item =>
            item.Type == AtcSessionEventType.ControllerHandoffCancelled);
        Assert.AreEqual(handoffId, cancelled.CorrelationId);
        Assert.AreEqual(ControllerHandoffStatus.CancelledByIdentityChange, cancelled.HandoffStatus);
        Assert.AreEqual("CCA1234", cancelled.Callsign);
        Assert.IsTrue(session.HandoffHistory.Any(item =>
            item.Status == ControllerHandoffStatus.CancelledByIdentityChange));
    }

    [TestMethod]
    public void SameCallsignUpdateDoesNotCancelPendingReadback()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Tower);
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "same-identity-readback",
            Callsign = "CCA1234",
            Runway = "18"
        });
        session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);

        session.UpdateAircraft(new AircraftSnapshot { Callsign = " cca1234 " });

        Assert.IsNotNull(session.PendingReadbackInstruction);
        Assert.AreEqual("same-identity-readback", session.PendingReadbackInstruction!.Id);
        Assert.IsFalse(session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.ReadbackInstructionCancelled));
    }
}
