using System.Security.Cryptography;
using System.Text.Json;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class RouteReleaseGateTests
{
    private static RoutePlan Route(string via = "Y") =>
        new("AP-A", "AP-B", "SIM-NAV", new RouteLeg[]
        {
            new("A", "X"), new("X", via), new(via, "B")
        }) { DeparturePositionId = "DEP", ApproachPositionId = "APP" };

    private static ReviewedRouteCatalog Catalog(RoutePlan plan, int assigned = 3, string middle = "CENTER-B")
    {
        var positions = new[] { "CENTER-A", middle, "CENTER-C" };
        var assignments = positions.Take(assigned).Select((id, i) =>
            new RouteAssignment(i, id, "FX-" + i)).ToArray();
        var definitions = new[]
        {
            new RouteCoverageDefinition(RouteCoverageValidator.GetRouteKey(plan), "C1", "F1", assignments)
        };
        var frequencies = positions.Select((id, i) =>
            new RouteFrequency("FX-" + i, id, "project-authored-fictional")).ToArray();
        var edges = new RouteEdge[]
        {
            new("DEP", positions[0]), new(positions[0], middle), new(middle, positions[2]),
            new(positions[2], "APP")
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1, coverageVersion = "C1", frequencyVersion = "F1",
            definitions, frequencies, edges
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var catalog = ReviewedRouteCatalog.Load(bytes, Convert.ToHexString(SHA256.HashData(bytes)), out var why);
        Assert.IsNotNull(catalog, why);
        return catalog!;
    }

    private static ActiveRouteSnapshot Start(RouteReleaseGate gate)
    {
        var plan = Route();
        var result = gate.Activate(plan, Catalog(plan));
        Assert.IsTrue(result.Accepted);
        return result.Active!;
    }

    [TestMethod]
    public void FirstPublication_RequiresReviewedFullPlanAndTerminalPair()
    {
        var gate = new RouteReleaseGate();
        var plan = Route();
        Assert.IsFalse(gate.Activate(plan, null).Accepted);
        Assert.IsFalse(gate.Activate(plan, Catalog(plan, assigned: 2)).Accepted);
        var enRouteOnly = plan with { DeparturePositionId = null, ApproachPositionId = null };
        Assert.IsFalse(gate.Activate(enRouteOnly, Catalog(enRouteOnly)).Accepted);
        Assert.IsNull(gate.Active);
        var catalog = Catalog(plan);
        var result = gate.Activate(plan, catalog);
        Assert.IsTrue(result.Accepted);
        Assert.AreEqual(catalog.Sha256, result.Active!.CatalogSha256);
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(plan), result.Active.RouteKey);
        Assert.AreNotEqual(Guid.Empty, result.Active.Stamp);
        Assert.AreEqual(3, result.Active.Assignments.Count);
        ((RouteLeg[])plan.Legs)[0] = new RouteLeg("WRONG", "X");
        Assert.AreEqual("A", gate.Active!.Plan.Legs[0].FromFixId);
        Assert.IsFalse(gate.Activate(Route(), catalog).Accepted);
        Assert.AreSame(result.Active, gate.Active);
    }

    [TestMethod]
    public void IncompleteReroute_KeepsIncumbent_AndDoesNotBlockCorrection()
    {
        var gate = new RouteReleaseGate();
        var current = Start(gate);
        var change = Route("R");
        foreach (var invalid in new ReviewedRouteCatalog?[] { null, Catalog(Route()), Catalog(change, 2) })
        {
            var decision = gate.Reroute(current.Stamp, 1, "X", "CENTER-B", change, invalid);
            Assert.IsFalse(decision.Accepted);
            Assert.AreSame(current, decision.Active);
            Assert.AreSame(current, gate.Active);
            Assert.IsTrue(decision.Diagnostics.Count > 0);
        }
        var replacement = gate.Reroute(current.Stamp, 1, "X", "CENTER-B", change, Catalog(change));
        Assert.IsTrue(replacement.Accepted);
        Assert.AreNotEqual(current.Stamp, replacement.Active!.Stamp);
        Assert.AreEqual("R", replacement.Active.Plan.Legs[1].ToFixId);
        Assert.AreNotEqual(current.CatalogSha256, replacement.Active.CatalogSha256);
        Assert.IsFalse(gate.Reroute(current.Stamp, 1, "X", "CENTER-B", Route(), Catalog(Route())).Accepted);
        Assert.AreSame(replacement.Active, gate.Active);
    }

    [TestMethod]
    public void CoveredButWrongAnchorOrFlownHistory_CannotReplaceCurrentPlan()
    {
        var gate = new RouteReleaseGate();
        var current = Start(gate);
        var change = Route("R");
        var catalog = Catalog(change);
        Assert.IsFalse(gate.Reroute(current.Stamp, 0, "X", "CENTER-B", change, catalog).Accepted);
        Assert.IsFalse(gate.Reroute(current.Stamp, 1, "Y", "CENTER-B", change, catalog).Accepted);
        Assert.IsFalse(gate.Reroute(current.Stamp, 1, "X", "CENTER-C", change, catalog).Accepted);
        Assert.IsFalse(gate.Reroute(current.Stamp, 1, "X", "CENTER-B", change,
            Catalog(change, middle: "CENTER-OTHER")).Accepted);
        var altered = Route("R");
        ((RouteLeg[])altered.Legs)[0] = new RouteLeg("Z", "X");
        Assert.IsFalse(gate.Reroute(current.Stamp, 1, "X", "CENTER-B", altered, Catalog(altered)).Accepted);
        Assert.AreSame(current, gate.Active);
    }

    [TestMethod]
    public void CancelOrReturnToIdenticalRoute_NeverRevivesAnOldStamp()
    {
        var gate = new RouteReleaseGate();
        var original = Start(gate);
        var change = Route("R");
        var revision = Catalog(change);
        Assert.IsTrue(gate.CancelReroutes(original.Stamp));
        Assert.IsFalse(gate.CancelReroutes(original.Stamp));
        Assert.AreEqual(original.RouteKey, gate.Active!.RouteKey);
        Assert.IsFalse(gate.Reroute(original.Stamp, 1, "X", "CENTER-B", change, revision).Accepted);
        var second = gate.Reroute(gate.Active.Stamp, 1, "X", "CENTER-B", change, revision);
        Assert.IsTrue(second.Accepted);
        var back = gate.Reroute(second.Active!.Stamp, 1, "X", "CENTER-B", Route(), Catalog(Route()));
        Assert.IsTrue(back.Accepted);
        Assert.AreEqual(original.RouteKey, back.Active!.RouteKey);
        Assert.AreNotEqual(original.Stamp, back.Active.Stamp);
        Assert.IsFalse(gate.Reroute(original.Stamp, 1, "X", "CENTER-B", change, revision).Accepted);
        Assert.AreSame(back.Active, gate.Active);
    }

    [TestMethod]
    public async Task TwoConcurrentRevisions_AtMostOneCanReplaceTheSameIncumbent()
    {
        var gate = new RouteReleaseGate();
        var stamp = Start(gate).Stamp;
        var plans = new[] { Route("R"), Route("S") };
        var catalogs = plans.Select(p => Catalog(p)).ToArray();
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 2).Select(i => Task.Run(() =>
            gate.Reroute(stamp, 1, "X", "CENTER-B", plans[i], catalogs[i]))));
        Assert.AreEqual(1, outcomes.Count(x => x.Accepted));
        Assert.AreSame(outcomes.Single(x => x.Accepted).Active, gate.Active);
    }
}
