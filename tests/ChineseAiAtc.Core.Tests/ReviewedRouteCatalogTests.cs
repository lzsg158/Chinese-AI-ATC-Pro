using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class ReviewedRouteCatalogTests
{
    private static readonly RoutePlan Plan = new("AP-A", "AP-B", "NAV-SIM",
        new[] { new RouteLeg("A", "X"), new RouteLeg("X", "B") });

    private static JsonObject Sample() => JsonSerializer.SerializeToNode(new
    {
        schemaVersion = 1,
        coverageVersion = "C1",
        frequencyVersion = "F1",
        definitions = new[]
        {
            new
            {
                routeKey = RouteCoverageValidator.GetRouteKey(Plan),
                coverageVersion = "C1",
                frequencyVersion = "F1",
                assignments = new[]
                {
                    new { legIndex = 0, positionId = "P", frequencyId = "FX-P" },
                    new { legIndex = 1, positionId = "Q", frequencyId = "FX-Q" }
                }
            }
        },
        frequencies = new[]
        {
            new { frequencyId = "FX-P", positionId = "P", origin = "project-authored-fictional" },
            new { frequencyId = "FX-Q", positionId = "Q", origin = "project-authored-fictional" }
        },
        edges = new[] { new { fromPositionId = "P", toPositionId = "Q" } }
    })!.AsObject();

    private static string Pin(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static void RejectedEvenWithMatchingDigest(byte[] bytes)
    {
        Assert.IsNull(ReviewedRouteCatalog.Load(bytes, Pin(bytes), out var diagnostic));
        Assert.IsFalse(string.IsNullOrWhiteSpace(diagnostic));
    }

    [TestMethod]
    public void ExactReviewedSnapshot_IsDetached_AndDoesNotApproveAnotherPath()
    {
        var bytes = Encoding.UTF8.GetBytes(Sample().ToJsonString());
        var digest = Pin(bytes);
        var catalog = ReviewedRouteCatalog.Load(bytes, digest.ToLowerInvariant(), out var diagnostic);
        Assert.IsNotNull(catalog);
        Assert.AreEqual(string.Empty, diagnostic);
        Assert.AreEqual(digest, catalog.Sha256);
        Array.Clear(bytes);
        var result = catalog.Check(Plan);
        Assert.IsTrue(result.IsReady);
        Assert.AreEqual("Q", result.Assignments[1].PositionId);
        var changed = Plan with { Legs = new[] { new RouteLeg("A", "Y"), new RouteLeg("Y", "B") } };
        Assert.IsFalse(catalog.Check(changed).IsReady);
        Assert.IsFalse(catalog.Check(null).IsReady);
    }

    [TestMethod]
    public void CallerMustPinExactBytes_IncludingTrailingWhitespace()
    {
        var bytes = Encoding.UTF8.GetBytes(Sample().ToJsonString());
        foreach (var pin in new[] { null, "", "bad", new string('0', 64), Pin(bytes) + " " })
            Assert.IsNull(ReviewedRouteCatalog.Load(bytes, pin, out _));
        var altered = bytes.Append((byte)' ').ToArray();
        Assert.IsNull(ReviewedRouteCatalog.Load(altered, Pin(bytes), out var reason));
        Assert.IsTrue(reason.StartsWith("PIN_MISMATCH", StringComparison.Ordinal));
        Assert.IsNotNull(ReviewedRouteCatalog.Load(bytes, Pin(bytes), out _));
    }

    [TestMethod]
    public void EmptyOversizedAndMalformedDocuments_AreNotPublications()
    {
        RejectedEvenWithMatchingDigest(Array.Empty<byte>());
        RejectedEvenWithMatchingDigest(new byte[ReviewedRouteCatalog.MaxBytes + 1]);
        RejectedEvenWithMatchingDigest(new byte[] { 0xff, 0x00 });
        var source = Sample().ToJsonString();
        foreach (var text in new[]
        {
            "null", "{}", "[1]", source + "{}",
            source.Replace("\"schemaVersion\":1", "\"schemaVersion\":1,\"schemaVersion\":1"),
            source.Replace("\"legIndex\":0", "\"legIndex\":1,\"legIndex\":0"),
            source.Replace("\"legIndex\":0,", ""),
            source.Replace("\"legIndex\":0", "\"legIndex\":\"0\""),
            source.Replace("\"schemaVersion\":1", "\"schemaVersion\":1,\"approved\":true"),
            source.Replace("\"schemaVersion\":1", "\"schemaVersion\":1,\"sha256\":\"self\""),
            source.Replace("\"frequencyId\"", "\"FrequencyId\"")
        })
            RejectedEvenWithMatchingDigest(Encoding.UTF8.GetBytes(text));
    }

    [DataTestMethod]
    [DataRow("definitions")]
    [DataRow("frequencies")]
    [DataRow("edges")]
    public void RejectsNullMissingOrDuplicateEntriesAcrossTheWholePublication(string collection)
    {
        var root = Sample();
        var list = root[collection]!.AsArray();
        list.Add(list[0]!.DeepClone());
        RejectedEvenWithMatchingDigest(Encoding.UTF8.GetBytes(root.ToJsonString()));
        list[1] = null;
        RejectedEvenWithMatchingDigest(Encoding.UTF8.GetBytes(root.ToJsonString()));
        root.Remove(collection);
        RejectedEvenWithMatchingDigest(Encoding.UTF8.GetBytes(root.ToJsonString()));
    }

    [TestMethod]
    public void RejectsBrokenVersionsOrReferencesBeforeSelectingAnyPlan()
    {
        var mutations = new Action<JsonObject>[]
        {
            root => root["schemaVersion"] = 2,
            root => root["frequencyVersion"] = "F2",
            root => root["coverageVersion"] = "C2",
            root => root["definitions"]![0]!["routeKey"] = "STALE",
            root => root["definitions"]![0]!["assignments"]![1]!["legIndex"] = 0,
            root => root["definitions"]![0]!["assignments"]![1]!["legIndex"] = 2,
            root => root["definitions"]![0]!["assignments"]![1]!["frequencyId"] = "UNKNOWN",
            root => root["frequencies"]![0]!["origin"] = "msfs",
            root => root["frequencies"]![0]!["positionId"] = "WRONG",
            root => root["edges"]![0]!["toPositionId"] = "OTHER",
            root => root["definitions"]!.AsArray().Clear()
        };
        foreach (var mutate in mutations)
        {
            var sample = Sample();
            mutate(sample);
            RejectedEvenWithMatchingDigest(Encoding.UTF8.GetBytes(sample.ToJsonString()));
        }
    }
}
