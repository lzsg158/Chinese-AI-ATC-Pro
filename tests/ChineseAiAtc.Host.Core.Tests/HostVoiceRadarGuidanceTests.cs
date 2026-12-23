using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// MOD-07 / R04.08 entry-level integration: sessions through the real
// HostSessionWorkspace entry, guidance through
// HostVoiceRadarGuidanceCoordinator into the shared GlobalAudioManager;
// Core service never newed here.
[TestClass]
public sealed class HostVoiceRadarGuidanceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);

    private static (HostVoiceRadarGuidanceCoordinator Coordinator, GlobalAudioManager Audio) Setup()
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
        return (new HostVoiceRadarGuidanceCoordinator(workspace, audio, clock: () => Now), audio);
    }

    private static HostVoiceRadarGuidanceUpdate Update(
        string callsign = "国航1234", DateTimeOffset? observed = null,
        string? requestId = "voice-host-1") => new()
        {
            RequestId = requestId,
            ObservedAtUtc = observed ?? Now.AddSeconds(-5),
            Vector = new RadarVectorRequest
            {
                Callsign = callsign,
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

    [TestMethod]
    public void AutomaticGuidanceThroughHostEntryQueuesNotPlayed()
    {
        var (coordinator, audio) = Setup();
        var result = coordinator.ObserveVoiceGuidance("sim:user", Update());
        Assert.AreEqual(HostVoiceGuidanceOutcome.QueuedNotPlayed, result.Outcome);
        Assert.IsTrue(result.IsQueued);
        Assert.IsFalse(result.ActuallyPlayed);
        Assert.AreEqual(1, audio.PendingCount);
        StringAssert.Contains(result.CoreResult!.AudioRequest!.Text, "右转航向180");
        Assert.IsTrue(coordinator.AuditEvents.Any(e => e.Kind == "VoiceGuidanceQueued"));
    }

    [TestMethod]
    public void TakeoverDropsPendingStopsAutomaticManualStillWorks()
    {
        var (coordinator, audio) = Setup();
        Assert.IsTrue(coordinator.ObserveVoiceGuidance("sim:user", Update()).IsQueued);
        coordinator.SetPilotTakeover("sim:user", true);
        Assert.AreEqual(0, audio.PendingCount);
        var automatic = coordinator.ObserveVoiceGuidance(
            "sim:user", Update(requestId: "voice-host-2"));
        Assert.AreEqual(HostVoiceGuidanceOutcome.Rejected, automatic.Outcome);
        Assert.AreEqual(0, audio.PendingCount);
        var manual = coordinator.RequestManualVoiceGuidance(
            "sim:user", Update(requestId: "voice-host-3"));
        Assert.AreEqual(HostVoiceGuidanceOutcome.ManualQueuedNotPlayed, manual.Outcome);
        Assert.AreEqual(1, audio.PendingCount);
        // Releasing takeover never re-queues the dropped guidance.
        coordinator.SetPilotTakeover("sim:user", false);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void UntrustedWrongCallsignStaleAndMissingSessionRejected()
    {
        var (coordinator, audio) = Setup();
        Assert.AreEqual(HostVoiceGuidanceOutcome.Rejected, coordinator.ObserveVoiceGuidance(
            "sim:user", Update(), AircraftObservationTrust.Untrusted).Outcome);
        Assert.AreEqual(HostVoiceGuidanceOutcome.Rejected, coordinator.ObserveVoiceGuidance(
            "sim:user", Update(callsign: "东航9999")).Outcome);
        Assert.AreEqual(HostVoiceGuidanceOutcome.Rejected, coordinator.ObserveVoiceGuidance(
            "sim:user", Update(observed: Now.AddSeconds(-60))).Outcome);
        Assert.AreEqual(HostVoiceGuidanceOutcome.Rejected, coordinator.ObserveVoiceGuidance(
            "sim:nobody", Update()).Outcome);
        Assert.AreEqual(HostVoiceGuidanceOutcome.Rejected, coordinator.ObserveVoiceGuidance(
            null, Update()).Outcome);
        Assert.AreEqual(0, audio.PendingCount);
    }
}
