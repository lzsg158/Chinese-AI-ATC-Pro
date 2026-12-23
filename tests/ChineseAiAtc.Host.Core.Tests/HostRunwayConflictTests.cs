using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// MOD-06 / R04.07 entry-level integration: sessions are built through
// the real HostSessionWorkspace entry and checks go through
// HostRunwayConflictCoordinator; the Core evaluator is never newed here.
[TestClass]
public sealed class HostRunwayConflictTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 5, 0, 0, TimeSpan.Zero);

    private static (HostSessionWorkspace Workspace, HostRunwayConflictCoordinator Coordinator)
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
        return (workspace, new HostRunwayConflictCoordinator(workspace, clock: () => Now));
    }

    private static HostRunwayConflictUpdate LandingUpdate(
        RunwayOccupancyState state = RunwayOccupancyState.Clear,
        IReadOnlyList<RunwayOccupantRecord?>? occupants = null) => new()
        {
            Operation = RunwayOperation.Landing,
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            SubjectEstimatedSecondsToTouchdown = 300,
            RunwayObservation = new RunwayOccupancyObservation
            {
                State = state,
                Source = RunwayEvidenceSources.TrustedSimulator,
                ObservedAtUtc = Now.AddSeconds(-5),
                AirportRecordId = "CN-APT-0001",
                RunwayDesignator = "18L",
                CoversFullRunway = true
            },
            Occupants = occupants ?? [],
            OccupantSetComplete = true,
            Approaches = [],
            ApproachSetComplete = true
        };

    private static RunwayOccupantRecord OtherOccupant() => new()
    {
        AircraftId = "sim:other",
        Kind = RunwayOccupancyKind.Crossing,
        AirportRecordId = "CN-APT-0001",
        RunwayDesignator = "18L",
        Source = RunwayEvidenceSources.TrustedSimulator,
        ObservedAtUtc = Now.AddSeconds(-5),
        CoversFullRunway = true
    };

    [TestMethod]
    public void ClearRunway_LandingCheckAcceptedThroughEntry()
    {
        var (workspace, coordinator) = Setup();
        var result = coordinator.ObserveRunwayConflict("sim:user", LandingUpdate());
        Assert.AreEqual(HostRunwayConflictStatus.NoConflictFound, result.Status);
        Assert.IsTrue(result.Evaluation!.IsAccepted);
        StringAssert.Contains(result.Message, "不是起飞或着陆许可");
        // A check changes no session state.
        Assert.AreEqual(FlightPhase.Approach,
            workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void OccupiedRunway_RejectedAndFeedsApproachGoAround()
    {
        var (workspace, coordinator) = Setup();
        var update = LandingUpdate(RunwayOccupancyState.Occupied, [OtherOccupant()]);

        var result = coordinator.ObserveRunwayConflict("sim:user", update);
        Assert.AreEqual(HostRunwayConflictStatus.Rejected, result.Status);
        CollectionAssert.Contains(
            result.Evaluation!.ConflictingAircraftIds.ToArray(), "sim:other");

        // R04.06 consumes the trusted conclusion as its runway evidence.
        var observation = coordinator.BuildApproachRunwayObservation("sim:user", update);
        Assert.AreEqual(RunwayOccupancyState.Occupied, observation.State);

        var approach = new HostApproachGuidanceCoordinator(workspace, clock: () => Now);
        var applied = approach.ApplyApproachUpdate("sim:user", new HostApproachUpdate
        {
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            LocalizerState = ApproachCaptureState.Captured,
            GlideslopeState = ApproachCaptureState.Captured,
            GearState = ApproachGearState.Down,
            RadioAltitudeFeet = 800,
            AirspeedKnots = 140,
            TargetSpeedKnots = 140,
            VerticalSpeedFpm = -700,
            RunwayObservation = observation
        });
        Assert.AreEqual(HostApproachApplicationStatus.GoAroundApplied, applied.Status);
        Assert.AreEqual(FlightPhase.GoAround,
            workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public void PilotTakeover_StopsAutomatic_ManualCheckStillWorks()
    {
        var (_, coordinator) = Setup();
        coordinator.SetPilotTakeover("sim:user", true);

        var automatic = coordinator.ObserveRunwayConflict("sim:user", LandingUpdate());
        Assert.AreEqual(HostRunwayConflictStatus.Rejected, automatic.Status);
        StringAssert.Contains(automatic.Message, "飞行员接管中");

        var manual = coordinator.RequestManualRunwayConflictCheck("sim:user", LandingUpdate());
        Assert.AreEqual(HostRunwayConflictStatus.ManualNoConflictFound, manual.Status);
    }

    [TestMethod]
    public void UntrustedSourceOrMissingSession_Rejected()
    {
        var (_, coordinator) = Setup();
        var untrusted = coordinator.ObserveRunwayConflict(
            "sim:user", LandingUpdate(), AircraftObservationTrust.Untrusted);
        Assert.AreEqual(HostRunwayConflictStatus.Rejected, untrusted.Status);

        var missing = coordinator.ObserveRunwayConflict("sim:nobody", LandingUpdate());
        Assert.AreEqual(HostRunwayConflictStatus.Rejected, missing.Status);
        Assert.IsNull(missing.Evaluation);
    }

    [TestMethod]
    public void IncompleteDataThroughEntry_RejectedNoReleaseText()
    {
        var (_, coordinator) = Setup();
        var result = coordinator.ObserveRunwayConflict("sim:user",
            LandingUpdate() with { OccupantSetComplete = null });
        Assert.AreEqual(HostRunwayConflictStatus.Rejected, result.Status);
        Assert.AreEqual(string.Empty, result.Evaluation!.ChineseText);
        Assert.IsTrue(result.Evaluation.Issues.Any(
            issue => issue.Code == "OCCUPANT_SET_INCOMPLETE"));
    }
}
