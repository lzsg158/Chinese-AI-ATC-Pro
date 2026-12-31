using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostPc01BridgeFacilitySourceTests
{
    private static string UsableBridgePath()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "ChineseAiAtcBridge.exe");
        File.WriteAllText(path, "stub");
        return path;
    }

    [TestMethod]
    public void RuntimeOnlyWorkspace_DisplaysUniqueSimulatorAirportWithoutGrantingAtc()
    {
        var workspace = new HostCurrentAirportWorkspace(new AirportCatalog(), new MsfsAirportMappingLedger(),
            runtimeOnly: true);
        var now = DateTimeOffset.UtcNow;
        var aircraft = new AircraftSnapshot { Latitude = 30, Longitude = 110, AltitudeFeet = 200,
            IsOnGround = true, Timestamp = now };
        var waiting = workspace.Observe(aircraft, now);
        Assert.IsFalse(waiting.CanLoadFacilityMap);
        StringAssert.Contains(waiting.Message, "无需扫描");
        var facility = new Pc01BridgeFacility("ZAAA", "测试机场", "ZA", 30, 110, 50, 1, 2, 1, "unknown");
        var result = new Pc01RuntimeAirportIdentification.RuntimeIdentification("unmatched-facility", null,
            facility, null, 0, "bridge-nearby", "display-only") { SimulatorFacilityConfirmed = true };
        workspace.ObserveRuntimeResult(result, 30, 110, now);
        var displayed = workspace.Observe(aircraft, now);
        Assert.AreEqual(HostCurrentAirportState.FacilityIdentified, displayed.State);
        Assert.IsTrue(displayed.CanLoadFacilityMap);
        Assert.IsFalse(displayed.IsIdentified);
        Assert.AreEqual("ZAAA", displayed.MatchedIcao);
        Assert.IsNull(displayed.AirportRecordId);
        Assert.AreEqual(0, displayed.Positions.Count);
        Assert.IsFalse(workspace.Observe(aircraft with { IsOnGround = false, AltitudeFeet = 20000 }, now).CanLoadFacilityMap);
        workspace.Reset(now);
        Assert.IsFalse(workspace.Observe(aircraft, now).CanLoadFacilityMap);
    }

    [TestMethod]
    public async Task Nearby_ParsesProtocolLines_AndFailsClosedWithoutPath()
    {
        var path = UsableBridgePath();
        try
        {
            var source = new HostPc01BridgeFacilitySource(path,
                (_, args, _) =>
                {
                    Assert.AreEqual("--airport-nearby", args[0]);
                    return Task.FromResult<IReadOnlyList<string>>(
                    [
                        "{\"type\":\"pc01NearbyFacility\",\"protocolVersion\":1,\"icao\":\"ZBAA\",\"region\":\"ZB\",\"lat\":40.08,\"lon\":116.58,\"source\":\"unknown\"}",
                        "{\"type\":\"pc01NearbyResult\",\"protocolVersion\":1,\"status\":\"complete\",\"emitted\":1}"
                    ]);
                });
            var query = await source.QueryNearbyAsync(40.08, 116.58, 5);
            Assert.IsTrue(query.IsComplete);
            Assert.AreEqual("ZBAA", query.Facilities[0].Ident);

            var noPath = new HostPc01BridgeFacilitySource(null);
            Assert.IsFalse((await noPath.QueryNearbyAsync(40, 116, 5)).IsComplete);
            Assert.IsFalse((await noPath.QueryByIdentAsync("ZBAA")).IsComplete);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public async Task ByIdent_RequiresCompleteMatchingFacility()
    {
        var path = UsableBridgePath();
        try
        {
            var source = new HostPc01BridgeFacilitySource(path,
                (_, args, _) => Task.FromResult<IReadOnlyList<string>>(
                [
                    "{\"type\":\"facility\",\"kind\":\"airport\",\"icao\":\"ZBAA\",\"region\":\"ZB\",\"airportName\":\"Beijing Capital\",\"latitude\":40.08,\"longitude\":116.58,\"runways\":3}",
                    "{\"type\":\"facilityResult\",\"icao\":\"ZBAA\",\"status\":\"complete\"}"
                ]));
            var query = await source.QueryByIdentAsync("zbaa");
            Assert.IsTrue(query.IsComplete);
            Assert.AreEqual(3, query.Facilities[0].RunwayCount);

            var partial = HostPc01BridgeFacilitySource.ParseByIdentLines(
                ["{\"type\":\"facilityResult\",\"icao\":\"ZBAA\",\"status\":\"partial\"}"],
                "ZBAA");
            Assert.IsFalse(partial.IsComplete);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public async Task NativeWire_NewUserIdentifiesBeijingAndLoadsProjectDataWithoutLedger()
    {
        var path = UsableBridgePath();
        try
        {
            var catalog = new AirportCatalog
            {
                AirportRecords = [new() { Id = "CN-APT-0017", AirportName = "北京首都国际机场" }]
            };
            var plan = new FrequencyPlan
            {
                Airports = [new() { Id = "APT", AirportRecordId = "CN-APT-0017", Name = "北京首都国际机场" }]
            };
            var detailCalls = 0;
            var source = new HostPc01BridgeFacilitySource(path, (_, args, _) =>
            {
                if (args[0] == "--airport-nearby")
                    return Task.FromResult<IReadOnlyList<string>>(
                    [
                        """{"type":"connection","status":"connected"}""",
                        """{"type":"pc01NearbyFacility","protocolVersion":1,"icao":"ZBAA","region":"ZB","lat":40.07869932801,"lon":116.5947671235,"elevationM":32.13500213623,"source":"unknown"}""",
                        """{"type":"pc01NearbyResult","protocolVersion":1,"status":"complete","emitted":1}"""
                    ]);
                Assert.AreEqual("--airport-facility", args[0]);
                Assert.AreEqual("ZBAA", args[1]);
                detailCalls++;
                return Task.FromResult<IReadOnlyList<string>>(
                [
                    """{"type":"connection","status":"connected"}""",
                    """{"type":"facility","kind":"airport","icao":"ZBAA","reportedIcao":"ZBAA","region":"ZB","name64":"北京首都机场","lat":40.07869932801,"lon":116.5947671235,"elevationM":32.13500213623,"runways":3,"taxiPaths":6524,"parkingSpots":384}""",
                    """{"type":"facility","kind":"runway","icao":"ZBAA"}""",
                    """{"type":"facilityResult","icao":"ZBAA","region":"ZB","status":"complete"}"""
                ]);
            });
            var service = new Pc01RuntimeAirportIdentification(catalog, source, plan);
            var result = await service.IdentifyCurrentAsync(40.0787, 116.5948);
            Assert.AreEqual(1, detailCalls);
            Assert.AreEqual("identified", result.Status);
            Assert.AreEqual("CN-APT-0017", result.Airport!.AirportRecordId);
            Assert.AreEqual(384, result.Facility!.StandCount);
            Assert.IsNotNull(result.Frequencies);
            var workspace = new HostCurrentAirportWorkspace(catalog, new MsfsAirportMappingLedger(), plan);
            var now = DateTimeOffset.UtcNow;
            var snapshot = new AircraftSnapshot { Latitude = 40.0787, Longitude = 116.5948,
                AltitudeFeet = 105, IsOnGround = true, Timestamp = now };
            workspace.ObserveRuntimeResult(result, snapshot.Latitude, snapshot.Longitude, now);
            Assert.AreEqual("ZBAA", workspace.Observe(snapshot, now).MatchedIcao);
            Assert.IsFalse(workspace.Observe(snapshot with { IsOnGround = false, AltitudeFeet = 20000 }, now).IsIdentified);
            Assert.IsFalse(workspace.Observe(snapshot with { Timestamp = now.AddSeconds(61) }, now.AddSeconds(61)).IsIdentified);
            workspace.Reset();
            Assert.IsFalse(workspace.Observe(snapshot, now).IsIdentified);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public async Task AsyncNearbyThenDetail_UsesConnectedBridgePathAndPublishesShanghaiWithoutLedger()
    {
        var path = UsableBridgePath();
        try
        {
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
                Airports = [new() { Id = "APT", AirportRecordId = "CN-APT-0074" }]
            };
            var nearbyReady = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var commands = new List<string>();
            var source = new HostPc01BridgeFacilitySource(path, async (resolvedPath, args, ct) =>
            {
                Assert.AreEqual(path, resolvedPath);
                commands.Add(args[0]);
                if (args[0] == "--airport-nearby")
                {
                    // Force a genuinely asynchronous continuation, as with a
                    // native process read. A WPF control is not accessible here.
                    await nearbyReady.Task.WaitAsync(ct).ConfigureAwait(false);
                    return
                    [
                        """{"type":"connection","status":"connected"}""",
                        """{"type":"pc01NearbyFacility","protocolVersion":1,"icao":"ZSSS","region":"ZS","lat":31.19666676968,"lon":121.3349997997,"source":"unknown"}""",
                        """{"type":"pc01NearbyFacility","protocolVersion":1,"icao":"ZXZ47","region":"","lat":31.2065718323,"lon":121.4003401995,"source":"unknown"}""",
                        """{"type":"pc01NearbyResult","protocolVersion":1,"status":"complete","emitted":2}"""
                    ];
                }
                Assert.AreEqual("--airport-facility", args[0]);
                Assert.AreEqual("ZSSS", args[1]);
                await Task.Yield();
                return
                [
                    """{"type":"connection","status":"connected"}""",
                    """{"type":"facility","kind":"airport","icao":"ZSSS","reportedIcao":"ZSSS","region":"ZS","name64":"虹桥机场","lat":31.19666676968,"lon":121.3349997997,"elevationM":0.113,"runways":2,"taxiPaths":100,"parkingSpots":50}""",
                    """{"type":"facilityResult","icao":"ZSSS","region":"ZS","status":"complete"}"""
                ];
            });
            var workspace = new HostCurrentAirportWorkspace(catalog, new MsfsAirportMappingLedger(), plan);
            var linkage = new HostPc01RuntimeLinkage(
                new Pc01RuntimeAirportIdentification(catalog, source, plan));
            var now = DateTimeOffset.UtcNow;
            var snapshot = new AircraftSnapshot
            {
                Latitude = 31.197, Longitude = 121.335, AltitudeFeet = 100,
                IsOnGround = true, Timestamp = now
            };
            Assert.IsFalse(workspace.Observe(snapshot, now).IsIdentified);
            var pending = linkage.IdentifyCurrentThrottledAsync(snapshot.Latitude, snapshot.Longitude, now);
            Assert.IsFalse(pending.IsCompleted);
            nearbyReady.SetResult(true);
            var result = await pending;
            Assert.IsNotNull(result);
            Assert.AreEqual("identified", result!.Status, result.Detail);
            CollectionAssert.AreEqual(new[] { "--airport-nearby", "--airport-facility" }, commands);
            workspace.ObserveRuntimeResult(result, snapshot.Latitude, snapshot.Longitude, now);
            var observed = workspace.Observe(snapshot, now);
            Assert.IsTrue(observed.IsIdentified, observed.Message);
            Assert.AreEqual("ZSSS", observed.MatchedIcao);
            Assert.AreEqual("上海虹桥国际机场", observed.AirportName);
            workspace.Reset();
            linkage.OnBridgeReconnected();
            Assert.IsFalse(workspace.Observe(snapshot, now).IsIdentified);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void NativeWire_BadConnectionCountAndReportedIdentAreRejected()
    {
        Assert.IsFalse(Pc01RuntimeAirportIdentification.ParseBridgeNearbyLines(
        [
            """{"type":"connection","status":"open_failed"}""",
            """{"type":"pc01NearbyResult","protocolVersion":1,"status":"complete","emitted":0}"""
        ]).IsComplete);
        Assert.IsFalse(Pc01RuntimeAirportIdentification.ParseBridgeNearbyLines(
        [
            """{"type":"connection","status":"connected"}""",
            """{"type":"pc01NearbyResult","protocolVersion":1,"status":"complete","emitted":1}"""
        ]).IsComplete);
        Assert.IsFalse(HostPc01BridgeFacilitySource.ParseByIdentLines(
        [
            """{"type":"connection","status":"connected"}""",
            """{"type":"facility","kind":"airport","icao":"ZBAA","reportedIcao":"ZBAD","region":"ZB","lat":40.08,"lon":116.58,"runways":3}""",
            """{"type":"facilityResult","icao":"ZBAA","status":"complete"}"""
        ], "ZBAA").IsComplete);
    }

    [TestMethod]
    public async Task Linkage_ThrottlesIdentify_AndInvalidatesOnReconnect()
    {
        var catalog = new AirportCatalog
        {
            AirportRecords =
            [
                new() { Id = "ZBAA-1", AirportName = "北京首都国际机场" }
            ]
        };
        var calls = 0;
        var bridge = new FakeSource(() => calls++);
        var linkage = new HostPc01RuntimeLinkage(
            new Pc01RuntimeAirportIdentification(catalog, bridge),
            TimeSpan.FromSeconds(30));
        var now = DateTimeOffset.UtcNow;
        var first = await linkage.IdentifyCurrentThrottledAsync(40.08, 116.58, now);
        Assert.IsNotNull(first);
        Assert.IsNull(await linkage.IdentifyCurrentThrottledAsync(
            40.08, 116.58, now.AddSeconds(5)));
        linkage.OnBridgeReconnected();
        linkage.NotifySceneryChanged("v2");
        var resolved = await linkage.ResolveFlightPlanIdentAsync("ZBAA");
        Assert.AreEqual("identified", resolved.Status);
        Assert.IsTrue(calls >= 2);
    }

    private sealed class FakeSource(Action onCall) : IPc01BridgeFacilitySource
    {
        public Task<Pc01BridgeFacilityQuery> QueryNearbyAsync(
            double latitude, double longitude, double radiusNauticalMiles,
            CancellationToken cancellationToken = default)
        {
            onCall();
            return Task.FromResult(new Pc01BridgeFacilityQuery("complete",
                [Facility()], "", 1, "ok"));
        }

        public Task<Pc01BridgeFacilityQuery> QueryByIdentAsync(
            string ident, CancellationToken cancellationToken = default)
        {
            onCall();
            return Task.FromResult(new Pc01BridgeFacilityQuery("complete",
                [Facility()], "", 1, "ok"));
        }

        private static Pc01BridgeFacility Facility() => new(
            "ZBAA", "北京首都国际机场", "ZB", 40.08, 116.58, 35, 3, 10, 20, "default");
    }
}
