using System.Security.Cryptography;
using System.Text.Json;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class RouteCoverageBatchAuditTests
{
    // Ordered synthetic legs only. No airport mapping or simulator evidence.
    private const string Origin = "project-authored-fictional";
    private static readonly string[] Positions = { "DEP-A", "ACC-N", "ACC-S", "APP-B" };

    private static RoutePlan Plan(string via) => new("AP-A", "AP-B", "NAV-1",
        new RouteLeg[] { new("OUT", via), new(via, "IN") })
        { DeparturePositionId = "DEP-A", ApproachPositionId = "APP-B" };

    private static string Pin(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static ReviewedRouteCatalog Catalog(bool gap = false, bool missingApproach = false)
    {
        var links = new[] { ("DEP-A", "ACC-N"), ("ACC-N", "APP-B"),
            ("DEP-A", "ACC-S"), ("ACC-S", "APP-B") };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1,
            coverageVersion = "C1",
            frequencyVersion = "F1",
            definitions = new[] { "N", "S" }.Select(via => new
            {
                routeKey = RouteCoverageValidator.GetRouteKey(Plan(via)),
                coverageVersion = "C1",
                frequencyVersion = "F1",
                assignments = Enumerable.Range(0, gap && via == "S" ? 1 : 2)
                    .Select(i => new { legIndex = i, positionId = "ACC-" + via, frequencyId = "FX-ACC-" + via })
            }),
            frequencies = Positions.Select(p => new { positionId = p, frequencyId = "FX-" + p, origin = Origin }),
            edges = links.Where(x => !missingApproach || x.Item1 != "ACC-S")
                .Select(x => new { fromPositionId = x.Item1, toPositionId = x.Item2 })
        });
        var result = ReviewedRouteCatalog.Load(bytes, Pin(bytes), out var reason);
        Assert.IsNotNull(result, reason);
        return result;
    }

    private static byte[] Channels(string version = "F1", bool live = false) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1,
            mode = "offline-simulation-pilot",
            runtimeEnabled = live,
            frequencyVersion = version,
            allocations = Positions.Select((p, index) => new
            {
                positionId = p, frequencyId = "FX-" + p, displayName = "模拟" + p,
                role = index == 0 ? "departure" : index == 3 ? "approach" : "acc",
                channelKHz = 118425 + 25 * index, spacingKHz = 25, origin = Origin
            })
        });

    private static void Counts(RouteCoverageBatchReport report, int total, int ready)
    {
        Assert.AreEqual(total, report.ExpectedCount);
        Assert.AreEqual(ready, report.ReadyCount);
        Assert.AreEqual(total - ready, report.BlockedCount);
        Assert.AreEqual(total, report.Rows.Count);
        Assert.AreEqual(total > 0 && total == ready, report.IsComplete);
        Assert.AreEqual(ready, report.Rows.Count(x => x.IsReady));
        for (var i = 0; i < total; i++)
        {
            Assert.AreEqual(i, report.Rows[i].Index);
            if (!report.Rows[i].IsReady)
                Assert.IsTrue(report.Rows[i].Diagnostics.Any(x => !string.IsNullOrWhiteSpace(x)));
        }
    }

    [TestMethod]
    public void EmptyPublicationNeverPasses()
    {
        var bytes = Channels();
        foreach (var plans in new RoutePlan?[]?[] { null, Array.Empty<RoutePlan?>() })
        {
            var report = RouteCoverageBatchAudit.Audit(plans, Catalog(), bytes, Pin(bytes));
            Counts(report, 0, 0);
            Assert.IsTrue(report.Diagnostics.Any(d => d.StartsWith("EMPTY_BATCH:", StringComparison.Ordinal)));
        }
    }

    [TestMethod]
    public void OversizePublicationIsNeverTruncatedToAPassingSubset()
    {
        var bytes = Channels();
        var plans = Enumerable.Range(1, 129).Select(i => Plan("P" + i)).ToArray();
        var report = RouteCoverageBatchAudit.Audit(plans, Catalog(), bytes, Pin(bytes));
        Assert.IsFalse(report.IsComplete);
        Assert.AreEqual(plans.Length, report.ExpectedCount);
        Assert.AreEqual(plans.Length, report.BlockedCount);
        Assert.AreEqual(0, report.ReadyCount);
        Assert.AreEqual(0, report.Rows.Count);
        Assert.IsTrue(report.Diagnostics.Any(d => d.StartsWith("BATCH_LIMIT:", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void SameAirportPairKeepsBothPathsInRequestOrderWithoutPublishingAssignments()
    {
        var south = Plan("S");
        var north = Plan("N");
        var bytes = Channels();
        var catalog = Catalog();
        var plans = new[] { south, north };
        var report = RouteCoverageBatchAudit.Audit(plans, catalog, bytes, Pin(bytes));
        Counts(report, 2, 2);
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(south), report.Rows[0].RouteKey);
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(north), report.Rows[1].RouteKey);
        Assert.AreNotEqual(report.Rows[0].RouteKey, report.Rows[1].RouteKey);
        var json = JsonSerializer.Serialize(report);
        foreach (var token in new[] { "Assignments", "ChannelKHz", "FrequencyId", "FX-ACC-", "ActiveRoute" })
            Assert.IsFalse(json.Contains(token, StringComparison.OrdinalIgnoreCase));
        CollectionAssert.AreEqual(new[] { south, north }, plans);
        CollectionAssert.AreEqual(Channels(), bytes);
    }

    [TestMethod]
    public void EveryOccurrenceOfDuplicateEvenAnIndependentCopyIsBlocked()
    {
        var bytes = Channels();
        var plans = new[] { Plan("S"), Plan("N"), Plan("S"), Plan("S") };
        var report = RouteCoverageBatchAudit.Audit(plans, Catalog(), bytes, Pin(bytes));
        Counts(report, 4, 1);
        Assert.IsTrue(report.Rows[1].IsReady);
        foreach (var i in new[] { 0, 2, 3 })
        {
            Assert.IsFalse(report.Rows[i].IsReady);
            Assert.IsTrue(report.Rows[i].Diagnostics.Any(d => d.StartsWith("DUPLICATE_ROUTE:", StringComparison.Ordinal)));
        }
    }

    [TestMethod]
    public void MissingReverseStaleVersionAndMalformedPlansStayInDenominator()
    {
        var north = Plan("N");
        var reverse = new RoutePlan("AP-B", "AP-A", "NAV-1",
            north.Legs.Reverse().Select(l => new RouteLeg(l.ToFixId, l.FromFixId)).ToArray())
            { DeparturePositionId = "DEP-B", ApproachPositionId = "APP-A" };
        var plans = new RoutePlan?[]
        {
            north, reverse, north with { NavigationVersion = "NAV-2" }, Plan("UNKNOWN"),
            null, north with { Legs = Array.Empty<RouteLeg>() },
            north with { Legs = new RouteLeg[] { new("OUT", "N"), new("S", "IN") } },
            north with { DeparturePositionId = null, ApproachPositionId = null }, Plan("S")
        };
        var bytes = Channels();
        var report = RouteCoverageBatchAudit.Audit(plans, Catalog(), bytes, Pin(bytes));
        Counts(report, plans.Length, 2);
        Assert.IsTrue(report.Rows[0].IsReady && report.Rows[^1].IsReady);
        foreach (var i in new[] { 1, 2, 3 })
        {
            Assert.AreEqual(RouteCoverageValidator.GetRouteKey(plans[i]), report.Rows[i].RouteKey);
            Assert.IsTrue(report.Rows[i].Diagnostics.Any(d => d.StartsWith("MISSING_DEFINITION:", StringComparison.Ordinal)));
        }
    }

    [DataTestMethod]
    [DataRow(true, false, "MISSING_ASSIGNMENT leg[1]")]
    [DataRow(false, true, "MISSING_EDGE leg[1]")]
    public void GapOrMissingApproachIdentifiesExactFailedInterval(bool gap, bool missingApproach, string reason)
    {
        var bytes = Channels();
        var report = RouteCoverageBatchAudit.Audit(new[] { Plan("N"), Plan("S") },
            Catalog(gap, missingApproach), bytes, Pin(bytes));
        Counts(report, 2, 1);
        Assert.IsTrue(report.Rows[0].IsReady);
        Assert.IsTrue(report.Rows[1].Diagnostics.Any(d => d.StartsWith(reason, StringComparison.Ordinal)));
    }

    [TestMethod]
    public void UnreviewedOrWrongScopeCannotClaimAnyReadyRowsEvenWithValidRoutes()
    {
        var plans = new[] { Plan("N"), Plan("S") };
        var bytes = Channels();
        var catalog = Catalog();
        Counts(RouteCoverageBatchAudit.Audit(plans, null, bytes, Pin(bytes)), 2, 0);
        Counts(RouteCoverageBatchAudit.Audit(plans, catalog, bytes, null), 2, 0);
        Counts(RouteCoverageBatchAudit.Audit(plans, catalog, bytes, new string('0', 64)), 2, 0);
        foreach (var wrong in new[] { Channels("F2"), Channels(live: true) })
            Counts(RouteCoverageBatchAudit.Audit(plans, catalog, wrong, Pin(wrong)), 2, 0);
        Counts(RouteCoverageBatchAudit.Audit(plans, catalog, bytes, Pin(bytes)), 2, 2);
    }
}
