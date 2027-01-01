using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class LocalTcTaxiPreviewGraphTests
{
    private static AirportGroundMap Map() => new("TEST", new(30, 110),
        [new("runway-0", AirportMapLayerKind.Runways, "test runway", AirportGroundShape.Polygon,
            "synthetic", DateTimeOffset.UnixEpoch, true,
            [new(-500, -15), new(500, -15), new(500, 15), new(-500, 15)])], [], []);
    private static TaxiNodeId P(int id) => new(TaxiNodeKind.Point, id);
    private static TaxiNodeId S(int id) => new(TaxiNodeKind.Stand, id);
    private static LocalTcTaxiPreviewNode Node(TaxiNodeId id, double x, double y, TaxiStop stop = TaxiStop.Normal)
        => new(id, stop, new(x, y), id.ToString());

    [TestMethod]
    public void ImportedNameChangePenaltyPrefersOneTaxiwayFamilyDespiteLongerGeometry()
    {
        var graph = LocalTcTaxiPreviewGraph.Create(Map(),
            [Node(S(0),0,300), Node(P(0),0,200), Node(P(1),150,200),
             Node(P(2),150,260), Node(P(3),300,200,TaxiStop.HoldShort)],
            [new(0,P(0),S(0),"A1",false), new(1,P(0),P(1),"B",false), new(2,P(1),P(3),"C",false),
             new(3,P(0),P(2),"A2",false), new(4,P(2),P(3),"A3",false)]);
        Assert.IsNotNull(graph);
        var route = graph.Plan(S(0),P(3));
        Assert.IsNotNull(route);
        CollectionAssert.AreEqual(new[]{0,3,4}, route.PathIds.ToArray());
        Assert.IsTrue(route.LengthMeters > 400);
        CollectionAssert.AreEqual(new[]{"A1","A2","A3"}, route.Names.ToArray());
    }

    [TestMethod]
    public void ImportedSharpTurnCostAvoidsAReverseTurnAfterLeavingTheStand()
    {
        var graph = LocalTcTaxiPreviewGraph.Create(Map(),
            [Node(S(0),0,400), Node(P(0),0,200), Node(P(1),20,270),
             Node(P(2),200,150), Node(P(3),200,270,TaxiStop.HoldShort)],
            [new(0,P(0),S(0),"A",false), new(1,P(0),P(1),"A",false), new(2,P(1),P(3),"A",false),
             new(3,P(0),P(2),"A",false), new(4,P(2),P(3),"A",false)]);
        Assert.IsNotNull(graph);
        var route = graph.Plan(S(0),P(3));
        Assert.IsNotNull(route);
        CollectionAssert.AreEqual(new[]{0,3,4}, route.PathIds.ToArray());
    }

    [TestMethod]
    public void NoRunwayCrossingEvenIfSceneryLabelsItTaxiAndNoIntermediateHold()
    {
        var graph = LocalTcTaxiPreviewGraph.Create(Map(),
            [Node(S(0),0,300), Node(P(0),0,100), Node(P(1),0,-100,TaxiStop.HoldShort),
             Node(P(2),100,100,TaxiStop.IlsHoldShort), Node(P(3),200,100,TaxiStop.HoldShort)],
            [new(0,P(0),S(0),"A",false), new(1,P(0),P(1),"A",false),
             new(2,P(0),P(2),"B",false), new(3,P(2),P(3),"B",false)]);
        Assert.IsNotNull(graph);
        Assert.IsNull(graph.Plan(S(0),P(1)));
        Assert.IsNotNull(graph.Plan(S(0),P(2)));
        Assert.IsNull(graph.Plan(S(0),P(3)), "No skip over the ILS hold.");
    }

    [TestMethod]
    public void DisconnectedStandIsNeverJoinedByCoordinateProximity()
    {
        var graph = LocalTcTaxiPreviewGraph.Create(Map(),
            [Node(S(0),0,300), Node(P(0),0,200), Node(P(1),1,200), Node(P(2),20,200,TaxiStop.HoldShort)],
            [new(0,P(0),S(0),null,true), new(1,P(1),P(2),"B",false)]);
        Assert.IsNotNull(graph);
        Assert.IsNull(graph.Plan(S(0),P(2)));
    }
}
