using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostRouteReleaseCoordinatorTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static RoutePlan Route(string via = "Y") =>
        new("AP-A", "AP-B", "SIM-NAV", new RouteLeg[]
        {
            new("A", "X"), new("X", via), new(via, "B")
        }) { DeparturePositionId = "DEP", ApproachPositionId = "APP" };

    private static string RouteJson(RoutePlan plan) => JsonSerializer.Serialize(plan, Json);

    private static (string Json, string Sha) Catalog(RoutePlan plan, int assigned = 3)
    {
        var positions = new[] { "CENTER-A", "CENTER-B", "CENTER-C" };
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
            new("DEP", positions[0]), new(positions[0], positions[1]), new(positions[1], positions[2]),
            new(positions[2], "APP")
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1, coverageVersion = "C1", frequencyVersion = "F1",
            definitions, frequencies, edges
        }, Json);
        return (Encoding.UTF8.GetString(bytes), Convert.ToHexString(SHA256.HashData(bytes)));
    }

    [TestMethod]
    public void Activate_WithReviewedCatalogAndFullRoute_PublishesActiveState()
    {
        var coordinator = new HostRouteReleaseCoordinator();
        var plan = Route();
        var (catalogJson, sha) = Catalog(plan);

        var result = coordinator.Activate("flight-1", RouteJson(plan), catalogJson, sha);

        Assert.IsTrue(result.Accepted, result.Message);
        Assert.AreEqual("ACTIVE", result.Code);
        Assert.IsNotNull(result.Active);
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(plan), result.Active!.RouteKey);
        Assert.AreEqual(sha, result.Active.CatalogSha256);
        Assert.AreEqual(3, result.Active.Assignments.Count);
        Assert.AreSame(result.Active, coordinator.ActiveRoute("flight-1"));

        var again = coordinator.Activate("flight-1", RouteJson(plan), catalogJson, sha);
        Assert.IsFalse(again.Accepted);
        Assert.AreEqual("ALREADY_ACTIVE", again.Code);
        Assert.AreSame(result.Active, again.Active);
        Assert.AreSame(result.Active, coordinator.ActiveRoute("flight-1"));
    }

    [TestMethod]
    public void Activate_RejectsInvalidPinCatalogOrRoute_WithoutPublishing()
    {
        var coordinator = new HostRouteReleaseCoordinator();
        var plan = Route();
        var (catalogJson, sha) = Catalog(plan);

        var noCatalog = coordinator.Activate("flight-1", RouteJson(plan), null, null);
        Assert.IsFalse(noCatalog.Accepted);
        Assert.AreEqual("NO_REVIEWED_CATALOG", noCatalog.Code);
        Assert.IsNull(noCatalog.Active);

        var noPin = coordinator.Activate("flight-1", RouteJson(plan), catalogJson, null);
        Assert.IsFalse(noPin.Accepted);
        Assert.AreEqual("PIN_REQUIRED", noPin.Code);

        var wrongPin = coordinator.Activate("flight-1", RouteJson(plan), catalogJson, new string('0', 64));
        Assert.IsFalse(wrongPin.Accepted);
        Assert.AreEqual("PIN_MISMATCH", wrongPin.Code);

        var badRoute = coordinator.Activate("flight-1", "{ not-json", catalogJson, sha);
        Assert.IsFalse(badRoute.Accepted);
        Assert.AreEqual("ROUTE_JSON_INVALID", badRoute.Code);

        var badCatalog = coordinator.Activate("flight-1", RouteJson(plan), "{}",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("{}"))));
        Assert.IsFalse(badCatalog.Accepted);
        Assert.AreNotEqual("ACTIVE", badCatalog.Code);
        Assert.IsNull(coordinator.ActiveRoute("flight-1"));
    }

    [TestMethod]
    public void Reroute_RequiresAnchorAndKeepsIncumbentOnFailure()
    {
        var coordinator = new HostRouteReleaseCoordinator();
        var plan = Route();
        var (catalogJson, sha) = Catalog(plan);
        var active = coordinator.Activate("flight-1", RouteJson(plan), catalogJson, sha).Active!;
        var revised = Route("R");
        var (revisedJson, revisedSha) = Catalog(revised);

        var wrongAnchor = coordinator.Reroute("flight-1", active.Stamp, 1, "Y", "CENTER-B",
            RouteJson(revised), revisedJson, revisedSha);
        Assert.IsFalse(wrongAnchor.Accepted);
        Assert.AreEqual("ANCHOR_MISMATCH", wrongAnchor.Code);
        Assert.AreSame(active, wrongAnchor.Active);
        Assert.AreSame(active, coordinator.ActiveRoute("flight-1"));

        var accepted = coordinator.Reroute("flight-1", active.Stamp, 1, "X", "CENTER-B",
            RouteJson(revised), revisedJson, revisedSha);
        Assert.IsTrue(accepted.Accepted, accepted.Message);
        Assert.AreEqual("REROUTED", accepted.Code);
        Assert.AreEqual("R", accepted.Active!.Plan.Legs[1].ToFixId);
        Assert.AreNotEqual(active.Stamp, accepted.Active.Stamp);
        Assert.AreNotEqual(active.CatalogSha256, accepted.Active.CatalogSha256);

        var stale = coordinator.Reroute("flight-1", active.Stamp, 1, "X", "CENTER-B",
            RouteJson(plan), catalogJson, sha);
        Assert.IsFalse(stale.Accepted);
        Assert.AreEqual("STALE_ACTIVATION", stale.Code);
        Assert.AreSame(accepted.Active, stale.Active);
    }

    [TestMethod]
    public void CancelReroute_InvalidatesStampAndPreservesPlan()
    {
        var coordinator = new HostRouteReleaseCoordinator();
        var plan = Route();
        var (catalogJson, sha) = Catalog(plan);
        var active = coordinator.Activate("flight-1", RouteJson(plan), catalogJson, sha).Active!;

        var cancelled = coordinator.CancelReroute("flight-1", active.Stamp);
        Assert.IsTrue(cancelled.Accepted);
        Assert.AreEqual("CANCELLED", cancelled.Code);
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(plan), cancelled.Active!.RouteKey);
        Assert.AreNotEqual(active.Stamp, cancelled.Active.Stamp);

        var oldStamp = coordinator.CancelReroute("flight-1", active.Stamp);
        Assert.IsFalse(oldStamp.Accepted);
        Assert.AreEqual("STALE_ACTIVATION", oldStamp.Code);
        Assert.AreSame(cancelled.Active, coordinator.ActiveRoute("flight-1"));
    }

    [TestMethod]
    public void FlightsHaveIndependentGateState()
    {
        var coordinator = new HostRouteReleaseCoordinator();
        var plan = Route();
        var (catalogJson, sha) = Catalog(plan);

        Assert.IsNull(coordinator.ActiveRoute("flight-a"));
        var a = coordinator.Activate("flight-a", RouteJson(plan), catalogJson, sha);
        Assert.IsTrue(a.Accepted, a.Message);
        Assert.IsNull(coordinator.ActiveRoute("flight-b"));

        var b = coordinator.Activate("flight-b", RouteJson(Route("R")), Catalog(Route("R")).Json,
            Catalog(Route("R")).Sha);
        Assert.IsTrue(b.Accepted, b.Message);
        Assert.AreNotSame(a.Active, b.Active);
        Assert.AreSame(a.Active, coordinator.ActiveRoute("flight-a"));
    }

    [TestMethod]
    public void ActivateFiles_ReadsBoundedInputsAndReportsMissingFiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), "atc-route-release-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var plan = Route();
            var (catalogJson, sha) = Catalog(plan);
            var routePath = Path.Combine(directory, "route.json");
            var catalogPath = Path.Combine(directory, "catalog.json");
            File.WriteAllText(routePath, RouteJson(plan));
            File.WriteAllText(catalogPath, catalogJson);

            var coordinator = new HostRouteReleaseCoordinator();
            var missingCatalog = coordinator.ActivateFiles("flight-1", routePath, null, sha);
            Assert.IsFalse(missingCatalog.Accepted);
            Assert.AreEqual("CATALOG_FILE_REQUIRED", missingCatalog.Code);

            var missingRoute = coordinator.ActivateFiles("flight-1", null, catalogPath, sha);
            Assert.IsFalse(missingRoute.Accepted);
            Assert.AreEqual("ROUTE_FILE_REQUIRED", missingRoute.Code);

            var accepted = coordinator.ActivateFiles("flight-1", routePath, catalogPath, sha);
            Assert.IsTrue(accepted.Accepted, accepted.Message);
            Assert.AreEqual(sha, accepted.Active!.CatalogSha256);

            File.WriteAllBytes(routePath, new byte[HostRoutePreviewWorkspace.MaxInputBytes + 1]);
            var oversized = coordinator.ActivateFiles("flight-2", routePath, catalogPath, sha);
            Assert.IsFalse(oversized.Accepted);
            Assert.AreEqual("INPUT_FILE_READ", oversized.Code);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static SimBriefPlanResult Ofp(params string[] fixes) => new()
    {
        Status = SimBriefPlanStatus.Parsed,
        Source = SimBriefPlanSource.OperatorProvided,
        Navlog = fixes.Select(id => new SimBriefNavlogFix { Identifier = id }).ToArray()
    };

    [TestMethod]
    public void ActivatePlan_FromAcceptedOfpAndReviewedCatalog_PublishesNormalizedRoute()
    {
        var coordinator = new HostRouteReleaseCoordinator();
        var ofp = Ofp("A", "X", "Y", "B");
        var built = SimBriefRoutePlanBuilder.Build(ofp, "AP-A", "AP-B", "SIM-NAV", "DEP", "APP");
        Assert.IsTrue(built.IsComplete, string.Join(" ", built.Issues.Select(i => i.Code)));
        var (catalogJson, sha) = Catalog(built.Plan!);

        var result = coordinator.ActivatePlan("flight-1", ofp, "AP-A", "AP-B", "SIM-NAV",
            "DEP", "APP", catalogJson, sha);

        Assert.IsTrue(result.Accepted, result.Message);
        Assert.AreEqual("ACTIVE", result.Code);
        Assert.IsNotNull(result.Active);
        Assert.AreEqual("FIX:A", result.Active!.Plan.Legs[0].FromFixId);
        Assert.AreEqual("FIX:B", result.Active.Plan.Legs[^1].ToFixId);
        Assert.AreEqual(sha, result.Active.CatalogSha256);
        Assert.AreSame(result.Active, coordinator.ActiveRoute("flight-1"));
    }

    [TestMethod]
    public void ActivatePlan_RejectsIncompletePlanOrMissingCatalog_WithoutPublishing()
    {
        var coordinator = new HostRouteReleaseCoordinator();

        var missingPlan = coordinator.ActivatePlan("flight-1", null, "AP-A", "AP-B", "SIM-NAV",
            "DEP", "APP", "{}", new string('0', 64));
        Assert.IsFalse(missingPlan.Accepted);
        Assert.AreEqual("ROUTE_PLAN_UNAVAILABLE", missingPlan.Code);
        Assert.IsNull(missingPlan.Active);

        var singlePoint = coordinator.ActivatePlan("flight-1", Ofp("A"), "AP-A", "AP-B", "SIM-NAV",
            "DEP", "APP", "{}", new string('0', 64));
        Assert.IsFalse(singlePoint.Accepted);
        Assert.AreEqual("ROUTE_POINTS_INSUFFICIENT", singlePoint.Code);

        var noCatalog = coordinator.ActivatePlan("flight-1", Ofp("A", "B"), "AP-A", "AP-B",
            "SIM-NAV", "DEP", "APP", null, null);
        Assert.IsFalse(noCatalog.Accepted);
        Assert.AreEqual("NO_REVIEWED_CATALOG", noCatalog.Code);
        Assert.IsNull(coordinator.ActiveRoute("flight-1"));
    }

    [TestMethod]
    public void ActivatePlanFiles_ReadsCatalogAndKeepsIncumbentOnFailure()
    {
        var directory = Path.Combine(Path.GetTempPath(), "atc-route-plan-release-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var coordinator = new HostRouteReleaseCoordinator();
            var ofp = Ofp("A", "X", "Y", "B");
            var built = SimBriefRoutePlanBuilder.Build(ofp, "AP-A", "AP-B", "SIM-NAV", "DEP", "APP");
            var (catalogJson, sha) = Catalog(built.Plan!);
            var catalogPath = Path.Combine(directory, "catalog.json");
            File.WriteAllText(catalogPath, catalogJson);

            var accepted = coordinator.ActivatePlanFiles("flight-1", ofp, "AP-A", "AP-B",
                "SIM-NAV", "DEP", "APP", catalogPath, sha);
            Assert.IsTrue(accepted.Accepted, accepted.Message);
            var incumbent = accepted.Active;

            var failed = coordinator.ActivatePlanFiles("flight-1", Ofp("A", "B"), "AP-A", "AP-B",
                "SIM-NAV", "DEP", "APP", Path.Combine(directory, "missing.json"), sha);
            Assert.IsFalse(failed.Accepted);
            Assert.AreEqual("INPUT_FILE_READ", failed.Code);
            Assert.AreSame(incumbent, failed.Active);
            Assert.AreSame(incumbent, coordinator.ActiveRoute("flight-1"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
