using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostMealServiceWorkspaceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 11, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void AutomaticCruiseStartFollowsAcceptedPhasesAndSharesManualState()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var workspace = new HostMealServiceWorkspace(sessions, audio, () => Start);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1001", FlightPhase.Taxi, AtcStation.Ground);

        Assert.IsTrue(sessions.TransitionFlightPhase("aircraft-a", FlightPhase.Taxi, FlightPhase.Takeoff).IsAccepted);
        Assert.IsTrue(sessions.TransitionFlightPhase("aircraft-a", FlightPhase.Takeoff, FlightPhase.Climb).IsAccepted);
        var cruise = sessions.TransitionFlightPhase("aircraft-a", FlightPhase.Climb, FlightPhase.Cruise);

        var snapshot = workspace.GetSnapshot("aircraft-a");
        var manual = workspace.Start("aircraft-a");

        Assert.IsTrue(cruise.IsAccepted);
        Assert.AreEqual(FlightPhase.Cruise, snapshot.CurrentPhase);
        Assert.AreEqual(MealServiceStatus.InService, snapshot.Service.Status);
        Assert.AreEqual(MealServiceStartSource.Automatic, snapshot.Service.StartSource);
        Assert.AreEqual(MealServiceOperationStatus.AlreadyStarted, manual.Status);
        Assert.AreEqual(1, audio.PendingCount);
        Assert.IsTrue(audio.TryStartNext(Start).Request!.Text.Contains("送餐", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AutomaticDisabledDoesNotQueueButManualStartIsAllowed()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var workspace = new HostMealServiceWorkspace(sessions, audio, () => Start);
        workspace.SetAutoStartEnabled(false);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1001", FlightPhase.Taxi, AtcStation.Ground);
        sessions.TransitionFlightPhase("aircraft-a", FlightPhase.Taxi, FlightPhase.Takeoff);
        sessions.TransitionFlightPhase("aircraft-a", FlightPhase.Takeoff, FlightPhase.Climb);
        var cruise = sessions.TransitionFlightPhase("aircraft-a", FlightPhase.Climb, FlightPhase.Cruise);

        var snapshot = workspace.GetSnapshot("aircraft-a");
        Assert.IsTrue(cruise.IsAccepted);
        Assert.AreEqual(MealServiceOperationStatus.AutomaticDisabled, snapshot.LastOperation!.Status);
        Assert.AreEqual(0, audio.PendingCount);
        var manual = workspace.Start("aircraft-a", MealServiceStartSource.Manual);
        Assert.AreEqual(MealServiceOperationStatus.Started, manual.Status);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void RejectedPhaseTransitionDoesNotAutoStart()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var workspace = new HostMealServiceWorkspace(sessions, audio, () => Start);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1001", FlightPhase.Taxi, AtcStation.Ground);

        var rejected = sessions.TransitionFlightPhase("aircraft-a", FlightPhase.Taxi, FlightPhase.Cruise);
        var snapshot = workspace.GetSnapshot("aircraft-a");

        Assert.IsFalse(rejected.IsAccepted);
        Assert.AreEqual(0, audio.PendingCount);
        Assert.AreEqual(FlightPhase.Taxi, snapshot.CurrentPhase);
        Assert.AreEqual(MealServiceStatus.NotStarted, snapshot.Service.Status);
    }

    [TestMethod]
    public void ServicesAreIsolatedPerAircraft()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var workspace = new HostMealServiceWorkspace(sessions, audio, () => Start);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1001", FlightPhase.Taxi, AtcStation.Ground);
        sessions.AddAircraftWithInitialState("aircraft-b", "CCA1002", FlightPhase.Taxi, AtcStation.Ground);

        workspace.Start("aircraft-a");
        workspace.Start("aircraft-b");
        workspace.Pause("aircraft-a", MealServicePauseReason.Manual);
        var a = workspace.GetSnapshot("aircraft-a");
        var b = workspace.GetSnapshot("aircraft-b");

        Assert.AreEqual(MealServiceStatus.Paused, a.Service.Status);
        Assert.AreEqual(MealServiceStatus.InService, b.Service.Status);
        Assert.AreEqual(MealServiceOperationStatus.BlockedWhilePaused,
            workspace.QueueContent("aircraft-a", MealServiceContent.Meal).Status);
        Assert.AreEqual(MealServiceOperationStatus.ContentQueued,
            workspace.QueueContent("aircraft-b", MealServiceContent.Meal).Status);
        Assert.AreEqual(3, audio.PendingCount);
    }

    [TestMethod]
    public void SafetyPauseCannotBeManuallyResumedBeforeClear()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var workspace = new HostMealServiceWorkspace(sessions, audio, () => Start);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1001", FlightPhase.Taxi, AtcStation.Ground);
        workspace.Start("aircraft-a");

        var paused = workspace.SetSafetyEvent("aircraft-a", true);
        var blocked = workspace.Resume("aircraft-a");
        var cleared = workspace.SetSafetyEvent("aircraft-a", false);
        var stillPaused = workspace.GetSnapshot("aircraft-a");
        var resumed = workspace.Resume("aircraft-a");

        Assert.AreEqual(MealServiceOperationStatus.Paused, paused.Status);
        Assert.AreEqual(MealServiceOperationStatus.BlockedBySafety, blocked.Status);
        Assert.AreEqual(MealServiceOperationStatus.ReasonCleared, cleared.Status);
        Assert.AreEqual(MealServiceStatus.Paused, stillPaused.Service.Status);
        Assert.AreEqual(MealServicePauseReason.None, stillPaused.Service.PauseReasons);
        Assert.AreEqual(MealServiceOperationStatus.Resumed, resumed.Status);
        Assert.AreEqual(MealServiceStatus.InService, resumed.Snapshot.Status);
    }

    [TestMethod]
    public void EndThenResetAllowsNextFlightAndLateAutoDoesNotRestart()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var workspace = new HostMealServiceWorkspace(sessions, audio, () => Start);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1001", FlightPhase.Taxi, AtcStation.Ground);
        workspace.Start("aircraft-a");

        var ended = workspace.End("aircraft-a");
        var lateResume = workspace.Resume("aircraft-a");
        var lateAuto = workspace.NotifyPhase("aircraft-a", FlightPhase.Cruise);
        var reset = workspace.ResetForNextFlight("aircraft-a");
        var next = workspace.Start("aircraft-a", MealServiceStartSource.Manual);

        Assert.AreEqual(MealServiceOperationStatus.Ended, ended.Status);
        Assert.AreEqual(MealServiceOperationStatus.AlreadyEnded, lateResume.Status);
        Assert.AreEqual(MealServiceOperationStatus.AlreadyEnded, lateAuto.Status);
        Assert.AreEqual(MealServiceOperationStatus.Reset, reset.Status);
        Assert.AreEqual(MealServiceOperationStatus.Started, next.Status);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void QueueSimulationUsesCabinCrewRoleAndSharedAudioManager()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var workspace = new HostMealServiceWorkspace(sessions, audio, () => Start);
        sessions.AddAircraftWithInitialState("aircraft-a", "CCA1001", FlightPhase.Taxi, AtcStation.Ground);
        workspace.Start("aircraft-a");

        var playback = workspace.TryStartNextAudio();
        var completed = workspace.CompleteCurrentAudio();

        Assert.IsTrue(playback.IsAccepted);
        Assert.IsNotNull(playback.Request);
        Assert.AreEqual(AudioRole.CabinCrew, playback.Request!.Role);
        Assert.IsTrue(playback.Request.Text.Contains("送餐", StringComparison.Ordinal));
        Assert.IsNotNull(completed);
        Assert.IsTrue(completed!.IsAccepted);
        Assert.AreEqual(0, audio.PendingCount);
    }
}
