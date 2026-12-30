using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// PC-09 entry-level integration: classification/separation and runway
// conflict auto-linkage exercised only through production host entries
// (traffic display, external lane workspace, flight automation traffic
// observation), never by newing Core evaluators directly.
[TestClass]
public sealed class HostTrafficSeparationEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 6, 0, 0, TimeSpan.Zero);
    private static readonly Guid Process = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static BridgeTrafficTarget Target(ulong token, string callsign) => new(
        (uint)token, token, (uint)token, callsign, null, null, "A320",
        30, 120, 3000, 250, 0, false, 90, 90, 1000, 1.0, 0.1);

    private static BridgeTrafficObservation Snapshot(
        bool complete, params BridgeTrafficTarget[] targets) => new(
        Process, 1, 7, 10, 100000, 1.0, 2.0, targets.Length, targets.Length,
        targets.Length, 0, 0, 0, complete, complete, !complete, false,
        complete ? "all_targets_received" : "enumeration_incomplete", targets, 0);

    [TestMethod]
    public void Display_ClassifiesUnknownKind_DuplicateTokenLosesSessionEligibility()
    {
        var view = HostTrafficDisplay.From(Snapshot(true,
            Target(7, "CCA1234"), Target(7, "CCA1234"), Target(8, "CES5678")));
        Assert.AreEqual(3, view.Rows.Count);
        Assert.IsTrue(view.Rows.All(row => row.Kind == TrafficObjectKind.Unknown));
        Assert.IsTrue(view.Rows.All(row => !row.IsKindConfirmed));
        Assert.IsTrue(view.Rows.All(row =>
            row.Lane == TrafficSourceLane.SimulatorTraffic));
        StringAssert.Contains(view.Rows[0].Classification, "交通类型未知");
        Assert.IsFalse(view.Rows[0].CanEstablishSession);
        Assert.IsFalse(view.Rows[1].CanEstablishSession);
        Assert.IsTrue(view.Rows[2].CanEstablishSession);
    }

    [TestMethod]
    public void ExternalLane_RefusesSimulatorSourceConfusion()
    {
        var workspace = new HostExternalFlightWorkspace();
        workspace.Apply(new ExternalFlightTrafficSnapshot
        {
            SourceId = TrafficClassificationSources.SimulatorBridge,
            SourceLabel = "冒充外部来源",
            ObservedAtUtc = Now,
            IsComplete = true,
            Targets =
            [
                new ExternalFlightTarget
                {
                    SourceId = TrafficClassificationSources.SimulatorBridge,
                    TargetKey = "X1",
                    ObservedAtUtc = Now,
                    Callsign = "CCA1234",
                    LatitudeDegrees = 30,
                    LongitudeDegrees = 120
                }
            ]
        }, Now);
        Assert.AreEqual(HostExternalFlightWorkspace.SourceConfusionStatus,
            workspace.View.StatusText);
        Assert.AreEqual(0, workspace.View.Targets.Count);
        Assert.IsFalse(workspace.View.IsConnected);
    }

    [TestMethod]
    public void ObserveTraffic_DuplicateTokenRejectedNotMerged()
    {
        var workspace = new HostSessionWorkspace();
        var automation = new HostFlightAutomationCoordinator(
            workspace, clock: () => Now);
        var result = automation.ObserveTraffic(Snapshot(true,
            Target(7, "CCA1234"), Target(7, "CCA1234"), Target(8, "CES5678")));
        Assert.AreEqual(1, result.AdmittedCount);
        Assert.AreEqual(2, result.RejectedCount);
        Assert.IsTrue(result.SeparationIssueCount > 0);
        Assert.AreEqual(1, workspace.Sessions.Count);
        Assert.IsNotNull(workspace.GetSummary(
            BridgeTrafficSessionTracker.CreateSessionKey(Process, 8)));
    }

    private static HostRunwayConflictUpdate LandingContext(
        IReadOnlyList<RunwayOccupantRecord?>? occupants = null) => new()
        {
            Operation = RunwayOperation.Landing,
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            SubjectEstimatedSecondsToTouchdown = 300,
            RunwayObservation = new RunwayOccupancyObservation
            {
                State = occupants is { Count: > 0 }
                    ? RunwayOccupancyState.Occupied
                    : RunwayOccupancyState.Clear,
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

    private static (HostSessionWorkspace Workspace,
        HostFlightAutomationCoordinator Automation,
        HostRunwayConflictCoordinator Conflict) SetupWithOwnship()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1",
            AircraftKey = TrafficClassificationSources.OwnshipStableKey,
            SessionId = "session-1",
            Callsign = "国航1234",
            Phase = FlightPhase.Approach,
            Station = AtcStation.Approach,
            AirportRecordId = "CN-APT-0001",
            UpdatedAt = Now
        });
        var conflict = new HostRunwayConflictCoordinator(workspace, clock: () => Now);
        var automation = new HostFlightAutomationCoordinator(
            workspace, clock: () => Now, runwayConflict: conflict);
        return (workspace, automation, conflict);
    }

    [TestMethod]
    public void CompleteTrafficSnapshot_AutoRunsRegisteredRunwayConflictCheck()
    {
        var (_, automation, _) = SetupWithOwnship();
        Assert.IsTrue(automation.RegisterRunwayConflictContext(
            TrafficClassificationSources.OwnshipStableKey, LandingContext()));
        Assert.IsNull(automation.LastRunwayConflictResult(
            TrafficClassificationSources.OwnshipStableKey));

        // Incomplete snapshots never trigger the automatic check.
        var incomplete = automation.ObserveTraffic(
            Snapshot(false, Target(8, "CES5678")));
        Assert.AreEqual(0, incomplete.RunwayConflictCheckCount);
        Assert.IsNull(automation.LastRunwayConflictResult(
            TrafficClassificationSources.OwnshipStableKey));

        var complete = automation.ObserveTraffic(
            Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(1, complete.RunwayConflictCheckCount);
        var result = automation.LastRunwayConflictResult(
            TrafficClassificationSources.OwnshipStableKey);
        Assert.IsNotNull(result);
        Assert.AreEqual(HostRunwayConflictStatus.NoConflictFound, result!.Status);
        StringAssert.Contains(result.Message, "不是起飞或着陆许可");
    }

    [TestMethod]
    public void AutoConflict_ExternalOccupantRejected_PilotTakeoverStopsAuto()
    {
        var (_, automation, conflict) = SetupWithOwnship();
        var externalOccupant = new RunwayOccupantRecord
        {
            AircraftId = "external:adsb-feed:CCA9999",
            Kind = RunwayOccupancyKind.Crossing,
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            Source = RunwayEvidenceSources.TrustedSimulator,
            ObservedAtUtc = Now.AddSeconds(-5),
            CoversFullRunway = true
        };
        Assert.IsTrue(automation.RegisterRunwayConflictContext(
            TrafficClassificationSources.OwnshipStableKey,
            LandingContext([externalOccupant])));
        var observed = automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(1, observed.RunwayConflictCheckCount);
        var rejected = automation.LastRunwayConflictResult(
            TrafficClassificationSources.OwnshipStableKey)!;
        Assert.AreEqual(HostRunwayConflictStatus.Rejected, rejected.Status);
        Assert.IsTrue(rejected.Evaluation!.Issues.Any(issue =>
            issue.Code == "EXTERNAL_FLIGHT_IN_SIMULATOR_CONFLICT"));

        // Pilot takeover stops the automatic check through the same entry.
        Assert.IsTrue(automation.RegisterRunwayConflictContext(
            TrafficClassificationSources.OwnshipStableKey, LandingContext()));
        conflict.SetPilotTakeover(
            TrafficClassificationSources.OwnshipStableKey, true);
        automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        var stopped = automation.LastRunwayConflictResult(
            TrafficClassificationSources.OwnshipStableKey)!;
        Assert.AreEqual(HostRunwayConflictStatus.Rejected, stopped.Status);
        StringAssert.Contains(stopped.Message, "飞行员接管中");
    }

    [TestMethod]
    public void RegisterContext_WithoutCoordinatorOrSessionFailsClosed()
    {
        var workspace = new HostSessionWorkspace();
        var unwired = new HostFlightAutomationCoordinator(workspace, clock: () => Now);
        Assert.IsFalse(unwired.RegisterRunwayConflictContext(
            TrafficClassificationSources.OwnshipStableKey, LandingContext()));

        var (_, automation, _) = SetupWithOwnship();
        Assert.IsFalse(automation.RegisterRunwayConflictContext(
            "sim:traffic:missing:1", LandingContext()));
    }
}
