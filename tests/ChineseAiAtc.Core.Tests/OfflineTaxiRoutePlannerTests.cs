using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class OfflineTaxiRoutePlannerTests
{
    // Typed fixture, not real geometry or movement permission.
    private static readonly TaxiNodeId Stand = new(TaxiNodeKind.Stand, 0);
    private static readonly TaxiNodeId A = new(TaxiNodeKind.Point, 0);
    private static readonly TaxiNodeId B = new(TaxiNodeKind.Point, 1);
    private static readonly TaxiNodeId C = new(TaxiNodeKind.Point, 2);
    private static readonly TaxiNodeId D = new(TaxiNodeKind.Point, 3);
    private static readonly TaxiNodeId Hold = new(TaxiNodeKind.Point, 4);
    private static readonly TaxiNodeId Strip = new(TaxiNodeKind.Point, 5);
    private static readonly TaxiBounds Bounds = new(-10_000, 10_000, -10_000, 10_000);
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddDays(20000);
    private static readonly TaxiReviewKey Key = new(new LiveAirportEvidence(Guid.NewGuid(),
        "SIM-A", new string('A',64), new string('B',64), "fixture", new string('C',64)), 1, 1, Guid.NewGuid());

    private static TaxiNode[] Nodes() =>
    [
        new(Stand, TaxiStop.Normal, -1000, 0), new(A, TaxiStop.Normal, 0, 0),
        new(B, TaxiStop.Normal, 1000, 1000), new(C, TaxiStop.Normal, 1000, -1000),
        new(D, TaxiStop.Normal, 2000, 0), new(Hold, TaxiStop.HoldShort, 3000, 0),
        new(Strip, TaxiStop.Runway, 4000, 0)
    ];

    private static TaxiLink Link(int i, TaxiNodeId from, TaxiNodeId to, long mm = 1500) =>
        new(i, from, to, mm, TaxiUse.Aircraft, true, true, true, true);

    private static TaxiLink[] Edges() =>
    [
        Link(1, Stand, A), Link(2, A, B), Link(3, A, C), Link(4, B, D),
        Link(5, C, D), Link(6, D, Hold), Link(7, Hold, Strip), Link(8, A, D, 5000)
    ];

    private static ReviewedTaxiGraph? Graph(TaxiLink[]? edges = null, TaxiNode[]? nodes = null) =>
        ReviewedTaxiGraph.Create(Key, Now, Now.AddMinutes(1), Bounds, nodes ?? Nodes(), edges ?? Edges());

    [TestMethod]
    public void ShortestPermittedRouteHasStableTieBreakAndTypedOrigin()
    {
        var graph = Graph(Edges().Reverse().ToArray())!;
        var route = OfflineTaxiRoutePlanner.Plan(graph, Key, Now, Stand, Hold)!;
        CollectionAssert.AreEqual(new[] { 1, 2, 4, 6 }, route.LinkIds.ToArray());
        Assert.AreEqual(6000L, route.LengthMm);
        Assert.AreEqual(TaxiStop.HoldShort, route.EndStop);
        Assert.IsNull(OfflineTaxiRoutePlanner.Plan(graph, Key, Now, D, A));
        Assert.IsNull(OfflineTaxiRoutePlanner.Plan(graph, Key, Now, A, A));
        Assert.IsNull(OfflineTaxiRoutePlanner.Plan(graph, Key, Now, A, new(TaxiNodeKind.Point, 100)));
    }

    [TestMethod]
    public void DoesNotExpandHoldsStandsOrRunwaysEvenWithUnrestrictedFlags()
    {
        foreach (var stop in new[] { TaxiStop.HoldShort, TaxiStop.IlsHoldShort })
        {
            var nodes = Nodes();
            nodes[2] = nodes[2] with { Stop = stop };
            var graph = Graph([Link(2, A, B), Link(4, B, D)], nodes)!;
            Assert.IsNotNull(OfflineTaxiRoutePlanner.Plan(graph, Key, Now, A, B));
            Assert.IsNull(OfflineTaxiRoutePlanner.Plan(graph, Key, Now, A, D));
            Assert.IsNull(OfflineTaxiRoutePlanner.Plan(graph, Key, Now, B, D));
            Assert.IsNull(OfflineTaxiRoutePlanner.Validate(graph, Key, Now, A, D, [2, 4]));
        }
        var viaStand = Graph([Link(1, A, Stand), Link(2, Stand, D, 4000)])!;
        Assert.IsNotNull(OfflineTaxiRoutePlanner.Plan(viaStand, Key, Now, A, Stand));
        Assert.IsNull(OfflineTaxiRoutePlanner.Plan(viaStand, Key, Now, A, D));
        Assert.IsNull(OfflineTaxiRoutePlanner.Plan(Graph([Link(1, D, Strip, 2000)])!, Key, Now, D, Strip));
    }

    [TestMethod]
    public void ProhibitedShortcutIsNeverUsedOrValidated()
    {
        var direct = Link(9, A, D, 2000);
        foreach (var bad in new[] { direct with { DirectionAllowed = false }, direct with { ClearOfTraffic = false },
            direct with { Permitted = false }, direct with { ClearOfRunway = false }, direct with { Use = TaxiUse.Closed },
            direct with { Use = TaxiUse.NonAircraft }, direct with { Use = TaxiUse.Runway } })
        {
            var graph = Graph([bad, Link(2, A, B), Link(4, B, D)])!;
            Assert.IsNull(OfflineTaxiRoutePlanner.Validate(graph, Key, Now, A, D, [9]));
            CollectionAssert.AreEqual(new[] { 2, 4 }, OfflineTaxiRoutePlanner.Plan(graph, Key, Now, A, D)!.LinkIds.ToArray());
        }
    }

    [TestMethod]
    public void MissingOrCorruptReviewCannotProduceAPartialGraph()
    {
        var link = Link(2, A, B);
        foreach (var bad in new[] { link with { DirectionAllowed = null }, link with { ClearOfTraffic = null },
            link with { Permitted = null }, link with { ClearOfRunway = null }, link with { Use = TaxiUse.Unknown },
            link with { Use = (TaxiUse)99 }, link with { From = A, To = A }, link with { LengthMm = 1000 },
            link with { LengthMm = long.MaxValue }, link with { To = new(TaxiNodeKind.Stand, 8) } })
            Assert.IsNull(Graph([Link(4, B, D), bad]));
        Assert.IsNull(Graph([link, Link(2, B, D)]));
        Assert.IsNull(Graph([link, link with { Id = 6 }]));
        var nodes = Nodes();
        foreach (var bad in new[] { nodes[1] with { Stop = TaxiStop.Unknown }, nodes[1] with { EastMm = 10001 },
            nodes[1] with { Stop = (TaxiStop)99 }, nodes[2], nodes[1] with { Id = new(TaxiNodeKind.Unknown, 0) } })
        {
            nodes[1] = bad;
            Assert.IsNull(Graph([link], nodes));
        }
    }

    [TestMethod]
    public void StaleSessionDifferentAirportAndExpiredConstraintsFailClosed()
    {
        var graph = Graph()!;
        foreach (var other in new[] { Key with { Airport = Key.Airport with { AirportRecordId = "SIM-B" } },
            Key with { Airport = Key.Airport with { ProcessInstance = Guid.NewGuid() } },
            Key with { Airport = Key.Airport with { SceneryPackageId = "other" } },
            Key with { Generation = 2 }, Key with { RequestId = 2 }, Key with { ReviewRevision = Guid.NewGuid() } })
        {
            Assert.IsNull(OfflineTaxiRoutePlanner.Plan(graph, other, Now, Stand, A));
            Assert.IsNull(OfflineTaxiRoutePlanner.Validate(graph, other, Now, Stand, A, [1]));
        }
        Assert.IsNull(OfflineTaxiRoutePlanner.Plan(graph, Key, Now.AddTicks(-1), Stand, A));
        Assert.IsNull(OfflineTaxiRoutePlanner.Validate(graph, Key, Now.AddMinutes(1), Stand, A, [1]));
        Assert.IsNull(ReviewedTaxiGraph.Create(Key, Now, Now, Bounds, Nodes(), Edges()));
        Assert.IsNull(ReviewedTaxiGraph.Create(Key with { RequestId = 0 }, Now, Now.AddMinutes(1), Bounds, Nodes(), Edges()));
    }

    [TestMethod]
    public void ValidatesEveryLinkAndRejectsCyclesGapsAndWrongDestination()
    {
        var edges = Edges().Append(Link(10, B, A)).ToArray();
        var graph = Graph(edges)!;
        edges[0] = edges[0] with { Use = TaxiUse.Closed };
        var ids = new[] { 1, 8, 6 };
        var result = OfflineTaxiRoutePlanner.Validate(graph, Key, Now, Stand, Hold, ids)!;
        ids[0] = 0;
        Assert.AreEqual(1, result.LinkIds[0]);
        Assert.AreEqual(8000L, result.LengthMm);
        foreach (int[] bad in new int[][] { [], [1, 8], [1, 6], [1, 2, 10, 8, 6], [1, 8, 900] })
            Assert.IsNull(OfflineTaxiRoutePlanner.Validate(graph, Key, Now, Stand, Hold, bad));
    }
}
