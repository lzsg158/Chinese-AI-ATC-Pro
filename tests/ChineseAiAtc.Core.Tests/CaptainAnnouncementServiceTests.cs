using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CaptainAnnouncementServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 8, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void AutomaticPhaseAnnouncementIsBilingualAndDoesNotRepeat()
    {
        var clock = new MutableClock(Start);
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => clock.Now);

        var first = service.NotifyPhase(FlightPhase.Parked);
        var second = service.NotifyPhase(FlightPhase.Parked);

        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, first.Status);
        Assert.AreEqual(2, first.RequestIds.Count);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.AlreadyAnnounced, second.Status);
        Assert.AreEqual(2, manager.PendingCount);
        Assert.IsTrue(service.CurrentPhaseAnnounced);

        var chinese = manager.TryStartNext(clock.Now);
        Assert.IsTrue(chinese.IsAccepted);
        Assert.AreEqual(AudioRole.Captain, chinese.Request!.Role);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, chinese.Request.Language);
        StringAssert.Contains(chinese.Request.Text, "欢迎登机");
        Assert.IsTrue(manager.CompletePlayback(chinese.PlaybackId!, clock.Now).IsAccepted);

        var english = manager.TryStartNext(clock.Now);
        Assert.IsTrue(english.IsAccepted);
        Assert.AreEqual(AtcPhraseologyLanguage.English, english.Request!.Language);
        StringAssert.Contains(english.Request.Text, "welcome aboard");
    }

    [TestMethod]
    public void ManualCurrentPhaseAnnouncementIsSuppressedWhenAutomaticAlreadyQueued()
    {
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => Start);

        Assert.AreEqual(
            CaptainAnnouncementEnqueueStatus.Enqueued,
            service.NotifyPhase(FlightPhase.Takeoff).Status);
        Assert.AreEqual(
            CaptainAnnouncementEnqueueStatus.AlreadyAnnounced,
            service.QueueManual(CaptainAnnouncementKind.TakeoffPreparation, null).Status);
        Assert.AreEqual(
            CaptainAnnouncementEnqueueStatus.Enqueued,
            service.NotifyPhase(FlightPhase.Climb).Status);
        Assert.AreEqual(
            CaptainAnnouncementEnqueueStatus.AlreadyAnnounced,
            service.QueueManual(CaptainAnnouncementKind.AfterTakeoff, null).Status);
        Assert.AreEqual(4, manager.PendingCount);
    }

    [TestMethod]
    public void NewPhaseAfterGoAroundCanAnnounceAgain()
    {
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => Start);

        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, service.NotifyPhase(FlightPhase.Approach).Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, service.NotifyPhase(FlightPhase.GoAround).Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, service.NotifyPhase(FlightPhase.Approach).Status);
        Assert.AreEqual(6, manager.PendingCount);
    }

    [TestMethod]
    public void AutomaticDisabledStillDeduplicatesLaterManualAnnouncement()
    {
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => Start)
        {
            AutoPhaseEnabled = false
        };

        var auto = service.NotifyPhase(FlightPhase.Cruise);
        var manual = service.QueueManual(CaptainAnnouncementKind.Cruise, null);
        var duplicate = service.QueueManual(CaptainAnnouncementKind.Cruise, null);

        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.AutomaticDisabled, auto.Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, manual.Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.AlreadyAnnounced, duplicate.Status);
        Assert.AreEqual(2, manager.PendingCount);
        Assert.IsTrue(service.CurrentPhaseAnnounced);
    }

    [TestMethod]
    public void DelayRequiresVerifiedInputAndSupportsChineseOnly()
    {
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => Start);
        var input = new CaptainAnnouncementInput
        {
            Source = CaptainAnnouncementInputSource.VerifiedState,
            DelayMinutes = 45
        };

        var missing = service.QueueManual(CaptainAnnouncementKind.Delay, null);
        var invalid = service.QueueManual(
            CaptainAnnouncementKind.Delay,
            input with { DelayMinutes = 0 });
        var enqueued = service.QueueManual(
            CaptainAnnouncementKind.Delay,
            input,
            CaptainAnnouncementLanguage.Chinese);

        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.MissingVerifiedInput, missing.Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.InvalidInput, invalid.Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, enqueued.Status);
        Assert.AreEqual(1, enqueued.RequestIds.Count);
        Assert.AreEqual(1, manager.PendingCount);

        var playback = manager.TryStartNext(Start);
        Assert.IsTrue(playback.IsAccepted);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, playback.Request!.Language);
        StringAssert.Contains(playback.Request.Text, "45");
    }

    [TestMethod]
    public void InvalidScenarioInputsAreRejected()
    {
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => Start);

        var unspecified = service.QueueManual(
            CaptainAnnouncementKind.Turbulence,
            new CaptainAnnouncementInput { Source = CaptainAnnouncementInputSource.Unspecified });
        var blankAirport = service.QueueManual(
            CaptainAnnouncementKind.Diversion,
            new CaptainAnnouncementInput
            {
                Source = CaptainAnnouncementInputSource.PilotOrOperator,
                DiversionAirport = "  "
            });
        var invalidAirport = service.QueueManual(
            CaptainAnnouncementKind.Diversion,
            new CaptainAnnouncementInput
            {
                Source = CaptainAnnouncementInputSource.PilotOrOperator,
                DiversionAirport = "RJTT\nBAD"
            });
        var expired = service.QueueManual(
            CaptainAnnouncementKind.Diversion,
            new CaptainAnnouncementInput
            {
                Source = CaptainAnnouncementInputSource.VerifiedState,
                DiversionAirport = "RJTT",
                ExpiresAtUtc = Start.AddSeconds(-1)
            });

        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.MissingVerifiedInput, unspecified.Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.MissingVerifiedInput, blankAirport.Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.InvalidInput, invalidAirport.Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.InvalidInput, expired.Status);
        Assert.AreEqual(0, manager.PendingCount);
    }

    [TestMethod]
    public void ScenarioInvalidationCancelsPendingAndClearsReplay()
    {
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => Start);
        var input = new CaptainAnnouncementInput
        {
            Source = CaptainAnnouncementInputSource.PilotOrOperator,
            DiversionAirport = "RJTT"
        };

        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, service.QueueManual(CaptainAnnouncementKind.Diversion, input).Status);
        Assert.AreEqual(2, manager.PendingCount);
        Assert.AreEqual(2, service.InvalidateScenario(CaptainAnnouncementKind.Diversion));
        Assert.AreEqual(0, manager.PendingCount);
        Assert.AreEqual(CaptainAnnouncementControlStatus.NoPreviousAnnouncement, service.Repeat().Status);
        Assert.AreEqual(
            CaptainAnnouncementEnqueueStatus.Enqueued,
            service.QueueManual(CaptainAnnouncementKind.Diversion, input).Status);
    }

    [TestMethod]
    public void ExpiredScenarioCannotBeReplayed()
    {
        var clock = new MutableClock(Start);
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => clock.Now);
        var input = new CaptainAnnouncementInput
        {
            Source = CaptainAnnouncementInputSource.VerifiedState,
            DiversionAirport = "RJTT",
            ExpiresAtUtc = Start.AddMinutes(1)
        };

        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, service.QueueManual(CaptainAnnouncementKind.Diversion, input).Status);
        clock.Now = Start.AddMinutes(2);

        var replay = service.Repeat();
        Assert.AreEqual(CaptainAnnouncementControlStatus.Rejected, replay.Status);
        Assert.AreEqual(CaptainAnnouncementControlStatus.NoPreviousAnnouncement, service.Repeat().Status);
        Assert.IsFalse(service.QueueManual(CaptainAnnouncementKind.Diversion, input).IsEnqueued);
    }

    [TestMethod]
    public void PauseResumeStopAndRepeatOperateOnStartedCaptainAudio()
    {
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => Start);
        Assert.AreEqual(
            CaptainAnnouncementEnqueueStatus.Enqueued,
            service.QueueManual(
                CaptainAnnouncementKind.Cruise,
                null,
                CaptainAnnouncementLanguage.Chinese).Status);

        var start = manager.TryStartNext(Start);
        Assert.IsTrue(start.IsAccepted);
        Assert.AreEqual(CaptainAnnouncementControlStatus.Paused, service.Pause().Status);
        Assert.IsTrue(manager.IsActivePlaybackPaused);
        Assert.AreEqual(CaptainAnnouncementControlStatus.Resumed, service.Resume().Status);
        Assert.IsFalse(manager.IsActivePlaybackPaused);
        Assert.AreEqual(CaptainAnnouncementControlStatus.Stopped, service.Stop().Status);
        Assert.AreEqual(0, manager.ActivePlaybacks.Count);

        var replay = service.Repeat();
        Assert.AreEqual(CaptainAnnouncementControlStatus.Replayed, replay.Status);
        Assert.AreEqual(1, manager.PendingCount);
        var replayed = manager.TryStartNext(Start);
        Assert.IsTrue(replayed.IsAccepted);
        StringAssert.Contains(replayed.Request!.Text, "巡航高度");
    }

    [TestMethod]
    public void ManualPhaseAnnouncementCanUseEnglishOnly()
    {
        var manager = new GlobalAudioManager();
        var service = new CaptainAnnouncementService(manager, () => Start);

        var result = service.QueueManual(
            CaptainAnnouncementKind.Landing,
            null,
            CaptainAnnouncementLanguage.English);

        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, result.Status);
        var playback = manager.TryStartNext(Start);
        Assert.IsTrue(playback.IsAccepted);
        Assert.AreEqual(AtcPhraseologyLanguage.English, playback.Request!.Language);
        StringAssert.Contains(playback.Request.Text, "complete stop");
    }

    private sealed class MutableClock
    {
        public MutableClock(DateTimeOffset now)
        {
            Now = now;
        }

        public DateTimeOffset Now { get; set; }
    }
}
