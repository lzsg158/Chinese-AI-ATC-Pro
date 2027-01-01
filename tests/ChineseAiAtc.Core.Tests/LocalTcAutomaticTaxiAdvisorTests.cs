using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class LocalTcAutomaticTaxiAdvisorTests
{
    private static TaxiNodeId P(int i) => new(TaxiNodeKind.Point, i);
    private static TaxiNodeId S(int i) => new(TaxiNodeKind.Stand, i);

    [TestMethod]
    public void PickUsesConnectedDistanceExcludesUnreachableAndDoesNotInventHold()
    {
        var map = new AirportGroundMap("TEST", new(0,0),
            [new("R", AirportMapLayerKind.Runways, "TEST", AirportGroundShape.Polygon, "synthetic",
                DateTimeOffset.UnixEpoch, true, [new(-500,-15),new(500,-15),new(500,15),new(-500,15)])], [], []);
        var graph = LocalTcTaxiPreviewGraph.Create(map,
            [new(S(0),TaxiStop.Normal,new(0,300),"stand"),
             new(P(0),TaxiStop.Normal,new(0,200),"point"),
             new(P(1),TaxiStop.HoldShort,new(100,200),"hold1"),
             new(P(2),TaxiStop.HoldShort,new(-300,200),"hold2"),
             new(P(3),TaxiStop.HoldShort,new(10,100),"unreachable"),
             new(P(4),TaxiStop.Normal,new(10,150),"unreachable point")],
            [new(0,P(0),S(0),"A",false), new(1,P(0),P(1),"A",false),
             new(2,P(0),P(2),"B",false), new(3,P(4),P(3),"C",false)]);
        Assert.IsNotNull(graph);
        LocalTcRunwayHoldCandidate[] candidates =
        [
            new("09",P(1),new(100,200),new(100,0),1000),
            new("27",P(2),new(-300,200),new(-300,0),1200),
            new("18",P(3),new(10,100),new(10,0),5000)
        ];
        var result = LocalTcAutomaticTaxiAdvisor.Pick(graph,S(0),candidates);
        Assert.IsNotNull(result);
        Assert.AreEqual("09",result.Candidate.RunwayEnd);
        Assert.AreEqual(P(1),result.Route.Destination);
        Assert.AreEqual(200,result.Route.LengthMeters,0.001);
        Assert.IsNull(LocalTcAutomaticTaxiAdvisor.Pick(graph,S(0),[candidates[2]]));
        Assert.IsNull(LocalTcAutomaticTaxiAdvisor.Pick(graph,S(0),[candidates[0],candidates[0]]));
    }

    [TestMethod]
    public void MarksStayAtFixedRoutePositionsStopAtActualHoldAndHideWhenInvalid()
    {
        var route = new LocalTcTaxiRoutePreview("TEST",S(0),P(2),[0,1],
            [new(0,0),new(0,100),new(200,100)],["A","B"],300);
        var first = LocalTcAutomaticTaxiAdvisor.Marks(route, StormTaxiSurfaceAdvisor.Analyze(route,new(0,10)));
        var second = LocalTcAutomaticTaxiAdvisor.Marks(route, StormTaxiSurfaceAdvisor.Analyze(route,new(0,25)));
        var common = first.Where(m => m.Kind == LocalTcTaxiMarkKind.Arrow && m.AlongMeters >= 60).ToArray();
        CollectionAssert.AreEqual(common,second.Where(m => m.Kind == LocalTcTaxiMarkKind.Arrow && m.AlongMeters >= 60).ToArray());
        Assert.IsTrue(first.Any(m => m.Kind == LocalTcTaxiMarkKind.Arrow && m.HeadingDegrees == 90));
        var bar = first.Single(m => m.Kind == LocalTcTaxiMarkKind.HoldBar);
        Assert.AreEqual(new AirportGroundPoint(200,100),bar.Position);
        Assert.IsTrue(first.Where(m => m.Kind == LocalTcTaxiMarkKind.Arrow).All(m => m.AlongMeters < 300));
        Assert.AreEqual(0,LocalTcAutomaticTaxiAdvisor.Marks(route, StormTaxiRouteProgress.Unknown).Count);
        Assert.AreEqual(0,LocalTcAutomaticTaxiAdvisor.Marks(route, StormTaxiSurfaceAdvisor.Analyze(route,new(500,500))).Count);
        var atHold = LocalTcAutomaticTaxiAdvisor.Marks(route, StormTaxiSurfaceAdvisor.Analyze(route,new(200,100)));
        Assert.AreEqual(1,atHold.Count);
        Assert.AreEqual(LocalTcTaxiMarkKind.HoldBar,atHold[0].Kind);
    }
}
