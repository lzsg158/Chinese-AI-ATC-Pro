using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// PC-07: long-leg subdivision at ACC responsibility changes plus the
// full-plan sector coverage audit. Synthetic geometry only; no real
// navigation data, COM or MSFS.
[TestClass]
public sealed class AccSectorCoveragePc07Tests
{
    private const string Source = "synthetic-trusted-attribution";

    // Three cities in a line ~222 km apart along the equator-ish parallel.
    private static CityAccAnchor[] Anchors() => new[]
    {
        new CityAccAnchor("CITY-A", 30.0, 110.0, 600),
        new CityAccAnchor("CITY-B", 30.0, 112.3, 600),
        new CityAccAnchor("CITY-C", 30.0, 114.6, 600)
    };

    private static RoutePlan Route(params (string From, string To)[] legs) =>
        new("APT-1", "APT-2", "SIM-NAV-1",
            legs.Select(l => new RouteLeg(l.From, l.To)).ToArray());

    private static RouteWaypointClaim Fix(string id, double lat, double lon, string? city = null) =>
        new(id, city, lat, lon, Source);

    [TestMethod]
    public void LongLegCrossingMiddleCity_SplitsWithHandoffChain()
    {
        // One ~444 km leg A -> C passing straight over B: previously the
        // whole leg stayed with A's sector and B never appeared.
        var result = AccRouteLegSubdivider.Subdivide(
            Route(("FIX-A", "FIX-C")),
            new[] { Fix("FIX-A", 30.0, 110.0), Fix("FIX-C", 30.0, 114.6) },
            Anchors(), Source);

        Assert.IsTrue(result.IsReady,
            string.Join("; ", result.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        Assert.AreEqual(3, result.Route!.Legs.Count);
        CollectionAssert.AreEqual(
            new[] { "CITY-A", "CITY-B", "CITY-C" },
            result.Waypoints.Take(3).Select(w => w.CityId).ToArray());
        Assert.AreEqual(2, result.Handoffs.Count);
        Assert.AreEqual("CITY-A", result.Handoffs[0].FromCityId);
        Assert.AreEqual("CITY-B", result.Handoffs[0].ToCityId);
        Assert.AreEqual("CITY-C", result.Handoffs[1].ToCityId);
        // Expanded chain is connected and handoff fixes are the leg joints.
        for (var i = 1; i < result.Route.Legs.Count; i++)
            Assert.AreEqual(result.Route.Legs[i - 1].ToFixId, result.Route.Legs[i].FromFixId);
        Assert.AreEqual(result.Handoffs[0].FixId, result.Route.Legs[1].FromFixId);
        Assert.IsTrue(result.Handoffs.All(h =>
            h.DistanceFromLegStartKm > 0 && h.DistanceFromLegStartKm < 500));
    }

    [TestMethod]
    public void ShortLegWithinOneCity_NotSplit()
    {
        var result = AccRouteLegSubdivider.Subdivide(
            Route(("FIX-A", "FIX-A2")),
            new[] { Fix("FIX-A", 30.0, 110.0), Fix("FIX-A2", 30.0, 110.3) },
            Anchors(), Source);

        Assert.IsTrue(result.IsReady);
        Assert.AreEqual(1, result.Route!.Legs.Count);
        Assert.AreEqual(0, result.Handoffs.Count);
        Assert.AreEqual("CITY-A", result.Waypoints[0].CityId);
    }

    [TestMethod]
    public void SubdividedChain_ResolvesThroughExistingResolver()
    {
        // Real formal plan: one direct Changsha -> Beijing leg subdivided
        // through Wuhan / Zhengzhou / Shijiazhuang, then resolved by the
        // existing resolver unchanged.
        var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));
        var anchors = new[]
        {
            new CityAccAnchor("CN-CITY-0082", 28.19, 112.98, 600),
            new CityAccAnchor("CN-CITY-0069", 30.78, 114.21, 600),
            new CityAccAnchor("CN-CITY-0083", 34.52, 113.84, 600),
            new CityAccAnchor("CN-CITY-0062", 38.28, 114.70, 600),
            new CityAccAnchor("CN-CITY-0005", 40.08, 116.58, 600)
        };
        var subdivision = AccRouteLegSubdivider.Subdivide(
            new RoutePlan("CN-APT-0035", "CN-APT-0017", "SIM-NAV-1",
                new[] { new RouteLeg("FIX-CS", "FIX-BJ") }),
            new[] { Fix("FIX-CS", 28.19, 112.98), Fix("FIX-BJ", 40.08, 116.58) },
            anchors, Source);
        Assert.IsTrue(subdivision.IsReady,
            string.Join("; ", subdivision.Issues.Select(i => $"{i.Code}: {i.Reason}")));

        var resolution = FlightPlanAccRouteResolver.Resolve(
            plan, subdivision.Route, subdivision.Waypoints);

        Assert.IsTrue(resolution.IsReady,
            string.Join("; ", resolution.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        CollectionAssert.AreEqual(
            new[]
            {
                "ACC-CN-CITY-0082", "ACC-CN-CITY-0069", "ACC-CN-CITY-0083",
                "ACC-CN-CITY-0062", "ACC-CN-CITY-0005"
            },
            resolution.SectorChain.Select(l => l.SectorId).ToArray());
    }

    [TestMethod]
    public void SampleOnEquidistantBoundary_DefersHandoffNotGuesses()
    {
        // A sample lands exactly midway between CITY-A and CITY-B. The
        // crossing is not guessed: responsibility stays with CITY-A until
        // the first unambiguous CITY-B sample.
        var result = AccRouteLegSubdivider.Subdivide(
            Route(("FIX-A", "FIX-B")),
            new[] { Fix("FIX-A", 30.0, 109.885), Fix("FIX-B", 30.0, 112.415) },
            Anchors(), Source);

        Assert.IsTrue(result.IsReady,
            string.Join("; ", result.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        Assert.AreEqual(1, result.Handoffs.Count);
        Assert.AreEqual("CITY-A", result.Handoffs[0].FromCityId);
        Assert.AreEqual("CITY-B", result.Handoffs[0].ToCityId);
    }

    [TestMethod]
    public void InvalidInputs_FailClosed()
    {
        var route = Route(("FIX-A", "FIX-C"));
        var good = new[] { Fix("FIX-A", 30.0, 110.0), Fix("FIX-C", 30.0, 114.6) };

        // NaN / out-of-range / missing coordinates.
        foreach (var bad in new[]
        {
            new[] { Fix("FIX-A", double.NaN, 110.0), good[1] },
            new[] { Fix("FIX-A", 91.0, 110.0), good[1] },
            new[] { Fix("FIX-A", 30.0, double.PositiveInfinity), good[1] },
            new[] { new RouteWaypointClaim("FIX-A", null, null, 110.0, Source), good[1] }
        })
        {
            var result = AccRouteLegSubdivider.Subdivide(route, bad, Anchors(), Source);
            Assert.IsFalse(result.IsReady);
            Assert.IsNull(result.Route);
            Assert.IsTrue(result.Issues.Any(i => i.Code == "AUTO_WAYPOINT_COORDINATE_MISSING"));
        }

        // Empty / null anchors, duplicate city anchor, NaN radius.
        Assert.IsFalse(AccRouteLegSubdivider.Subdivide(
            route, good, Array.Empty<CityAccAnchor>(), Source).IsReady);
        Assert.IsFalse(AccRouteLegSubdivider.Subdivide(
            route, good, null, Source).IsReady);
        var duplicate = Anchors().Append(new CityAccAnchor("CITY-A", 31.0, 111.0, 600)).ToArray();
        Assert.IsTrue(AccRouteLegSubdivider.Subdivide(route, good, duplicate, Source)
            .Issues.Any(i => i.Code == "INVALID_CITY_ANCHOR"));
        var nanRadius = new[] { new CityAccAnchor("CITY-A", 30.0, 110.0, double.NaN) };
        Assert.IsFalse(AccRouteLegSubdivider.Subdivide(route, good, nanRadius, Source).IsReady);

        // Spacing beyond the 50 km cap or non-finite.
        foreach (var spacing in new[] { 0.0, -1.0, 50.1, double.NaN, double.PositiveInfinity })
        {
            Assert.IsTrue(AccRouteLegSubdivider.Subdivide(
                route, good, Anchors(), Source, sampleSpacingKm: spacing)
                .Issues.Any(i => i.Code == "AUTO_SUBDIVIDE_SPACING_INVALID"), $"spacing {spacing}");
        }

        // Null route / waypoint count mismatch / conflicting prior attribution.
        Assert.IsFalse(AccRouteLegSubdivider.Subdivide(null, good, Anchors(), Source).IsReady);
        Assert.IsFalse(AccRouteLegSubdivider.Subdivide(
            route, new[] { good[0] }, Anchors(), Source).IsReady);
        var conflict = new[] { Fix("FIX-A", 30.0, 110.0, "CITY-C"), good[1] };
        Assert.IsTrue(AccRouteLegSubdivider.Subdivide(route, conflict, Anchors(), Source)
            .Issues.Any(i => i.Code == "AUTO_WAYPOINT_CITY_CONFLICT"));
    }

    [TestMethod]
    public void EquidistantAndOverDistanceSamples_FailClosed()
    {
        // Midpoint exactly between A and B anchors: ambiguous, not guessed.
        var equidistant = AccRouteLegSubdivider.Subdivide(
            Route(("FIX-M", "FIX-M2")),
            new[] { Fix("FIX-M", 30.0, 111.15), Fix("FIX-M2", 30.0, 111.16) },
            Anchors(), Source);
        Assert.IsFalse(equidistant.IsReady);
        Assert.IsTrue(equidistant.Issues.Any(i => i.Code == "AUTO_WAYPOINT_CITY_AMBIGUOUS"));

        // Far from every anchor (radius 600 km): unknown, not guessed.
        var far = AccRouteLegSubdivider.Subdivide(
            Route(("FIX-F", "FIX-F2")),
            new[] { Fix("FIX-F", 20.0, 100.0), Fix("FIX-F2", 20.0, 100.2) },
            Anchors(), Source);
        Assert.IsFalse(far.IsReady);
        Assert.IsTrue(far.Issues.Any(i => i.Code == "AUTO_WAYPOINT_CITY_UNKNOWN"));

        // Long leg whose middle leaves every anchor radius.
        var sparse = new[]
        {
            new CityAccAnchor("CITY-A", 30.0, 110.0, 150),
            new CityAccAnchor("CITY-C", 30.0, 114.6, 150)
        };
        var middle = AccRouteLegSubdivider.Subdivide(
            Route(("FIX-A", "FIX-C")),
            new[] { Fix("FIX-A", 30.0, 110.0), Fix("FIX-C", 30.0, 114.6) },
            sparse, Source);
        Assert.IsFalse(middle.IsReady);
        Assert.IsTrue(middle.Issues.Any(i => i.Code == "AUTO_WAYPOINT_CITY_UNKNOWN"));
    }

    // ---- Coverage audit ----

    private static FrequencyAssignment Freq(decimal mhz, bool enabled = true) => new()
    {
        FrequencyMHz = mhz, SpacingKHz = 25m, Enabled = enabled, RadioUnit = RadioUnit.COM1
    };

    private static FrequencyAccSector Sector(
        string id, decimal mhz, bool enabled = true, bool freqEnabled = true,
        params string[] adjacent) => new()
    {
        Id = id, Name = id, Enabled = enabled,
        Frequency = Freq(mhz, freqEnabled),
        AdjacentSectorIds = adjacent.ToList()
    };

    private static FrequencyCity City(string id, params FrequencyAccSector[] sectors) => new()
    {
        Id = id, Name = id, RegionId = "REGION-1", AccSectors = sectors.ToList()
    };

    private static FrequencyAirport Airport(string id, string cityId, string? recordId = null) => new()
    {
        Id = id, Name = id, CityId = cityId,
        AirportRecordId = recordId ?? $"REC-{id}"
    };

    private static FrequencyPlan SyntheticPlan() => new()
    {
        PlanId = "synthetic", PlanVersion = "1",
        Regions = new() { new FrequencyRegion { Id = "REGION-1", Name = "R" } },
        Cities = new()
        {
            City("CITY-A", Sector("ACC-CITY-A", 120.100m)),
            City("CITY-B", Sector("ACC-CITY-B", 121.100m)),
            City("CITY-C", Sector("ACC-CITY-C", 122.100m))
        },
        Airports = new()
        {
            Airport("APT-1", "CITY-A"), Airport("APT-2", "CITY-C")
        }
    };

    [TestMethod]
    public void Audit_CompleteSyntheticPlan_NoErrors()
    {
        var report = AccSectorCoverageAuditor.Audit(SyntheticPlan());
        Assert.IsTrue(report.IsComplete,
            string.Join("; ", report.Issues.Select(i => $"{i.Code}: {i.Message}")));
        Assert.AreEqual(3, report.CityCount);
        Assert.AreEqual(2, report.AirportCount);
        Assert.AreEqual(3, report.UsableSectorCount);
        Assert.AreEqual(3, report.CitiesWithUsableSectorCount);
        Assert.AreEqual(2, report.AirportsWithKnownCityCount);
    }

    [TestMethod]
    public void Audit_ReportsEveryGapKindDeterministically()
    {
        var plan = SyntheticPlan();
        plan.Cities.Add(City("CITY-NONE"));                                   // no sector
        plan.Cities.Add(City("CITY-DISABLED",                                 // primary disabled
            Sector("ACC-CITY-DISABLED", 123.100m, enabled: false),
            Sector("ACC-CITY-DISABLED-S2", 123.200m)));
        plan.Cities.Add(City("CITY-NOPRIMARY",                                // multi, no primary
            Sector("ACC-CITY-NOPRIMARY-S2", 124.100m),
            Sector("ACC-CITY-NOPRIMARY-S3", 124.200m)));
        plan.Cities.Add(City("CITY-BADFREQ",                                  // invalid frequency
            Sector("ACC-CITY-BADFREQ", 999.000m)));
        plan.Cities.Add(City("CITY-CONFLICT",                                 // same-city freq conflict
            Sector("ACC-CITY-CONFLICT", 125.100m),
            Sector("ACC-CITY-CONFLICT-S2", 125.100m)));
        plan.Cities.Add(City("CITY-ADJ",                                      // adjacent freq conflict
            Sector("ACC-CITY-ADJ", 120.100m, adjacent: new[] { "ACC-CITY-A" })));
        plan.Airports.Add(Airport("APT-ORPHAN", "CITY-GHOST"));               // unknown city
        plan.Airports.Add(Airport("APT-NOSECTOR", "CITY-NONE"));              // city w/o sector
        plan.Airports.Add(Airport("APT-NORECORD", "CITY-A", recordId: ""));   // missing record id

        var report = AccSectorCoverageAuditor.Audit(plan);
        var codes = report.Issues.Select(i => i.Code).ToHashSet();

        Assert.IsFalse(report.IsComplete);
        foreach (var code in new[]
        {
            "CITY_NO_ACC_SECTOR", "PRIMARY_SECTOR_DISABLED", "SECTOR_DISABLED",
            "PRIMARY_SECTOR_MISSING", "SECTOR_FREQUENCY_INVALID",
            "CITY_NO_USABLE_ACC_SECTOR", "FREQUENCY_CONFLICT_SAME_CITY",
            "FREQUENCY_CONFLICT_ADJACENT", "AIRPORT_CITY_UNKNOWN",
            "AIRPORT_CITY_NO_USABLE_SECTOR", "AIRPORT_RECORD_ID_MISSING"
        })
        {
            Assert.IsTrue(codes.Contains(code),
                $"missing {code}; got {string.Join(",", codes.Order())}");
        }
        // Deterministic ordering: auditing twice yields identical sequences.
        var again = AccSectorCoverageAuditor.Audit(plan);
        CollectionAssert.AreEqual(
            report.Issues.Select(i => (i.Code, i.CityId, i.AirportId, i.SectorId)).ToArray(),
            again.Issues.Select(i => (i.Code, i.CityId, i.AirportId, i.SectorId)).ToArray());
        var sorted = report.Issues.OrderBy(i => i.Code, StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(sorted, report.Issues.ToArray());
    }

    [TestMethod]
    public void Audit_NullAndEmptyPlan_FailClosed()
    {
        var nullReport = AccSectorCoverageAuditor.Audit(null);
        Assert.IsFalse(nullReport.IsComplete);
        Assert.IsTrue(nullReport.Issues.Any(i => i.Code == "PLAN_REQUIRED"));

        var empty = AccSectorCoverageAuditor.Audit(new FrequencyPlan());
        Assert.AreEqual(0, empty.CityCount);
        Assert.AreEqual(0, empty.AirportCount);
    }

    [TestMethod]
    public void Audit_RealFrequencyPlan_FullTraversal()
    {
        var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));
        var report = AccSectorCoverageAuditor.Audit(plan);

        Assert.AreEqual(plan.Cities.Count, report.CityCount);
        Assert.AreEqual(plan.Airports.Count, report.AirportCount);
        Assert.AreEqual(plan.Cities.Sum(c => c.AccSectors.Count), report.SectorCount);
        Assert.AreEqual(report.CityCount, report.CitiesWithUsableSectorCount);
        Assert.AreEqual(report.AirportCount, report.AirportsWithKnownCityCount);
        Assert.IsTrue(report.IsComplete,
            string.Join("; ", report.Issues.Take(10).Select(i => $"{i.Code}: {i.Message}")));
    }
}
