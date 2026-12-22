using System.Text.Json;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostRoutePreviewWorkspaceTests
{
    private const string OriginAcc = "ACC-CN-CITY-SVC-0001";
    private const string DestinationAcc = "ACC-CN-CITY-0010";

    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    private static HostRoutePreviewWorkspace LoadedWorkspace()
    {
        var workspace = new HostRoutePreviewWorkspace(DataDirectory);
        workspace.Load();
        Assert.IsFalse(workspace.HadLoadWarning, workspace.LoadStatus);
        Assert.IsNotNull(workspace.Plan);
        return workspace;
    }

    private static string RouteJson(int legCount = 2) => JsonSerializer.Serialize(new
    {
        originAirportId = "CN-APT-0001",
        destinationAirportId = "CN-APT-0029",
        navigationVersion = "SIM-NAV-1",
        legs = Enumerable.Range(0, legCount)
            .Select(i => new { fromFixId = $"FIX-{i}", toFixId = $"FIX-{i + 1}" })
            .ToArray()
    });

    private static string ClaimsJson(params (int LegIndex, string PositionId)[] claims) =>
        JsonSerializer.Serialize(new
        {
            claims = claims.Select(claim => new
            {
                legIndex = claim.LegIndex,
                positionId = claim.PositionId
            }).ToArray()
        });

    [TestMethod]
    public void Preview_FormalPlanAndClaims_ReturnsFullAirportTerminalAccChain()
    {
        var result = LoadedWorkspace().Preview(
            RouteJson(), ClaimsJson((0, OriginAcc), (1, DestinationAcc)));

        Assert.IsTrue(result.IsReady,
            string.Join("; ", result.Issues.Select(issue => $"{issue.Code}: {issue.Reason}")));
        Assert.AreEqual("0.4.0", result.PlanVersion);
        Assert.AreEqual("CN-APT-0001", result.OriginAirportId);
        Assert.AreEqual("CN-APT-0029", result.DestinationAirportId);
        Assert.IsTrue(result.RouteKey.Length > 0);
        Assert.AreEqual(11, result.Segments.Count);
        Assert.AreEqual(10, result.Handoffs.Count);
        Assert.AreEqual(0, result.Issues.Count);

        var enroute = result.Segments
            .Where(segment => segment.Kind == FormalRouteSegmentKind.Enroute)
            .ToArray();
        Assert.AreEqual(2, enroute.Length);
        Assert.AreEqual(132.125m, enroute[0].FrequencyMHz);
        Assert.AreEqual(130.225m, enroute[1].FrequencyMHz);

        var combined = result.Handoffs
            .Where(handoff => handoff.IsCombinedApronGroundHandoff)
            .ToArray();
        Assert.AreEqual(2, combined.Length);
        Assert.IsTrue(combined.All(handoff => !handoff.RequiresRetune));
    }

    [TestMethod]
    public void Preview_MissingClaim_BlocksAndReturnsNoPartialSegments()
    {
        var result = LoadedWorkspace().Preview(
            RouteJson(3), ClaimsJson((0, OriginAcc), (2, DestinationAcc)));

        Assert.IsFalse(result.IsReady);
        Assert.AreEqual(0, result.Segments.Count);
        Assert.AreEqual(0, result.Handoffs.Count);
        var issue = result.Issues.Single(item => item.Code == "MISSING_SEGMENT");
        Assert.AreEqual(1, issue.LegIndex);
        Assert.IsFalse(string.IsNullOrWhiteSpace(issue.Reason));
    }

    [TestMethod]
    public void Preview_UnknownClaimedSeat_IsReportedByResolverPerLeg()
    {
        var result = LoadedWorkspace().Preview(
            RouteJson(), ClaimsJson((0, "ACC-NO-SUCH-SECTOR"), (1, DestinationAcc)));

        Assert.IsFalse(result.IsReady);
        Assert.AreEqual(0, result.Segments.Count);
        var issue = result.Issues.Single(item => item.Code == "UNKNOWN_POSITION");
        Assert.AreEqual(0, issue.LegIndex);
        Assert.AreEqual("ACC-NO-SUCH-SECTOR", issue.PositionId);
    }

    [TestMethod]
    public void Preview_MalformedRouteAndClaims_ReturnStableInputCodes()
    {
        var workspace = LoadedWorkspace();

        var badRoute = workspace.Preview("{ not-json", ClaimsJson((0, OriginAcc)));
        Assert.IsFalse(badRoute.IsReady);
        Assert.AreEqual(0, badRoute.Segments.Count);
        Assert.AreEqual("ROUTE_JSON_INVALID", badRoute.Issues.Single().Code);

        var badClaims = workspace.Preview(RouteJson(), "{ not-json");
        Assert.IsFalse(badClaims.IsReady);
        Assert.AreEqual(0, badClaims.Segments.Count);
        Assert.IsTrue(badClaims.RouteKey.Length > 0);
        Assert.AreEqual("CLAIMS_JSON_INVALID", badClaims.Issues.Single().Code);
    }

    [TestMethod]
    public void Preview_UnknownOrDuplicateRouteProperty_IsRejected()
    {
        var workspace = LoadedWorkspace();
        var claims = ClaimsJson((0, OriginAcc), (1, DestinationAcc));

        var unknown = RouteJson().Replace(
            "\"navigationVersion\"", "\"unexpected\": true, \"navigationVersion\"");
        var unknownResult = workspace.Preview(unknown, claims);
        Assert.IsFalse(unknownResult.IsReady);
        Assert.AreEqual("ROUTE_JSON_INVALID", unknownResult.Issues.Single().Code);

        var route = RouteJson();
        var duplicate = route.Replace(
            "\"originAirportId\":\"CN-APT-0001\"",
            "\"originAirportId\":\"CN-APT-0001\",\"originAirportId\":\"CN-APT-0001\"");
        Assert.AreNotEqual(route, duplicate);
        var duplicateResult = workspace.Preview(duplicate, claims);
        Assert.IsFalse(duplicateResult.IsReady);
        Assert.AreEqual("ROUTE_JSON_INVALID", duplicateResult.Issues.Single().Code);
    }

    [TestMethod]
    public void Load_MissingPlan_ReportsWarningAndResolverReturnsPlanRequired()
    {
        var directory = Path.Combine(
            Path.GetTempPath(), "ATC missing route preview " + Guid.NewGuid().ToString("N"));
        var workspace = new HostRoutePreviewWorkspace(directory);

        workspace.Load();

        Assert.IsTrue(workspace.HadLoadWarning);
        Assert.IsNull(workspace.Plan);
        StringAssert.Contains(workspace.LoadStatus, "未找到");
        var result = workspace.Preview(
            RouteJson(), ClaimsJson((0, OriginAcc), (1, DestinationAcc)));
        Assert.IsFalse(result.IsReady);
        Assert.AreEqual(0, result.Segments.Count);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "PLAN_REQUIRED"));
    }

    [TestMethod]
    public void PreviewFiles_ReadsBoundedJsonFilesAndResolves()
    {
        var directory = Path.Combine(
            Path.GetTempPath(), "ATC route preview files " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var routePath = Path.Combine(directory, "route.json");
            var claimsPath = Path.Combine(directory, "claims.json");
            File.WriteAllText(routePath, RouteJson());
            File.WriteAllText(claimsPath, ClaimsJson((0, OriginAcc), (1, DestinationAcc)));

            var result = LoadedWorkspace().PreviewFiles(routePath, claimsPath);

            Assert.IsTrue(result.IsReady,
                string.Join("; ", result.Issues.Select(issue => $"{issue.Code}: {issue.Reason}")));
            Assert.AreEqual(11, result.Segments.Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void PreviewFiles_OversizedRoute_IsRejectedBeforeParsing()
    {
        var directory = Path.Combine(
            Path.GetTempPath(), "ATC oversized route " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var routePath = Path.Combine(directory, "route.json");
            var claimsPath = Path.Combine(directory, "claims.json");
            File.WriteAllBytes(routePath, new byte[HostRoutePreviewWorkspace.MaxInputBytes + 1]);
            File.WriteAllText(claimsPath, ClaimsJson((0, OriginAcc), (1, DestinationAcc)));

            var result = LoadedWorkspace().PreviewFiles(routePath, claimsPath);

            Assert.IsFalse(result.IsReady);
            Assert.AreEqual("ROUTE_FILE_READ", result.Issues.Single().Code);
            StringAssert.Contains(result.Issues.Single().Reason, "2 MiB");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
