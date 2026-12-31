using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FlightTodAdvisoryTests
{
    private static SimBriefNavlogFix Fix(string id, double lat, double lon) => new()
    { Identifier = id, LatitudeDegrees = lat, LongitudeDegrees = lon };
    private static ActiveFlightPlan Plan(params SimBriefNavlogFix[] fixes) => new()
    {
        PreviewVersion = 1, RouteSyntaxValid = true,
        Plan = new() { Status = SimBriefPlanStatus.Parsed, Navlog = fixes }
    };
    private static AircraftSnapshot At(double lon, double lat = 0, double heading = 90) => new()
    { Callsign = "TEST1", Latitude = lat, Longitude = lon, HeadingDegrees = heading,
        GroundSpeedKnots = 360, AltitudeFeet = 30000 };
    private static ActiveFlightPlan Standard() => Plan(Fix("AAA", 0, 0),
        Fix("TOD", 0, 2), Fix("BBB", 0, 3));

    [TestMethod]
    public void EstimatesAlongTrackAtFiveAndOneMinutes()
    {
        var five = FlightTodAdvisoryService.Estimate(Standard(), At(1.55), FlightPhase.Cruise);
        Assert.IsNotNull(five);
        Assert.AreEqual(5, five.Minutes);
        Assert.AreEqual(27, five.DistanceNm, 0.1);
        var one = FlightTodAdvisoryService.Estimate(Standard(), At(1.92), FlightPhase.Cruise);
        Assert.IsNotNull(one);
        Assert.AreEqual(1, one.Minutes);
        StringAssert.Contains(one.Text(AtcPhraseologyLanguage.Chinese), "并非下降许可");
    }

    [TestMethod]
    public void RejectsOffRoutePassedReverseGroundAndWrongPhase()
    {
        var plan = Standard();
        Assert.IsNull(FlightTodAdvisoryService.Estimate(plan, At(1), FlightPhase.Cruise));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(plan, At(1.8, .2), FlightPhase.Cruise));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(plan, At(2.1), FlightPhase.Cruise));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(plan, At(1.8, heading: 270), FlightPhase.Cruise));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(plan, At(1.8) with { IsOnGround = true }, FlightPhase.Cruise));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(plan, At(1.8), FlightPhase.Descent));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(plan, At(1.8) with { GroundSpeedKnots = 0 }, FlightPhase.Cruise));
    }

    [TestMethod]
    public void RejectsMissingDuplicateAndCrossingTod()
    {
        Assert.IsNull(FlightTodAdvisoryService.Estimate(Plan(Fix("A", 0, 0), Fix("B", 0, 2),
            Fix("C", 0, 3)), At(1.8), FlightPhase.Cruise));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(Plan(Fix("A", 0, 0), Fix("TOD", 0, 2),
            Fix("TOD", 0, 3), Fix("B", 0, 4)), At(1.8), FlightPhase.Cruise));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(Plan(Fix("A", 0, 0), Fix("TOD", 0, 2),
            Fix("B", 0, 3), Fix("C", 0, 1)), At(1.8), FlightPhase.Cruise));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(Plan(Fix("A", 0, 0),
            Fix("TOD", 0, 2) with { LongitudeDegrees = null }, Fix("B", 0, 3)), At(1.8), FlightPhase.Cruise));
    }

    [TestMethod]
    public void HandlesDateLineAndDoesNotUseDirectAirportDistance()
    {
        var plan = Plan(Fix("A", 0, 179), Fix("TOD", 0, -179), Fix("B", 0, -178));
        Assert.AreEqual(5, FlightTodAdvisoryService.Estimate(plan, At(-179.45), FlightPhase.Cruise)!.Minutes);
        var turn = Plan(Fix("A", 0, 0), Fix("B", 0, 2), Fix("TOD", 1, 2), Fix("C", 2, 2));
        Assert.IsNull(FlightTodAdvisoryService.Estimate(turn, At(1.9), FlightPhase.Cruise));
    }

    [TestMethod]
    public void DescentReviewWindowUsesSignedDistanceAndRejectsOffRouteOrWrongPhase()
    {
        var plan = Standard();
        Assert.IsFalse(FlightTodAdvisoryService.IsAtDescentWindow(plan, At(1.92), FlightPhase.Cruise));
        Assert.IsTrue(FlightTodAdvisoryService.IsAtDescentWindow(plan, At(1.98), FlightPhase.Cruise));
        Assert.IsTrue(FlightTodAdvisoryService.IsAtDescentWindow(plan, At(2), FlightPhase.Cruise));
        Assert.IsTrue(FlightTodAdvisoryService.IsAtDescentWindow(plan, At(2.05), FlightPhase.Cruise));
        Assert.IsFalse(FlightTodAdvisoryService.IsAtDescentWindow(plan, At(2.2), FlightPhase.Cruise));
        Assert.IsFalse(FlightTodAdvisoryService.IsAtDescentWindow(plan, At(1.98, .2), FlightPhase.Cruise));
        Assert.IsFalse(FlightTodAdvisoryService.IsAtDescentWindow(plan, At(1.98), FlightPhase.Descent));
    }

    [TestMethod]
    public void CalculatedMarkersAreNotRouteIdentityClaims()
    {
        var plan = Standard().Plan with { Navlog = [Fix("AAA", 0, 0), Fix("TOC", 0, 1),
            Fix("TOD", 0, 2), Fix("BBB", 0, 3)] };
        var result = SimBriefRoutePlanBuilder.BuildNavigation(plan, "NAV-V1");
        Assert.AreEqual(2, result.Waypoints.Count);
        Assert.AreEqual("FIX:AAA", result.Waypoints[0].FixId);
        Assert.AreEqual("FIX:BBB", result.Waypoints[1].FixId);
        Assert.AreEqual(4, plan.Navlog.Count);
    }
}
