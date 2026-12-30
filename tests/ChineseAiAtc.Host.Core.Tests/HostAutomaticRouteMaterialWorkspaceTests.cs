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
        Assert.AreEqual(5, material.Claims.Count);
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
        Assert.AreEqual(5, result.Active!.Assignments.Count);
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
}
