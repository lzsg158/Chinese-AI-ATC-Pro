using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class StormTaxiSurfaceAdvisorTests
{
    private static AirportGroundFeature Feature(string id, AirportMapLayerKind layer, string name,
        AirportGroundShape shape, params AirportGroundPoint[] points) =>
        new(id, layer, name, shape, "synthetic", DateTimeOffset.UnixEpoch, true, points);

    private static AirportGroundMap Map(params AirportGroundFeature[] features) =>
        new("TEST", new(0, 0), features, [], []);

    private static LocalTcTaxiRoutePreview Route(AirportGroundPoint[] points, string[] names) =>
        new("TEST", new(TaxiNodeKind.Stand, 0), new(TaxiNodeKind.Point, 1),
            Enumerable.Range(0, names.Length).ToArray(), points, names, 0);

    [TestMethod]
    public void GroundLocationIdentifiesUniqueStandTaxiwayClosedPathAndRunway()
    {
        var map = Map(
            Feature("stand-7", AirportMapLayerKind.Stands, "Stand 7", AirportGroundShape.Point, new AirportGroundPoint(0, 100)),
            Feature("stand-8", AirportMapLayerKind.Stands, "Stand 8", AirportGroundShape.Point, new AirportGroundPoint(100, 100)),
            Feature("taxipath-0", AirportMapLayerKind.Taxiways, "A", AirportGroundShape.Polyline, new(100, 200), new(200, 200)),
            Feature("taxipath-1", AirportMapLayerKind.Taxiways, "B", AirportGroundShape.Polyline, new(200, 200), new(200, 300)),
            Feature("taxipath-closed-2", AirportMapLayerKind.Taxiways, "C", AirportGroundShape.Polyline, new(300, 300), new(400, 300)),
            Feature("runway-0", AirportMapLayerKind.Runways, "R", AirportGroundShape.Polygon,
                new(-500, -15), new(500, -15), new(500, 15), new(-500, 15)));
        var stand = StormTaxiSurfaceAdvisor.Locate(map, new(5, 100));
        Assert.AreEqual(StormTaxiSurfaceKind.Stand, stand.Kind);
        Assert.AreEqual(7, stand.StandIndex!.Value);
        var taxiway = StormTaxiSurfaceAdvisor.Locate(map, new(150, 200));
        Assert.AreEqual(StormTaxiSurfaceKind.Taxiway, taxiway.Kind);
        Assert.AreEqual("A", taxiway.Label);
        Assert.AreEqual(StormTaxiSurfaceKind.Ambiguous, StormTaxiSurfaceAdvisor.Locate(map, new(200, 200)).Kind);
        Assert.AreEqual(StormTaxiSurfaceKind.ClosedTaxiway, StormTaxiSurfaceAdvisor.Locate(map, new(350, 300)).Kind);
        Assert.AreEqual(StormTaxiSurfaceKind.Runway, StormTaxiSurfaceAdvisor.Locate(map, new(0, 10)).Kind);
        Assert.AreEqual(StormTaxiSurfaceKind.Unknown, StormTaxiSurfaceAdvisor.Locate(map, new(1000, 1000)).Kind);
    }

    [TestMethod]
    public void EquallyCloseStandsAndUnknownGeometryDoNotProduceFalseIdentification()
    {
        var map = Map(
            Feature("stand-0", AirportMapLayerKind.Stands, "S0", AirportGroundShape.Point, new AirportGroundPoint(0, 100)),
            Feature("stand-1", AirportMapLayerKind.Stands, "S1", AirportGroundShape.Point, new AirportGroundPoint(20, 100)));
        var result = StormTaxiSurfaceAdvisor.Locate(map, new(10, 100));
        Assert.AreEqual(StormTaxiSurfaceKind.Ambiguous, result.Kind);
        Assert.IsNull(result.StandIndex);
        Assert.AreEqual(StormTaxiSurfaceKind.Unknown, StormTaxiSurfaceAdvisor.Locate(map, new(double.NaN, 100)).Kind);
    }

    [TestMethod]
    public void RouteProjectionReportsRemainingRightTurnAndHoldWithoutInventingMovement()
    {
        var route = Route([new(0, 0), new(0, 100), new(100, 100)], ["A", "B"]);
        var result = StormTaxiSurfaceAdvisor.Analyze(route, new(0, 40));
        Assert.AreEqual(StormTaxiProgressKind.OnRoute, result.Kind);
        Assert.AreEqual(160, result.RemainingMeters!.Value, 0.001);
        Assert.AreEqual(60, result.DistanceToNextMeters!.Value, 0.001);
        Assert.AreEqual(StormTaxiTurnDirection.Right, result.NextTurn!.Value);
        Assert.AreEqual("B", result.NextTaxiway);
        Assert.IsFalse(result.NearHold);
        var hold = StormTaxiSurfaceAdvisor.Analyze(route, new(100, 100));
        Assert.IsTrue(hold.NearHold);
        Assert.IsTrue(hold.AtHold);
        Assert.IsNull(hold.NextTurn);
        Assert.AreEqual(0, hold.RemainingMeters!.Value, 0.001);
        var off = StormTaxiSurfaceAdvisor.Analyze(route, new(500, 500));
        Assert.AreEqual(StormTaxiProgressKind.OffRoute, off.Kind);
        Assert.IsNull(off.NextTurn);
        Assert.IsNull(off.RemainingMeters);
    }

    [TestMethod]
    public void SameNameTurnAndOverlappingRouteBranchesAreHandledExplicitly()
    {
        var bend = Route([new(0, 0), new(0, 100), new(-100, 100)], ["A", "A"]);
        Assert.AreEqual(StormTaxiTurnDirection.Left, StormTaxiSurfaceAdvisor.Analyze(bend, new(0, 40)).NextTurn!.Value);
        var loop = Route([new(0, 0), new(0, 200), new(10, 200), new(10, 0)], ["A", "B", "C"]);
        var ambiguous = StormTaxiSurfaceAdvisor.Analyze(loop, new(5, 30));
        Assert.AreEqual(StormTaxiProgressKind.Ambiguous, ambiguous.Kind);
        Assert.IsNull(ambiguous.NextTurn);
        Assert.IsNull(ambiguous.RemainingMeters);
        Assert.AreEqual(StormTaxiProgressKind.Unknown,
            StormTaxiSurfaceAdvisor.Analyze(Route([new(0, 0), new(0, 0)], ["A"]), new(0, 0)).Kind);
    }
}
