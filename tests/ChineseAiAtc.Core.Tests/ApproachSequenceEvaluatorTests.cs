using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-06 / V06 adversarial tests: ordering, 90 s separation, cumulative
// delay advice, and fail-closed evidence validation.
[TestClass]
public sealed class ApproachSequenceEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 5, 0, 0, TimeSpan.Zero);
    private readonly ApproachSequenceEvaluator _evaluator = new();

    private static RunwayApproachTrafficRecord Record(
        string id, double? eta, string? source = RunwayEvidenceSources.TrustedSimulator,
        DateTimeOffset? observed = null, string airport = "CN-APT-0001", string runway = "18L") => new()
        {
            AircraftId = id,
            AirportRecordId = airport,
            RunwayDesignator = runway,
            EstimatedSecondsToTouchdown = eta,
            Source = source,
            ObservedAtUtc = observed ?? Now.AddSeconds(-5)
        };

    private static ApproachSequenceRequest Request(
        IReadOnlyList<RunwayApproachTrafficRecord?>? approaches, bool? complete = true) => new()
        {
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            EvaluationTimeUtc = Now,
            Approaches = approaches,
            ApproachSetComplete = complete
        };

    [TestMethod]
    public void DefaultResultIsRejectedWithNoEntriesOrText()
    {
        var result = new ApproachSequenceResult();
        Assert.AreEqual(ApproachSequenceStatus.Rejected, result.Status);
        Assert.IsFalse(result.IsAccepted);
        Assert.AreEqual(0, result.Entries.Count);
        Assert.AreEqual(string.Empty, result.ChineseText);
    }

    [TestMethod]
    public void OrdersByTouchdownEstimateAndStatesNotAClearance()
    {
        var result = _evaluator.Evaluate(Request(
            [Record("sim:c", 600), Record("sim:a", 300), Record("sim:b", 450)]));
        Assert.AreEqual(ApproachSequenceStatus.Sequenced, result.Status);
        CollectionAssert.AreEqual(
            new[] { "sim:a", "sim:b", "sim:c" },
            result.Entries.Select(e => e.AircraftId).ToArray());
        Assert.IsTrue(result.Entries.All(e => e.SuggestedDelaySeconds == 0));
        StringAssert.Contains(result.ChineseText, "不是着陆许可");
    }

    [TestMethod]
    public void TooClosePairGetsCumulativeDelayAdviceAndConflictStatus()
    {
        var result = _evaluator.Evaluate(Request(
            [Record("sim:a", 300), Record("sim:b", 330), Record("sim:c", 360)]));
        Assert.AreEqual(ApproachSequenceStatus.SequencedWithConflicts, result.Status);
        Assert.IsFalse(result.IsAccepted);
        Assert.AreEqual(ApproachSequenceEntryStatus.SpacingOk, result.Entries[0].Status);
        Assert.AreEqual(ApproachSequenceEntryStatus.TooCloseToPredecessor, result.Entries[1].Status);
        Assert.AreEqual(60, result.Entries[1].SuggestedDelaySeconds);
        // Cumulative: c must wait behind b's adjusted 390 + 90 = 480.
        Assert.AreEqual(120, result.Entries[2].SuggestedDelaySeconds);
        StringAssert.Contains(result.Entries[1].ChineseAdvice, "不是着陆许可");
    }

    [TestMethod]
    public void ExactlyNinetySecondsIsAccepted()
    {
        var result = _evaluator.Evaluate(Request([Record("sim:a", 300), Record("sim:b", 390)]));
        Assert.AreEqual(ApproachSequenceStatus.Sequenced, result.Status);
    }

    [TestMethod]
    public void EqualEstimatesConflictWithDeterministicOrder()
    {
        var result = _evaluator.Evaluate(Request([Record("sim:b", 300), Record("sim:a", 300)]));
        Assert.AreEqual(ApproachSequenceStatus.SequencedWithConflicts, result.Status);
        Assert.AreEqual("sim:a", result.Entries[0].AircraftId);
        Assert.AreEqual(90, result.Entries[1].SuggestedDelaySeconds);
    }

    [TestMethod]
    public void OrdersAndSpacesUsingNormalizedTouchdownTime()
    {
        // Raw estimates would order b before a; normalized to the
        // evaluation clock a is 280 s and b is 283 s.
        var ordering = _evaluator.Evaluate(Request(
        [
            Record("sim:a", 300, observed: Now.AddSeconds(-20)),
            Record("sim:b", 285, observed: Now.AddSeconds(-2))
        ]));
        Assert.AreEqual(ApproachSequenceStatus.SequencedWithConflicts, ordering.Status);
        Assert.AreEqual("sim:a", ordering.Entries[0].AircraftId);
        Assert.AreEqual("sim:b", ordering.Entries[1].AircraftId);
        Assert.AreEqual(280, ordering.Entries[0].EstimatedSecondsToTouchdown);

        // Raw gap is 100 s but normalized gap is 80 s, below the minimum.
        var spacing = _evaluator.Evaluate(Request(
        [
            Record("sim:a", 300),
            Record("sim:b", 400, observed: Now.AddSeconds(-20))
        ]));
        Assert.AreEqual(ApproachSequenceStatus.SequencedWithConflicts, spacing.Status);
        Assert.IsTrue(spacing.Issues.Any(i =>
            i.Code == "APPROACH_TOUCHDOWN_SEPARATION_INSUFFICIENT"));
    }

    [TestMethod]
    public void UntrustedSourceRejectsWholeSequence()
    {
        var result = _evaluator.Evaluate(Request(
            [Record("sim:a", 300), Record("sim:b", 500, source: "x")]));
        Assert.AreEqual(ApproachSequenceStatus.Rejected, result.Status);
        Assert.AreEqual(0, result.Entries.Count);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "APPROACH_SOURCE_UNTRUSTED"));
    }

    [TestMethod]
    public void IncompleteOrMissingOrEmptySetRejected()
    {
        Assert.AreEqual(ApproachSequenceStatus.Rejected,
            _evaluator.Evaluate(Request([Record("sim:a", 300)], complete: null)).Status);
        Assert.AreEqual(ApproachSequenceStatus.Rejected,
            _evaluator.Evaluate(Request(null)).Status);
        Assert.AreEqual(ApproachSequenceStatus.Rejected,
            _evaluator.Evaluate(Request([])).Status);
    }

    [TestMethod]
    public void NullRecordAndDuplicateAircraftRejected()
    {
        Assert.AreEqual(ApproachSequenceStatus.Rejected,
            _evaluator.Evaluate(Request([Record("sim:a", 300), null])).Status);
        var duplicate = _evaluator.Evaluate(Request(
            [Record("sim:a", 300), Record("SIM:A", 500)]));
        Assert.AreEqual(ApproachSequenceStatus.Rejected, duplicate.Status);
        Assert.IsTrue(duplicate.Issues.Any(i => i.Code == "DUPLICATE_APPROACH"));
    }

    [TestMethod]
    public void StaleFutureAndNonUtcEvidenceRejected()
    {
        Assert.AreEqual(ApproachSequenceStatus.Rejected, _evaluator.Evaluate(Request(
            [Record("sim:a", 300, observed: Now.AddSeconds(-31))])).Status);
        Assert.AreEqual(ApproachSequenceStatus.Rejected, _evaluator.Evaluate(Request(
            [Record("sim:a", 300, observed: Now.AddSeconds(1))])).Status);
        Assert.AreEqual(ApproachSequenceStatus.Rejected, _evaluator.Evaluate(Request(
            [Record("sim:a", 300, observed: Now.ToOffset(TimeSpan.FromHours(8)))])).Status);
    }

    [TestMethod]
    public void MissingNanFractionalAndOutOfRangeEtaRejected()
    {
        foreach (var eta in new double?[] { null, double.NaN, double.PositiveInfinity, 300.5, -1, 3601 })
        {
            var result = _evaluator.Evaluate(Request([Record("sim:a", eta)]));
            Assert.AreEqual(ApproachSequenceStatus.Rejected, result.Status, $"eta={eta}");
        }
    }

    [TestMethod]
    public void AirportOrRunwayMismatchRejected()
    {
        Assert.AreEqual(ApproachSequenceStatus.Rejected, _evaluator.Evaluate(Request(
            [Record("sim:a", 300, airport: "CN-APT-0002")])).Status);
        Assert.AreEqual(ApproachSequenceStatus.Rejected, _evaluator.Evaluate(Request(
            [Record("sim:a", 300, runway: "36R")])).Status);
    }

    [TestMethod]
    public void InvalidOptionsThrow()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            new ApproachSequenceEvaluator(new ApproachSequenceOptions
            {
                MinTouchdownSeparationSeconds = double.NaN
            }));
    }
}
