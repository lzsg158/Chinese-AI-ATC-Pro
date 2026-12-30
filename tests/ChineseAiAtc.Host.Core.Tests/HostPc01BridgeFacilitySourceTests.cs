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
    public async Task Nearby_ParsesProtocolLines_AndFailsClosedWithoutPath()
    {
        var path = UsableBridgePath();
        try
        {
            var source = new HostPc01BridgeFacilitySource(() => path,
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

            var noPath = new HostPc01BridgeFacilitySource(() => null);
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
            var source = new HostPc01BridgeFacilitySource(() => path,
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
