using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

/// <summary>PC-07: OFP AIRAC assessment wired into automatic material and the
/// one-click release entry. Illegal cycles fail closed; missing evidence or a
/// cycle difference is an UNVERIFIED diagnostic that keeps a valid route.</summary>
[TestClass]
public sealed class HostNavigationCompatibilityReleaseTests
{
    private static FrequencyPlan LoadPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));

    private static MsfsAirportMappingEntry Verified(
        FrequencyPlan plan, string cityId, string icao, double lat, double lon)
    {
        var airport = plan.Airports.First(a => a.CityId == cityId);
        return new MsfsAirportMappingEntry
        {
            AirportRecordId = airport.AirportRecordId!,
            MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch,
            FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.Verified,
            Facility = new MsfsAirportFacilityReference
            {
                Icao = icao, Latitude = lat, Longitude = lon, Runways = 1
            }
        };
    }

    private static HostAutomaticRouteMaterialWorkspace Workspace()
    {
        var plan = LoadPlan();
        var mappings = new[]
        {
            Verified(plan, "CN-CITY-0082", "ZGHA", 28.19, 112.98),
            Verified(plan, "CN-CITY-0069", "ZHHH", 30.78, 114.21),
            Verified(plan, "CN-CITY-0083", "ZHCC", 34.52, 113.84),
            Verified(plan, "CN-CITY-0062", "ZBSJ", 38.28, 114.70),
            Verified(plan, "CN-CITY-0005", "ZBAA", 40.08, 116.58)
        };
        mappings[0] = mappings[0] with { AirportRecordId = "CN-APT-0035" };
        mappings[4] = mappings[4] with { AirportRecordId = "CN-APT-0017" };
        return new HostAutomaticRouteMaterialWorkspace(plan, mappings);
    }

    private static SimBriefPlanResult FlightPlan(
        string? airacCycle = "2513", bool withCoordinates = true) =>
        new()
        {
            Status = SimBriefPlanStatus.Parsed,
            OriginIcao = "ZGHA",
            DestinationIcao = "ZBAA",
            AiracCycle = airacCycle,
            Navlog = new[]
            {
                ("CS", 28.19, 112.98), ("WH", 30.78, 114.21),
                ("ZZ", 34.52, 113.84), ("SJZ", 38.28, 114.70),
                ("BJ", 40.08, 116.58), ("BJAPP", 40.08, 116.58)
            }.Select(fix => new SimBriefNavlogFix
            {
                Identifier = fix.Item1,
                LatitudeDegrees = withCoordinates ? fix.Item2 : null,
                LongitudeDegrees = withCoordinates ? fix.Item3 : null
            }).ToArray()
        };

    private static AiracCycleEvidence Reference(string source, string cycle) =>
        new() { SourceName = source, Cycle = cycle };

    [TestMethod]
    public void Assess_ValidCycleWithoutEvidence_IsUnverifiedNotCompatible()
    {
        var assessment = HostNavigationCompatibility.Assess(FlightPlan());

        Assert.AreEqual(HostNavigationCompatibilityStatus.CycleValidUnverified, assessment.Status);
        Assert.IsFalse(assessment.IsBlocking);
        Assert.IsFalse(assessment.IsCompatibilityVerified);
        Assert.AreEqual("OFP-AIRAC-2513-UNVERIFIED", assessment.NavigationVersion);
        Assert.AreEqual("AUTO_NAV_EVIDENCE_MISSING", assessment.Issues[0].Code);
        StringAssert.Contains(assessment.Summary, "未验证");
        StringAssert.Contains(assessment.Summary, "不冒充兼容");
    }

    [TestMethod]
    public void Assess_EmptyCycle_IsMissingDiagnosticNotBlocking()
    {
        foreach (var cycle in new string?[] { null, "", "   " })
        {
            var assessment = HostNavigationCompatibility.Assess(FlightPlan(cycle));
            Assert.AreEqual(
                HostNavigationCompatibilityStatus.CycleMissingUnverified, assessment.Status);
            Assert.IsFalse(assessment.IsBlocking);
            Assert.AreEqual("OFP-NAV-UNVERIFIED", assessment.NavigationVersion);
            Assert.AreEqual("AUTO_NAV_CYCLE_MISSING", assessment.Issues[0].Code);
        }
    }

    [TestMethod]
    public void Assess_IllegalCycle_FailClosed()
    {
        foreach (var cycle in new[] { "2515", "2500", "251", "25133", "abcd", "25 13", "25-13" })
        {
            var assessment = HostNavigationCompatibility.Assess(FlightPlan(cycle));
            Assert.AreEqual(
                HostNavigationCompatibilityStatus.InvalidCycle, assessment.Status, cycle);
            Assert.IsTrue(assessment.IsBlocking, cycle);
            Assert.AreEqual("AUTO_NAV_CYCLE_INVALID", assessment.Issues[0].Code);
        }
        // Surrounding whitespace is trimmed, matching the OFP parser.
        Assert.IsFalse(HostNavigationCompatibility.Assess(FlightPlan(" 2513 ")).IsBlocking);
    }

    [TestMethod]
    public void Assess_CycleDifference_IsDiagnosticAndKeepsRoute()
    {
        var assessment = HostNavigationCompatibility.Assess(FlightPlan("2513"),
            [Reference("FMS", "2413"), Reference("MSFS", "2513")]);

        Assert.AreEqual(
            HostNavigationCompatibilityStatus.CycleDiffersUnverified, assessment.Status);
        Assert.IsFalse(assessment.IsBlocking);
        Assert.AreEqual("AUTO_NAV_CYCLE_DIFFERS", assessment.Issues[0].Code);
        StringAssert.Contains(assessment.Summary, "FMS 周期 2413");
        StringAssert.Contains(assessment.Summary, "不丢弃有效航线");
        StringAssert.Contains(assessment.Summary, "未验证");

        var older = HostNavigationCompatibility.Assess(FlightPlan("2413"),
            [Reference("MSFS", "2513")]);
        StringAssert.Contains(older.Summary, "OFP 较旧");
    }

    [TestMethod]
    public void Assess_MatchingLabels_StillUnverifiedWithoutIdentityEvidence()
    {
        var assessment = HostNavigationCompatibility.Assess(FlightPlan("2513"),
            [Reference("FMS", "2513"), Reference("MSFS", "2513")]);

        Assert.AreEqual(
            HostNavigationCompatibilityStatus.CycleMatchesUnverified, assessment.Status);
        Assert.IsFalse(assessment.IsBlocking);
        Assert.IsFalse(assessment.IsCompatibilityVerified);
        StringAssert.Contains(assessment.Summary, "仍标注未验证");
    }

    [TestMethod]
    public void Assess_MalformedReferenceEvidence_FailClosed()
    {
        var cases = new IEnumerable<AiracCycleEvidence?>[]
        {
            [Reference("FMS", "2515")],
            [Reference("FMS", "2513"), Reference("FMS", "2513")],
            [Reference("SimBrief", "2513")],
            [null],
            [new AiracCycleEvidence { SourceName = "MSFS", Cycle = null }]
        };
        foreach (var references in cases)
        {
            var assessment = HostNavigationCompatibility.Assess(FlightPlan(), references);
            Assert.AreEqual(
                HostNavigationCompatibilityStatus.InvalidReferenceEvidence, assessment.Status);
            Assert.IsTrue(assessment.IsBlocking);
            Assert.AreEqual("AUTO_NAV_REFERENCE_INVALID", assessment.Issues[0].Code);
        }
    }

    [TestMethod]
    public void Prepare_IllegalCycle_BlocksMaterialWithoutCatalog()
    {
        var material = Workspace().Prepare(FlightPlan("2515"));

        Assert.IsFalse(material.IsReady);
        Assert.IsNull(material.CatalogJson);
        Assert.IsTrue(material.Issues.Any(i => i.Code == "AUTO_NAV_CYCLE_INVALID"));
        Assert.AreEqual(
            HostNavigationCompatibilityStatus.InvalidCycle, material.Navigation!.Status);
    }

    [TestMethod]
    public void Prepare_EmptyCycle_ReadyWithUnverifiedDiagnostic()
    {
        var material = Workspace().Prepare(FlightPlan(null));

        Assert.IsTrue(material.IsReady,
            string.Join("; ", material.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        Assert.AreEqual("OFP-NAV-UNVERIFIED", material.NavigationVersion);
        Assert.IsTrue(material.Issues.Any(i => i.Code == "AUTO_NAV_CYCLE_MISSING"));
        Assert.IsTrue(material.Claims.Count >= 5);
    }

    [TestMethod]
    public void Prepare_CycleDifference_ReadyAndRouteNotDiscarded()
    {
        var material = Workspace().Prepare(FlightPlan("2513"),
            [Reference("FMS", "2413")]);

        Assert.IsTrue(material.IsReady,
            string.Join("; ", material.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        Assert.IsTrue(material.Claims.Count >= 5);
        Assert.IsTrue(material.Issues.Any(i => i.Code == "AUTO_NAV_CYCLE_DIFFERS"));
        Assert.AreEqual("OFP-AIRAC-2513-UNVERIFIED", material.NavigationVersion);
    }

    [TestMethod]
    public void ActivateAutomatic_OneClickPublishesWithNavigationDiagnostic()
    {
        var coordinator = new HostRouteReleaseCoordinator(Workspace());

        var result = coordinator.ActivateAutomatic("flight-pc07", FlightPlan());

        Assert.IsTrue(result.Accepted, result.Message);
        Assert.AreEqual("ACTIVE", result.Code);
        Assert.IsTrue(result.Active!.Assignments.Count >= 5);
        Assert.AreEqual("OFP-AIRAC-2513-UNVERIFIED", result.Active.Plan.NavigationVersion);
        CollectionAssert.Contains(result.Diagnostics.ToArray(), "AUTO_NAV_EVIDENCE_MISSING");
        StringAssert.Contains(result.Message, "未验证");
        StringAssert.Contains(result.Message, "不代表 ATC 许可");
        Assert.AreSame(result.Active, coordinator.ActiveRoute("flight-pc07"));
    }

    [TestMethod]
    public void ActivateAutomatic_IllegalCycle_KeepsIncumbentAndPublishesNothing()
    {
        var coordinator = new HostRouteReleaseCoordinator(Workspace());

        var rejectedFirst = coordinator.ActivateAutomatic("flight-pc07", FlightPlan("abcd"));
        Assert.IsFalse(rejectedFirst.Accepted);
        Assert.AreEqual("AUTO_NAV_CYCLE_INVALID", rejectedFirst.Code);
        Assert.IsNull(rejectedFirst.Active);
        Assert.IsNull(coordinator.ActiveRoute("flight-pc07"));

        var accepted = coordinator.ActivateAutomatic("flight-pc07", FlightPlan());
        Assert.IsTrue(accepted.Accepted, accepted.Message);

        var rejected = coordinator.ActivateAutomatic("flight-pc07", FlightPlan("2515"));
        Assert.IsFalse(rejected.Accepted);
        Assert.AreEqual("AUTO_NAV_CYCLE_INVALID", rejected.Code);
        Assert.AreSame(accepted.Active, rejected.Active);
        Assert.AreSame(accepted.Active, coordinator.ActiveRoute("flight-pc07"));
    }

    [TestMethod]
    public void ActivateAutomatic_RepeatActivation_KeepsIncumbent()
    {
        var coordinator = new HostRouteReleaseCoordinator(Workspace());
        var first = coordinator.ActivateAutomatic("flight-pc07", FlightPlan());
        Assert.IsTrue(first.Accepted, first.Message);

        var repeat = coordinator.ActivateAutomatic("flight-pc07", FlightPlan());

        Assert.IsFalse(repeat.Accepted);
        Assert.AreEqual("ALREADY_ACTIVE", repeat.Code);
        Assert.AreSame(first.Active, repeat.Active);
        Assert.AreEqual(first.Active!.Stamp, coordinator.ActiveRoute("flight-pc07")!.Stamp);
        Assert.IsTrue(repeat.Diagnostics.Any(
            d => d.StartsWith("ALREADY_ACTIVE", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ActivateAutomatic_MaterialNotReady_KeepsIncumbentWithReason()
    {
        var coordinator = new HostRouteReleaseCoordinator(Workspace());
        var accepted = coordinator.ActivateAutomatic("flight-pc07", FlightPlan());
        Assert.IsTrue(accepted.Accepted, accepted.Message);

        var noCoordinates = coordinator.ActivateAutomatic(
            "flight-pc07", FlightPlan(withCoordinates: false));
        Assert.IsFalse(noCoordinates.Accepted);
        Assert.AreEqual("AUTO_WAYPOINT_COORDINATE_MISSING", noCoordinates.Code);
        Assert.AreSame(accepted.Active, noCoordinates.Active);

        var noPlan = coordinator.ActivateAutomatic("flight-other", null);
        Assert.IsFalse(noPlan.Accepted);
        Assert.AreEqual("AUTO_PLAN_UNAVAILABLE", noPlan.Code);
        Assert.IsNull(coordinator.ActiveRoute("flight-other"));

        var rejectedPlan = coordinator.ActivateAutomatic("flight-other",
            FlightPlan() with { Status = SimBriefPlanStatus.Rejected });
        Assert.IsFalse(rejectedPlan.Accepted);
        Assert.AreEqual("AUTO_PLAN_UNAVAILABLE", rejectedPlan.Code);
        Assert.IsNull(coordinator.ActiveRoute("flight-other"));
    }

    [TestMethod]
    public void ActivatePlan_IllegalCycleCannotBypassAutomaticCheck()
    {
        var coordinator = new HostRouteReleaseCoordinator(Workspace());
        var accepted = coordinator.ActivateAutomatic("flight-pc07", FlightPlan());
        Assert.IsTrue(accepted.Accepted, accepted.Message);

        var bypass = coordinator.ActivatePlan("flight-pc07", FlightPlan("2515"),
            "CN-APT-0035", "CN-APT-0017", "OPERATOR-LABEL", "DEP", "APP",
            "{}", new string('0', 64));

        Assert.IsFalse(bypass.Accepted);
        Assert.AreEqual("AUTO_NAV_CYCLE_INVALID", bypass.Code);
        Assert.AreSame(accepted.Active, bypass.Active);
        Assert.AreSame(accepted.Active, coordinator.ActiveRoute("flight-pc07"));
    }
}
