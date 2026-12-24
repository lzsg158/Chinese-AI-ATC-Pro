using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostDestinationIntroductionWorkspaceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 11, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void PlanActivationInDescentQueuesAndApproachWithdrawsRemainingCopy()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var introductions = new HostDestinationIntroductionWorkspace(
            sessions, audio, clock: () => Start);
        var add = sessions.AddAircraftWithInitialState(
            "aircraft-a", "CCA1234", FlightPhase.Descent, AtcStation.Center);
        Assert.IsTrue(add.IsRegistered, add.Message);

        var activation = sessions.ActivateFlightPlan(
            "aircraft-a", Request(1, "CCA1234", "ZBAA"));
        Assert.IsTrue(activation.IsAccepted, activation.Message);
        var snapshot = introductions.GetSnapshot("aircraft-a");
        Assert.AreEqual(DestinationIntroductionStatus.Queued, snapshot.Introduction.LastResult!.Status);
        Assert.AreEqual(1, audio.PendingCount);

        var start = introductions.TryStartNextAudio("aircraft-a");
        Assert.IsNotNull(start);
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, start!.Status);
        Assert.IsTrue(introductions.GetSnapshot("aircraft-a").Introduction.IsIntroduced);

        var approach = sessions.TransitionFlightPhase(
            "aircraft-a", FlightPhase.Descent, FlightPhase.Approach);
        Assert.IsTrue(approach.IsAccepted, approach.Message);
        snapshot = introductions.GetSnapshot("aircraft-a");
        Assert.AreEqual(DestinationIntroductionStatus.WindowClosed, snapshot.Introduction.LastResult!.Status);
        Assert.AreEqual(0, audio.ActivePlaybacks.Count);
        Assert.IsTrue(snapshot.Introduction.IsIntroduced);
        Assert.AreEqual(0, audio.PendingCount);
    }

    [TestMethod]
    public void NewSessionWithSameKeyStartsWithFreshIntroductionState()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var introductions = new HostDestinationIntroductionWorkspace(
            sessions, audio, clock: () => Start);
        sessions.AddAircraftWithInitialState(
            "aircraft-a", "CCA1234", FlightPhase.Descent, AtcStation.Center);
        Assert.IsTrue(sessions.ActivateFlightPlan(
            "aircraft-a", Request(1, "CCA1234", "ZBAA")).IsAccepted);
        introductions.TryStartNextAudio("aircraft-a");
        var oldSession = introductions.GetSnapshot("aircraft-a").SessionId;
        Assert.IsTrue(introductions.GetSnapshot("aircraft-a").Introduction.IsIntroduced);

        Assert.IsTrue(sessions.RemoveAircraft("aircraft-a"));
        sessions.AddAircraftWithInitialState(
            "aircraft-a", "CCA1234", FlightPhase.Descent, AtcStation.Center);
        var fresh = introductions.GetSnapshot("aircraft-a");
        Assert.AreNotEqual(oldSession, fresh.SessionId);
        Assert.IsFalse(fresh.Introduction.IsIntroduced);

        Assert.IsTrue(sessions.ActivateFlightPlan(
            "aircraft-a", Request(1, "CCA1234", "ZBAA")).IsAccepted);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void TwoAircraftSessionsDoNotShareIntroductions()
    {
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var introductions = new HostDestinationIntroductionWorkspace(
            sessions, audio, clock: () => Start);
        sessions.AddAircraftWithInitialState(
            "aircraft-a", "CCA1234", FlightPhase.Descent, AtcStation.Center);
        sessions.AddAircraftWithInitialState(
            "aircraft-b", "CES5678", FlightPhase.Descent, AtcStation.Center);
        Assert.IsTrue(sessions.ActivateFlightPlan(
            "aircraft-a", Request(1, "CCA1234", "ZBAA")).IsAccepted);
        Assert.IsTrue(sessions.ActivateFlightPlan(
            "aircraft-b", Request(1, "CES5678", "ZSPD")).IsAccepted);
        Assert.AreEqual(2, audio.PendingCount);

        introductions.TryStartNextAudio("aircraft-a");
        Assert.IsTrue(introductions.GetSnapshot("aircraft-a").Introduction.IsIntroduced);
        Assert.IsFalse(introductions.GetSnapshot("aircraft-b").Introduction.IsIntroduced);
        Assert.AreEqual(1, audio.PendingCount);
    }

    private static FlightPlanActivationRequest Request(long version, string callsign, string destination) =>
        new()
        {
            PreviewVersion = version,
            PilotConfirmed = true,
            Callsign = callsign,
            Plan = new SimBriefPlanResult
            {
                Status = SimBriefPlanStatus.Parsed,
                Callsign = callsign,
                AircraftType = "B738",
                OriginIcao = "ZSSS",
                DestinationIcao = destination,
                RouteTokens = ["WXI"]
            }
        };
}
