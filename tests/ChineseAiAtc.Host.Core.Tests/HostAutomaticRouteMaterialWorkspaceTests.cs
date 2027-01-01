using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAutomaticRouteMaterialWorkspaceTests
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

    private static (FrequencyPlan Plan, MsfsAirportMappingEntry[] Mappings) Fixture()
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
        // Pin origin/destination records to the catalogue IDs used by the route.
        mappings[0] = mappings[0] with { AirportRecordId = "CN-APT-0035" };
        mappings[4] = mappings[4] with { AirportRecordId = "CN-APT-0017" };
        return (plan, mappings);
    }

    private static SimBriefPlanResult FlightPlan(bool withCoordinates = true)
    {
        SimBriefNavlogFix Fix(string id, double lat, double lon) => new()
        {
            Identifier = id,
            LatitudeDegrees = withCoordinates ? lat : null,
            LongitudeDegrees = withCoordinates ? lon : null
        };
        return new SimBriefPlanResult
        {
            Status = SimBriefPlanStatus.Parsed,
            OriginIcao = "ZGHA",
            DestinationIcao = "ZBAA",
            AiracCycle = "2513",
            Navlog = new[]
            {
                Fix("CS", 28.19, 112.98), Fix("WH", 30.78, 114.21),
                Fix("ZZ", 34.52, 113.84), Fix("SJZ", 38.28, 114.70),
                Fix("BJ", 40.08, 116.58), Fix("BJAPP", 40.08, 116.58)
            }
        };
    }

    [TestMethod]
    public void Prepare_DerivesAllMaterialWithoutManualJson()
    {
        var (plan, mappings) = Fixture();
        var workspace = new HostAutomaticRouteMaterialWorkspace(plan, mappings);

        var material = workspace.Prepare(FlightPlan());

        Assert.IsTrue(material.IsReady,
            string.Join("; ", material.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        Assert.AreEqual("CN-APT-0035", material.OriginAirportRecordId);
        Assert.AreEqual("CN-APT-0017", material.DestinationAirportRecordId);
        Assert.AreEqual("OFP-AIRAC-2513-UNVERIFIED", material.NavigationVersion);
        Assert.IsFalse(string.IsNullOrWhiteSpace(material.DeparturePositionId));
        Assert.IsFalse(string.IsNullOrWhiteSpace(material.ApproachPositionId));
        // PC-07: each enroute leg crosses into the next responsibility
        // city mid-leg, so 5 navlog legs expand to 9 responsibility legs.
        Assert.AreEqual(9, material.Claims.Count);
        Assert.AreEqual(4, material.Handoffs.Count);
        Assert.IsNotNull(material.CatalogJson);
        Assert.AreEqual(64, material.CatalogSha256!.Length);
        StringAssert.Contains(material.Provenance, "非独立外部审核");
    }

    [TestMethod]
    public void ActivateAutomatic_PublishesWithoutCatalogFileOrPinInput()
    {
        var (plan, mappings) = Fixture();
        var coordinator = new HostRouteReleaseCoordinator(
            new HostAutomaticRouteMaterialWorkspace(plan, mappings));

        var result = coordinator.ActivateAutomatic("flight-auto", FlightPlan());

        Assert.IsTrue(result.Accepted, result.Message);
        Assert.IsNotNull(result.Active);
        Assert.AreEqual(9, result.Active!.Assignments.Count);
    }

    [TestMethod]
    public void Prepare_UnverifiedOriginOrMissingCoordinates_FailsClosed()
    {
        var (plan, mappings) = Fixture();
        var withoutOrigin = mappings.Skip(1).ToArray();
        var unresolved = new HostAutomaticRouteMaterialWorkspace(plan, withoutOrigin)
            .Prepare(FlightPlan());
        Assert.IsFalse(unresolved.IsReady);
        Assert.IsTrue(unresolved.Issues.Any(i => i.Code == "AUTO_ORIGIN_UNRESOLVED"));
        Assert.IsNull(unresolved.CatalogJson);

        var noCoordinates = new HostAutomaticRouteMaterialWorkspace(plan, mappings)
            .Prepare(FlightPlan(withCoordinates: false));
        Assert.IsFalse(noCoordinates.IsReady);
        Assert.IsTrue(noCoordinates.Issues.Any(
            i => i.Code == "AUTO_WAYPOINT_COORDINATE_MISSING"));
    }

    [TestMethod]
    public void Prepare_DuplicateVerifiedIcao_IsAmbiguousNotGuessed()
    {
        var (plan, mappings) = Fixture();
        var duplicate = mappings[0] with { AirportRecordId = "CN-APT-9999" };
        var material = new HostAutomaticRouteMaterialWorkspace(
            plan, mappings.Append(duplicate).ToArray()).Prepare(FlightPlan());

        Assert.IsFalse(material.IsReady);
        Assert.IsTrue(material.Issues.Any(i => i.Code == "AUTO_ORIGIN_UNRESOLVED"));
    }
    // PC-07 entry-level: one direct Changsha -> Beijing leg (~1400 km) with
    // no intermediate navlog fixes must hand off mid-leg through the cities
    // it crosses instead of staying with Changsha's sector the whole way.
    [TestMethod]
    public void Prepare_LongDirectLeg_HandsOffMidLegAcrossCities()
    {
        var (plan, mappings) = Fixture();
        var workspace = new HostAutomaticRouteMaterialWorkspace(plan, mappings);
        var direct = new SimBriefPlanResult
        {
            Status = SimBriefPlanStatus.Parsed,
            OriginIcao = "ZGHA",
            DestinationIcao = "ZBAA",
            AiracCycle = "2513",
            Navlog = new[]
            {
                new SimBriefNavlogFix { Identifier = "CS", LatitudeDegrees = 28.19, LongitudeDegrees = 112.98 },
                new SimBriefNavlogFix { Identifier = "BJ", LatitudeDegrees = 40.08, LongitudeDegrees = 116.58 },
                new SimBriefNavlogFix { Identifier = "BJAPP", LatitudeDegrees = 40.08, LongitudeDegrees = 116.58 }
            }
        };

        var material = workspace.Prepare(direct);

        Assert.IsTrue(material.IsReady,
            string.Join("; ", material.Issues.Select(i => $"{i.Code}: {i.Reason}")));
        // Wuhan, Zhengzhou, Shijiazhuang and Beijing responsibility areas
        // are entered mid-leg; each entry is a recorded handoff point.
        var entered = material.Handoffs.Select(h => h.ToCityId).ToArray();
        CollectionAssert.AreEqual(
            new[] { "CN-CITY-0069", "CN-CITY-0083", "CN-CITY-0062", "CN-CITY-0005" },
            entered);
        Assert.IsTrue(material.Handoffs.All(h => h.OriginalLegIndex == 0));
        // Expanded route/claims/catalogue stay mutually consistent.
        Assert.AreEqual(material.Route!.Legs.Count, material.Claims.Count);
        Assert.IsTrue(material.Claims.Count > 2);
        var sectorChain = material.Claims.Select(c => c.PositionId).ToArray();
        Assert.AreEqual("ACC-CN-CITY-0082", sectorChain[0]);
        Assert.AreEqual("ACC-CN-CITY-0005", sectorChain[^1]);
        Assert.IsNotNull(material.SectorCoverageAudit);
        Assert.IsTrue(material.SectorCoverageAudit!.IsComplete,
            string.Join("; ", material.SectorCoverageAudit.Issues.Take(5)
                .Select(i => $"{i.Code}: {i.Message}")));

        // The subdivided catalogue must publish through the production
        // coordinator entry, not just prepare.
        var coordinator = new HostRouteReleaseCoordinator(
            new HostAutomaticRouteMaterialWorkspace(plan, mappings));
        var result = coordinator.ActivateAutomatic("flight-pc07", direct);
        Assert.IsTrue(result.Accepted, result.Message);
        Assert.AreEqual(material.Claims.Count, result.Active!.Assignments.Count);
    }

    [TestMethod]
    public void AuditSectorCoverage_RealPlan_TraversesAllCitiesAndAirports()
    {
        var (plan, mappings) = Fixture();
        var report = new HostAutomaticRouteMaterialWorkspace(plan, mappings)
            .AuditSectorCoverage();

        Assert.AreEqual(plan.Cities.Count, report.CityCount);
        Assert.AreEqual(plan.Airports.Count, report.AirportCount);
        Assert.IsTrue(report.IsComplete,
            string.Join("; ", report.Issues.Take(5).Select(i => $"{i.Code}: {i.Message}")));
    }
    [TestMethod]
    public void ManualProjectOnlyPlanWithLivePairMustMatchExactSelectedRecords()
    {
        var (plan, mappings) = Fixture();
        var workspace = new HostAutomaticRouteMaterialWorkspace(plan, mappings);
        var manual = FlightPlan() with { Source = SimBriefPlanSource.ManualInput,
            OriginIcao = null, DestinationIcao = null, OriginAirportRecordId = "CN-APT-0035",
            DestinationAirportRecordId = "CN-APT-0017" };
        var pair = new HostLivePlanAirportPair(new("ZGHA", "CN-APT-0035", 28.19, 112.98),
            new("ZBAA", "CN-APT-0017", 40.08, 116.58));
        var material = workspace.Prepare(manual, liveAirports: pair, requireLiveAirportIdentity: true);
        Assert.IsTrue(material.IsReady, string.Join("; ", material.Issues.Select(i => i.Reason)));
        var rejected = workspace.Prepare(manual with { OriginAirportRecordId = "CN-APT-0074" },
            liveAirports: pair, requireLiveAirportIdentity: true);
        Assert.IsFalse(rejected.IsReady);
        Assert.IsTrue(rejected.Issues.Any(i => i.Code == "AUTO_LIVE_AIRPORT_IDENTITY_UNAVAILABLE"));
    }

    [TestMethod]
    public void LiveEndpointModeNeverFallsBackToLedgerAndKeepsReviewedCityAnchors()
    {
        var (plan, mappings) = Fixture();
        var workspace = new HostAutomaticRouteMaterialWorkspace(plan, mappings);
        var requested = FlightPlan();
        var missing = workspace.Prepare(requested, requireLiveAirportIdentity: true);
        Assert.IsFalse(missing.IsReady);
        Assert.IsTrue(missing.Issues.Any(i => i.Code == "AUTO_LIVE_AIRPORT_IDENTITY_UNAVAILABLE"));
        var pair = new HostLivePlanAirportPair(new("ZGHA", "CN-APT-0035", 28.19, 112.98),
            new("ZBAA", "CN-APT-0017", 40.08, 116.58));
        var live = workspace.Prepare(requested, liveAirports: pair, requireLiveAirportIdentity: true);
        Assert.IsTrue(live.IsReady, string.Join("; ", live.Issues.Select(i => i.Reason)));
        Assert.AreEqual(9, live.Claims.Count);
        var noAnchors = new HostAutomaticRouteMaterialWorkspace(plan, []).Prepare(requested,
            liveAirports: pair, requireLiveAirportIdentity: true);
        Assert.IsFalse(noAnchors.IsReady);
        var conflict = workspace.Prepare(requested, liveAirports: pair with
        {
            Origin = pair.Origin with { RecordId = "CN-APT-0074" }
        }, requireLiveAirportIdentity: true);
        Assert.IsFalse(conflict.IsReady);
        Assert.IsTrue(conflict.Issues.Any(i => i.Code == "AUTO_REVIEWED_ANCHOR_IDENTITY_CONFLICT"));
    }
}
