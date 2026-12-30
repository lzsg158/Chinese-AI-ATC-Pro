using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostCurrentAirportWorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 0, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void IdentifiedAirportLoadsProjectPositionsSectorsAndRoutes()
    {
        var workspace = new HostCurrentAirportWorkspace(Catalog(), Ledger(Verified("CN-APT-0001", "ZAAA")), Plan());

        var observation = workspace.Observe(Snapshot(40.01, 116.02), Now);

        Assert.AreEqual(HostCurrentAirportState.Identified, observation.State);
        Assert.IsTrue(observation.IsIdentified);
        Assert.AreEqual("CN-APT-0001", observation.AirportRecordId);
        Assert.AreEqual("测试机场", observation.AirportName);
        Assert.AreEqual("ZAAA", observation.MatchedIcao);
        Assert.IsTrue(observation.DistanceNauticalMiles is > 0 and < 5);
        Assert.AreEqual(3, observation.Positions.Count);
        Assert.AreEqual(1, observation.Sectors.Count);
        Assert.AreEqual(2, observation.Routes.Count);
        var delivery = observation.Positions.Single(position => position.PositionId == "DEL1");
        Assert.AreEqual("放行", delivery.Station);
        Assert.AreEqual("121.6 MHz", delivery.FrequencyText);
        Assert.AreEqual("已加载（启用）", delivery.StatusText);
        StringAssert.Contains(observation.Message, "已加载项目原创席位 3 项");
        StringAssert.Contains(observation.Message, "不自动切换当前活动席位或 COM 频率");
    }

    [TestMethod]
    public void StaleOrMissingTelemetryNeverIdentifiesAirport()
    {
        var workspace = new HostCurrentAirportWorkspace(Catalog(), Ledger(Verified("CN-APT-0001", "ZAAA")), Plan());

        var missing = workspace.Observe(null, Now);
        Assert.AreEqual(HostCurrentAirportState.NoTelemetry, missing.State);
        Assert.AreEqual(0, missing.Positions.Count);

        var stale = workspace.Observe(
            Snapshot(40.0, 116.0, timestamp: Now.AddSeconds(-11)), Now);
        Assert.AreEqual(HostCurrentAirportState.StaleTelemetry, stale.State);
        Assert.AreEqual(0, stale.Positions.Count);
        Assert.AreEqual(0, stale.Routes.Count);
        StringAssert.Contains(stale.Message, "不据此识别或加载机场");
    }

    [TestMethod]
    public void MappingWithoutVerifiedFacilityNeverIdentifiesAirport()
    {
        var pending = new MsfsAirportMappingEntry
        {
            AirportRecordId = "CN-APT-0001",
            MatchStatus = MsfsAirportMappingStatuses.PendingMsfsData
        };
        var workspace = new HostCurrentAirportWorkspace(Catalog(), Ledger(pending), Plan());
        Assert.AreEqual(HostCurrentAirportState.MappingUnavailable,
            workspace.Observe(Snapshot(40.0, 116.0), Now).State);

        var verifiedMatchOnly = Verified("CN-APT-0001", "ZAAA");
        verifiedMatchOnly = verifiedMatchOnly with
        {
            FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.NotReviewed
        };
        workspace = new HostCurrentAirportWorkspace(Catalog(), Ledger(verifiedMatchOnly), Plan());
        var observation = workspace.Observe(Snapshot(40.0, 116.0), Now);
        Assert.AreEqual(HostCurrentAirportState.MappingUnavailable, observation.State);
        StringAssert.Contains(observation.Message, "PC-01");
    }

    [TestMethod]
    public void NoVerifiedAirportWithinRadiusIsUnmatched()
    {
        var workspace = new HostCurrentAirportWorkspace(Catalog(), Ledger(Verified("CN-APT-0001", "ZAAA")), Plan());

        var observation = workspace.Observe(Snapshot(40.5, 116.0), Now);

        Assert.AreEqual(HostCurrentAirportState.Unmatched, observation.State);
        Assert.AreEqual(0, observation.Positions.Count);
        StringAssert.Contains(observation.Message, "不加载任何机场频率或席位");
    }

    [TestMethod]
    public void TwoEquallyCloseVerifiedAirportsAreAmbiguous()
    {
        var catalog = Catalog(("CN-APT-0001", "机场甲"), ("CN-APT-0002", "机场乙"));
        var ledger = Ledger(
            Verified("CN-APT-0001", "ZAAA", latitude: 40.0, longitude: 116.0, airportName: "甲机场"),
            Verified("CN-APT-0002", "ZAAB", latitude: 40.0, longitude: 116.02, airportName: "乙机场"));
        var workspace = new HostCurrentAirportWorkspace(catalog, ledger, Plan());

        var observation = workspace.Observe(Snapshot(40.0, 116.01), Now);

        Assert.AreEqual(HostCurrentAirportState.Ambiguous, observation.State);
        Assert.AreEqual(0, observation.Positions.Count);
        StringAssert.Contains(observation.Message, "ZAAA");
        StringAssert.Contains(observation.Message, "ZAAB");
    }

    [TestMethod]
    public void HighOverflightIsNotMistakenForBeingAtTheAirport()
    {
        var workspace = new HostCurrentAirportWorkspace(Catalog(), Ledger(Verified("CN-APT-0001", "ZAAA")), Plan());

        var observation = workspace.Observe(
            Snapshot(40.0, 116.0, altitudeFeet: 20000, isOnGround: false), Now);

        Assert.AreEqual(HostCurrentAirportState.Unmatched, observation.State);
        Assert.AreEqual(0, observation.Positions.Count);
    }

    [TestMethod]
    public void IdentifiedAirportWithoutFrequencyPlanDoesNotInventData()
    {
        var workspace = new HostCurrentAirportWorkspace(Catalog(), Ledger(Verified("CN-APT-0001", "ZAAA")), null);

        var observation = workspace.Observe(Snapshot(40.0, 116.0), Now);

        Assert.AreEqual(HostCurrentAirportState.Identified, observation.State);
        Assert.AreEqual(0, observation.Positions.Count);
        Assert.AreEqual(0, observation.Sectors.Count);
        Assert.AreEqual(0, observation.Routes.Count);
        StringAssert.Contains(observation.Message, "项目频率计划未加载");
    }

    [TestMethod]
    public void DynamicIdentificationStatusIsReportedVerbatim()
    {
        var workspace = new HostCurrentAirportWorkspace(Catalog(), Ledger(Verified("CN-APT-0001", "ZAAA")), Plan());
        var identified = workspace.Observe(Snapshot(40.01, 116.02), Now);
        Assert.AreEqual("identified", identified.DynamicIdentificationStatus);
        StringAssert.Contains(identified.Message, "动态识别状态 identified");
        var unmatched = workspace.Observe(Snapshot(40.5, 116.0), Now);
        Assert.AreEqual("facility-unavailable", unmatched.DynamicIdentificationStatus);
        StringAssert.Contains(unmatched.Message, "设施未加载");
        var (departure, destination) = workspace.ResolveFlightPlanAirports("ZAAA", "ZZZZ");
        Assert.AreEqual("identified", departure.Status);
        Assert.AreEqual("unresolved", destination.Status);
        Assert.AreEqual(1, workspace.DynamicCoverage.DatabaseCoverage);
    }

    private static AirportCatalog Catalog(
        params (string Id, string Name)[] records) =>
        new()
        {
            CatalogId = "test",
            AirportRecords = records
                .DefaultIfEmpty((Id: "CN-APT-0001", Name: "测试机场"))
                .Select(record => new AirportCatalogRecord { Id = record.Id, AirportName = record.Name })
                .ToList()
        };

    private static MsfsAirportMappingLedger Ledger(params MsfsAirportMappingEntry[] entries) =>
        new() { AirportMappings = entries.ToList() };

    private static MsfsAirportMappingEntry Verified(
        string recordId,
        string icao,
        double latitude = 40.0,
        double longitude = 116.0,
        string airportName = "测试机场",
        string region = "ZB") =>
        new()
        {
            AirportRecordId = recordId,
            MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch,
            FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.Verified,
            Facility = new MsfsAirportFacilityReference
            {
                Icao = icao,
                Region = region,
                AirportName = airportName,
                Latitude = latitude,
                Longitude = longitude,
                ElevationM = 35
            }
        };

    private static AircraftSnapshot Snapshot(
        double latitude,
        double longitude,
        double altitudeFeet = 100,
        bool isOnGround = true,
        DateTimeOffset? timestamp = null) =>
        new()
        {
            Callsign = "CCA1234",
            Latitude = latitude,
            Longitude = longitude,
            AltitudeFeet = altitudeFeet,
            IsOnGround = isOnGround,
            GroundSpeedKnots = isOnGround ? 0 : 240,
            HeadingDegrees = 0,
            VerticalSpeedFpm = 0,
            Timestamp = timestamp ?? Now
        };

    private static FrequencyPlan Plan() =>
        new()
        {
            PlanId = "test-plan",
            PlanVersion = "1",
            AirportCatalogId = "test",
            Cities =
            [
                new FrequencyCity
                {
                    Id = "CITY1",
                    Name = "测试城市",
                    RegionId = "REGION1",
                    AccSectors =
                    [
                        new FrequencyAccSector
                        {
                            Id = "ACC1",
                            Name = "测试区调",
                            Frequency = new FrequencyAssignment
                            {
                                FrequencyMHz = 124.0m,
                                SpacingKHz = 25,
                                Enabled = true,
                                RadioUnit = RadioUnit.COM1
                            },
                            Enabled = true,
                            AdjacentSectorIds = ["ACC2"],
                            HandoffTargetSectorIds = ["ACC2"]
                        }
                    ]
                }
            ],
            Airports =
            [
                new FrequencyAirport
                {
                    Id = "APT1",
                    Name = "测试机场",
                    CityId = "CITY1",
                    AirportRecordId = "CN-APT-0001",
                    Positions = new AirportFrequencyPositions
                    {
                        ClearanceDelivery = Position("DEL1", "放行席", 121.6m, ["GND1"]),
                        Ground = Position("GND1", "地面席", 121.8m, ["TWR1"]),
                        Tower = Position("TWR1", "塔台席", 118.2m, ["ACC1"])
                    }
                }
            ],
            HandoffRoutes =
            [
                new FrequencyHandoffRoute
                {
                    Id = "H1",
                    FromPositionId = "DEL1",
                    ToPositionId = "GND1",
                    Condition = "放行后联系地面"
                },
                new FrequencyHandoffRoute
                {
                    Id = "H2",
                    FromPositionId = "TWR1",
                    ToPositionId = "ACC1"
                }
            ]
        };

    private static FrequencyPosition Position(
        string id,
        string displayName,
        decimal frequencyMHz,
        string[] targets) =>
        new()
        {
            Id = id,
            DisplayName = displayName,
            Frequency = new FrequencyAssignment
            {
                FrequencyMHz = frequencyMHz,
                SpacingKHz = 25,
                Enabled = true,
                RadioUnit = RadioUnit.COM1
            },
            Enabled = true,
            HandoffTargetPositionIds = targets.ToList()
        };
}
