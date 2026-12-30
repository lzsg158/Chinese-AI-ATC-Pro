using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class Pc01DynamicAirportIdentificationTests
{
    private static Pc01DynamicAirportIdentification Fixture()
    {
        var catalog = new AirportCatalog
        {
            AirportRecords =
            [
                new() { Id = "CN-APT-0017", AirportName = "北京首都国际机场" },
                new() { Id = "CN-APT-0019", AirportName = "长春龙嘉国际机场" },
                new() { Id = "CN-APT-0128", AirportName = "十堰武当山机场" },
                new() { Id = "CN-APT-0212", AirportName = "鄂州花湖国际机场" },
            ]
        };
        MsfsAirportMappingEntry Verified(string id, string icao, string name,
            double lat, double lon) => new()
        {
            AirportRecordId = id,
            MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch,
            Facility = new MsfsAirportFacilityReference
            {
                Icao = icao, AirportName = name, Latitude = lat, Longitude = lon, Runways = 1
            }
        };
        var ledger = new MsfsAirportMappingLedger
        {
            AirportMappings =
            [
                Verified("CN-APT-0017", "ZBAA", "北京首都国际机场", 40.0799, 116.6031),
                // Third-party/default scenery may carry the stale facility name.
                Verified("CN-APT-0019", "ZYCC", "大房身机场", 43.9983, 125.6883),
                new()
                {
                    AirportRecordId = "CN-APT-0128",
                    MatchStatus = MsfsAirportMappingStatuses.Ambiguous
                },
                new()
                {
                    AirportRecordId = "CN-APT-0212",
                    MatchStatus = MsfsAirportMappingStatuses.Unavailable
                },
            ]
        };
        return new Pc01DynamicAirportIdentification(catalog, ledger);
    }

    [TestMethod]
    public void IdentifyCurrent_ByPositionAndHints_DefaultAndThirdPartyNames()
    {
        var id = Fixture();
        var byPosition = id.IdentifyCurrent(40.0815, 116.5841);
        Assert.AreEqual("identified", byPosition.Status);
        Assert.AreEqual("ZBAA", byPosition.Airport!.VerifiedIdent);
        // Stale/third-party facility name hint agrees with position.
        var thirdParty = id.IdentifyCurrent(43.9983, 125.6883,
            simulatorNameHint: "大房身机场");
        Assert.AreEqual("identified", thirdParty.Status);
        Assert.AreEqual("ZYCC", thirdParty.Airport!.VerifiedIdent);
        var byIdent = id.IdentifyCurrent(40.0799, 116.6031, simulatorIdentHint: "zbaa");
        Assert.AreEqual("identified", byIdent.Status);
    }

    [TestMethod]
    public void IdentifyCurrent_MissingConflictAndInvalid_NeverGuessed()
    {
        var id = Fixture();
        // At Ezhou Huahu (facility missing): not identified, no fake mapping.
        var missing = id.IdentifyCurrent(30.3412, 115.0393);
        Assert.AreEqual("facility-unavailable", missing.Status);
        Assert.IsNull(missing.Airport);
        // Hint contradicts position (old/new site style conflict).
        var conflict = id.IdentifyCurrent(40.0799, 116.6031, simulatorIdentHint: "ZYCC");
        Assert.AreEqual("conflict", conflict.Status);
        Assert.IsNull(conflict.Airport);
        Assert.AreEqual("invalid-position", id.IdentifyCurrent(double.NaN, 116).Status);
        Assert.AreEqual("invalid-position", id.IdentifyCurrent(91, 116).Status);
    }

    [TestMethod]
    public void FlightPlanAndCoverage_ThreeCountersSeparate()
    {
        var id = Fixture();
        var (departure, destination) = id.ResolveFlightPlan("ZBAA", "ZHEC");
        Assert.AreEqual("identified", departure.Status);
        Assert.AreEqual("unresolved", destination.Status);
        Assert.AreEqual("unresolved", id.ResolveFlightPlanIdent("ZZZZ").Status);
        Assert.AreEqual("unresolved", id.ResolveFlightPlanIdent(null).Status);
        var coverage = id.GetCoverage();
        Assert.AreEqual(4, coverage.DatabaseCoverage);
        Assert.AreEqual(2, coverage.DynamicIdentificationCapability);
        Assert.AreEqual(2, coverage.SimulatorFacilityAvailable);
    }

    [TestMethod]
    public void ResolveByName_UniqueVerifiedOnly_MissingNeverGuessed()
    {
        var id = Fixture();
        Assert.AreEqual("ZBAA", id.ResolveByName("北京首都机场").Airport!.VerifiedIdent);
        // Verified facility (stale/third-party) name also resolves.
        Assert.AreEqual("ZYCC", id.ResolveByName("大房身机场").Airport!.VerifiedIdent);
        // Missing/unverified airports stay unresolved by name too.
        Assert.AreEqual("unresolved", id.ResolveByName("鄂州花湖国际机场").Status);
        Assert.AreEqual("unresolved", id.ResolveByName("十堰武当山机场").Status);
        Assert.AreEqual("unresolved", id.ResolveByName("").Status);
        Assert.AreEqual("unresolved", id.ResolveByName(null).Status);
    }

    [TestMethod]
    public async Task OnDemandCache_SceneryChangeDuringLoad_NotCached()
    {
        Pc01OnDemandFacilityCache<string>? cache = null;
        cache = new Pc01OnDemandFacilityCache<string>((ident, _) =>
        {
            cache!.NotifySceneryChanged("community-v3");
            return Task.FromResult<string?>($"detail-{ident}");
        }, TimeSpan.FromMinutes(10));
        var t0 = DateTimeOffset.UtcNow;
        var result = await cache.GetAsync("ZBAA", t0);
        Assert.AreEqual("loaded-scenery-changed", result.Status);
        Assert.AreEqual(0, cache.CachedCount);
        cache.InvalidateAll();
        Assert.AreEqual(0, cache.CachedCount);
    }

    [TestMethod]
    public async Task OnDemandCache_LoadHitExpirySceneryInvalidationAndStale()
    {
        var loads = 0;
        var fail = false;
        var cache = new Pc01OnDemandFacilityCache<string>((ident, _) =>
        {
            loads++;
            if (fail) throw new InvalidOperationException("bridge down");
            return Task.FromResult<string?>($"detail-{ident}-{loads}");
        }, TimeSpan.FromMinutes(10));
        var t0 = DateTimeOffset.UtcNow;
        Assert.AreEqual("loaded", (await cache.GetAsync("ZBAA", t0)).Status);
        Assert.AreEqual("cache-hit", (await cache.GetAsync("ZBAA", t0.AddMinutes(5))).Status);
        Assert.AreEqual(1, loads);
        // TTL expiry reloads.
        Assert.AreEqual("loaded", (await cache.GetAsync("ZBAA", t0.AddMinutes(11))).Status);
        Assert.AreEqual(2, loads);
        // Scenery change invalidates everything (third-party install/update).
        cache.NotifySceneryChanged("community-v2");
        Assert.AreEqual("loaded", (await cache.GetAsync("ZBAA", t0.AddMinutes(12))).Status);
        Assert.AreEqual(3, loads);
        // Failed reload after expiry: stale data labelled stale, never fresh.
        fail = true;
        var stale = await cache.GetAsync("ZBAA", t0.AddMinutes(30));
        Assert.AreEqual("stale-load-failed", stale.Status);
        Assert.IsNotNull(stale.Detail);
        var failed = await cache.GetAsync("ZSPD", t0);
        Assert.AreEqual("load-failed", failed.Status);
        Assert.IsNull(failed.Detail);
        Assert.AreEqual("invalid-ident", (await cache.GetAsync(" ", t0)).Status);
    }
}
