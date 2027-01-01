using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class Pc01RuntimeAirportIdentificationTests
{
    private sealed class FakeBridge : IPc01BridgeFacilitySource
    {
        public Pc01BridgeFacilityQuery Nearby { get; set; } =
            Pc01BridgeFacilityQuery.Failed("unavailable", "not set");
        public Dictionary<string, Pc01BridgeFacilityQuery> ByIdent { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public int NearbyCalls { get; private set; }
        public int ByIdentCalls { get; private set; }

        public Task<Pc01BridgeFacilityQuery> QueryNearbyAsync(
            double latitude, double longitude, double radiusNauticalMiles,
            CancellationToken cancellationToken = default)
        {
            NearbyCalls++;
            return Task.FromResult(Nearby);
        }

        public Task<Pc01BridgeFacilityQuery> QueryByIdentAsync(
            string ident, CancellationToken cancellationToken = default)
        {
            ByIdentCalls++;
            return Task.FromResult(ByIdent.TryGetValue(ident, out var query)
                ? query
                : Pc01BridgeFacilityQuery.Failed("facility-unavailable", "no facility"));
        }
    }

    private static Pc01BridgeFacilityQuery Complete(params Pc01BridgeFacility[] facilities) =>
        new("complete", facilities, "scenery-v1", 1, "ok");

    private static Pc01BridgeFacility Facility(
        string ident, string name, double lat, double lon,
        int? runways = 1, string source = "default") =>
        new(ident, name, "ZB", lat, lon, 50, runways, 10, 20, source);

    private static (Pc01RuntimeAirportIdentification Service, FakeBridge Bridge) Fixture(
        bool withLedger = false)
    {
        var catalog = new AirportCatalog
        {
            AirportRecords =
            [
                new() { Id = "CN-APT-0017", AirportName = "北京首都国际机场" },
                new() { Id = "CN-APT-0128", AirportName = "十堰武当山机场" },
                new() { Id = "CN-APT-0212", AirportName = "鄂州花湖国际机场" },
                new() { Id = "CN-APT-0169", AirportName = "青岛胶东国际机场" },
            ]
        };
        var plan = new FrequencyPlan
        {
            Airports =
            [
                new()
                {
                    Id = "CN-APT-0017", AirportRecordId = "CN-APT-0017",
                    Name = "北京首都国际机场"
                }
            ]
        };
        MsfsAirportMappingLedger? ledger = withLedger
            ? new MsfsAirportMappingLedger
            {
                AirportMappings =
                [
                    new()
                    {
                        AirportRecordId = "CN-APT-0017",
                        MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch,
                        Facility = new MsfsAirportFacilityReference
                        {
                            Icao = "ZBAA", AirportName = "北京首都国际机场",
                            Latitude = 40.0799, Longitude = 116.6031, Runways = 3
                        }
                    }
                ]
            }
            : null;
        var bridge = new FakeBridge();
        return (new Pc01RuntimeAirportIdentification(catalog, bridge, plan, ledger), bridge);
    }

    [TestMethod]
    public async Task ByIdentAmbiguousOrMalformedFacilitiesAreNotFirstMatch()
    {
        var (service, bridge) = Fixture();
        var airport = Facility("ZBAA", "北京首都国际机场", 40.08, 116.6);
        bridge.ByIdent["ZBAA"] = Complete(airport, airport with { Longitude = 117 });
        Assert.AreNotEqual("identified", (await service.ResolveFlightPlanIdentAsync("ZBAA")).Status);
        service.InvalidateFacilityCache();
        bridge.ByIdent["ZBAA"] = Complete(airport with { Latitude = double.NaN });
        Assert.AreNotEqual("identified", (await service.ResolveFlightPlanIdentAsync("ZBAA")).Status);
        service.InvalidateFacilityCache();
        bridge.ByIdent["ZBAA"] = Complete(airport);
        Assert.AreEqual("identified", (await service.ResolveFlightPlanIdentAsync("ZBAA")).Status);
    }

    [TestMethod]
    public async Task ActualSimulatorAirportWithoutProjectBinding_IsDisplayOnly()
    {
        var (service, bridge) = Fixture();
        var actual = Facility("ZAAA", "模拟器新增机场", 30, 110, 2);
        bridge.Nearby = Complete(actual, Facility("ZXXX", "无跑道设施", 30, 110, 0),
            Facility("J@", "invalid", 30, 110));
        var result = await service.IdentifyCurrentAsync(30, 110);
        Assert.AreEqual("unmatched-facility", result.Status);
        Assert.IsTrue(result.SimulatorFacilityConfirmed);
        Assert.AreEqual("ZAAA", result.Facility!.Ident);
        Assert.IsNull(result.Airport);
        Assert.IsNull(result.Frequencies);
        bridge.Nearby = Complete(actual, Facility("ZBBB", "另一个机场", 30.001, 110));
        var ambiguous = await service.IdentifyCurrentAsync(30, 110);
        Assert.IsFalse(ambiguous.SimulatorFacilityConfirmed);
    }

    [TestMethod]
    public async Task NewUserNoLedger_IdentifiesFromBridgeFacilityAndAssociatesFrequencies()
    {
        var (service, bridge) = Fixture(withLedger: false);
        bridge.Nearby = Complete(Facility("ZBAA", "北京首都机场", 40.0799, 116.6031, 3));
        var result = await service.IdentifyCurrentAsync(40.0815, 116.5841);
        Assert.AreEqual("identified", result.Status);
        Assert.AreEqual("CN-APT-0017", result.Airport!.AirportRecordId);
        Assert.IsFalse(result.Airport.LedgerVerified);
        Assert.IsNotNull(result.Frequencies);
        var coverage = service.GetCoverage(runtimeObservedAvailable: 1);
        Assert.AreEqual(4, coverage.DatabaseCoverage);
        Assert.AreEqual(4, coverage.DynamicIdentificationCapability);
        Assert.AreEqual(0, coverage.LedgerVerifiedFacilityAvailable);
        Assert.AreEqual(1, coverage.RuntimeObservedAvailable);
    }

    [TestMethod]
    public async Task ThirdPartyScenery_IdentifiesByLiveFacilityName()
    {
        var (service, bridge) = Fixture();
        bridge.Nearby = Complete(Facility(
            "ZSQD", "青岛胶东国际机场", 36.3619, 120.0883, 2, "third-party"));
        var result = await service.IdentifyCurrentAsync(36.3619, 120.0883);
        Assert.AreEqual("identified", result.Status);
        Assert.AreEqual("third-party", result.Facility!.NormalizedSource);
    }

    [TestMethod]
    public async Task MissingIncompleteConflictAndBridgeFailure_NeverGuessed()
    {
        var (service, bridge) = Fixture(withLedger: true);
        bridge.Nearby = Complete();
        Assert.AreEqual("facility-unavailable",
            (await service.IdentifyCurrentAsync(30.3412, 115.0393)).Status);

        bridge.Nearby = Complete(Facility("ZHSY", "十堰武当山机场", 32.5875, 110.9090, 0));
        var incomplete = await service.IdentifyCurrentAsync(32.5875, 110.9090);
        Assert.AreEqual("facility-incomplete", incomplete.Status);
        Assert.AreEqual("CN-APT-0128", incomplete.Airport!.AirportRecordId);

        // Ident says Beijing, name says Qingdao: old/new style conflict.
        bridge.Nearby = Complete(Facility("ZBAA", "青岛胶东国际机场", 40.0799, 116.6031));
        Assert.AreEqual("conflict",
            (await service.IdentifyCurrentAsync(40.0799, 116.6031)).Status);

        bridge.Nearby = Pc01BridgeFacilityQuery.Failed("bridge-timeout", "slow");
        Assert.AreEqual("bridge-unavailable",
            (await service.IdentifyCurrentAsync(40.0799, 116.6031)).Status);

        Assert.AreEqual("invalid-position",
            (await service.IdentifyCurrentAsync(double.NaN, 116.6)).Status);
    }

    [TestMethod]
    public async Task FlightPlanIdent_ResolvesViaBridgeAndCachesUntilSceneryChanges()
    {
        var (service, bridge) = Fixture();
        bridge.ByIdent["ZBAA"] = Complete(
            Facility("ZBAA", "北京首都国际机场", 40.0799, 116.6031, 3));
        var now = DateTimeOffset.UtcNow;
        var first = await service.ResolveFlightPlanIdentAsync("zbaa", now);
        var second = await service.ResolveFlightPlanIdentAsync("ZBAA", now.AddMinutes(1));
        Assert.AreEqual("identified", first.Status);
        Assert.AreEqual("identified", second.Status);
        Assert.AreEqual(1, bridge.ByIdentCalls);
        service.NotifySceneryChanged("scenery-v2");
        var third = await service.ResolveFlightPlanIdentAsync("ZBAA", now.AddMinutes(2));
        Assert.AreEqual("identified", third.Status);
        Assert.AreEqual(2, bridge.ByIdentCalls);
    }

    [TestMethod]
    public async Task ShanghaiNativeFacilities_IgnoreLocalIdentifiersAndResolveVerifiedCityShortName()
    {
        // Real field shapes from the supplied inventory/airport-summary.
        // No ledger, no hardcoded airport binding and no user-side scan.
        var catalog = new AirportCatalog
        {
            AirportRecords =
            [
                new() { Id = "CN-APT-0074", AirportName = "上海虹桥国际机场",
                    CityName = "上海", CityMappingStatus = "verified" },
                new() { Id = "CN-APT-0044", AirportName = "上海浦东国际机场",
                    CityName = "上海", CityMappingStatus = "verified" }
            ]
        };
        var plan = new FrequencyPlan
        {
            Airports = [new() { Id = "CN-APT-0074", AirportRecordId = "CN-APT-0074" }]
        };
        var bridge = new FakeBridge();
        var root = new Pc01BridgeFacility("ZSSS", "虹桥机场", "ZS",
            31.19666676968, 121.3349997997, 0.113, 2, 100, 50, "unknown");
        var local = new Pc01BridgeFacility("ZXZ47", null, "",
            31.2065718323, 121.4003401995, 19.434, null, null, null, "unknown");
        bridge.Nearby = Complete(local, root with { Name = null, RunwayCount = null });
        // ZXZ47 deliberately has no detail response: it must never be queried.
        bridge.ByIdent["ZSSS"] = Complete(root);
        var service = new Pc01RuntimeAirportIdentification(catalog, bridge, plan);
        var result = await service.IdentifyCurrentAsync(31.197, 121.335);
        Assert.AreEqual("identified", result.Status);
        Assert.AreEqual("CN-APT-0074", result.Airport!.AirportRecordId);
        Assert.AreEqual("ZSSS", result.Facility!.Ident);
        Assert.IsNotNull(result.Frequencies);
        Assert.IsFalse(result.Airport.LedgerVerified);
        Assert.AreEqual(1, bridge.ByIdentCalls);
        StringAssert.Contains(result.Detail, "Skipped 1");
        Assert.AreEqual("identified", (await service.ResolveFlightPlanIdentAsync("ZSSS")).Status);
        // A local scenery ID with the same display name is not a project airport.
        bridge.Nearby = Complete(local with { Name = "虹桥机场", RunwayCount = 1 });
        Assert.AreEqual("unmatched-facility",
            (await service.IdentifyCurrentAsync(local.Latitude, local.Longitude)).Status);
    }

    [TestMethod]
    public async Task EligibleNearbyFailure_BlocksWhenCloseButNotWhenDistant()
    {
        var (service, bridge) = Fixture();
        var airport = Facility("ZBAA", "北京首都国际机场", 40.0799, 116.6031, 3);
        var nearbyUnknown = Facility("ZBBB", "", 40.0799, 116.604, null);
        bridge.Nearby = Complete(airport, nearbyUnknown);
        Assert.AreEqual("bridge-unavailable",
            (await service.IdentifyCurrentAsync(40.0799, 116.6031)).Status);
        var calls = bridge.ByIdentCalls;
        bridge.Nearby = Complete(airport, nearbyUnknown with { Latitude = 40.14 });
        Assert.AreEqual("identified",
            (await service.IdentifyCurrentAsync(40.0799, 116.6031)).Status);
        Assert.AreEqual(calls, bridge.ByIdentCalls);
    }

    [TestMethod]
    public async Task MissingRegionIsNotConflictButExplicitContradictionIs()
    {
        var (service, bridge) = Fixture();
        var root = Facility("ZBAA", "北京首都国际机场", 40.0799, 116.6031, 3);
        bridge.ByIdent["ZBAA"] = Complete(root);
        bridge.Nearby = Complete(root with { Name = null, RunwayCount = null, Region = "" });
        Assert.AreEqual("identified",
            (await service.IdentifyCurrentAsync(root.Latitude, root.Longitude)).Status);
        bridge.Nearby = Complete(root with { Name = null, RunwayCount = null, Region = "ZS" });
        Assert.AreEqual("conflict",
            (await service.IdentifyCurrentAsync(root.Latitude, root.Longitude)).Status);
    }

    [TestMethod]
    public async Task DerivedShortName_MustBeUniqueAndCityMustBeVerified()
    {
        var bridge = new FakeBridge { Nearby = Complete(Facility("ZSSS", "虹桥机场", 31.2, 121.3)) };
        var a = new AirportCatalogRecord { Id = "a", AirportName = "上海虹桥国际机场",
            CityName = "上海", CityMappingStatus = "verified" };
        var b = a with { Id = "b", AirportName = "测试虹桥机场", CityName = "测试" };
        var ambiguous = new Pc01RuntimeAirportIdentification(
            new AirportCatalog { AirportRecords = [a, b] }, bridge);
        Assert.AreEqual("ambiguous", (await ambiguous.IdentifyCurrentAsync(31.2, 121.3)).Status);
        var unverified = new Pc01RuntimeAirportIdentification(
            new AirportCatalog { AirportRecords = [a with { CityMappingStatus = "not-verified" }] }, bridge);
        Assert.AreEqual("unmatched-facility", (await unverified.IdentifyCurrentAsync(31.2, 121.3)).Status);
    }

    [TestMethod]
    public void ParseBridgeNearbyLines_FailClosedOnProtocolAndRows()
    {
        var ok = Pc01RuntimeAirportIdentification.ParseBridgeNearbyLines(
        [
            """{"type":"pc01NearbyFacility","protocolVersion":1,"icao":"ZBAA","region":"ZB","name":"北京首都国际机场","lat":40.0799,"lon":116.6031,"elevationM":35,"source":"unknown"}""",
            """{"type":"pc01NearbyResult","protocolVersion":1,"status":"complete","sceneryVersion":"v1"}"""
        ]);
        Assert.IsTrue(ok.IsComplete);
        Assert.AreEqual(1, ok.Facilities.Count);

        var wrongVersion = Pc01RuntimeAirportIdentification.ParseBridgeNearbyLines(
        [
            """{"type":"pc01NearbyResult","protocolVersion":99,"status":"complete"}"""
        ]);
        Assert.IsFalse(wrongVersion.IsComplete);

        var noTerminal = Pc01RuntimeAirportIdentification.ParseBridgeNearbyLines(
        [
            """{"type":"pc01NearbyFacility","protocolVersion":1,"icao":"ZBAA","lat":40,"lon":116}"""
        ]);
        Assert.IsFalse(noTerminal.IsComplete);

        var badRow = Pc01RuntimeAirportIdentification.ParseBridgeNearbyLines(
        [
            """{"type":"pc01NearbyFacility","protocolVersion":1,"icao":"ZBAA","lat":999,"lon":116}""",
            """{"type":"pc01NearbyResult","protocolVersion":1,"status":"complete"}"""
        ]);
        Assert.IsFalse(badRow.IsComplete);
    }
}
