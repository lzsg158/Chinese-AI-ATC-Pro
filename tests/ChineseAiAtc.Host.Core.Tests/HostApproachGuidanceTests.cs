using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// MOD-06 / R04.06 entry-level integration: sessions are built through the
// real HostSessionWorkspace entry and updates go through
// HostApproachGuidanceCoordinator; the Core evaluator is never newed here.
[TestClass]
public sealed class HostApproachGuidanceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 4, 0, 0, TimeSpan.Zero);

    private static (HostSessionWorkspace Workspace, HostApproachGuidanceCoordinator Coordinator)
        Setup(FlightPhase phase = FlightPhase.Approach)
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1",
            AircraftKey = "sim:user",
            SessionId = "session-1",
            Callsign = "国航1234",
            Phase = phase,
            Station = AtcStation.Approach,
            AirportRecordId = "CN-APT-0001",
            UpdatedAt = Now
        });
        return (workspace, new HostApproachGuidanceCoordinator(workspace, clock: () => Now));
    }

    private static HostApproachUpdate StableUpdate(double altitudeFeet = 800) => new()
    {
        AirportRecordId = "CN-APT-0001",
        RunwayDesignator = "18L",
        LocalizerState = ApproachCaptureState.Captured,
        GlideslopeState = ApproachCaptureState.Captured,
        GearState = ApproachGearState.Down,
        RadioAltitudeFeet = altitudeFeet,
        AirspeedKnots = 140,
        TargetSpeedKnots = 140,
        VerticalSpeedFpm = -700,
        RunwayObservation = new RunwayOccupancyObservation
        {
            State = RunwayOccupancyState.Clear,
            Source = RunwayEvidenceSources.TrustedSimulator,
            ObservedAtUtc = Now.AddSeconds(-5),
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            CoversFullRunway = true
        },
        LandingClearance = new LandingClearanceEvidence
        {
            ClearanceId = "CLR-1",
            Source = RunwayEvidenceSources.TrustedSimulator,
            Callsign = "国航1234",
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            IssuedAtUtc = Now.AddMinutes(-1),
            IssuedByStation = AtcStation.Tower,
            IsRevoked = false
        }
    };

    [TestMethod]
    public void StableApproach_SuggestsHandoffWithoutStationChange()
    {
        var (workspace, coordinator) = Setup();
        var result = coordinator.ApplyApproachUpdate("sim:user", StableUpdate());
        Assert.AreEqual(HostApproachApplicationStatus.HandoffSuggested, result.Status);
        Assert.AreEqual(FlightPhase.Approach, workspace.GetSummary("sim:user")!.CurrentFlightPhase);
        Assert.AreEqual(AtcStation.Approach, workspace.GetSummary("sim:user")!.ActiveStation);
    }

    [TestMethod]
    public void UnstableApproach_GoAroundLandsOnSession()
    {
        var (workspace, coordinator) = Setup();
        var result = coordinator.ApplyApproachUpdate("sim:user",
            StableUpdate() with { GearState = ApproachGearState.Up });
        Assert.AreEqual(HostApproachApplicationStatus.GoAroundApplied, result.Status);
        Assert.AreEqual(FlightPhase.GoAround, workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void MissingData_FailsClosedToGoAround()
    {
        var (workspace, coordinator) = Setup();
        var result = coordinator.ApplyApproachUpdate("sim:user", new HostApproachUpdate
        {
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            RadioAltitudeFeet = 400
        });
        Assert.AreEqual(HostApproachApplicationStatus.GoAroundApplied, result.Status);
        Assert.AreEqual(FlightPhase.GoAround, workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void PilotTakeover_BlocksAutomaticButManualGoAroundWorks()
    {
        var (workspace, coordinator) = Setup();
        coordinator.SetPilotTakeover("sim:user", true);
        var automatic = coordinator.ApplyApproachUpdate("sim:user",
            StableUpdate() with { GearState = ApproachGearState.Up });
        Assert.AreEqual(HostApproachApplicationStatus.Rejected, automatic.Status);
        Assert.AreEqual(FlightPhase.Approach, workspace.GetSummary("sim:user")!.CurrentFlightPhase);

        var manual = coordinator.RequestManualGoAround("sim:user");
        Assert.AreEqual(HostApproachApplicationStatus.ManualGoAroundApplied, manual.Status);
        Assert.AreEqual(FlightPhase.GoAround, workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void UntrustedWrongPhaseAndMissingSession_ChangeNothing()
    {
        var (workspace, coordinator) = Setup();
        var untrusted = coordinator.ApplyApproachUpdate("sim:user",
            StableUpdate() with { GearState = ApproachGearState.Up },
            AircraftObservationTrust.Untrusted);
        Assert.AreEqual(HostApproachApplicationStatus.Rejected, untrusted.Status);
        Assert.AreEqual(FlightPhase.Approach, workspace.GetSummary("sim:user")!.CurrentFlightPhase);

        var missing = coordinator.ApplyApproachUpdate("sim:missing", StableUpdate());
        Assert.AreEqual(HostApproachApplicationStatus.Rejected, missing.Status);

        var (cruiseWorkspace, cruiseCoordinator) = Setup(FlightPhase.Cruise);
        var wrongPhase = cruiseCoordinator.ApplyApproachUpdate("sim:user", StableUpdate());
        Assert.AreEqual(HostApproachApplicationStatus.Rejected, wrongPhase.Status);
        Assert.AreEqual(FlightPhase.Cruise, cruiseWorkspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void NullOrEmptyAircraftKey_IsRejectedNotCrash()
    {
        var (workspace, coordinator) = Setup();
        foreach (var key in new string?[] { null, "", "   " })
        {
            var applied = coordinator.ApplyApproachUpdate(key, StableUpdate());
            Assert.AreEqual(HostApproachApplicationStatus.Rejected, applied.Status);
            var manual = coordinator.RequestManualGoAround(key);
            Assert.AreEqual(HostApproachApplicationStatus.Rejected, manual.Status);
            Assert.ThrowsException<ArgumentException>(() =>
                coordinator.SetPilotTakeover(key, true));
            Assert.ThrowsException<ArgumentException>(() =>
                coordinator.IsPilotTakeoverActive(key));
        }
        Assert.AreEqual(FlightPhase.Approach,
            workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void DefaultResult_IsRejectedWithNoAction()
    {
        var result = new HostApproachApplicationResult();
        Assert.AreEqual(HostApproachApplicationStatus.Rejected, result.Status);
        Assert.IsFalse(result.IsApplied);
    }
}
