using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostCabinAnnouncementWorkspaceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void InitialSessionQueuesOneSegmentAndPhaseTransitionFollowsAcceptedState()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCabinAnnouncementWorkspace(sessions, audio, () => Start);

        var add = sessions.AddAircraftWithInitialState(
            "aircraft-a",
            "CCA1234",
            FlightPhase.Parked,
            AtcStation.Ground);
        var initial = announcements.GetSnapshot("aircraft-a");
        var transition = sessions.TransitionFlightPhase(
            "aircraft-a",
            FlightPhase.Parked,
            FlightPhase.Pushback);
        var after = announcements.GetSnapshot("aircraft-a");

        Assert.IsTrue(add.IsRegistered);
        Assert.IsTrue(transition.IsAccepted);
        Assert.AreEqual(1, audio.PendingCount);
        Assert.AreEqual(CabinAnnouncementKind.Welcome, initial.Run.Kind);
        Assert.AreEqual(CabinAnnouncementRunStatus.Queued, initial.Run.Status);
        Assert.AreEqual(4, initial.Run.Segments.Count);
        Assert.AreEqual(FlightPhase.Pushback, after.CurrentPhase);
        Assert.AreEqual(CabinAnnouncementStartStatus.NoAnnouncementForPhase, after.LastStart!.Status);
        Assert.AreEqual(1, audio.PendingCount);
        Assert.IsFalse(after.CurrentPhaseAnnounced);
    }

    [TestMethod]
    public void RejectedTransitionDoesNotQueueOrChangeCabinPhase()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCabinAnnouncementWorkspace(sessions, audio);
        sessions.AddAircraftWithInitialState(
            "aircraft-a",
            "CCA1234",
            FlightPhase.Parked,
            AtcStation.Ground);
        var before = audio.PendingCount;

        var rejected = sessions.TransitionFlightPhase(
            "aircraft-a",
            FlightPhase.Parked,
            FlightPhase.Cruise);
        var snapshot = announcements.GetSnapshot("aircraft-a");

        Assert.IsFalse(rejected.IsAccepted);
        Assert.AreEqual(before, audio.PendingCount);
        Assert.AreEqual(FlightPhase.Parked, snapshot.CurrentPhase);
        Assert.AreEqual(CabinAnnouncementKind.Welcome, snapshot.Run.Kind);
        Assert.AreEqual(CabinAnnouncementRunStatus.Queued, snapshot.Run.Status);
    }

    [TestMethod]
    public void AutomaticDisabledStillAllowsManualAnnouncementWithPhaseDeduplication()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCabinAnnouncementWorkspace(sessions, audio);
        announcements.SetAutoPhaseEnabled(false);
        sessions.AddAircraftWithInitialState(
            "aircraft-a",
            "CCA1234",
            FlightPhase.Parked,
            AtcStation.Ground);

        Assert.AreEqual(0, audio.PendingCount);
        var manual = announcements.StartManual("aircraft-a", CabinAnnouncementKind.Welcome, CabinAnnouncementLanguage.Chinese);
        var duplicate = announcements.NotifyPhase("aircraft-a", FlightPhase.Parked);

        Assert.AreEqual(CabinAnnouncementStartStatus.Started, manual.Status);
        Assert.AreEqual(CabinAnnouncementStartStatus.AlreadyAnnounced, duplicate.Status);
        Assert.AreEqual(1, audio.PendingCount);
        Assert.AreEqual(2, announcements.GetSnapshot("aircraft-a").Run.Segments.Count);
    }

    [TestMethod]
    public void ManualStateIsIsolatedPerAircraft()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCabinAnnouncementWorkspace(sessions, audio);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1234", FlightPhase.Parked, AtcStation.Ground);
        sessions.AddAircraftWithInitialState("aircraft-b", "CES5678", FlightPhase.Parked, AtcStation.Ground);

        Assert.AreEqual(2, audio.PendingCount);
        var stop = announcements.Stop("aircraft-a");
        var a = announcements.GetSnapshot("aircraft-a");
        var b = announcements.GetSnapshot("aircraft-b");

        Assert.AreEqual(CabinAnnouncementControlStatus.Stopped, stop.Status);
        Assert.AreEqual(CabinAnnouncementRunStatus.Cancelled, a.Run.Status);
        Assert.AreEqual(CabinAnnouncementRunStatus.Queued, b.Run.Status);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void TryStartNextAndCompleteAdvanceOnlyTheRequestedAircraft()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCabinAnnouncementWorkspace(sessions, audio, () => Start);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1234", FlightPhase.Parked, AtcStation.Ground);

        var expectedRoles = new[] { AudioRole.Purser, AudioRole.CabinCrew, AudioRole.Purser, AudioRole.CabinCrew };
        for (var index = 0; index < expectedRoles.Length; index++)
        {
            var start = announcements.TryStartNextSegment("aircraft-a");
            Assert.IsTrue(start.IsAccepted);
            Assert.AreEqual(expectedRoles[index], start.Request!.Role);
            Assert.AreEqual(index, announcements.GetSnapshot("aircraft-a").Run.CurrentSegmentIndex);
            var complete = announcements.CompleteCurrentSegment("aircraft-a");
            Assert.IsNotNull(complete);
            Assert.IsTrue(complete!.IsAccepted);
        }

        var completed = announcements.GetSnapshot("aircraft-a");
        Assert.AreEqual(CabinAnnouncementRunStatus.Completed, completed.Run.Status);
        Assert.AreEqual(0, audio.PendingCount);
        Assert.AreEqual(CabinAnnouncementControlStatus.Replayed, announcements.Repeat("aircraft-a").Status);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void InterruptedSegmentCanResumeWithoutReplayingCompletedSections()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCabinAnnouncementWorkspace(sessions, audio, () => Start);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1234", FlightPhase.Parked, AtcStation.Ground);

        var first = announcements.TryStartNextSegment("aircraft-a");
        Assert.IsTrue(first.IsAccepted);
        Assert.IsNotNull(announcements.CompleteCurrentSegment("aircraft-a"));
        var second = announcements.TryStartNextSegment("aircraft-a");
        Assert.IsTrue(second.IsAccepted);

        var interrupt = announcements.Interrupt("aircraft-a");
        Assert.AreEqual(CabinAnnouncementControlStatus.Interrupted, interrupt.Status);
        Assert.AreEqual(0, audio.PendingCount);
        Assert.AreEqual(CabinAnnouncementRunStatus.Suspended, announcements.GetSnapshot("aircraft-a").Run.Status);

        var resume = announcements.ResumeInterrupted("aircraft-a");
        Assert.AreEqual(CabinAnnouncementControlStatus.Restored, resume.Status);
        var resumed = announcements.TryStartNextSegment("aircraft-a");
        Assert.IsTrue(resumed.IsAccepted);
        Assert.AreEqual(AudioRole.CabinCrew, resumed.Request!.Role);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, resumed.Request.Language);
        Assert.IsNotNull(announcements.CompleteCurrentSegment("aircraft-a"));
        var remainingRoles = new[] { AudioRole.Purser, AudioRole.CabinCrew };
        for (var index = 0; index < remainingRoles.Length; index++)
        {
            var next = announcements.TryStartNextSegment("aircraft-a");
            Assert.IsTrue(next.IsAccepted);
            Assert.AreEqual(remainingRoles[index], next.Request!.Role);
            Assert.AreEqual(AtcPhraseologyLanguage.English, next.Request.Language);
            Assert.IsNotNull(announcements.CompleteCurrentSegment("aircraft-a"));
        }

        var completed = announcements.GetSnapshot("aircraft-a");
        Assert.AreEqual(CabinAnnouncementRunStatus.Completed, completed.Run.Status);
        Assert.IsTrue(completed.Run.Segments[0].Status == CabinAnnouncementSegmentStatus.Completed);
    }

    [TestMethod]
    public void AnnouncementStartedFiresForAcceptedAutomaticBroadcastsOnly()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCabinAnnouncementWorkspace(sessions, audio, () => Start);
        var started = new List<CabinAnnouncementStartResult>();
        announcements.AnnouncementStarted += (key, result) =>
        {
            Assert.AreEqual("aircraft-a", key);
            started.Add(result);
        };

        sessions.AddAircraftWithInitialState(
            "aircraft-a", "CCA1234", FlightPhase.Parked, AtcStation.Ground);
        Assert.AreEqual(1, started.Count);
        Assert.AreEqual(CabinAnnouncementKind.Welcome, started[0].Kind);

        var duplicate = announcements.NotifyPhase("aircraft-a", FlightPhase.Parked);
        Assert.IsFalse(duplicate.IsStarted);
        Assert.AreEqual(1, started.Count);
    }

    [TestMethod]
    public void AnnouncementStartedFiresForAcceptedManualBroadcastsOnly()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCabinAnnouncementWorkspace(sessions, audio, () => Start);
        announcements.SetAutoPhaseEnabled(false);
        var started = new List<CabinAnnouncementStartResult>();
        announcements.AnnouncementStarted += (key, result) =>
        {
            Assert.AreEqual("aircraft-a", key);
            started.Add(result);
        };

        sessions.AddAircraftWithInitialState(
            "aircraft-a", "CCA1234", FlightPhase.Parked, AtcStation.Ground);
        Assert.AreEqual(0, started.Count);

        var manual = announcements.StartManual(
            "aircraft-a", CabinAnnouncementKind.ArrivalPreparation, CabinAnnouncementLanguage.English);
        Assert.IsTrue(manual.IsStarted);
        Assert.AreEqual(1, started.Count);
        Assert.AreEqual(CabinAnnouncementKind.ArrivalPreparation, started[0].Kind);
    }
}
