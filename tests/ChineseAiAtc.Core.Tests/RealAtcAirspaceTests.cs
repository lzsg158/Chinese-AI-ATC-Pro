using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// Real ATC airspace data-layer tests. Offline only; no real AIP frequencies,
// no MSFS/COM dependency, and no changes to existing route/frequency behavior.
[TestClass]
public sealed class RealAtcAirspaceTests
{
    private static AtcAirspacePlan LoadPlan() =>
        RealAtcAirspaceJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "real-atc-airspace.json")));

    private static FrequencyPlan LoadExistingFrequencyPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));

    private static string[] Names(RealAtcRouteResolution result) =>
        result.Segments.Select(s => s.DisplayName).ToArray();

    [TestMethod]
    public void BundledData_IsValid_AndDoesNotConflictWith2A2FrequencyPlan()
    {
        var plan = LoadPlan();
        var existing = LoadExistingFrequencyPlan();
        var validation = RealAtcAirspaceValidator.Validate(plan, existing);

        Assert.IsTrue(validation.IsValid,
            string.Join("; ", validation.Issues.Select(i => $"{i.Code}: {i.Message}")));
        Assert.AreEqual(2, plan.Routes.Count);
        Assert.AreEqual(21, plan.Frequencies.Count);
        Assert.AreEqual("project-authored-fictional", plan.Origin);

        var existingValues = existing.Airports
            .SelectMany(a => new[]
            {
                a.Positions.ClearanceDelivery, a.Positions.Ground, a.Positions.Tower,
                a.Positions.Departure, a.Positions.Approach, a.Positions.Apron
            })
            .Where(p => p is not null)
            .Select(p => p!.Frequency.FrequencyMHz)
            .Concat(existing.Cities.SelectMany(c => c.AccSectors).Select(s => s.Frequency.FrequencyMHz))
            .ToHashSet();
        foreach (var frequency in plan.Frequencies)
            Assert.IsFalse(existingValues.Contains(frequency.FrequencyMHz),
                $"新层频率 {frequency.FrequencyMHz} 不得与 2A-2 冲突");
    }

    [TestMethod]
    public void Route1_ZbaaToZsss_ResolvesExactOrderedRealUnitChain()
    {
        var result = RealAtcRouteResolver.Resolve(LoadPlan(), "CN-APT-0017", "CN-APT-0074");

        Assert.AreEqual(RealAtcRouteStatus.Available, result.Status);
        Assert.IsTrue(result.IsAvailable);
        Assert.AreEqual("ROUTE-REAL-ZBAA-ZSSS", result.RouteId);
        Assert.AreEqual(0, result.Issues.Count);
        CollectionAssert.AreEqual(new[]
        {
            "北京放行", "北京地面", "北京塔台", "北京离场", "北京区调",
            "济南区调", "上海区调", "上海进近", "虹桥塔台", "虹桥地面"
        }, Names(result));
        CollectionAssert.AreEqual(Enumerable.Range(1, 10).ToArray(), result.Segments.Select(s => s.Sequence).ToArray());
        CollectionAssert.AllItemsAreUnique(result.Segments.Select(s => s.SegmentId).ToArray());
        CollectionAssert.AllItemsAreUnique(result.Segments.Select(s => s.FrequencyMHz).ToArray());
        for (var i = 0; i < result.Segments.Count; i++)
        {
            Assert.AreEqual(i == result.Segments.Count - 1 ? null : result.Segments[i + 1].SegmentId,
                result.Segments[i].HandoffToNextSegmentId);
            Assert.AreEqual("project-authored-fictional", result.Segments[i].FrequencyOrigin);
            Assert.IsFalse(result.Segments[i].DisplayName.Contains("模拟"));
            Assert.AreNotEqual(AtcAirspaceUnitKind.Administration, result.Segments[i].UnitKind);
        }
        Assert.AreEqual(AtcAirspaceUnitKind.ClearanceDelivery, result.Segments[0].UnitKind);
        Assert.AreEqual(AtcAirspaceUnitKind.AreaControl, result.Segments[4].UnitKind);
        Assert.AreEqual(AtcAirspaceUnitKind.Ground, result.Segments[9].UnitKind);
    }

    [TestMethod]
    public void Route2_ZgggToZgha_ResolvesMultiSegmentAccHandoffsWithRealUnitDisplayName()
    {
        var result = RealAtcRouteResolver.Resolve(LoadPlan(), "CN-APT-0033", "CN-APT-0035");

        Assert.AreEqual(RealAtcRouteStatus.Available, result.Status);
        Assert.AreEqual("ROUTE-REAL-ZGGG-ZGHA", result.RouteId);
        CollectionAssert.AreEqual(new[]
        {
            "广州放行", "广州地面", "广州塔台", "广州离场",
            "广州区调", "广州区调", "长沙区调", "长沙区调",
            "长沙进近", "长沙塔台", "长沙地面"
        }, Names(result));

        var guangzhouSegments = result.Segments.Where(s => s.UnitId == "UNIT-ZGGG-ACC").ToArray();
        Assert.AreEqual(2, guangzhouSegments.Length);
        Assert.AreEqual(2, guangzhouSegments.Select(s => s.SegmentId).Distinct().Count());
        Assert.AreEqual(2, guangzhouSegments.Select(s => s.FrequencyMHz).Distinct().Count());
        Assert.IsTrue(guangzhouSegments.All(s => s.DisplayName == "广州区调"));
        Assert.IsFalse(guangzhouSegments.Any(s => s.DisplayName.Contains("扇区")));

        var changshaSegments = result.Segments.Where(s => s.UnitId == "UNIT-ZGHA-ACC").ToArray();
        Assert.AreEqual(2, changshaSegments.Length);
        Assert.AreEqual(2, changshaSegments.Select(s => s.SegmentId).Distinct().Count());
        Assert.AreEqual(2, changshaSegments.Select(s => s.FrequencyMHz).Distinct().Count());
        Assert.IsTrue(changshaSegments.All(s => s.DisplayName == "长沙区调"));

        Assert.AreEqual(result.Segments[4].SegmentId, result.Segments[3].HandoffToNextSegmentId);
        Assert.AreEqual(result.Segments[5].SegmentId, result.Segments[4].HandoffToNextSegmentId);
        Assert.AreEqual(result.Segments[6].SegmentId, result.Segments[5].HandoffToNextSegmentId);
        Assert.AreEqual(result.Segments[7].SegmentId, result.Segments[6].HandoffToNextSegmentId);
        Assert.IsNull(result.Segments[^1].HandoffToNextSegmentId);
    }

    [TestMethod]
    public void UnknownProjectRoute_ReturnsUnavailablePendingVerificationWithoutFabricatingChain()
    {
        var result = RealAtcRouteResolver.Resolve(LoadPlan(), "CN-APT-0001", "CN-APT-0002");

        Assert.AreEqual(RealAtcRouteStatus.Unavailable, result.Status);
        Assert.IsFalse(result.IsAvailable);
        Assert.IsNull(result.RouteId);
        Assert.AreEqual(0, result.Segments.Count);
        Assert.IsTrue(result.Issues.Any(i => i.Code == RealAtcRouteResolver.RouteNotVerifiedCode));
        Assert.IsTrue(result.Issues.Any(i => i.Message.Contains("不可用") && i.Message.Contains("待核实")));
    }

    [TestMethod]
    public void IcaoInput_IsRejectedInsteadOfPretendingToBeProjectAirportId()
    {
        var result = RealAtcRouteResolver.Resolve(LoadPlan(), "ZBAA", "ZSSS");

        Assert.AreEqual(RealAtcRouteStatus.Unavailable, result.Status);
        Assert.AreEqual(0, result.Segments.Count);
        Assert.IsTrue(result.Issues.Any(i => i.Code == RealAtcRouteResolver.AirportIdNotProjectCode));
        Assert.IsTrue(result.Issues.All(i => !string.IsNullOrWhiteSpace(i.Message)));
    }

    [TestMethod]
    public void MissingOrInvalidPlanAndInput_DoNotThrow_AndReturnExplicitDegradation()
    {
        var noPlan = RealAtcRouteResolver.Resolve(null, "CN-APT-0017", "CN-APT-0074");
        Assert.AreEqual(RealAtcRouteStatus.Unavailable, noPlan.Status);
        Assert.IsTrue(noPlan.Issues.Any(i => i.Code == RealAtcRouteResolver.PlanUnavailableCode));
        Assert.AreEqual(0, noPlan.Segments.Count);

        var missingInput = RealAtcRouteResolver.Resolve(LoadPlan(), "", "CN-APT-0074");
        Assert.AreEqual(RealAtcRouteStatus.Unavailable, missingInput.Status);
        Assert.IsTrue(missingInput.Issues.Any(i => i.Code == RealAtcRouteResolver.AirportIdRequiredCode));

        var plan = LoadPlan();
        var broken = plan with
        {
            Routes = [plan.Routes[0] with { SegmentIds = [] }]
        };
        var invalid = RealAtcRouteResolver.Resolve(broken, "CN-APT-0017", "CN-APT-0074");
        Assert.AreEqual(RealAtcRouteStatus.Unavailable, invalid.Status);
        Assert.AreEqual(0, invalid.Segments.Count);
        Assert.IsTrue(invalid.Issues.Any(i => i.Code == RealAtcRouteResolver.PlanInvalidCode));
        Assert.IsTrue(invalid.Issues.Any(i => i.Code == "ROUTE_EMPTY_CHAIN"));
    }

    [TestMethod]
    public void FrequencyConflictWith2A2Plan_IsReportedAndBlocksResolution()
    {
        var plan = LoadPlan();
        var existing = LoadExistingFrequencyPlan();
        var conflicting = plan with
        {
            Frequencies =
            [
                plan.Frequencies[0] with { FrequencyMHz = 131.925m },
                .. plan.Frequencies.Skip(1)
            ]
        };
        var validation = RealAtcAirspaceValidator.Validate(conflicting, existing);
        Assert.IsFalse(validation.IsValid);
        Assert.IsTrue(validation.Issues.Any(i => i.Code == "FREQUENCY_CONFLICTS_WITH_2A2_PLAN"));

        var resolution = RealAtcRouteResolver.Resolve(conflicting, "CN-APT-0017", "CN-APT-0074", existing);
        Assert.AreEqual(RealAtcRouteStatus.Unavailable, resolution.Status);
        Assert.AreEqual(0, resolution.Segments.Count);
        Assert.IsTrue(resolution.Issues.Any(i => i.Code == "FREQUENCY_CONFLICTS_WITH_2A2_PLAN"));
    }

    [TestMethod]
    public void Validator_RejectsDuplicateIdsEmptyChainIllegalUnitsAndReservedOrDuplicateFrequencies()
    {
        var plan = LoadPlan();

        var duplicateIds = plan with
        {
            Units = [.. plan.Units, plan.Units[3]],
            Segments = [.. plan.Segments, plan.Segments[0]]
        };
        var duplicateResult = RealAtcAirspaceValidator.Validate(duplicateIds);
        Assert.IsFalse(duplicateResult.IsValid);
        Assert.IsTrue(duplicateResult.Issues.Any(i => i.Code == "DUPLICATE_UNIT_ID"));
        Assert.IsTrue(duplicateResult.Issues.Any(i => i.Code == "DUPLICATE_SEGMENT_ID"));

        var emptyChain = plan with
        {
            Routes = [plan.Routes[0] with { SegmentIds = [] }]
        };
        Assert.IsTrue(RealAtcAirspaceValidator.Validate(emptyChain).Issues.Any(i => i.Code == "ROUTE_EMPTY_CHAIN"));

        var fakeUnits = plan with
        {
            Units =
            [
                .. plan.Units,
                new AtcAirspaceUnit
                {
                    Id = "ACC-CN-CITY-SVC-0001",
                    Kind = AtcAirspaceUnitKind.AreaControl,
                    RealName = "北京区调",
                    Region = "CN-N",
                    ParentUnitId = "AUTH-ATMB-N",
                    SourceUrl = "data/frequency-plan.json"
                },
                new AtcAirspaceUnit
                {
                    Id = "UNIT-BAD-NAME",
                    Kind = AtcAirspaceUnitKind.Tower,
                    RealName = "模拟塔台",
                    Region = "CN-N",
                    ParentUnitId = "AUTH-ATMB-N",
                    SourceUrl = "https://example.invalid/source"
                }
            ]
        };
        var unitResult = RealAtcAirspaceValidator.Validate(fakeUnits);
        Assert.IsTrue(unitResult.Issues.Any(i => i.Code == "CITY_ACC_IMPERSONATION"));
        Assert.IsTrue(unitResult.Issues.Any(i => i.Code == "UNIT_NAME_FORBIDDEN_TEXT"));

        var badFrequencies = plan with
        {
            Frequencies =
            [
                .. plan.Frequencies,
                new AtcAirspaceFrequency
                {
                    Id = "FRQ-RESERVED", FrequencyMHz = 121.500m, SpacingKHz = 25m,
                    Origin = "project-authored-fictional", Role = "tower"
                },
                new AtcAirspaceFrequency
                {
                    Id = "FRQ-DUPLICATE", FrequencyMHz = plan.Frequencies[0].FrequencyMHz,
                    SpacingKHz = 25m, Origin = "project-authored-fictional", Role = "tower"
                }
            ]
        };
        var freqResult = RealAtcAirspaceValidator.Validate(badFrequencies);
        Assert.IsTrue(freqResult.Issues.Any(i => i.Code == "RESERVED_FREQUENCY"));
        Assert.IsTrue(freqResult.Issues.Any(i => i.Code == "DUPLICATE_FREQUENCY_VALUE"));
    }

    [TestMethod]
    public void Resolver_IsDeterministicForSameInput()
    {
        var plan = LoadPlan();
        var first = RealAtcRouteResolver.Resolve(plan, "CN-APT-0033", "CN-APT-0035");
        var second = RealAtcRouteResolver.Resolve(plan, "CN-APT-0033", "CN-APT-0035");

        Assert.AreEqual(first.Status, second.Status);
        Assert.AreEqual(first.RouteId, second.RouteId);
        CollectionAssert.AreEqual(first.Segments.ToArray(), second.Segments.ToArray());
        CollectionAssert.AreEqual(first.Issues.ToArray(), second.Issues.ToArray());
    }
}
