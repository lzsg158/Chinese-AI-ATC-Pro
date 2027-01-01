using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostDescentReviewWorkspaceTests
{
    private static readonly Guid Process = Guid.Parse("8caa8fe2-7aa7-4eee-b0ba-e1267fcb3c47");
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string Session = "synthetic-private-session";
    private static ActiveFlightPlan Plan() => new()
    {
        PreviewVersion = 1, RouteSyntaxValid = true,
        Plan = new()
        {
            Status = SimBriefPlanStatus.Parsed, OriginIcao = "TSTA", DestinationIcao = "TSTB",
            Navlog =
            [
                new() { Identifier = "TSTA", LatitudeDegrees = 0, LongitudeDegrees = 0 },
                new() { Identifier = "TOD", LatitudeDegrees = 0, LongitudeDegrees = 1 },
                new() { Identifier = "TSTB", LatitudeDegrees = 1, LongitudeDegrees = 1 }
            ]
        }
    };
    private static HostDescentTerrainResult Terrain(ActiveFlightPlan plan) =>
        new(HostReviewedDescentCorridorSource.ComputePlanSha256(plan),
            HostLiveDescentTerrainReader.PlanPoints(plan).Select(p => new HostTerrainSample(p, 0)).ToArray(), "fixture");
    private static HostDescentProcedureReviewMaterial Procedure(ActiveFlightPlan plan) =>
        new(HostReviewedDescentCorridorSource.ComputePlanSha256(plan)!, "TSTB",
            new("TEST1", "TEST2", "09", true, [new("FIX", "XX", 1, 1, 0, 1)], [0]),
            [new(0, "FIX", true, null, 20000, ProcedureConstraintStatus.Unverified)]);

    [TestMethod]
    public void PartialAndCompleteObservedReportsNeverClaimApprovalOrIncludeSessionToken()
    {
        var plan = Plan();
        var workspace = new HostDescentReviewWorkspace();
        workspace.Track(Process, 1, 1, Session, plan);
        Assert.IsNull(workspace.ExportJson(Process, 1, 1, Session, plan, Now));
        Assert.IsTrue(workspace.ObserveProcedure(Process, 1, 1, Session, plan, Procedure(plan), Now));
        using (var partial = JsonDocument.Parse(workspace.ExportJson(Process, 1, 1, Session, plan, Now)!))
        {
            Assert.AreEqual(JsonValueKind.Null, partial.RootElement.GetProperty("terrain").ValueKind);
            Assert.AreEqual("not-reviewed", partial.RootElement.GetProperty("approvalStatus").GetString());
        }
        Assert.IsTrue(workspace.ObserveTerrain(Process, 1, 1, Session, plan, Terrain(plan), Now));
        var report = workspace.ExportJson(Process, 1, 1, Session, plan, Now)!;
        Assert.IsFalse(report.Contains(Session));
        Assert.IsFalse(report.Contains(Process.ToString()));
        using var document = JsonDocument.Parse(report);
        Assert.AreEqual(21, document.RootElement.GetProperty("terrain").GetProperty("samples").GetArrayLength());
        Assert.AreEqual("Unverified", document.RootElement.GetProperty("procedure").GetProperty("altitudeChecks")[0].GetProperty("status").GetString());
        Assert.IsFalse(HostReviewedDescentReleasePackage.Parse(System.Text.Encoding.UTF8.GetBytes(report)).Enabled);
    }

    [TestMethod]
    public void ScopeChangesAndBadResultsDoNotReuseOldEvidence()
    {
        var plan = Plan();
        var workspace = new HostDescentReviewWorkspace();
        workspace.Track(Process, 1, 1, Session, plan);
        Assert.IsTrue(workspace.ObserveTerrain(Process, 1, 1, Session, plan, Terrain(plan), Now));
        Assert.IsNull(workspace.ExportJson(Process, 1, 2, Session, plan, Now));
        Assert.IsNull(workspace.ExportJson(Process, 1, 1, Session, plan with {}, Now));
        Assert.IsNull(workspace.ExportJson(Process, 1, 1, Session, plan, Now.AddSeconds(-1)));
        workspace.Track(Process, 1, 2, Session, plan);
        Assert.IsFalse(workspace.ObserveTerrain(Process, 1, 1, Session, plan, Terrain(plan), Now));
        Assert.IsNull(workspace.ExportJson(Process, 1, 2, Session, plan, Now));
        Assert.IsTrue(workspace.ObserveTerrain(Process, 1, 2, Session, plan, Terrain(plan), Now));
        var invalid = Terrain(plan) with { Samples = Terrain(plan).Samples.Take(20).ToArray() };
        Assert.IsFalse(workspace.ObserveTerrain(Process, 1, 2, Session, plan, invalid, Now));
        Assert.IsNull(workspace.ExportJson(Process, 1, 2, Session, plan, Now));
        Assert.IsTrue(workspace.ObserveProcedure(Process, 1, 2, Session, plan, Procedure(plan), Now));
        workspace.Clear();
        Assert.IsNull(workspace.ExportJson(Process, 1, 2, Session, plan, Now));
    }
}
