using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// MOD-09 entry-level integration through HostSessionWorkspace +
// HostAirportMapCoordinator; Core service never newed here.
[TestClass]
public sealed class HostAirportMapTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);

    private static HostAirportMapCoordinator Setup()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1", AircraftKey = "sim:user", SessionId = "session-1",
            Callsign = "国航1234", Phase = FlightPhase.Taxi, Station = AtcStation.Ground,
            AirportRecordId = "CN-APT-0001", UpdatedAt = Now
        });
        return new HostAirportMapCoordinator(workspace, clock: () => Now);
    }

    private static HostAirportMapUpdate MapUpdate() => new()
    {
        AirportRecordId = "CN-APT-0001", FeatureSetComplete = true, ZoomLevel = 12,
        Features =
        [
            new AirportMapFeatureRecord
            {
                FeatureId = "RWY18L", Layer = AirportMapLayerKind.Runways,
                AirportRecordId = "CN-APT-0001", EastMm = 0, NorthMm = 0,
                GeometryReliable = true, Source = RunwayEvidenceSources.TrustedSimulator,
                ObservedAtUtc = Now.AddSeconds(-5)
            }
        ]
    };

    [TestMethod]
    public void MapAndSceneryThroughHostEntry()
    {
        var coordinator = Setup();
        var map = coordinator.ObserveMap("sim:user", MapUpdate());
        Assert.AreEqual(HostAirportMapStatus.Accepted, map.Status);
        Assert.AreEqual(4, map.Map!.Layers.Count);
        var scenery = coordinator.ObserveScenery("sim:user", new HostSceneryUpdate
        {
            AirportRecordId = "CN-APT-0001", ObservationSetComplete = true,
            Observations =
            [
                new SceneryObservationRecord
                {
                    AirportRecordId = "CN-APT-0001", Origin = SceneryOrigin.Default,
                    Source = RunwayEvidenceSources.TrustedSimulator,
                    ObservedAtUtc = Now.AddSeconds(-5)
                }
            ]
        });
        Assert.AreEqual(SceneryOrigin.Default, scenery.Scenery!.Origin);
        Assert.IsTrue(coordinator.AuditEvents.Any(e => e.Kind == "AirportMap"));
    }

    [TestMethod]
    public void TakeoverStopsAutomaticManualStillWorksAndEmptyKeyRejected()
    {
        var coordinator = Setup();
        coordinator.SetPilotTakeover("sim:user", true);
        Assert.AreEqual(HostAirportMapStatus.Rejected,
            coordinator.ObserveMap("sim:user", MapUpdate()).Status);
        Assert.AreEqual(HostAirportMapStatus.ManualAccepted,
            coordinator.RequestManualMap("sim:user", MapUpdate()).Status);
        Assert.AreEqual(HostAirportMapStatus.Rejected,
            coordinator.ObserveMap(null, MapUpdate()).Status);
        Assert.AreEqual(HostAirportMapStatus.Rejected,
            coordinator.ObserveMap("sim:missing", MapUpdate()).Status);
    }

    [TestMethod]
    public void GeometryRecalculationThroughHostEntryKeepsStaleLabelled()
    {
        var coordinator = Setup();
        var stand = new TaxiNodeId(TaxiNodeKind.Stand, 0);
        var hold = new TaxiNodeId(TaxiNodeKind.Point, 0);
        TaxiReviewKey Key(Guid rev) => new(
            new LiveAirportEvidence(Guid.NewGuid(), "CN-APT-0001",
                new string('A', 64), new string('B', 64), "fixture", new string('C', 64)),
            1, 1, rev);
        var oldKey = Key(Guid.NewGuid());
        var graph = ReviewedTaxiGraph.Create(oldKey, Now.AddMinutes(-1), Now.AddMinutes(5),
            new TaxiBounds(-10000, 10000, -10000, 10000),
            [new(stand, TaxiStop.Normal, -1000, 0), new(hold, TaxiStop.HoldShort, 1000, 0)],
            [new(1, stand, hold, 2500, TaxiUse.Aircraft, true, true, true, true)])!;
        var previous = OfflineTaxiRoutePlanner.Plan(graph, oldKey, Now, stand, hold)!;
        var result = coordinator.RequestGeometryRecalculation("sim:user",
            new GeometryRecalculationRequest
            {
                PreviousRoute = previous, NewGeometryReliable = false
            });
        Assert.AreEqual(HostAirportMapStatus.ManualDegraded, result.Status);
        Assert.IsTrue(result.Recalculation!.PreviousInvalidated);
    }
}
