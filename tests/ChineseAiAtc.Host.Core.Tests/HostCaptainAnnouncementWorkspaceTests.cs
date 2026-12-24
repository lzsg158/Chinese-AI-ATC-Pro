using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostCaptainAnnouncementWorkspaceTests
{
    [TestMethod]
    public void InitialSessionAndAcceptedPhaseTransitionQueueCaptainAnnouncements()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCaptainAnnouncementWorkspace(sessions, audio);

        var add = sessions.AddAircraftWithInitialState(
            "aircraft-a",
            "CCA1234",
            FlightPhase.Parked,
            AtcStation.Ground);
        var transition = sessions.TransitionFlightPhase(
            "aircraft-a",
            FlightPhase.Parked,
            FlightPhase.Pushback);

        Assert.IsTrue(add.IsRegistered);
        Assert.IsTrue(transition.IsAccepted);
        Assert.AreEqual(4, audio.PendingCount);
        var snapshot = announcements.GetSnapshot("aircraft-a");
        Assert.AreEqual(FlightPhase.Pushback, snapshot.CurrentPhase);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, snapshot.LastEnqueue!.Status);
        Assert.AreEqual(CaptainAnnouncementKind.DepartureBriefing, snapshot.LastEnqueue.Kind);
    }

    [TestMethod]
    public void RejectedTransitionDoesNotQueueOrChangeAnnouncementPhase()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCaptainAnnouncementWorkspace(sessions, audio);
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
        Assert.AreEqual(CaptainAnnouncementKind.Boarding, snapshot.LastEnqueue!.Kind);
    }

    [TestMethod]
    public void AutomaticDisableStillAllowsManualAnnouncementButNotDuplicate()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCaptainAnnouncementWorkspace(sessions, audio);
        announcements.SetAutoPhaseEnabled(false);
        sessions.AddAircraftWithInitialState(
            "aircraft-a",
            "CCA1234",
            FlightPhase.Parked,
            AtcStation.Ground);

        Assert.AreEqual(0, audio.PendingCount);
        var manual = announcements.QueueManual(
            "aircraft-a",
            CaptainAnnouncementKind.Boarding,
            null);
        var duplicate = announcements.QueueManual(
            "aircraft-a",
            CaptainAnnouncementKind.Boarding,
            null);

        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.Enqueued, manual.Status);
        Assert.AreEqual(CaptainAnnouncementEnqueueStatus.AlreadyAnnounced, duplicate.Status);
        Assert.AreEqual(2, audio.PendingCount);
    }

    [TestMethod]
    public void ManualAnnouncementStateIsIsolatedPerAircraft()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var announcements = new HostCaptainAnnouncementWorkspace(sessions, audio);
        sessions.AddAircraftWithInitialState(
            "aircraft-a",
            "CCA1234",
            FlightPhase.Cruise,
            AtcStation.Center);
        sessions.AddAircraftWithInitialState(
            "aircraft-b",
            "CES5678",
            FlightPhase.Cruise,
            AtcStation.Center);

        Assert.AreEqual(4, audio.PendingCount);
        var result = announcements.Pause("aircraft-a");
        Assert.AreEqual(CaptainAnnouncementControlStatus.NoActivePlayback, result.Status);
        Assert.IsNotNull(announcements.GetSnapshot("aircraft-b").LastEnqueue);
        Assert.AreEqual(CaptainAnnouncementKind.Cruise, announcements.GetSnapshot("aircraft-b").LastEnqueue!.Kind);
    }
}
