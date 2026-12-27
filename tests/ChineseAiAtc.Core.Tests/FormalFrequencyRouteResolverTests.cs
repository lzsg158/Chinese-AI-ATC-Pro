using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// R17.04 offline sub-scope only: formal plan 0.6.0 data, synthetic fix ids,
// no real COM and no MSFS evidence.
[TestClass]
public sealed class FormalFrequencyRouteResolverTests
{
    private const string Origin = "CN-APT-0001";
    private const string Destination = "CN-APT-0029";
    private const string OriginAcc = "ACC-CN-CITY-SVC-0001";
    private const string DestinationAcc = "ACC-CN-CITY-0010";

    private static FrequencyPlan LoadPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));

    private static RoutePlan Route(int legCount = 2) =>
        new(Origin, Destination, "SIM-NAV-1",
            Enumerable.Range(0, legCount)
                .Select(i => new RouteLeg($"FIX-{i}", $"FIX-{i + 1}"))
                .ToArray());

    private static FormalRouteSegmentClaim[] Claims(params string[] positionIds) =>
        positionIds.Select((id, i) => new FormalRouteSegmentClaim(i, id)).ToArray();

    private static void AssertBlockedWith(FormalRouteResolution result, string code)
    {
        Assert.IsFalse(result.IsReady);
        Assert.AreEqual(0, result.Segments.Count, "Partial resolution must not be publishable.");
        Assert.AreEqual(0, result.Handoffs.Count);
        Assert.IsTrue(
            result.Issues.Any(issue => issue.Code == code),
            $"Expected {code}, got: {string.Join(", ", result.Issues.Select(i => i.Code))}");
        Assert.IsTrue(result.Issues.All(issue => !string.IsNullOrWhiteSpace(issue.Reason)));
    }

    [TestMethod]
    public void FormalPlan_ResolvesAirportTerminalAccChainWithCombinedApronGround()
    {
        var result = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), Route(), Claims(OriginAcc, DestinationAcc));

        Assert.IsTrue(result.IsReady,
            string.Join("; ", result.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        Assert.AreEqual("0.6.0", result.PlanVersion);
        Assert.AreEqual(11, result.Segments.Count);
        CollectionAssert.AreEqual(
            new[]
            {
                AtcStation.ClearanceDelivery, AtcStation.Apron, AtcStation.Ground,
                AtcStation.Tower, AtcStation.Departure, AtcStation.Center,
                AtcStation.Center, AtcStation.Approach, AtcStation.Tower,
                AtcStation.Ground, AtcStation.Apron
            },
            result.Segments.Select(s => s.Station).ToArray());

        var enroute = result.Segments.Where(s => s.Kind == FormalRouteSegmentKind.Enroute).ToArray();
        Assert.AreEqual(131.925m, enroute[0].FrequencyMHz);
        Assert.AreEqual(133.150m, enroute[1].FrequencyMHz);
        Assert.AreEqual(0, enroute[0].LegIndex);
        Assert.AreEqual(1, enroute[1].LegIndex);

        // APRON/GND combined group: same channel, logical handoff, no retune.
        var apron = result.Segments[1];
        var ground = result.Segments[2];
        Assert.AreEqual(apron.FrequencyMHz, ground.FrequencyMHz);
        Assert.IsTrue(apron.IsCombinedPosition);
        Assert.IsFalse(ground.RequiresRetuneFromPrevious);
        var combined = result.Handoffs.Single(h =>
            h.FromPositionId == apron.PositionId && h.ToPositionId == ground.PositionId);
        Assert.IsTrue(combined.IsCombinedApronGroundHandoff);
        Assert.IsFalse(combined.RequiresRetune);
        Assert.AreEqual("HO-APT-0001-APRON-GND", combined.HandoffRouteId);

        Assert.AreEqual(10, result.Handoffs.Count);
        Assert.IsTrue(result.Handoffs
            .Where(h => !h.IsCombinedApronGroundHandoff)
            .All(h => h.RequiresRetune));
    }

    [TestMethod]
    public void SameAccAcrossAdjacentLegs_KeepsSegmentsWithoutHandoffOrRetune()
    {
        var result = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), Route(3), Claims(OriginAcc, OriginAcc, DestinationAcc));

        Assert.IsTrue(result.IsReady,
            string.Join("; ", result.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        var enroute = result.Segments.Where(s => s.Kind == FormalRouteSegmentKind.Enroute).ToArray();
        Assert.AreEqual(3, enroute.Length);
        Assert.IsFalse(enroute[1].RequiresRetuneFromPrevious);
        Assert.IsFalse(result.Handoffs.Any(h =>
            h.FromPositionId == OriginAcc && h.ToPositionId == OriginAcc));
    }

    [TestMethod]
    public void MissingLegClaim_ReportsMissingSegmentWithLegIndex()
    {
        var result = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), Route(3),
            new FormalRouteSegmentClaim[]
            {
                new(0, OriginAcc), new(2, DestinationAcc)
            });

        AssertBlockedWith(result, "MISSING_SEGMENT");
        Assert.AreEqual(1, result.Issues.Single(i => i.Code == "MISSING_SEGMENT").LegIndex);
    }

    [TestMethod]
    public void UnknownWrongKindAndDuplicateClaims_AreReportedPerLeg()
    {
        var unknown = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), Route(), Claims("ACC-NO-SUCH-SECTOR", DestinationAcc));
        AssertBlockedWith(unknown, "UNKNOWN_POSITION");
        Assert.AreEqual(0, unknown.Issues.Single(i => i.Code == "UNKNOWN_POSITION").LegIndex);

        var wrongKind = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), Route(), Claims($"POS-{Origin}-DEP", DestinationAcc));
        AssertBlockedWith(wrongKind, "WRONG_STATION_KIND");

        var duplicate = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), Route(),
            new FormalRouteSegmentClaim[]
            {
                new(0, OriginAcc), new(0, DestinationAcc), new(1, DestinationAcc)
            });
        AssertBlockedWith(duplicate, "DUPLICATE_CLAIM");

        var outOfRange = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), Route(),
            new FormalRouteSegmentClaim[]
            {
                new(0, OriginAcc), new(1, DestinationAcc), new(9, DestinationAcc)
            });
        AssertBlockedWith(outOfRange, "OUT_OF_RANGE");
    }

    [TestMethod]
    public void ClaimWithoutFormalHandoffEdge_IsBlockedNotGuessed()
    {
        // Departure seat only hands off to its own city ACC in the formal plan.
        var result = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), Route(1), Claims(DestinationAcc));

        AssertBlockedWith(result, "MISSING_HANDOFF_EDGE");
    }

    [TestMethod]
    public void UnknownAirportAndTerminalMismatch_AreReported()
    {
        var unknownAirport = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(),
            new RoutePlan("CN-APT-9999", Destination, "SIM-NAV-1",
                new[] { new RouteLeg("FIX-0", "FIX-1") }),
            Claims(OriginAcc));
        AssertBlockedWith(unknownAirport, "UNKNOWN_AIRPORT");

        var route = Route() with { DeparturePositionId = "POS-WRONG-DEP", ApproachPositionId = $"POS-{Destination}-APP" };
        var mismatch = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), route, Claims(OriginAcc, DestinationAcc));
        AssertBlockedWith(mismatch, "TERMINAL_MISMATCH");
    }

    [TestMethod]
    public void WrongPlanVersionAndNullStructure_AreBlockedWithoutThrowing()
    {
        var oldVersion = FormalFrequencyRouteResolver.Resolve(
            LoadPlan() with { PlanVersion = "0.3.0" }, Route(), Claims(OriginAcc, DestinationAcc));
        AssertBlockedWith(oldVersion, "PLAN_VERSION_MISMATCH");

        var nullAirports = FormalFrequencyRouteResolver.Resolve(
            LoadPlan() with { Airports = null! }, Route(), Claims(OriginAcc, DestinationAcc));
        AssertBlockedWith(nullAirports, "PLAN_STRUCTURE_INVALID");

        var plan = LoadPlan();
        var airportIndex = plan.Airports.FindIndex(a => a.AirportRecordId == Origin);
        plan.Airports[airportIndex] = plan.Airports[airportIndex] with { Positions = null! };
        var nullPositions = FormalFrequencyRouteResolver.Resolve(
            plan, Route(), Claims(OriginAcc, DestinationAcc));
        AssertBlockedWith(nullPositions, "PLAN_STRUCTURE_INVALID");

        AssertBlockedWith(
            FormalFrequencyRouteResolver.Resolve(null, Route(), Claims(OriginAcc, DestinationAcc)),
            "PLAN_REQUIRED");
        AssertBlockedWith(
            FormalFrequencyRouteResolver.Resolve(LoadPlan(), Route(), null),
            "CLAIMS_REQUIRED");
        AssertBlockedWith(
            FormalFrequencyRouteResolver.Resolve(LoadPlan(), null, Claims(OriginAcc)),
            "INVALID_ROUTE");
    }


    [TestMethod]
    public void MultiSectorClaims_ResolveAdjacentSectorsAndSameCityHandoff()
    {
        const string destinationSecondary = "ACC-CN-CITY-0010-S2";
        var result = FormalFrequencyRouteResolver.Resolve(
            LoadPlan(), Route(3), Claims(OriginAcc, destinationSecondary, DestinationAcc));

        Assert.IsTrue(result.IsReady,
            string.Join("; ", result.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        var enroute = result.Segments.Where(segment => segment.Kind == FormalRouteSegmentKind.Enroute).ToArray();
        Assert.AreEqual(3, enroute.Length);
        Assert.AreEqual(destinationSecondary, enroute[1].PositionId);
        Assert.AreEqual(DestinationAcc, enroute[2].PositionId);
        Assert.AreNotEqual(enroute[1].FrequencyMHz, enroute[2].FrequencyMHz);
        Assert.IsTrue(result.Handoffs.Any(handoff =>
            handoff.FromPositionId == destinationSecondary && handoff.ToPositionId == DestinationAcc));
        Assert.IsTrue(result.Handoffs.Any(handoff =>
            handoff.FromPositionId == OriginAcc && handoff.ToPositionId == destinationSecondary));
    }

    [TestMethod]
    public void NonAdjacentSectorClaim_IsBlockedNotGuessed()
    {
        var plan = LoadPlan();
        var originCity = plan.Cities.Single(city => city.AccSectors.Any(sector => sector.Id == OriginAcc));
        var originSectorIds = originCity.AccSectors.Select(sector => sector.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nonAdjacent = plan.Cities
            .SelectMany(city => city.AccSectors)
            .First(sector => !originSectorIds.Contains(sector.Id)
                && !originCity.AccSectors.Any(origin => origin.AdjacentSectorIds.Contains(sector.Id, StringComparer.OrdinalIgnoreCase)));

        var result = FormalFrequencyRouteResolver.Resolve(
            plan, Route(2), Claims(OriginAcc, nonAdjacent.Id));

        AssertBlockedWith(result, "MISSING_HANDOFF_EDGE");
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "MISSING_HANDOFF_EDGE" && issue.LegIndex == 1));
    }

    [TestMethod]
    public void DisabledSecondarySectorClaim_CannotTakeResponsibility()
    {
        var plan = LoadPlan();
        var city = plan.Cities.Single(item => item.AccSectors.Any(sector => sector.Id == DestinationAcc));
        var index = city.AccSectors.FindIndex(sector => sector.Id == DestinationAcc);
        var secondaryId = $"{DestinationAcc}-S2";
        var secondaryIndex = city.AccSectors.FindIndex(sector => sector.Id == secondaryId);
        Assert.IsTrue(secondaryIndex >= 0);
        city.AccSectors[secondaryIndex] = city.AccSectors[secondaryIndex] with { Enabled = false };

        var result = FormalFrequencyRouteResolver.Resolve(
            plan, Route(), Claims(OriginAcc, secondaryId));

        AssertBlockedWith(result, "POSITION_DISABLED");
        Assert.IsTrue(index >= 0);
    }

    [TestMethod]
    public void DisabledAccSector_CannotTakeResponsibility()
    {
        var plan = LoadPlan();
        var city = plan.Cities.Single(c => c.AccSectors.Any(s => s.Id == OriginAcc));
        var sectorIndex = city.AccSectors.FindIndex(s => s.Id == OriginAcc);
        city.AccSectors[sectorIndex] = city.AccSectors[sectorIndex] with { Enabled = false };

        var result = FormalFrequencyRouteResolver.Resolve(
            plan, Route(), Claims(OriginAcc, DestinationAcc));

        AssertBlockedWith(result, "POSITION_DISABLED");
    }

    [TestMethod]
    public void BrokenApronGroundCombinedGroup_IsAConflict()
    {
        var plan = LoadPlan();
        var airportIndex = plan.Airports.FindIndex(a => a.AirportRecordId == Origin);
        var airport = plan.Airports[airportIndex];
        plan.Airports[airportIndex] = airport with
        {
            Positions = airport.Positions with
            {
                Apron = airport.Positions.Apron! with { CombinedWithPositionIds = [] }
            }
        };

        var result = FormalFrequencyRouteResolver.Resolve(
            plan, Route(), Claims(OriginAcc, DestinationAcc));

        AssertBlockedWith(result, "COMBINED_POSITION_CONFLICT");
    }
}
