using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostReviewedDescentReleasePackageTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    // Synthetic package only: this never appears in the embedded product data.
    private static readonly TrafficSeparationPolicy Policy = new(100000, 10000, 1000, 200, 60, 5, 5, 3, 5);
    private static readonly HostReviewedDescentCorridor Corridor = new(new string('A', 64),
        "test-route", 0, "test-segment", 30000, 29000, 0, 0, 2, "fixture-terrain",
        "fixture-procedure", Now, Now.AddDays(1));
    // Serialize the fixture with exact field names: the option drops computed
    // properties such as TrafficSeparationPolicy.IsValid, while the root object
    // is assembled explicitly so its own read-only properties are kept.
    private static readonly JsonSerializerOptions PartOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IgnoreReadOnlyProperties = true
    };

    private static string Pack(params HostReviewedDescentCorridor[] rows) =>
        new System.Text.Json.Nodes.JsonObject
        {
            ["schemaVersion"] = 1,
            ["reviewId"] = "test-review",
            ["policy"] = JsonSerializer.SerializeToNode(Policy, PartOptions),
            ["corridors"] = JsonSerializer.SerializeToNode(rows, PartOptions)
        }.ToJsonString();

    private static HostReviewedDescentReleasePackage Parse(string json) =>
        HostReviewedDescentReleasePackage.Parse(Encoding.UTF8.GetBytes(json));

    [TestMethod]
    public void EmptyUnreviewedReleaseDoesNotEnableOrDetachClearance()
    {
        var result = Parse("""{"schemaVersion":1,"reviewId":null,"policy":null,"corridors":[]}""");
        Assert.IsFalse(result.Enabled);
        Assert.IsNull(result.Policy);
        StringAssert.Contains(result.Message, "尚未收录");
        var bundled = HostReviewedDescentReleasePackage.LoadBundled();
        // The fixture is explicitly unreviewed. If project maintainers later
        // ship approved records, this test must be updated alongside that review.
        Assert.IsFalse(bundled.Enabled);
        StringAssert.Contains(bundled.Message, "尚未收录");
    }

    [TestMethod]
    public void CompleteSyntheticPackageProducesSourceAndExplicitPolicy()
    {
        var result = Parse(Pack(Corridor));
        Assert.IsTrue(result.Enabled, result.Message);
        Assert.IsNotNull(result.Source);
        Assert.AreEqual(Policy, result.Policy);
        StringAssert.Contains(result.Message, "test-review");
    }

    [TestMethod]
    public void WrongVersionMissingDuplicateOrExtraFieldsRejectEntirePackage()
    {
        var good = Pack(Corridor);
        string[] invalid =
        [
            good.Replace("\"schemaVersion\":1", "\"schemaVersion\":2"),
            good.Replace("\"schemaVersion\":1", "\"schemaVersion\":1,\"schemaVersion\":1"),
            good.Replace("\"entryLatitude\":0,", ""),
            good.Replace("\"segmentIndex\":0,", ""),
            good.Replace("\"entryLongitude\":0", "\"entryLongitude\":0,\"entryLongitude\":0"),
            good.Replace("\"entryLongitude\":0", "\"entryLongitude\":0,\"unknown\":0"),
            good.Replace("\"requiredCoverageRadiusMeters\":100000,", ""),
            good.Replace("\"reviewId\":\"test-review\"", "\"reviewId\":null"),
            Pack(Corridor, Corridor with { PlanSha256 = Corridor.PlanSha256.ToLowerInvariant() }),
            Pack(Corridor with { MinimumSafeAltitudeFeet = 31000 }),
            Pack(Corridor with { TerrainEvidenceId = Corridor.ProcedureEvidenceId }),
            Pack(),
            "{}"
        ];
        foreach (var json in invalid)
        {
            var result = Parse(json);
            Assert.IsFalse(result.Enabled, json);
            Assert.IsNull(result.Source, json);
            Assert.IsNull(result.Policy, json);
        }
    }

    [TestMethod]
    public void InvalidBytesAndInvalidPolicyFailClosed()
    {
        Assert.IsFalse(HostReviewedDescentReleasePackage.Parse(new byte[1024 * 1024 + 1]).Enabled);
        Assert.IsFalse(HostReviewedDescentReleasePackage.Parse(new byte[] { 0xff, 0xfe, 0xff }).Enabled);
        Assert.IsFalse(Parse(Pack(Corridor).Replace("\"maximumSnapshotAgeSeconds\":5", "\"maximumSnapshotAgeSeconds\":100")).Enabled);
    }
}
