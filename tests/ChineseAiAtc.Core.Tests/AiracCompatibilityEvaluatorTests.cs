using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AiracCompatibilityEvaluatorTests
{
    private readonly AiracCompatibilityEvaluator _evaluator = new();
    private static AiracCompatibilityRequest Request()
    {
        var sources = new[] { "FMS", "MSFS", "SimBrief" };
        var cycles = new[] { "2413", "2501", "2612" };
        return new()
        {
            Cycles = sources.Select((s,i) => new AiracCycleEvidence { SourceName = s, Cycle = cycles[i] }).ToArray(),
            CycleSetComplete = true, AvailableSetComplete = true,
            RequestedWaypoints = ["A", "OLDPT", "A"], AvailableWaypoints = ["A", "NEWPT"],
            RouteEvidence = sources.Select((s,i) => new AiracSourceRouteEvidence
            {
                SourceName = s, Cycle = cycles[i], LegsVerified = true,
                Occurrences = [new("A","A","id-a"), new("OLDPT", i == 0 ? "NEWPT" : "OLDPT","id-b"), new("A","A","id-a")]
            }).ToArray()
        };
    }

    [TestMethod]
    public void MixedCyclesAndRepeatedOccurrenceWithEvidenceAccepted()
    {
        var r = _evaluator.Evaluate(Request());
        Assert.IsTrue(r.IsAccepted);
        Assert.IsTrue(r.CyclesDiffer);
        Assert.IsNull(r.AgreedCycle);
        CollectionAssert.AreEqual(new[] { "A", "NEWPT", "A" }, r.FinalWaypoints.ToArray());
    }

    [TestMethod]
    public void NamesAloneOrIncompleteSourcesNeverQualify()
    {
        var req = Request();
        var r = _evaluator.Evaluate(req with { RouteEvidence = null });
        Assert.IsFalse(r.IsAccepted);
        CollectionAssert.AreEqual(req.RequestedWaypoints!.ToArray(), r.FinalWaypoints.ToArray());
        Assert.IsFalse(_evaluator.Evaluate(req with { Cycles = [req.Cycles![0]] }).IsAccepted);
    }

    [TestMethod]
    public void IdentityOrLegConflictPreservesEntireRoute()
    {
        var req = Request();
        var evidence = req.RouteEvidence!.ToArray();
        evidence[2] = evidence[2]! with { Occurrences =
            [new("A","A","id-a"), new("OLDPT","OLDPT","wrong"), new("A","A","id-a")] };
        var result = _evaluator.Evaluate(req with { RouteEvidence = evidence });
        Assert.IsFalse(result.IsAccepted);
        CollectionAssert.AreEqual(new[] { "A", "OLDPT", "A" }, result.FinalWaypoints.ToArray());
        evidence[2] = req.RouteEvidence![2]! with { LegsVerified = false };
        Assert.IsFalse(_evaluator.Evaluate(req with { RouteEvidence = evidence }).IsAccepted);
    }

    [TestMethod]
    public void MultipleCandidatesRequireMatchingConfirmation()
    {
        var req = Request() with { SubstituteCandidates =
            new Dictionary<string, IReadOnlyList<string?>> { ["OLDPT"] = ["NEWPT","OTHER"] } };
        Assert.IsFalse(_evaluator.Evaluate(req).IsAccepted);
        Assert.IsFalse(_evaluator.Evaluate(req with { PilotConfirmedSubstitutes =
            new Dictionary<string,string?> { ["OLDPT"] = "OTHER" } }).IsAccepted);
        Assert.IsTrue(_evaluator.Evaluate(req with { PilotConfirmedSubstitutes =
            new Dictionary<string,string?> { ["OLDPT"] = "NEWPT" } }).IsAccepted);
    }

    [TestMethod]
    public void CandidateEvidenceMustContainResolvedTarget()
    {
        var req = Request() with { SubstituteCandidates =
            new Dictionary<string, IReadOnlyList<string?>> { ["OLDPT"] = ["OTHER"] } };
        var rejected = _evaluator.Evaluate(req);
        Assert.IsFalse(rejected.IsAccepted);
        Assert.AreEqual("AIRAC_TARGET_NOT_CANDIDATE", rejected.Issues[0].Code);
        CollectionAssert.AreEqual(new[] { "A", "OLDPT", "A" }, rejected.FinalWaypoints.ToArray());

        var confirmed = _evaluator.Evaluate(req with { PilotConfirmedSubstitutes =
            new Dictionary<string, string?> { ["OLDPT"] = "NEWPT" } });
        Assert.IsFalse(confirmed.IsAccepted);
        Assert.AreEqual("AIRAC_TARGET_NOT_CANDIDATE", confirmed.Issues[0].Code);
        CollectionAssert.AreEqual(new[] { "A", "OLDPT", "A" }, confirmed.FinalWaypoints.ToArray());
    }

    [TestMethod]
    public void PendingConfirmationListsEvidenceAndClearsAfterConfirmation()
    {
        var req = Request() with { SubstituteCandidates =
            new Dictionary<string, IReadOnlyList<string?>> { ["OLDPT"] = ["NEWPT", "OTHER", "NEWPT", " "] } };
        var pending = _evaluator.Evaluate(req);
        Assert.IsFalse(pending.IsAccepted);
        Assert.AreEqual(1, pending.PendingConfirmations.Count);
        var item = pending.PendingConfirmations[0];
        Assert.AreEqual("OLDPT", item.OriginalWaypoint);
        Assert.AreEqual("NEWPT", item.ResolvedWaypoint);
        CollectionAssert.AreEqual(new[] { "NEWPT", "OTHER" }, item.Candidates.ToArray());

        var confirmed = _evaluator.Evaluate(req with { PilotConfirmedSubstitutes =
            new Dictionary<string, string?> { ["OLDPT"] = "NEWPT" } });
        Assert.IsTrue(confirmed.IsAccepted);
        Assert.AreEqual(0, confirmed.PendingConfirmations.Count);
        CollectionAssert.AreEqual(new[] { "A", "NEWPT", "A" }, confirmed.FinalWaypoints.ToArray());
    }
}
