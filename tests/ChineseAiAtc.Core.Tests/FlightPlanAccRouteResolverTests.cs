using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// R17.04 offline remainder: ACC handoff follows the flight-plan route.
// Synthetic trusted waypoint attribution only; no real navigation data,
// no COM, no MSFS.
[TestClass]
public sealed class FlightPlanAccRouteResolverTests
{
    private const string Source = "synthetic-trusted-attribution";

    private static FrequencyPlan LoadPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));

    // Changsha -> Wuhan -> Zhengzhou -> Shijiazhuang -> Beijing, direct chain.
    private static (RoutePlan Route, RouteWaypointClaim[] Waypoints) DirectRoute() =>
    (
        new RoutePlan("CN-APT-0035", "CN-APT-0017", "SIM-NAV-1",
            new[]
            {
                new RouteLeg("FIX-CS", "FIX-WH"),
                new RouteLeg("FIX-WH", "FIX-ZZ"),
                new RouteLeg("FIX-ZZ", "FIX-SJZ"),
                new RouteLeg("FIX-SJZ", "FIX-BJ"),
                new RouteLeg("FIX-BJ", "FIX-BJ-APP")
            }),
        new[]
        {
            new RouteWaypointClaim("FIX-CS", "CN-CITY-0082", 28.19, 112.98, Source),
            new RouteWaypointClaim("FIX-WH", "CN-CITY-0069", 30.78, 114.21, Source),
            new RouteWaypointClaim("FIX-ZZ", "CN-CITY-0083", 34.52, 113.84, Source),
            new RouteWaypointClaim("FIX-SJZ", "CN-CITY-0062", 38.28, 114.70, Source),
            new RouteWaypointClaim("FIX-BJ", "CN-CITY-0005", 40.08, 116.58, Source),
            new RouteWaypointClaim("FIX-BJ-APP", "CN-CITY-0005", 40.08, 116.58, Source)
        }
    );

    private static void AssertBlockedWith(FlightPlanAccRouteResolution result, string code)
    {
        Assert.IsFalse(result.IsReady);
        Assert.AreEqual(0, result.SectorChain.Count, "Partial chain must not be publishable.");
        Assert.IsTrue(
            result.Issues.Any(issue => issue.Code == code),
            $"Expected {code}, got: {string.Join(", ", result.Issues.Select(i => i.Code))}");
        Assert.IsTrue(result.Issues.All(issue => !string.IsNullOrWhiteSpace(issue.Reason)));
    }

    [TestMethod]
    public void ChangshaToBeijing_DirectCityChain_NotViaGuangzhou()
    {
        var (route, waypoints) = DirectRoute();
        var result = FlightPlanAccRouteResolver.Resolve(LoadPlan(), route, waypoints);

        Assert.IsTrue(result.IsReady,
            string.Join("; ", result.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        CollectionAssert.AreEqual(
            new[] { "长沙", "武汉", "郑州", "石家庄", "北京" },
            result.SectorChain.Select(l => l.CityName).ToArray());
        CollectionAssert.AreEqual(
            new[] { 132.925m, 132.750m, 133.075m, 134.225m, 134.650m },
            result.SectorChain.Select(l => l.FrequencyMHz).ToArray());
        Assert.IsFalse(result.SectorChain.Any(l => l.CityName == "广州"));
        // Formal resolver reuse: full airport chain + derived ACC handoffs.
        Assert.IsNotNull(result.FormalResolution);
        Assert.IsTrue(result.FormalResolution!.IsReady);
        Assert.AreEqual(5, result.Claims.Count);
    }

    [TestMethod]
    public void UnknownOrUntrustedWaypointAttribution_FailsClosed()
    {
        var (route, waypoints) = DirectRoute();

        var unknownCity = waypoints.ToArray();
        unknownCity[1] = unknownCity[1] with { CityId = "CN-CITY-NO-SUCH" };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), route, unknownCity),
            "WAYPOINT_CITY_UNKNOWN");

        var noAttribution = waypoints.ToArray();
        noAttribution[2] = noAttribution[2] with { CityId = null, Latitude = null, Longitude = null };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), route, noAttribution),
            "WAYPOINT_CITY_UNKNOWN");

        var untrusted = waypoints.ToArray();
        untrusted[1] = untrusted[1] with { AttributionSource = null };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), route, untrusted),
            "WAYPOINT_ATTRIBUTION_UNTRUSTED");
    }

    [TestMethod]
    public void ConflictingWaypointAttribution_IsRejected()
    {
        var (route, waypoints) = DirectRoute();
        // Same fix appears twice with different cities (route revisits FIX-WH).
        var loopRoute = new RoutePlan("CN-APT-0035", "CN-APT-0017", "SIM-NAV-1",
            new[]
            {
                new RouteLeg("FIX-CS", "FIX-WH"),
                new RouteLeg("FIX-WH", "FIX-ZZ"),
                new RouteLeg("FIX-ZZ", "FIX-WH"),
                new RouteLeg("FIX-WH", "FIX-BJ"),
                new RouteLeg("FIX-BJ", "FIX-BJ-APP")
            });
        var conflictWaypoints = new[]
        {
            waypoints[0], waypoints[1], waypoints[2],
            waypoints[1] with { CityId = "CN-CITY-0083" },
            waypoints[4], waypoints[5]
        };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), loopRoute, conflictWaypoints),
            "WAYPOINT_CITY_CONFLICT");
    }

    [TestMethod]
    public void SectorReentryLoop_IsRejected()
    {
        var (_, waypoints) = DirectRoute();
        var loopRoute = new RoutePlan("CN-APT-0035", "CN-APT-0017", "SIM-NAV-1",
            new[]
            {
                new RouteLeg("FIX-CS", "FIX-WH"),
                new RouteLeg("FIX-WH", "FIX-ZZ"),
                new RouteLeg("FIX-ZZ", "FIX-WH2"),
                new RouteLeg("FIX-WH2", "FIX-BJ"),
                new RouteLeg("FIX-BJ", "FIX-BJ-APP")
            });
        var loopWaypoints = new[]
        {
            waypoints[0], waypoints[1], waypoints[2],
            new RouteWaypointClaim("FIX-WH2", "CN-CITY-0069", 30.78, 114.21, Source),
            waypoints[4], waypoints[5]
        };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), loopRoute, loopWaypoints),
            "SECTOR_REENTRY_LOOP");
    }

    [TestMethod]
    public void HubDetourViaGuangzhou_IsRejectedByGeographicProgress()
    {
        var detourRoute = new RoutePlan("CN-APT-0035", "CN-APT-0017", "SIM-NAV-1",
            new[]
            {
                new RouteLeg("FIX-CS", "FIX-GZ"),
                new RouteLeg("FIX-GZ", "FIX-BJ"),
                new RouteLeg("FIX-BJ", "FIX-BJ-APP")
            });
        var detourWaypoints = new[]
        {
            new RouteWaypointClaim("FIX-CS", "CN-CITY-0082", 28.19, 112.98, Source),
            new RouteWaypointClaim("FIX-GZ", "CN-CITY-0022", 23.39, 113.30, Source),
            new RouteWaypointClaim("FIX-BJ", "CN-CITY-0005", 40.08, 116.58, Source),
            new RouteWaypointClaim("FIX-BJ-APP", "CN-CITY-0005", 40.08, 116.58, Source)
        };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), detourRoute, detourWaypoints),
            "ROUTE_DETOUR");
    }

    [TestMethod]
    public void CoordinateAnchors_ResolveUniquely_AmbiguousOrOutsideFailsClosed()
    {
        var (route, waypoints) = DirectRoute();
        var anchors = new[]
        {
            new CityAccAnchor("CN-CITY-0082", 28.19, 112.98, 80),
            new CityAccAnchor("CN-CITY-0069", 30.78, 114.21, 80),
            new CityAccAnchor("CN-CITY-0083", 34.52, 113.84, 80),
            new CityAccAnchor("CN-CITY-0062", 38.28, 114.70, 80),
            new CityAccAnchor("CN-CITY-0005", 40.08, 116.58, 80)
        };
        var coordinateOnly = waypoints.Select(w => w with { CityId = null }).ToArray();
        var resolved = FlightPlanAccRouteResolver.Resolve(
            LoadPlan(), route, coordinateOnly, anchors);
        Assert.IsTrue(resolved.IsReady,
            string.Join("; ", resolved.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        Assert.AreEqual("长沙", resolved.SectorChain[0].CityName);

        var ambiguousAnchors = anchors
            .Append(new CityAccAnchor("CN-CITY-0022", 30.78, 114.21, 80)).ToArray();
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), route, coordinateOnly, ambiguousAnchors),
            "WAYPOINT_CITY_CONFLICT");

        var outside = coordinateOnly.ToArray();
        outside[1] = outside[1] with { Latitude = 20.0, Longitude = 100.0 };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), route, outside, anchors),
            "WAYPOINT_CITY_UNKNOWN");
    }

    [TestMethod]
    public void MultiSectorRoute_DefaultsToPrimaryAndMarksBasis()
    {
        var (route, waypoints) = DirectRoute();
        var plan = LoadPlan();
        var result = FlightPlanAccRouteResolver.Resolve(plan, route, waypoints);

        Assert.IsTrue(result.IsReady,
            string.Join("; ", result.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        Assert.AreEqual(5, result.SectorChain.Count);
        foreach (var leg in result.SectorChain)
        {
            Assert.AreEqual($"ACC-{leg.CityId}", leg.SectorId);
            Assert.IsTrue(leg.UsedDefaultPrimarySector);
            Assert.IsNotNull(leg.SelectionBasis);
            Assert.IsTrue(leg.SelectionBasis!.Contains("默认主扇区"));
        }
        Assert.AreEqual(plan.Cities.Count(c => c.AccSectors.Count == 4), 7);
    }

    [TestMethod]
    public void MultiSectorRoute_ExplicitSecondaryClaimIsHonored()
    {
        var (route, waypoints) = DirectRoute();
        var secondary = "ACC-CN-CITY-0069-S2";
        var claims = new string?[] { null, secondary, null, null, null };
        var result = FlightPlanAccRouteResolver.Resolve(
            LoadPlan(), route, waypoints, sectorClaims: claims);

        Assert.IsTrue(result.IsReady,
            string.Join("; ", result.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        Assert.AreEqual("ACC-CN-CITY-0082", result.SectorChain[0].SectorId);
        Assert.IsTrue(result.SectorChain[0].UsedDefaultPrimarySector);
        Assert.AreEqual(secondary, result.SectorChain[1].SectorId);
        Assert.IsFalse(result.SectorChain[1].UsedDefaultPrimarySector);
        Assert.IsTrue(result.SectorChain[1].SelectionBasis!.Contains("显式声明"));
        Assert.IsTrue(result.FormalResolution!.IsReady);
    }

    [TestMethod]
    public void MultiSectorRoute_InvalidClaimsAndDisabledPrimaryFailClosed()
    {
        var (route, waypoints) = DirectRoute();

        var wrongCity = new string?[] { "ACC-CN-CITY-0069", null, null, null, null };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), route, waypoints, sectorClaims: wrongCity),
            "ACC_SECTOR_NOT_IN_CITY");

        var unknown = new string?[] { "ACC-CN-CITY-9999", null, null, null, null };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), route, waypoints, sectorClaims: unknown),
            "ACC_SECTOR_UNKNOWN");

        var mismatch = new string?[] { null, null };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(LoadPlan(), route, waypoints, sectorClaims: mismatch),
            "ACC_SECTOR_CLAIM_COUNT_MISMATCH");

        var disabledSecondaryPlan = LoadPlan();
        var secondaryCity = disabledSecondaryPlan.Cities.Single(c => c.Id == "CN-CITY-0082");
        var secondaryIndex = secondaryCity.AccSectors.FindIndex(s => s.Id == "ACC-CN-CITY-0082-S2");
        secondaryCity.AccSectors[secondaryIndex] =
            secondaryCity.AccSectors[secondaryIndex] with { Enabled = false };
        var explicitDisabled = new string?[] { "ACC-CN-CITY-0082-S2", null, null, null, null };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(disabledSecondaryPlan, route, waypoints, sectorClaims: explicitDisabled),
            "ACC_SECTOR_DISABLED");

        var disabledPrimaryPlan = LoadPlan();
        var primaryCity = disabledPrimaryPlan.Cities.Single(c => c.Id == "CN-CITY-0082");
        var primary = primaryCity.AccSectors.Single(s => s.Id == "ACC-CN-CITY-0082");
        primaryCity.AccSectors[primaryCity.AccSectors.IndexOf(primary)] = primary with { Enabled = false };
        AssertBlockedWith(
            FlightPlanAccRouteResolver.Resolve(disabledPrimaryPlan, route, waypoints),
            "ACC_PRIMARY_SECTOR_DISABLED");
    }

    [TestMethod]
    public void AccFrequencies_RespectMultiSectorReuseAndAdjacencyConstraints()
    {
        var plan = LoadPlan();
        var sectors = plan.Cities.SelectMany(c => c.AccSectors).ToArray();
        Assert.AreEqual(548, sectors.Length);
        Assert.IsTrue(sectors.Select(s => s.Frequency.FrequencyMHz).Distinct().Count() < sectors.Length);
        Assert.AreEqual(548, sectors.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(267, plan.Cities
            .Select(c => c.AccSectors.Single(s => s.Id == $"ACC-{c.Id}").Frequency.FrequencyMHz)
            .Distinct().Count());
    }
}
