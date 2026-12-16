using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class RoutePreviewServiceTests
{
    private const string Origin = "project-authored-fictional";
    private static readonly string[] Seats =
        { "DEP-A", "ACC-A", "ACC-N", "ACC-S", "ACC-B", "APP-B" };

    private static RoutePlan Plan(string branch = "N") =>
        new("AP-A", "AP-B", "NAV-1", new RouteLeg[]
        {
            new("SIM-OUT", "SIM-" + branch + "1"),
            new("SIM-" + branch + "1", "SIM-" + branch + "2"),
            new("SIM-" + branch + "2", "SIM-IN")
        }) { DeparturePositionId = "DEP-A", ApproachPositionId = "APP-B" };

    private static string Pin(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

    private static ReviewedRouteCatalog Catalog()
    {
        var definitions = new[] { "S", "N" }.Select(branch => new
        {
            routeKey = RouteCoverageValidator.GetRouteKey(Plan(branch)),
            coverageVersion = "C1",
            frequencyVersion = "F1",
            assignments = new[] { "ACC-A", "ACC-" + branch, "ACC-B" }
                .Select((seat, index) => new { legIndex = index, positionId = seat, frequencyId = "FX-" + seat })
        });
        var edges = new (string from, string to)[]
        {
            ("DEP-A", "ACC-A"), ("ACC-A", "ACC-N"), ("ACC-N", "ACC-B"),
            ("ACC-A", "ACC-S"), ("ACC-S", "ACC-B"), ("ACC-B", "APP-B")
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1,
            coverageVersion = "C1",
            frequencyVersion = "F1",
            definitions,
            frequencies = Seats.Select(id => new { frequencyId = "FX-" + id, positionId = id, origin = Origin }),
            edges = edges.Select(x => new { fromPositionId = x.from, toPositionId = x.to })
        });
        var catalog = ReviewedRouteCatalog.Load(bytes, Pin(bytes), out var error);
        Assert.IsNotNull(catalog, error);
        return catalog;
    }

    private static JsonObject Channels() => JsonSerializer.SerializeToNode(new
    {
        schemaVersion = 1,
        frequencyVersion = "F1",
        mode = "offline-simulation-pilot",
        runtimeEnabled = false,
        allocations = Seats.Select((seat, i) => new
        {
            frequencyId = "FX-" + seat,
            positionId = seat,
            origin = Origin,
            displayName = "模拟" + seat,
            role = i == 0 ? "departure" : i == 5 ? "approach" : "acc",
            channelKHz = 118425 + 25 * i,
            spacingKHz = 25
        })
    })!.AsObject();

    private static byte[] Bytes(JsonObject json) => Encoding.UTF8.GetBytes(json.ToJsonString());

    private static void Blocked(RoutePreviewResult result)
    {
        Assert.IsFalse(result.IsReady);
        Assert.AreEqual(0, result.Rows.Count);
        Assert.IsNull(result.Departure);
        Assert.IsNull(result.Approach);
        Assert.IsTrue(result.Diagnostics.Any(x => !string.IsNullOrWhiteSpace(x)));
    }

    [DataTestMethod]
    [DataRow("N", "ACC-N", 118475)]
    [DataRow("S", "ACC-S", 118500)]
    public void SameAirports_OnlyTheSelectedPlanProvidesItsActualRows(string branch, string middle, int kHz)
    {
        var plan = Plan(branch);
        var data = Bytes(Channels());
        var preview = RoutePreviewService.Preview(plan, Catalog(), data, Pin(data));
        Assert.IsTrue(preview.IsReady, string.Join("; ", preview.Diagnostics));
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(plan), preview.RouteKey);
        Assert.AreEqual(3, preview.Rows.Count);
        var expected = new[] { "ACC-A", middle, "ACC-B" };
        var channels = new[] { 118450, kHz, 118525 };
        for (var i = 0; i < preview.Rows.Count; i++)
        {
            var row = preview.Rows[i];
            Assert.AreEqual(i, row.LegIndex);
            Assert.AreEqual(plan.Legs[i].FromFixId, row.FromFixId);
            Assert.AreEqual(plan.Legs[i].ToFixId, row.ToFixId);
            Assert.AreEqual(expected[i], row.PositionId);
            Assert.AreEqual("模拟" + expected[i], row.DisplayName);
            Assert.AreEqual("FX-" + expected[i], row.FrequencyId);
            Assert.AreEqual(channels[i], row.ChannelKHz);
        }
        Assert.IsNotNull(preview.Departure);
        Assert.IsNotNull(preview.Approach);
        Assert.AreEqual("DEP-A", preview.Departure.PositionId);
        Assert.AreEqual("FX-DEP-A", preview.Departure.FrequencyId);
        Assert.AreEqual(118425, preview.Departure.ChannelKHz);
        Assert.AreEqual("APP-B", preview.Approach.PositionId);
        Assert.AreEqual("FX-APP-B", preview.Approach.FrequencyId);
        Assert.AreEqual(118550, preview.Approach.ChannelKHz);
    }

    [TestMethod]
    public void MissingInputsOrChangedBytes_DoNotReturnPartialData()
    {
        var plan = Plan();
        var catalog = Catalog();
        var data = Bytes(Channels());
        var pin = Pin(data);
        Blocked(RoutePreviewService.Preview(null, catalog, data, pin));
        Blocked(RoutePreviewService.Preview(plan, null, data, pin));
        Blocked(RoutePreviewService.Preview(plan, catalog, data, null));
        Blocked(RoutePreviewService.Preview(plan, catalog, data, new string('0', 64)));
        Blocked(RoutePreviewService.Preview(plan, catalog, data.Append((byte)' ').ToArray(), pin));
    }

    [TestMethod]
    public void ReversedOrMixedPathAndStaleNavigationCannotBorrowOtherPlans()
    {
        var north = Plan();
        var south = Plan("S");
        var data = Bytes(Channels());
        var catalog = Catalog();
        var mixed = north with
        {
            Legs = new[] { north.Legs[0], new RouteLeg("SIM-N1", "SIM-S2"), south.Legs[2] }
        };
        var reversed = new RoutePlan("AP-B", "AP-A", "NAV-1",
            north.Legs.Reverse().Select(x => new RouteLeg(x.ToFixId, x.FromFixId)).ToArray())
            { DeparturePositionId = "DEP-B", ApproachPositionId = "APP-A" };
        foreach (var plan in new[] { mixed, reversed, north with { NavigationVersion = "NAV-0" },
                     north with { DeparturePositionId = null, ApproachPositionId = null } })
            Blocked(RoutePreviewService.Preview(plan, catalog, data, Pin(data)));
    }

    [TestMethod]
    public void EvenMatchingDigestCannotAuthorizeInconsistentOrNonSimulationChannels()
    {
        var catalog = Catalog();
        var plan = Plan();
        var changes = new Action<JsonObject>[]
        {
            x => x["schemaVersion"] = 2,
            x => x["frequencyVersion"] = "F2",
            x => x["runtimeEnabled"] = true,
            x => x.Remove("runtimeEnabled"),
            x => x["mode"] = "live",
            x => x["allocations"]![2]!["origin"] = "external",
            x => x["allocations"]![2]!["frequencyId"] = "FX-X",
            x => x["allocations"]![2]!["positionId"] = "ACC-X",
            x => x["allocations"]![2]!["role"] = "departure",
            x => x["allocations"]![0]!["role"] = "approach",
            x => x["allocations"]![5]!["role"] = "acc",
            x => x["allocations"]![2]!["channelKHz"] = 118476,
            x => x["allocations"]![2]!["channelKHz"] = 137000,
            x => x["allocations"]![2]!["channelKHz"] = 118450,
            x => x["allocations"]![2]!["spacingKHz"] = 50,
            x => x["allocations"]!.AsArray().RemoveAt(2),
            x => x["allocations"]!.AsArray().RemoveAt(5),
            x => x["allocations"]!.AsArray().Add(x["allocations"]![2]!.DeepClone())
        };
        foreach (var mutate in changes)
        {
            var sample = Channels();
            mutate(sample);
            var data = Bytes(sample);
            Blocked(RoutePreviewService.Preview(plan, catalog, data, Pin(data)));
        }
    }

    [TestMethod]
    public void MissingMalformedOrDuplicateJsonPropertiesCannotSilentlyEnablePreview()
    {
        var json = Channels().ToJsonString();
        var catalog = Catalog();
        foreach (var item in new[]
        {
            "", "{", "null", "[]",
            json.Replace("\"runtimeEnabled\":false", "\"runtimeEnabled\":true,\"runtimeEnabled\":false"),
            json.Replace("\"channelKHz\":118475", "\"channelKHz\":118500,\"channelKHz\":118475"),
            json.Replace("\"schemaVersion\":1", "\"schemaVersion\":1,\"unexpected\":true")
        })
        {
            var data = Encoding.UTF8.GetBytes(item);
            Blocked(RoutePreviewService.Preview(Plan(), catalog, data, Pin(data)));
        }
    }
}
