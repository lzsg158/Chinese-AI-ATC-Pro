using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AiracCompatibilityEvaluatorTests
{
    private readonly AiracCompatibilityEvaluator _evaluator = new();

    private static AiracCompatibilityRequest Request() => new()
    {
        Cycles =
        [
            new() { SourceName = "FMS", Cycle = "2413" },
            new() { SourceName = "MSFS", Cycle = "2413" },
            new() { SourceName = "SimBrief", Cycle = "2413" }
        ],
        CycleSetComplete = true,
        RequestedWaypoints = ["WXI", "OLDPT", "AND"],
        AvailableWaypoints = ["WXI", "NEWPT", "AND", "ALT1", "ALT2"],
        AvailableSetComplete = true,
        SubstituteCandidates = new Dictionary<string, IReadOnlyList<string?>>
        {
            ["OLDPT"] = ["NEWPT"]
        }
    };

    [TestMethod]
    public void SingleSubstituteAutoAppliedAndAnnounced()
    {
        var r = _evaluator.Evaluate(Request());
        Assert.AreEqual(AiracCompatibilityStatus.Compatible, r.Status);
        CollectionAssert.AreEqual(new[] { "WXI", "NEWPT", "AND" }, r.FinalWaypoints.ToArray());
        StringAssert.Contains(r.Announcements[0], "自动替代为 NEWPT");
    }

    [TestMethod]
    public void CycleConflictNotSilentlyResolved()
    {
        var req = Request() with
        {
            Cycles = [new() { SourceName = "FMS", Cycle = "2413" },
                      new() { SourceName = "SimBrief", Cycle = "2412" }]
        };
        var r = _evaluator.Evaluate(req);
        Assert.AreEqual(AiracCompatibilityStatus.CycleConflict, r.Status);
        CollectionAssert.AreEqual(new[] { "WXI", "OLDPT", "AND" }, r.FinalWaypoints.ToArray());
    }

    [TestMethod]
    public void MultipleCandidatesNeedPilotConfirmation()
    {
        var req = Request() with
        {
            SubstituteCandidates = new Dictionary<string, IReadOnlyList<string?>>
            { ["OLDPT"] = ["ALT1", "ALT2"] }
        };
        var r = _evaluator.Evaluate(req);
        Assert.AreEqual(AiracCompatibilityStatus.WaypointConflict, r.Status);
        StringAssert.Contains(r.Message, "须飞行员确认");
        var confirmed = _evaluator.Evaluate(req with
        {
            PilotConfirmedSubstitutes = new Dictionary<string, string?> { ["OLDPT"] = "ALT2" }
        });
        Assert.AreEqual(AiracCompatibilityStatus.Compatible, confirmed.Status);
        StringAssert.Contains(confirmed.Announcements[0], "飞行员确认替代为 ALT2");
    }

    [TestMethod]
    public void MissingNoCandidateAndIncompleteReject()
    {
        var noCandidate = _evaluator.Evaluate(Request() with { SubstituteCandidates = null });
        Assert.AreEqual(AiracCompatibilityStatus.WaypointConflict, noCandidate.Status);
        StringAssert.Contains(noCandidate.Message, "不伪造");
        Assert.AreEqual(AiracCompatibilityStatus.Rejected,
            _evaluator.Evaluate(Request() with { CycleSetComplete = false }).Status);
        Assert.AreEqual(AiracCompatibilityStatus.Rejected,
            _evaluator.Evaluate(null).Status);
        Assert.AreEqual(AiracCompatibilityStatus.Rejected, _evaluator.Evaluate(
            Request() with { Cycles = [new() { SourceName = "FMS", Cycle = "2499" }] }).Status);
    }
}
