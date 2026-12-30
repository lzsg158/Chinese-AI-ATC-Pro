using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// PC-05 offline: taxi-route overlay builder + ground-map label declutter.
// Adversarial cases must reject whole, never partially render or invent.
[TestClass]
public sealed class TaxiRouteOverlayBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 6, 0, 0, TimeSpan.Zero);

    private static TaxiGuidanceNode[] Route() =>
    [
        new() { NodeId = "n1", EastMm = 0, NorthMm = 0, TaxiwayName = "A", Stop = TaxiStop.Normal },
        new() { NodeId = "n2", EastMm = 100_000, NorthMm = 0, TaxiwayName = "A", Stop = TaxiStop.Normal },
        new() { NodeId = "n3", EastMm = 100_000, NorthMm = 100_000, TaxiwayName = "B", Stop = TaxiStop.HoldShort },
        new() { NodeId = "n4", EastMm = 100_000, NorthMm = 200_000, TaxiwayName = "B", Stop = TaxiStop.Runway }
    ];

    private static TaxiGuidanceResult Guidance() => new TaxiGuidanceEvaluator().Evaluate(new()
    {
        AirportRecordId = "CN-APT-0001",
        EvaluationTimeUtc = Now,
        Position = new()
        {
            AircraftId = "sim:user", AirportRecordId = "CN-APT-0001",
            EastMm = 0, NorthMm = 0, HeadingDegrees = 90,
            Source = RunwayEvidenceSources.TrustedSimulator,
            ObservedAtUtc = Now.AddSeconds(-5)
        },
        RouteNodes = Route(),
        RouteSetComplete = true
    });

    private static TaxiRouteOverlay Build(
        IReadOnlyList<TaxiGuidanceNode?>? route = null,
        TaxiGuidanceResult? guidance = null,
        TaxiRouteOverlayOptions? options = null) =>
        TaxiRouteOverlayBuilder.Build(new()
        {
            RouteNodes = route ?? Route(),
            Guidance = guidance ?? Guidance(),
            Options = options
        });

    [TestMethod]
    public void AcceptedGuidanceBuildsPolylineArrowsHoldMarkersAndHud()
    {
        var guidance = Guidance();
        Assert.IsTrue(guidance.IsAccepted);
        var overlay = Build(guidance: guidance);

        Assert.IsTrue(overlay.IsAccepted, string.Join(";", overlay.Issues.Select(i => i.Code)));
        Assert.AreEqual(4, overlay.RoutePoints.Count);
        Assert.AreEqual(new AirportGroundPoint(100, 0), overlay.RoutePoints[1]);
        Assert.AreEqual(3, overlay.Arrows.Count);
        Assert.AreEqual(90.0, overlay.Arrows[0].BearingDegrees);
        Assert.AreEqual(0.0, overlay.Arrows[1].BearingDegrees);
        Assert.IsTrue(overlay.Arrows[0].IsActiveSegment);
        Assert.IsFalse(overlay.Arrows[1].IsActiveSegment);
        // Default 25 m arrow along +east from n1.
        Assert.AreEqual(new AirportGroundPoint(25, 0), overlay.Arrows[0].Tip);
        Assert.AreEqual(2, overlay.HoldMarkers.Count);
        Assert.AreEqual("等待点", overlay.HoldMarkers[0].Label);
        Assert.AreEqual("跑道等待点", overlay.HoldMarkers[1].Label);
        Assert.AreEqual("n2", overlay.NextNodeId);
        Assert.IsTrue(overlay.Nodes[1].IsNextNode);
        Assert.IsTrue(overlay.HudLines.Count >= 1);
        StringAssert.Contains(string.Join("", overlay.HudLines), "不是滑行许可");
        StringAssert.Contains(string.Join("", overlay.HudLines), "游戏内显示未接");
        // Building the map-window overlay never claims in-game display.
        Assert.IsFalse(guidance.ActuallyDisplayed);
    }

    [TestMethod]
    public void ArrowTipClampedToShortSegmentEnd()
    {
        var route = Route();
        route[1] = route[1] with { EastMm = 10_000 };
        var guidance = Guidance() with { NextTaxiwayName = "A" };
        var overlay = Build(route, guidance);
        Assert.IsTrue(overlay.IsAccepted);
        Assert.AreEqual(new AirportGroundPoint(10, 0), overlay.Arrows[0].Tip);
    }

    [TestMethod]
    public void BuildIsDeterministic()
    {
        var a = Build();
        var b = Build();
        CollectionAssert.AreEqual(a.RoutePoints.ToArray(), b.RoutePoints.ToArray());
        CollectionAssert.AreEqual(a.Arrows.ToArray(), b.Arrows.ToArray());
        CollectionAssert.AreEqual(a.HudLines.ToArray(), b.HudLines.ToArray());
    }

    [TestMethod]
    public void NullOrRejectedGuidanceRejectedNoStaleOverlay()
    {
        Assert.IsFalse(TaxiRouteOverlayBuilder.Build(null).IsAccepted);
        Assert.IsFalse(Build(guidance: new TaxiGuidanceResult()).IsAccepted);
        var nullGuidance = TaxiRouteOverlayBuilder.Build(new() { RouteNodes = Route(), Guidance = null });
        Assert.IsFalse(nullGuidance.IsAccepted);
        Assert.AreEqual(0, nullGuidance.RoutePoints.Count);
        Assert.AreEqual(0, nullGuidance.Arrows.Count);
    }

    [TestMethod]
    public void IncompleteGuidanceFieldsRejected()
    {
        var g = Guidance();
        Assert.IsFalse(Build(guidance: g with { NextNodeId = null }).IsAccepted);
        Assert.IsFalse(Build(guidance: g with { ArrowBearingDegrees = double.NaN }).IsAccepted);
        Assert.IsFalse(Build(guidance: g with { ArrowBearingDegrees = 360 }).IsAccepted);
        Assert.IsFalse(Build(guidance: g with { DistanceToNextNodeMeters = -1 }).IsAccepted);
        Assert.IsFalse(Build(guidance: g with { DistanceToNextNodeMeters = double.PositiveInfinity }).IsAccepted);
        Assert.IsFalse(Build(guidance: g with { Deviation = TaxiDeviationState.Unknown }).IsAccepted);
        Assert.IsFalse(Build(guidance: g with { Deviation = (TaxiDeviationState)999 }).IsAccepted);
        Assert.IsFalse(Build(guidance: g with { HudText = "  " }).IsAccepted);
    }

    [TestMethod]
    public void IllegalRouteNodesRejected()
    {
        Assert.IsFalse(Build(route: []).IsAccepted);
        Assert.IsFalse(Build(route: [Route()[0]]).IsAccepted);
        Assert.IsFalse(Build(route: [Route()[0], null]).IsAccepted);
        var dup = Route(); dup[1] = dup[1] with { NodeId = "n1" };
        Assert.IsFalse(Build(route: dup).IsAccepted);
        var noCoord = Route(); noCoord[1] = noCoord[1] with { NorthMm = null };
        Assert.IsFalse(Build(route: noCoord).IsAccepted);
        var badStop = Route(); badStop[1] = badStop[1] with { Stop = TaxiStop.Unknown };
        Assert.IsFalse(Build(route: badStop).IsAccepted);
        var illegalStop = Route(); illegalStop[1] = illegalStop[1] with { Stop = (TaxiStop)999 };
        Assert.IsFalse(Build(route: illegalStop).IsAccepted);
        var blankId = Route(); blankId[1] = blankId[1] with { NodeId = " " };
        Assert.IsFalse(Build(route: blankId).IsAccepted);
    }

    [TestMethod]
    public void ZeroLengthSegmentRejectedDirectionUnknown()
    {
        var route = Route();
        route[1] = route[1] with { EastMm = 0, NorthMm = 0 };
        var overlay = Build(route: route);
        Assert.IsFalse(overlay.IsAccepted);
        Assert.IsTrue(overlay.Issues.Any(i => i.Code == "ROUTE_SEGMENT_ZERO_LENGTH"));
    }

    [TestMethod]
    public void GuidanceRouteConflictsRejected()
    {
        var g = Guidance();
        Assert.IsFalse(Build(guidance: g with { NextNodeId = "nope" }).IsAccepted);
        Assert.IsFalse(Build(guidance: g with { NextNodeId = "n1" }).IsAccepted);
        // n2 is Normal but guidance claims a hold ahead.
        Assert.IsFalse(Build(guidance: g with { HoldShortAhead = true }).IsAccepted);
        Assert.IsFalse(Build(guidance: g with { NextTaxiwayName = "Z" }).IsAccepted);
        // Next node is the hold-short n3 but guidance denies the hold.
        var atHold = g with
        {
            NextNodeId = "n3", NextTaxiwayName = "B", HoldShortAhead = false
        };
        Assert.IsFalse(Build(guidance: atHold).IsAccepted);
        var atHoldOk = atHold with { HoldShortAhead = true };
        var overlay = Build(guidance: atHoldOk);
        Assert.IsTrue(overlay.IsAccepted);
        Assert.IsTrue(overlay.HoldMarkers[0].IsNextNode);
        Assert.IsTrue(overlay.Arrows[1].IsActiveSegment);
    }

    [TestMethod]
    public void InvalidOptionsAndHudOverflowRejectedNotTruncated()
    {
        Assert.IsFalse(Build(options: new() { ArrowLengthMeters = 0 }).IsAccepted);
        Assert.IsFalse(Build(options: new() { ArrowLengthMeters = double.NaN }).IsAccepted);
        Assert.IsFalse(Build(options: new() { ArrowLengthMeters = 1001 }).IsAccepted);
        Assert.IsFalse(Build(options: new() { MaxHudLines = 0 }).IsAccepted);
        Assert.IsFalse(Build(options: new() { MaxHudLines = 9 }).IsAccepted);
        var longHud = Guidance() with { HudText = "一。二。三。四。五。" };
        var overlay = Build(guidance: longHud);
        Assert.IsFalse(overlay.IsAccepted);
        Assert.IsTrue(overlay.Issues.Any(i => i.Code == "HUD_LINES_EXCEED_LIMIT"));
        Assert.AreEqual(0, overlay.HudLines.Count);
    }
}

[TestClass]
public sealed class AirportGroundLabelDeclutterTests
{
    private static GroundMapLabelCandidate Label(string id, double x, double y,
        int priority = 0, double width = 50, double height = 14, string? text = null) => new()
        {
            LabelId = id, Text = text ?? id, X = x, Y = y,
            Width = width, Height = height, Priority = priority
        };

    [TestMethod]
    public void HigherPriorityWinsOverlapRegardlessOfInputOrder()
    {
        var low = Label("low", 0, 0, priority: 1);
        var high = Label("high", 10, 2, priority: 9);
        foreach (var input in new[] { new[] { low, high }, new[] { high, low } })
        {
            var result = AirportGroundLabelDeclutter.Select(input);
            Assert.IsTrue(result.IsAccepted);
            CollectionAssert.AreEqual(new[] { "high" },
                result.Visible.Select(v => v.LabelId).ToArray());
            CollectionAssert.AreEqual(new[] { "low" }, result.SuppressedLabelIds.ToArray());
        }
    }

    [TestMethod]
    public void EqualPriorityTieBreakByIdDeterministic()
    {
        var b = Label("b", 0, 0, priority: 5);
        var a = Label("a", 5, 0, priority: 5);
        var result = AirportGroundLabelDeclutter.Select([b, a]);
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(new[] { "a" }, result.Visible.Select(v => v.LabelId).ToArray());
        CollectionAssert.AreEqual(new[] { "b" }, result.SuppressedLabelIds.ToArray());
    }

    [TestMethod]
    public void NonOverlappingAndEdgeTouchingLabelsAllVisible()
    {
        var result = AirportGroundLabelDeclutter.Select(
            [Label("a", 0, 0), Label("b", 200, 0), Label("c", 0, 200)],
            new() { Padding = 0 });
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(3, result.Visible.Count);
        Assert.AreEqual(0, result.SuppressedLabelIds.Count);

        // Shared edge is not overlap when padding is zero...
        var touching = AirportGroundLabelDeclutter.Select(
            [Label("a", 0, 0), Label("b", 50, 0)], new() { Padding = 0 });
        Assert.AreEqual(2, touching.Visible.Count);
        // ...but default padding suppresses the neighbour.
        var padded = AirportGroundLabelDeclutter.Select([Label("a", 0, 0), Label("b", 50, 0)]);
        Assert.AreEqual(1, padded.Visible.Count);
        Assert.AreEqual(1, padded.SuppressedLabelIds.Count);
    }

    [TestMethod]
    public void OverlapAcrossGridCellsStillSuppressed()
    {
        // Rectangles straddle cell boundaries; grid is only an index.
        var result = AirportGroundLabelDeclutter.Select(
            [Label("a", 60, 60, priority: 2, width: 30, height: 30),
             Label("b", 80, 80, priority: 1, width: 30, height: 30)],
            new() { GridCellSize = 64, Padding = 0 });
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(new[] { "a" }, result.Visible.Select(v => v.LabelId).ToArray());
    }

    [TestMethod]
    public void MaxLabelsCapsVisibleRestSuppressed()
    {
        var labels = Enumerable.Range(0, 10)
            .Select(i => Label($"l{i}", i * 200, 0, priority: i)).ToArray();
        var result = AirportGroundLabelDeclutter.Select(labels, new() { MaxLabels = 3 });
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(3, result.Visible.Count);
        Assert.AreEqual(7, result.SuppressedLabelIds.Count);
        Assert.AreEqual("l9", result.Visible[0].LabelId);
    }

    [TestMethod]
    public void EmptyAcceptedNullRejected()
    {
        var empty = AirportGroundLabelDeclutter.Select([]);
        Assert.IsTrue(empty.IsAccepted);
        Assert.AreEqual(0, empty.Visible.Count);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(null).IsAccepted);
    }

    [TestMethod]
    public void IllegalCandidatesRejectWholeBatch()
    {
        Assert.IsFalse(AirportGroundLabelDeclutter.Select([Label("a", 0, 0), null]).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(
            [Label("a", 0, 0), Label("a", 500, 0)]).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(
            [Label("a", double.NaN, 0)]).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(
            [Label("a", 0, double.PositiveInfinity)]).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(
            [Label("a", 0, 0, width: 0)]).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(
            [Label("a", 0, 0, height: -3)]).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(
            [Label(" ", 0, 0)]).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(
            [Label("a", 0, 0, text: " ")]).IsAccepted);
        var rejected = AirportGroundLabelDeclutter.Select([Label("a", 0, 0), null]);
        Assert.AreEqual(0, rejected.Visible.Count);
    }

    [TestMethod]
    public void IllegalOptionsRejected()
    {
        var labels = new[] { Label("a", 0, 0) };
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(labels,
            new() { GridCellSize = 0 }).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(labels,
            new() { GridCellSize = double.NaN }).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(labels,
            new() { Padding = -1 }).IsAccepted);
        Assert.IsFalse(AirportGroundLabelDeclutter.Select(labels,
            new() { MaxLabels = 0 }).IsAccepted);
    }
}
