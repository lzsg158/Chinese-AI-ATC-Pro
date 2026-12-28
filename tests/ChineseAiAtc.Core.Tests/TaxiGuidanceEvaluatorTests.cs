using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-10 R05.06/R05.07/R05.08 adversarial offline tests.
[TestClass]
public sealed class TaxiGuidanceEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);
    private readonly TaxiGuidanceEvaluator _eval = new();

    private static TaxiPositionRecord Pos(long east = 0, long north = 0,
        double heading = 90, string source = RunwayEvidenceSources.TrustedSimulator,
        DateTimeOffset? observed = null) => new()
        {
            AircraftId = "sim:user", AirportRecordId = "CN-APT-0001",
            EastMm = east, NorthMm = north, HeadingDegrees = heading,
            Source = source, ObservedAtUtc = observed ?? Now.AddSeconds(-5)
        };

    private static TaxiGuidanceNode[] Route() =>
    [
        new() { NodeId = "n1", EastMm = 0, NorthMm = 0, TaxiwayName = "A", Stop = TaxiStop.Normal },
        new() { NodeId = "n2", EastMm = 100_000, NorthMm = 0, TaxiwayName = "A", Stop = TaxiStop.Normal },
        new() { NodeId = "n3", EastMm = 100_000, NorthMm = 100_000, TaxiwayName = "B", Stop = TaxiStop.HoldShort }
    ];

    private TaxiGuidanceRequest Req(TaxiPositionRecord? pos = null) => new()
    {
        AirportRecordId = "CN-APT-0001", EvaluationTimeUtc = Now,
        Position = pos ?? Pos(), RouteNodes = Route(), RouteSetComplete = true
    };

    [TestMethod]
    public void ArrowHudAndHoldShortFromTrustedPosition()
    {
        var r = _eval.Evaluate(Req());
        Assert.IsTrue(r.IsAccepted);
        Assert.AreEqual(90.0, r.ArrowBearingDegrees);
        Assert.AreEqual("直行", r.TurnInstruction);
        Assert.AreEqual(TaxiDeviationState.OnRoute, r.Deviation);
        Assert.IsFalse(r.ActuallyDisplayed);
        StringAssert.Contains(r.HudText, "不是滑行许可");
        var nearHold = _eval.Evaluate(Req(Pos(100_000, 50_000, heading: 0)));
        Assert.IsTrue(nearHold.HoldShortAhead);
        StringAssert.Contains(nearHold.HudText, "不得穿越");
    }

    [TestMethod]
    public void DeviationBeyondThresholdFlagged()
    {
        var r = _eval.Evaluate(Req(Pos(50_000, 50_000)));
        Assert.IsTrue(r.IsAccepted);
        Assert.AreEqual(TaxiDeviationState.Deviated, r.Deviation);
        Assert.IsTrue(r.DeviationMeters > 30);
    }

    [TestMethod]
    public void UnconfirmedHoldShortCannotBeSkipped()
    {
        var route = Route().Append(new TaxiGuidanceNode
        {
            NodeId = "n4", EastMm = 200_000, NorthMm = 100_000,
            TaxiwayName = "C", Stop = TaxiStop.Normal
        }).ToArray();
        var beyondHold = Req(Pos(150_000, 100_000, heading: 0)) with
        {
            RouteNodes = route
        };

        var rejected = _eval.Evaluate(beyondHold);
        Assert.IsFalse(rejected.IsAccepted);
        Assert.IsTrue(rejected.Issues.Any(i => i.Code == "HOLD_SHORT_UNCONFIRMED"));

        var confirmed = _eval.Evaluate(beyondHold with { ConfirmedNodeIds = ["n3"] });
        Assert.IsTrue(confirmed.IsAccepted);
        Assert.AreEqual("n4", confirmed.NextNodeId);
        Assert.IsFalse(confirmed.HoldShortAhead);
    }

    [TestMethod]
    public void NextNodeIdIsReportedForOrdinaryGuidance()
    {
        var r = _eval.Evaluate(Req());
        Assert.AreEqual("n2", r.NextNodeId);
    }

    [TestMethod]
    public void StaleInventedOrMissingPositionRejected()
    {
        Assert.IsFalse(_eval.Evaluate(Req(Pos(observed: Now.AddMinutes(-5)))).IsAccepted);
        Assert.IsFalse(_eval.Evaluate(Req(Pos(source: "x"))).IsAccepted);
        Assert.IsFalse(_eval.Evaluate(Req() with { Position = null }).IsAccepted);
        Assert.IsFalse(_eval.Evaluate(Req(Pos(heading: double.NaN))).IsAccepted);
        Assert.IsFalse(_eval.Evaluate(Req() with { RouteSetComplete = null }).IsAccepted);
    }

    [TestMethod]
    public void InvalidRouteNodeRejectedNoInventedCoordinates()
    {
        var route = Route();
        route[1] = route[1] with { EastMm = null };
        Assert.IsFalse(_eval.Evaluate(Req() with { RouteNodes = route }).IsAccepted);
        var badStop = Route();
        badStop[1] = badStop[1] with { Stop = (TaxiStop)999 };
        Assert.IsFalse(_eval.Evaluate(Req() with { RouteNodes = badStop }).IsAccepted);
    }
}
