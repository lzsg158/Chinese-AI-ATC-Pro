using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

/// <summary>PC-13 entry integration: Bridge telemetry -> phase linkage.</summary>
[TestClass]
public sealed class HostFlightPhaseAnnouncementLinkageTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    private const string Key = "aircraft-a";

    private sealed class Rig : IDisposable
    {
        public HostSessionWorkspace Sessions { get; } = new();
        public GlobalAudioManager Audio { get; } = new();
        public HostCaptainAnnouncementWorkspace Captain { get; }
        public HostCabinAnnouncementWorkspace Cabin { get; }
        public HostCopilotChecklistWorkspace Checklist { get; }
        public HostDestinationIntroductionWorkspace Destination { get; }
        public HostFlightPhaseAnnouncementLinkage Linkage { get; }
        private int _tick;

        public Rig(FlightPhase initial = FlightPhase.Parked)
        {
            Captain = new HostCaptainAnnouncementWorkspace(Sessions, Audio);
            Cabin = new HostCabinAnnouncementWorkspace(Sessions, Audio);
            Checklist = new HostCopilotChecklistWorkspace(audio: Audio) { AutoReadEnabled = false };
            Destination = new HostDestinationIntroductionWorkspace(Sessions, Audio, clock: () => Start);
            Linkage = new HostFlightPhaseAnnouncementLinkage(Captain, Cabin, Checklist, Destination,
                sessionPhase: key => Sessions.GetSummary(key)?.CurrentFlightPhase);
            Sessions.AddAircraftWithInitialState(Key, "CCA1234", initial, AtcStation.Ground);
        }

        public HostFlightPhaseLinkageResult Feed(string json, int samples = 3,
            bool auto = true, bool takeover = false, double ageSeconds = 0)
        {
            HostFlightPhaseLinkageResult result = null!;
            for (var i = 0; i < samples; i++)
                result = Linkage.Observe(Key, json, "CCA1234",
                    Start.AddSeconds(_tick++), TimeSpan.FromSeconds(ageSeconds), auto, takeover);
            return result;
        }

        public void Dispose()
        {
            Captain.Dispose(); Cabin.Dispose(); Destination.Dispose();
        }
    }

    private static string Telemetry(bool onGround, double groundSpeed, double verticalFpm,
        double altitude = 100, double agl = 0, bool paused = false) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{{\"lat\":30,\"lon\":120,\"altitudeFt\":{altitude},\"groundSpeedKt\":{groundSpeed},\"verticalFpm\":{verticalFpm},\"headingDeg\":90,\"aglFt\":{agl},\"onGround\":{(onGround ? "true" : "false")},\"paused\":{(paused ? "true" : "false")}}}");

    [TestMethod]
    public void GroundProgression_TriggersAnnouncementsAndChecklist_ThenDeduplicates()
    {
        using var rig = new Rig();
        // Session baseline (Parked) is adopted without re-announcing it.
        var parked = rig.Feed(Telemetry(true, 0, 0));
        Assert.AreEqual(HostFlightPhaseLinkageStatus.NoChange, parked.Status);
        Assert.AreEqual(FlightPhase.Parked, parked.Phase);
        Assert.AreEqual(CopilotChecklistPhase.Preflight, rig.Checklist.Snapshot().Phase);

        var taxi = rig.Feed(Telemetry(true, 15, 0));
        // Parked -> Taxi may pass through Pushback inference; feed until Taxi confirms.
        if (taxi.Phase != FlightPhase.Taxi)
            taxi = rig.Feed(Telemetry(true, 15, 0));
        Assert.AreEqual(FlightPhase.Taxi, taxi.Phase);
        Assert.AreEqual(CopilotChecklistPhase.Taxi, rig.Checklist.Snapshot().Phase);
        Assert.AreEqual(FlightPhase.Taxi, rig.Captain.GetSnapshot(Key).CurrentPhase);
        Assert.AreEqual(FlightPhase.Taxi, rig.Cabin.GetSnapshot(Key).CurrentPhase);

        var pending = rig.Audio.PendingCount;
        var repeat = rig.Feed(Telemetry(true, 15, 0), samples: 1);
        Assert.AreEqual(HostFlightPhaseLinkageStatus.NoChange, repeat.Status);
        Assert.AreEqual(pending, rig.Audio.PendingCount, "same phase must not re-announce");
    }

    [TestMethod]
    public void PausedMissingAndStaleTelemetry_FailClosed()
    {
        using var rig = new Rig();
        var pending = rig.Audio.PendingCount;
        Assert.AreEqual(HostFlightPhaseLinkageStatus.RejectedTelemetry,
            rig.Feed(Telemetry(true, 0, 0, paused: true), samples: 1).Status);
        Assert.AreEqual(HostFlightPhaseLinkageStatus.RejectedTelemetry,
            rig.Feed("{\"lat\":30}", samples: 1).Status);
        Assert.AreEqual(HostFlightPhaseLinkageStatus.RejectedTelemetry,
            rig.Feed(null!, samples: 1).Status);
        Assert.AreEqual(HostFlightPhaseLinkageStatus.RejectedTelemetry,
            rig.Feed(Telemetry(true, 0, 0), samples: 1, ageSeconds: 60).Status);
        Assert.AreEqual(FlightPhase.Unknown, rig.Linkage.CurrentPhase);
        Assert.AreEqual(pending, rig.Audio.PendingCount);
    }

    [TestMethod]
    public void DisabledAndTakeover_HoldTrigger_UntilReleased()
    {
        using var rig = new Rig();
        Assert.AreEqual(HostFlightPhaseLinkageStatus.Disabled,
            rig.Feed(Telemetry(true, 0, 0), auto: false).Status);
        Assert.AreEqual(HostFlightPhaseLinkageStatus.TakeoverActive,
            rig.Feed(Telemetry(true, 0, 0), takeover: true).Status);
        Assert.AreEqual(FlightPhase.Unknown, rig.Linkage.CurrentPhase);
        var released = rig.Feed(Telemetry(true, 15, 0));
        if (released.Phase != FlightPhase.Taxi)
            released = rig.Feed(Telemetry(true, 15, 0));
        Assert.AreEqual(HostFlightPhaseLinkageStatus.Triggered, released.Status);
        Assert.AreEqual(FlightPhase.Taxi, released.Phase);
    }

    [TestMethod]
    public void Descent_TriggersDestinationSync_ApproachClosesWindow()
    {
        using var rig = new Rig(FlightPhase.Cruise);
        Assert.IsTrue(rig.Sessions.ActivateFlightPlan(Key, new FlightPlanActivationRequest
        {
            PreviewVersion = 1, PilotConfirmed = true, Callsign = "CCA1234",
            Plan = new SimBriefPlanResult
            {
                Status = SimBriefPlanStatus.Parsed, Callsign = "CCA1234",
                AircraftType = "B738", OriginIcao = "ZSSS",
                DestinationIcao = "ZBAA", RouteTokens = ["WXI"]
            }
        }).IsAccepted);

        // Mid-flight start: Cruise baseline adopted, not re-announced.
        var cruise = rig.Feed(Telemetry(false, 450, 0, altitude: 35000, agl: 34900));
        Assert.AreEqual(HostFlightPhaseLinkageStatus.NoChange, cruise.Status);
        Assert.AreEqual(FlightPhase.Cruise, cruise.Phase);
        Assert.AreEqual(CopilotChecklistPhase.Cruise, rig.Checklist.Snapshot().Phase);

        // Session phase path (automation coordinator) moves first, as in MainWindow.
        Assert.IsTrue(rig.Sessions.TransitionFlightPhase(
            Key, FlightPhase.Cruise, FlightPhase.Descent).IsAccepted);
        var descent = rig.Feed(Telemetry(false, 300, -1500, altitude: 20000, agl: 19900));
        Assert.AreEqual(HostFlightPhaseLinkageStatus.Triggered, descent.Status);
        Assert.AreEqual(FlightPhase.Descent, descent.Phase);
        Assert.AreEqual(CopilotChecklistPhase.Descent, rig.Checklist.Snapshot().Phase);
        Assert.IsNotNull(descent.Destination);
        Assert.IsTrue(descent.Destination!.Status is DestinationIntroductionStatus.Queued
            or DestinationIntroductionStatus.AlreadyQueued, descent.Destination.Message);

        Assert.IsTrue(rig.Sessions.TransitionFlightPhase(
            Key, FlightPhase.Descent, FlightPhase.Approach).IsAccepted);
        var approach = rig.Feed(Telemetry(false, 160, -800, altitude: 2500, agl: 2000));
        Assert.AreEqual(FlightPhase.Approach, approach.Phase);
        Assert.AreEqual(CopilotChecklistPhase.Approach, rig.Checklist.Snapshot().Phase);
        Assert.AreEqual(DestinationIntroductionStatus.WindowClosed, approach.Destination!.Status);
    }

    [TestMethod]
    public void Reset_RederivesPhaseForNextFlight()
    {
        using var rig = new Rig();
        Assert.AreEqual(FlightPhase.Parked, rig.Feed(Telemetry(true, 0, 0)).Phase);
        rig.Linkage.Reset();
        Assert.AreEqual(FlightPhase.Unknown, rig.Linkage.CurrentPhase);
        var again = rig.Feed(Telemetry(true, 15, 0));
        if (again.Phase != FlightPhase.Taxi)
            again = rig.Feed(Telemetry(true, 15, 0));
        Assert.AreEqual(HostFlightPhaseLinkageStatus.Triggered, again.Status);
        Assert.AreEqual(FlightPhase.Taxi, again.Phase);
        Assert.AreEqual(CopilotChecklistPhase.Taxi, rig.Checklist.Snapshot().Phase);
    }
}
