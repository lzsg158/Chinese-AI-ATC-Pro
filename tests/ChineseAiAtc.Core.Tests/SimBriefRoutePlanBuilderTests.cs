using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class SimBriefRoutePlanBuilderTests
{
    private static SimBriefPlanResult Plan(string[] tokens, string? sid = null,
        string? star = null, IReadOnlyList<SimBriefNavlogFix>? navlog = null) => new()
    {
        Status = SimBriefPlanStatus.Parsed,
        Source = SimBriefPlanSource.OperatorProvided,
        RouteTokens = tokens,
        RouteAnalysis = new SimBriefRouteParser().Parse(tokens, sid, star),
        Sid = sid,
        Star = star,
        Navlog = navlog ?? []
    };

    [TestMethod]
    public void BuildFromNavlogDisambiguatesRepeatedFixesAndCarriesCoordinates()
    {
        var navlog = new[]
        {
            Fix("ZHO", 30.0, 114.0),
            Fix("ZHO", 31.0, 115.0),
            Fix("WXI", 32.0, 116.0)
        };
        var result = SimBriefRoutePlanBuilder.Build(
            Plan(["ZHO", "WXI"], navlog: navlog),
            "CN-APT-0001", "CN-APT-0002", "NAV-V1");

        Assert.IsTrue(result.IsUsable);
        Assert.IsTrue(result.IsComplete);
        Assert.IsFalse(result.NavigationIdentityValidated);
        var route = result.Plan!;
        Assert.AreEqual(2, route.Legs.Count);
        Assert.AreEqual("FIX:ZHO", route.Legs[0].FromFixId);
        Assert.AreEqual("FIX:ZHO#2", route.Legs[0].ToFixId);
        Assert.AreEqual("FIX:WXI", route.Legs[1].ToFixId);
        Assert.AreEqual(3, result.Waypoints.Count);
        Assert.AreEqual(30.0, result.Waypoints[0].Latitude);
        Assert.AreEqual(114.0, result.Waypoints[0].Longitude);
        Assert.IsNull(result.Waypoints[0].CityId);
        Assert.IsNull(result.Waypoints[0].AttributionSource);
        Assert.IsFalse(string.IsNullOrEmpty(RouteCoverageValidator.GetRouteKey(route)));
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(route),
            RouteCoverageValidator.GetRouteKey(route));
    }

    [TestMethod]
    public void BuildNavigationExtractsWaypointsWithoutFabricatingRoutePlan()
    {
        var navlog = new[]
        {
            Fix("AAA", 30.0, 114.0),
            Fix("BBB", 31.0, 115.0)
        };

        var result = SimBriefRoutePlanBuilder.BuildNavigation(
            Plan(["AAA", "W1", "BBB"], navlog: navlog),
            "NAV-V1");

        Assert.IsNull(result.Plan);
        Assert.IsFalse(result.IsUsable);
        Assert.AreEqual(2, result.Waypoints.Count);
        Assert.AreEqual("FIX:AAA", result.Waypoints[0].FixId);
        Assert.AreEqual("FIX:BBB", result.Waypoints[1].FixId);
    }

    [TestMethod]
    public void BuildAttachesRestrictionToExactNavlogLegOnly()
    {
        var navlog = new[]
        {
            Fix("AAA", 30.0, 114.0),
            Fix("BBB", 31.0, 115.0),
            Fix("CCC", 32.0, 116.0)
        };
        var result = SimBriefRoutePlanBuilder.Build(
            Plan(["AAA", "W1", "BBB", "F350", "CCC"], navlog: navlog),
            "CN-APT-0001", "CN-APT-0002", "NAV-V1");

        Assert.IsTrue(result.IsUsable);
        Assert.IsTrue(result.IsComplete);
        var route = result.Plan!;
        Assert.AreEqual(2, route.Legs.Count);
        Assert.IsNull(route.Legs[0].AltitudeBandId);
        Assert.AreEqual("F350", route.Legs[1].AltitudeBandId);
    }

    [TestMethod]
    public void BuildUsesStructuredLegsWithoutNavlogButReportsUnresolvedProcedure()
    {
        var result = SimBriefRoutePlanBuilder.Build(
            Plan(["ZHO", "W1", "WXI"], sid: "TEST1"),
            "CN-APT-0001", "CN-APT-0002", "NAV-V1");

        Assert.IsTrue(result.IsUsable);
        Assert.IsFalse(result.IsComplete);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "ROUTE_PROCEDURE_NOT_EXPANDED"));
        var route = result.Plan!;
        Assert.AreEqual(1, route.Legs.Count);
        Assert.AreEqual("FIX:ZHO", route.Legs[0].FromFixId);
        Assert.AreEqual("FIX:WXI", route.Legs[0].ToFixId);
        Assert.AreEqual(2, result.Waypoints.Count);
    }

    [TestMethod]
    public void BuildAcceptsStructuredLegRestrictionAndTerminalsWithoutNavlog()
    {
        var result = SimBriefRoutePlanBuilder.Build(
            Plan(["AAA", "F350", "BBB", "CCC"]),
            "CN-APT-0001", "CN-APT-0002", "NAV-V1",
            departurePositionId: "DEP-0001", approachPositionId: "APP-0002");

        Assert.IsTrue(result.IsUsable);
        Assert.IsTrue(result.IsComplete);
        var route = result.Plan!;
        Assert.AreEqual("F350", route.Legs[0].AltitudeBandId);
        Assert.AreEqual("DEP-0001", route.DeparturePositionId);
        Assert.AreEqual("APP-0002", route.ApproachPositionId);
    }

    [TestMethod]
    public void BuildRejectsInvalidInputsExplicitly()
    {
        var valid = Plan(["AAA", "BBB"]);
        AssertIssue(SimBriefRoutePlanBuilder.Build(null, "A", "B", "V"), "ROUTE_PLAN_UNAVAILABLE");
        AssertIssue(SimBriefRoutePlanBuilder.Build(valid, null, "B", "V"), "ROUTE_AIRPORTS_INVALID");
        AssertIssue(SimBriefRoutePlanBuilder.Build(valid, "A", "A", "V"), "ROUTE_AIRPORTS_SAME");
        AssertIssue(SimBriefRoutePlanBuilder.Build(valid, "A", "B", null), "ROUTE_NAVIGATION_VERSION_REQUIRED");
        AssertIssue(SimBriefRoutePlanBuilder.Build(valid, "A", "B", "V",
            departurePositionId: "DEP"), "ROUTE_TERMINALS_REQUIRED");
        AssertIssue(SimBriefRoutePlanBuilder.Build(
            new SimBriefPlanResult { Status = SimBriefPlanStatus.Parsed },
            "A", "B", "V"), "ROUTE_POINTS_UNAVAILABLE");
    }

    [TestMethod]
    public void BuildRejectsDisconnectedAndSelfLoopLegs()
    {
        var disconnected = new SimBriefPlanResult
        {
            Status = SimBriefPlanStatus.Parsed,
            RouteAnalysis = new SimBriefRouteParseResult
            {
                IsSyntaxValid = true,
                Legs =
                [
                    Leg("AAA", "BBB"), Leg("CCC", "DDD")
                ]
            }
        };
        AssertIssue(SimBriefRoutePlanBuilder.Build(disconnected, "A", "B", "V"),
            "ROUTE_LEGS_DISCONNECTED");

        var selfLoop = new SimBriefPlanResult
        {
            Status = SimBriefPlanStatus.Parsed,
            RouteAnalysis = new SimBriefRouteParseResult
            {
                IsSyntaxValid = true,
                Legs = [Leg("AAA", "AAA")]
            }
        };
        AssertIssue(SimBriefRoutePlanBuilder.Build(selfLoop, "A", "B", "V"),
            "ROUTE_LEG_SELF_LOOP");
    }

    [TestMethod]
    public void BuildRejectsSinglePointAndIncompleteCoordinates()
    {
        var onePoint = Plan(["AAA"], navlog: [Fix("AAA", 30, 114)]);
        AssertIssue(SimBriefRoutePlanBuilder.Build(onePoint, "A", "B", "V"),
            "ROUTE_POINTS_INSUFFICIENT");

        var partial = Plan(["AAA", "BBB"], navlog:
        [
            Fix("AAA", 30, 114),
            new SimBriefNavlogFix { Identifier = "BBB", LatitudeDegrees = 31 }
        ]);
        var result = SimBriefRoutePlanBuilder.Build(partial, "A", "B", "V");
        Assert.IsTrue(result.IsUsable);
        Assert.IsFalse(result.IsComplete);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "ROUTE_COORDINATE_INCOMPLETE"));
        Assert.IsNull(result.Waypoints[1].Latitude);
        Assert.IsNull(result.Waypoints[1].Longitude);
    }

    private static void AssertIssue(RoutePlanBuildResult result, string code)
    {
        Assert.IsTrue(result.Issues.Any(i => i.Code == code),
            $"expected {code}, got {string.Join(",", result.Issues.Select(i => i.Code))}");
    }

    private static SimBriefNavlogFix Fix(string id, double lat, double lon) => new()
    {
        Identifier = id,
        LatitudeDegrees = lat,
        LongitudeDegrees = lon
    };

    private static SimBriefRouteLeg Leg(string from, string to) => new()
    {
        From = new SimBriefRoutePoint { Identifier = from, Kind = SimBriefRoutePointKind.Fix },
        To = new SimBriefRoutePoint { Identifier = to, Kind = SimBriefRoutePointKind.Fix },
        IsDirect = true
    };
}
