using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class Pc01ExpandedScanScopeTests
{
    private static MsfsAirportInventoryRecord Row(string icao, string region, double lat, double lon) => new()
    {
        Icao = icao, Region = region, Latitude = lat, Longitude = lon
    };

    [TestMethod]
    public void ExpandedCandidate_CoversAllZPrefixesAndBoundingBox()
    {
        // Old mainland prefixes still covered.
        Assert.IsTrue(MainlandScopedAirportMapping.ExpandedCandidate(Row("ZBAA", "ZB", 40.08, 116.58)));
        // Z prefixes outside the old ten (e.g. Hong Kong / Taiwan / Macau).
        Assert.IsTrue(MainlandScopedAirportMapping.ExpandedCandidate(Row("VHHH", "VH", 22.31, 113.91)));
        Assert.IsTrue(MainlandScopedAirportMapping.ExpandedCandidate(Row("RCTP", "RC", 25.08, 121.23)));
        Assert.IsTrue(MainlandScopedAirportMapping.ExpandedCandidate(Row("ZKPY", "ZK", 39.22, 125.67)));
        // Non-Z ident inside the China bounding box (renamed/alias facilities).
        Assert.IsTrue(MainlandScopedAirportMapping.ExpandedCandidate(Row("SIM01", "", 32.59, 110.91)));
        // Outside box and not Z: not a candidate.
        Assert.IsFalse(MainlandScopedAirportMapping.ExpandedCandidate(Row("KJFK", "KJ", 40.64, -73.78)));
        Assert.IsFalse(MainlandScopedAirportMapping.ExpandedCandidate(Row("EGLL", "EG", 51.47, -0.45)));
        // NaN coordinates never qualify through the box.
        Assert.IsFalse(MainlandScopedAirportMapping.ExpandedCandidate(Row("SIM02", "", double.NaN, 110.91)));
    }

    [TestMethod]
    public void ExpandedScope_IsDistinctFromLegacyScope()
    {
        Assert.AreEqual("mainland-icao-prefix-candidates-v1", MainlandScopedAirportMapping.Scope);
        Assert.AreEqual("china-expanded-candidates-v2", MainlandScopedAirportMapping.ExpandedScope);
    }
}
