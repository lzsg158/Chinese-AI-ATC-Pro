using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MetarRunwayVisualRangeEvaluatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 17, 17, 0, 0, TimeSpan.Zero);

    private static readonly MetarFreshnessPolicy FreshnessPolicy =
        new(TimeSpan.FromMinutes(30));

    [TestMethod]
    public void Evaluate_ReturnsFreshExactRunwayObservation()
    {
        var result = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600V1000D R27R/P0800FT -DZ BKN003 08/07 Q1011",
            "EGLL",
            "27l",
            Now,
            FreshnessPolicy);

        Assert.IsTrue(result.IsAvailable);
        Assert.AreEqual(MetarRunwayVisualRangeAssessmentReason.ObservationAvailable, result.Reason);
        Assert.AreEqual("EGLL", result.AirportIdent);
        Assert.AreEqual("27L", result.Runway);
        Assert.AreEqual(600, result.Observation!.MinimumMeters);
        Assert.AreEqual(1000, result.Observation.MaximumMeters!.Value);
        Assert.AreEqual(MetarRunwayVisualRangeTrend.Downward, result.Observation.Trend);
        Assert.AreEqual(new DateTimeOffset(2026, 12, 17, 16, 50, 0, TimeSpan.Zero),
            result.ReportTimeUtc);
        Assert.AreEqual(TimeSpan.FromMinutes(10), result.ReportAge);
    }

    [TestMethod]
    public void Evaluate_RejectsAirportStationMismatch()
    {
        var result = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600 08/07 Q1011",
            "KJFK",
            "27L",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayVisualRangeAssessmentReason.AirportStationMismatch);
    }

    [TestMethod]
    public void Evaluate_RejectsStaleReport()
    {
        var result = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171000Z 18008KT 0800 R27L/0600 08/07 Q1011",
            "EGLL",
            "27L",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayVisualRangeAssessmentReason.ReportStale);
    }

    [TestMethod]
    public void Evaluate_RejectsFutureReport()
    {
        var result = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171701Z 18008KT 0800 R27L/0600 08/07 Q1011",
            "EGLL",
            "27L",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayVisualRangeAssessmentReason.ReportFuture);
    }

    [TestMethod]
    public void Evaluate_RejectsMissingExactRunwayGroup()
    {
        var result = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600 08/07 Q1011",
            "EGLL",
            "27R",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayVisualRangeAssessmentReason.RunwayGroupMissing);
    }

    [TestMethod]
    public void Evaluate_RejectsDuplicateGroupsForRequestedRunway()
    {
        var result = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600 R27L/0800 08/07 Q1011",
            "EGLL",
            "27L",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayVisualRangeAssessmentReason.DuplicateRunwayGroup);
    }

    [TestMethod]
    public void Evaluate_RejectsInvalidAirportRunwayAndPolicy()
    {
        var invalidAirport = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600 08/07 Q1011",
            "egll",
            "27L",
            Now,
            FreshnessPolicy);
        var invalidRunway = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600 08/07 Q1011",
            "EGLL",
            "37",
            Now,
            FreshnessPolicy);
        var invalidPolicy = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600 08/07 Q1011",
            "EGLL",
            "27L",
            Now,
            new MetarFreshnessPolicy(TimeSpan.Zero));
        var invalidNow = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600 08/07 Q1011",
            "EGLL",
            "27L",
            default,
            FreshnessPolicy);

        AssertUnknown(invalidAirport, MetarRunwayVisualRangeAssessmentReason.AirportIdentInvalid);
        AssertUnknown(invalidRunway, MetarRunwayVisualRangeAssessmentReason.RunwayDesignatorInvalid);
        AssertUnknown(invalidPolicy, MetarRunwayVisualRangeAssessmentReason.PolicyInvalid);
        AssertUnknown(invalidNow, MetarRunwayVisualRangeAssessmentReason.EvaluationTimeInvalid);
    }

    [TestMethod]
    public void Evaluate_RejectsInvalidReportTime()
    {
        var result = MetarRunwayVisualRangeEvaluator.Evaluate(
            "METAR EGLL 321650Z 18008KT 0800 R27L/0600 08/07 Q1011",
            "EGLL",
            "27L",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayVisualRangeAssessmentReason.ReportInvalid);
    }

    private static void AssertUnknown(
        MetarRunwayVisualRangeAssessment result,
        MetarRunwayVisualRangeAssessmentReason expectedReason)
    {
        Assert.AreEqual(MetarRunwayVisualRangeAssessmentStatus.Unknown, result.Status);
        Assert.AreEqual(expectedReason, result.Reason);
        Assert.IsFalse(result.IsAvailable);
        Assert.IsNull(result.Observation);
        Assert.IsNull(result.ReportTimeUtc);
        Assert.IsNull(result.ReportAge);
    }
}
