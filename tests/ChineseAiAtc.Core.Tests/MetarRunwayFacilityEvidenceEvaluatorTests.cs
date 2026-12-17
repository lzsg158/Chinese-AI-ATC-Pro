using System.Text.Json;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MetarRunwayFacilityEvidenceEvaluatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 17, 17, 0, 0, TimeSpan.Zero);

    private static readonly MetarFreshnessPolicy FreshnessPolicy =
        new(TimeSpan.FromMinutes(30));

    private const string FreshRvrReport =
        "METAR ZBXX 171650Z 18008KT 0800 R27/0600 08/07 Q1011";

    private static LiveAirportFacilityReceiverTests.Session OpenSession(int runways = 1) =>
        new LiveAirportFacilityReceiverTests.Session(runways: runways).Open().AlsoPublish();

    [TestMethod]
    public void Evaluate_BindsFreshRvrToOneReviewedPhysicalRunway()
    {
        var session = OpenSession();

        var result = MetarRunwayFacilityEvidenceEvaluator.Evaluate(
            session.Receiver,
            session.Evidence,
            FreshRvrReport,
            "27",
            Now,
            FreshnessPolicy);

        Assert.IsTrue(result.IsAvailable);
        Assert.AreEqual(MetarRunwayFacilityEvidenceReason.ObservationAvailable, result.Reason);
        Assert.AreEqual(session.Evidence.AirportRecordId, result.AirportRecordId);
        Assert.AreEqual("ZBXX", result.AirportIdent);
        Assert.AreEqual("27", result.RequestedRunway);
        Assert.AreEqual("09/27", result.PhysicalRunway);
        Assert.AreEqual(0, result.RunwayFacilityIndex);
        Assert.AreEqual(600, result.Observation!.MinimumMeters);
        Assert.AreEqual(new DateTimeOffset(2026, 12, 17, 16, 50, 0, TimeSpan.Zero),
            result.ReportTimeUtc);
    }

    [TestMethod]
    public void Evaluate_RejectsRunwayNotPresentInReviewedFacility()
    {
        var session = OpenSession();

        var result = MetarRunwayFacilityEvidenceEvaluator.Evaluate(
            session.Receiver,
            session.Evidence,
            FreshRvrReport,
            "36",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayFacilityEvidenceReason.RunwayNotFound);
    }

    [TestMethod]
    public void Evaluate_RejectsAmbiguousDuplicatePhysicalRunwayIdentity()
    {
        var session = OpenSession(runways: 2);

        var result = MetarRunwayFacilityEvidenceEvaluator.Evaluate(
            session.Receiver,
            session.Evidence,
            FreshRvrReport,
            "27",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayFacilityEvidenceReason.RunwayAmbiguous);
    }

    [TestMethod]
    public void Evaluate_RejectsStaleFacilityEvidenceAfterReceiverWithdrawal()
    {
        var session = OpenSession();
        var replacementEvidence = session.Evidence with { ProcessInstance = Guid.NewGuid() };

        var result = MetarRunwayFacilityEvidenceEvaluator.Evaluate(
            session.Receiver,
            replacementEvidence,
            FreshRvrReport,
            "27",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayFacilityEvidenceReason.FacilityUnavailableOrStale);
    }

    [TestMethod]
    public void Evaluate_PropagatesAirportStationMismatchWithoutRvrValue()
    {
        var session = OpenSession();

        var result = MetarRunwayFacilityEvidenceEvaluator.Evaluate(
            session.Receiver,
            session.Evidence,
            "METAR KJFK 171650Z 18008KT 0800 R27/0600 08/07 Q1011",
            "27",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayFacilityEvidenceReason.RvrObservationUnavailable);
        Assert.AreEqual(MetarRunwayVisualRangeAssessmentReason.AirportStationMismatch,
            result.RvrReason);
    }

    [TestMethod]
    public void Evaluate_PropagatesMissingRvrGroupWithoutInventingObservation()
    {
        var session = OpenSession();

        var result = MetarRunwayFacilityEvidenceEvaluator.Evaluate(
            session.Receiver,
            session.Evidence,
            "METAR ZBXX 171650Z 18008KT 0800 08/07 Q1011",
            "27",
            Now,
            FreshnessPolicy);

        AssertUnknown(result, MetarRunwayFacilityEvidenceReason.RvrObservationUnavailable);
        Assert.AreEqual(MetarRunwayVisualRangeAssessmentReason.RunwayGroupMissing,
            result.RvrReason);
    }

    [TestMethod]
    public void Evaluate_RejectsInvalidRunwayAndIncompleteFacilityRows()
    {
        var session = OpenSession();
        var invalidRunway = MetarRunwayFacilityEvidenceEvaluator.Evaluate(
            session.Receiver,
            session.Evidence,
            FreshRvrReport,
            "37",
            Now,
            FreshnessPolicy);

        var incomplete = new LiveAirportFacilityReceiverTests.Session().Open();
        var lines = incomplete.Batch().Where(IsNotRunway);
        incomplete.All(lines);
        var missingFacility = MetarRunwayFacilityEvidenceEvaluator.Evaluate(
            incomplete.Receiver,
            incomplete.Evidence,
            FreshRvrReport,
            "27",
            Now,
            FreshnessPolicy);

        AssertUnknown(invalidRunway, MetarRunwayFacilityEvidenceReason.RunwayDesignatorInvalid);
        AssertUnknown(missingFacility, MetarRunwayFacilityEvidenceReason.FacilityUnavailableOrStale);
    }

    private static bool IsNotRunway(string line)
    {
        using var document = JsonDocument.Parse(line);
        return !document.RootElement.TryGetProperty("kind", out var kind)
            || kind.GetString() != "runway";
    }

    private static void AssertUnknown(
        MetarRunwayFacilityEvidenceAssessment result,
        MetarRunwayFacilityEvidenceReason expectedReason)
    {
        Assert.AreEqual(MetarRunwayFacilityEvidenceStatus.Unknown, result.Status);
        Assert.AreEqual(expectedReason, result.Reason);
        Assert.IsFalse(result.IsAvailable);
        Assert.IsNull(result.Observation);
        Assert.IsNull(result.ReportTimeUtc);
        Assert.IsNull(result.ReportAge);
    }
}

internal static class MetarRunwayFacilitySessionTestExtensions
{
    public static LiveAirportFacilityReceiverTests.Session AlsoPublish(
        this LiveAirportFacilityReceiverTests.Session session)
    {
        session.All(session.Batch());
        return session;
    }
}
