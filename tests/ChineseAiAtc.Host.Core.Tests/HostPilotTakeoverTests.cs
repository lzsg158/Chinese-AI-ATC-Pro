using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// MOD-08 / R04.09 entry-level integration: unified takeover through
// HostPilotTakeoverCoordinator switching the real wired coordinators;
// manual functions remain, release needs explicit confirmation, and the
// not-integrated boundary is reported by name.
[TestClass]
public sealed class HostPilotTakeoverTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);

    private sealed record Rig(
        HostPilotTakeoverCoordinator Takeover,
        HostVoiceRadarGuidanceCoordinator Voice,
        HostAutopilotLinkageCoordinator Linkage,
        HostApproachSequenceCoordinator Sequencing,
        GlobalAudioManager Audio);

    private static Rig Setup(bool wireSequencing = true)
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1",
            AircraftKey = "sim:user",
            SessionId = "session-1",
            Callsign = "国航1234",
            Phase = FlightPhase.Approach,
            Station = AtcStation.Approach,
            AirportRecordId = "CN-APT-0001",
            UpdatedAt = Now
        });
        var audio = new GlobalAudioManager();
        var voice = new HostVoiceRadarGuidanceCoordinator(workspace, audio, clock: () => Now);
        var linkage = new HostAutopilotLinkageCoordinator(workspace, clock: () => Now);
        var sequencing = new HostApproachSequenceCoordinator(workspace, clock: () => Now);
        var takeover = new HostPilotTakeoverCoordinator(
            workspace,
            voiceGuidance: voice,
            linkage: linkage,
            sequencing: wireSequencing ? sequencing : null,
            clock: () => Now);
        return new Rig(takeover, voice, linkage, sequencing, audio);
    }

    private static HostVoiceRadarGuidanceUpdate VoiceUpdate(string requestId) => new()
    {
        RequestId = requestId,
        ObservedAtUtc = Now.AddSeconds(-5),
        Vector = new RadarVectorRequest
        {
            Callsign = "国航1234",
            CurrentHeadingDegrees = 90,
            CurrentAltitudeMeters = 3000,
            Components =
            [
                new RadarVectorComponent
                {
                    Kind = RadarVectorComponentKind.TurnRightToHeading, Value = 180
                }
            ]
        }
    };

    private static HostApproachSequenceUpdate SequenceUpdate() => new()
    {
        AirportRecordId = "CN-APT-0001",
        RunwayDesignator = "18L",
        Approaches =
        [
            new RunwayApproachTrafficRecord
            {
                AircraftId = "sim:user",
                AirportRecordId = "CN-APT-0001",
                RunwayDesignator = "18L",
                EstimatedSecondsToTouchdown = 300,
                Source = RunwayEvidenceSources.TrustedSimulator,
                ObservedAtUtc = Now.AddSeconds(-5)
            }
        ],
        ApproachSetComplete = true
    };

    [TestMethod]
    public void EngageStopsVoiceLinkageAndSequencingManualRetained()
    {
        var rig = Setup();
        rig.Linkage.EnableLinkage("sim:user");
        Assert.IsTrue(rig.Voice.ObserveVoiceGuidance(
            "sim:user", VoiceUpdate("voice-t1")).IsQueued);
        Assert.AreEqual(1, rig.Audio.PendingCount);

        var engaged = rig.Takeover.EngageTakeover("sim:user", "手动飞行");
        Assert.AreEqual(HostPilotTakeoverStatus.TakeoverEngaged, engaged.Status);
        Assert.IsTrue(engaged.IsTakeoverActive);
        Assert.AreEqual(0, rig.Audio.PendingCount);
        Assert.AreEqual(AutopilotLinkageState.DisengagedByPilot,
            rig.Linkage.GetLinkageState("sim:user"));
        Assert.AreEqual(HostVoiceGuidanceOutcome.Rejected,
            rig.Voice.ObserveVoiceGuidance("sim:user", VoiceUpdate("voice-t2")).Outcome);
        Assert.AreEqual(HostApproachSequenceStatus.Rejected,
            rig.Sequencing.ObserveApproachSequence("sim:user", SequenceUpdate()).Status);
        // Manual functions remain through their own coordinators.
        Assert.AreEqual(HostVoiceGuidanceOutcome.ManualQueuedNotPlayed,
            rig.Voice.RequestManualVoiceGuidance("sim:user", VoiceUpdate("voice-t3")).Outcome);
        Assert.AreEqual(HostApproachSequenceStatus.ManualSequenced,
            rig.Sequencing.RequestManualApproachSequence("sim:user", SequenceUpdate()).Status);
        // Unwired coordinators are named, not implied switched.
        Assert.IsTrue(engaged.NotIntegratedCoordinators.Any(
            name => name.Contains("R04.06")));
        Assert.IsTrue(engaged.NotIntegratedCoordinators.Any(
            name => name.Contains("R04.07")));
        Assert.AreEqual(3, engaged.IntegratedCoordinators.Count);
    }

    [TestMethod]
    public void ReleaseNeedsExplicitConfirmationAndNeverReenablesLinkage()
    {
        var rig = Setup();
        rig.Linkage.EnableLinkage("sim:user");
        rig.Takeover.EngageTakeover("sim:user");

        var refused = rig.Takeover.ReleaseTakeover("sim:user", explicitPilotConfirmation: false);
        Assert.AreEqual(HostPilotTakeoverStatus.Rejected, refused.Status);
        Assert.IsTrue(rig.Takeover.IsTakeoverActive("sim:user"));
        Assert.IsTrue(rig.Voice.IsPilotTakeoverActive("sim:user"));

        var released = rig.Takeover.ReleaseTakeover("sim:user", explicitPilotConfirmation: true);
        Assert.AreEqual(HostPilotTakeoverStatus.TakeoverReleased, released.Status);
        Assert.IsFalse(rig.Takeover.IsTakeoverActive("sim:user"));
        Assert.IsFalse(rig.Sequencing.IsPilotTakeoverActive("sim:user"));
        // Linkage stays off until explicitly enabled again.
        Assert.AreNotEqual(AutopilotLinkageState.Enabled,
            rig.Linkage.GetLinkageState("sim:user"));
        Assert.IsTrue(rig.Voice.ObserveVoiceGuidance(
            "sim:user", VoiceUpdate("voice-t4")).IsQueued);
    }

    [TestMethod]
    public void DirectCoordinatorTakeoverHonouredAndClearedByUnifiedRelease()
    {
        var rig = Setup(wireSequencing: false);
        rig.Sequencing.SetPilotTakeover("sim:user", true);
        // Sequencing is not wired here, so unified state does not claim it.
        Assert.IsFalse(rig.Takeover.IsTakeoverActive("sim:user"));
        Assert.IsTrue(rig.Takeover.NotIntegratedCoordinators.Any(
            name => name.Contains("V06")));

        rig.Voice.SetPilotTakeover("sim:user", true);
        Assert.IsTrue(rig.Takeover.IsTakeoverActive("sim:user"));
        var released = rig.Takeover.ReleaseTakeover("sim:user", explicitPilotConfirmation: true);
        Assert.AreEqual(HostPilotTakeoverStatus.AlreadyReleased, released.Status);
        Assert.IsFalse(rig.Voice.IsPilotTakeoverActive("sim:user"));
        Assert.IsFalse(rig.Takeover.IsTakeoverActive("sim:user"));
        // The unwired sequencing coordinator was not switched.
        Assert.IsTrue(rig.Sequencing.IsPilotTakeoverActive("sim:user"));
    }

    [TestMethod]
    public void EngageWithoutSessionBlocksReleaseWithoutSessionRefused()
    {
        var rig = Setup();
        var engaged = rig.Takeover.EngageTakeover("sim:ghost");
        Assert.AreEqual(HostPilotTakeoverStatus.TakeoverEngaged, engaged.Status);
        Assert.IsTrue(rig.Takeover.IsTakeoverActive("sim:ghost"));
        var refused = rig.Takeover.ReleaseTakeover("sim:ghost", explicitPilotConfirmation: true);
        Assert.AreEqual(HostPilotTakeoverStatus.Rejected, refused.Status);
        Assert.IsTrue(rig.Takeover.IsTakeoverActive("sim:ghost"));
        Assert.AreEqual(HostPilotTakeoverStatus.Rejected,
            rig.Takeover.EngageTakeover(null).Status);
        Assert.IsTrue(rig.Takeover.IsTakeoverActive(null));
    }
}
