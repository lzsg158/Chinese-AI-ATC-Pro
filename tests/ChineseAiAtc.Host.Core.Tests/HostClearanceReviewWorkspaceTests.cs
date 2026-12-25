using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostClearanceReviewWorkspaceTests
{
    private const string ValidTakeoffJson = """
        {
          "callsign": "TEST123",
          "airportId": "ZAAA",
          "activeStation": "Tower",
          "flightPhase": "Taxi",
          "intent": "RequestTakeoff",
          "runway": "18L",
          "nowUtc": "2026-12-25T12:30:00Z",
          "policy": {
            "trustTrafficProjection": true,
            "trustRunwayObservation": true,
            "trustMetarWeather": true,
            "minimumVisibilityMeters": 5000,
            "maximumWindSpeedKnots": 50,
            "maximumGustKnots": 80
          },
          "evidence": {
            "trafficStatus": "NoConflictWithinProjection",
            "runwayStatus": "NoSurfaceOrLowAircraftDetectedWithinObservedSet",
            "runwayDesignator": "18L",
            "metar": "METAR ZAAA 251200Z 20010KT 9999 SCT030 18/14 Q1013",
            "metarObservedAtUtc": "2026-12-25T12:00:00Z",
            "activeRadioVerified": true
          }
        }
        """;

    [TestMethod]
    public async Task TakeoffReviewWithTrustedCurrentEvidenceIsValidatedForControllerReview()
    {
        var result = await new HostClearanceReviewWorkspace().ReviewAsync(ValidTakeoffJson);

        Assert.IsTrue(result.Evaluated, result.Message);
        Assert.IsNotNull(result.Validation);
        Assert.AreEqual(ClearanceValidationStatus.ValidatedForControllerReview, result.Validation.Status);
        Assert.IsTrue(result.Validation.CanPresentForControllerReview);
        Assert.AreEqual(0, result.Validation.Failures.Count);
        StringAssert.Contains(result.Message, "可提交管制员复核");
        StringAssert.Contains(result.Message, "尚未发出许可");
        Assert.AreEqual(32, result.SessionId.Length);
        Assert.IsNotNull(result.Evidence);
        Assert.AreEqual(TrafficSeparationStatus.Satisfied, result.Evidence.TrafficStatus);
        Assert.AreEqual(RunwayOccupancyStatus.Clear, result.Evidence.RunwayOccupancy);
        Assert.AreEqual(WeatherOperationalStatus.WithinLimits, result.Evidence.WeatherStatus);
        Assert.AreEqual("TEST123", result.Evidence.Callsign);
    }

    [TestMethod]
    public async Task TakeoffReviewWithoutTrustedPolicyIsRejectedAsUnknownEvidence()
    {
        const string json = """
            {
              "callsign": "TEST123",
              "airportId": "ZAAA",
              "activeStation": "Tower",
              "flightPhase": "Taxi",
              "intent": "RequestTakeoff",
              "runway": "18L",
              "nowUtc": "2026-12-25T12:30:00Z",
              "evidence": {
                "trafficStatus": "NoConflictWithinProjection",
                "runwayStatus": "NoSurfaceOrLowAircraftDetectedWithinObservedSet",
                "runwayDesignator": "18L",
                "metar": "METAR ZAAA 251200Z 20010KT 9999 SCT030 18/14 Q1013",
                "metarObservedAtUtc": "2026-12-25T12:00:00Z",
                "activeRadioVerified": true
              }
            }
            """;
        var result = await new HostClearanceReviewWorkspace().ReviewAsync(json);

        Assert.IsTrue(result.Evaluated, result.Message);
        Assert.IsNotNull(result.Validation);
        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Validation.Status);
        Assert.IsTrue(result.Validation.Failures.Contains(ClearanceValidationFailure.RunwayNotClear), "缺少预期失败项。");
        Assert.IsTrue(result.Validation.Failures.Contains(ClearanceValidationFailure.WeatherNotWithinLimits), "缺少预期失败项。");
        Assert.IsTrue(result.Validation.Failures.Contains(ClearanceValidationFailure.TrafficSeparationNotConfirmed), "缺少预期失败项。");
        StringAssert.Contains(result.Message, "未发出许可");
        Assert.IsFalse(result.Validation.CanPresentForControllerReview);
    }

    [TestMethod]
    public async Task TakeoffWithOccupiedRunwayAndPredictedConflictIsRejected()
    {
        var json = ValidTakeoffJson
            .Replace("NoConflictWithinProjection", "ConflictPredicted")
            .Replace("NoSurfaceOrLowAircraftDetectedWithinObservedSet", "AircraftOnRunway");
        var result = await new HostClearanceReviewWorkspace().ReviewAsync(json);

        Assert.IsTrue(result.Evaluated, result.Message);
        Assert.IsNotNull(result.Validation);
        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Validation.Status);
        Assert.IsTrue(result.Validation.Failures.Contains(ClearanceValidationFailure.RunwayNotClear), "缺少预期失败项。");
        Assert.IsTrue(result.Validation.Failures.Contains(ClearanceValidationFailure.TrafficSeparationNotConfirmed), "缺少预期失败项。");
        Assert.IsNotNull(result.Evidence);
        Assert.AreEqual(RunwayOccupancyStatus.Occupied, result.Evidence.RunwayOccupancy);
        Assert.AreEqual(TrafficSeparationStatus.Conflict, result.Evidence.TrafficStatus);
    }

    [TestMethod]
    public async Task TaxiReviewWithValidatedGroundRouteAndNoCrossingIsValidated()
    {
        const string json = """
            {
              "callsign": "CBA123",
              "airportId": "ZBBB",
              "activeStation": "Ground",
              "flightPhase": "Parked",
              "intent": "RequestTaxi",
              "groundRouteId": "G1",
              "nowUtc": "2026-12-25T12:30:00Z",
              "evidence": {
                "activeRadioVerified": true,
                "standAreaStatus": "Clear",
                "groundRouteStatus": "Validated",
                "runwayCrossingStatus": "NotRequired"
              }
            }
            """;
        var result = await new HostClearanceReviewWorkspace().ReviewAsync(json);

        Assert.IsTrue(result.Evaluated, result.Message);
        Assert.IsNotNull(result.Validation);
        Assert.AreEqual(ClearanceValidationStatus.ValidatedForControllerReview, result.Validation.Status);
        Assert.AreEqual(0, result.Validation.Failures.Count);
        Assert.IsNotNull(result.Evidence);
        Assert.AreEqual("G1", result.Evidence.GroundRouteId);
        Assert.AreEqual(GroundRouteValidationStatus.Validated, result.Evidence.GroundRouteStatus);
    }

    [TestMethod]
    public async Task MissingEvidenceAndUnsupportedIntentAreRejectedByTheGate()
    {
        var missingEvidence = await new HostClearanceReviewWorkspace().ReviewAsync("""
            {
              "callsign": "TEST123",
              "airportId": "ZAAA",
              "activeStation": "Tower",
              "flightPhase": "Taxi",
              "intent": "RequestTakeoff",
              "runway": "18L",
              "nowUtc": "2026-12-25T12:30:00Z",
              "evidence": {}
            }
            """);
        Assert.IsTrue(missingEvidence.Evaluated, missingEvidence.Message);
        Assert.IsNotNull(missingEvidence.Validation);
        Assert.AreEqual(ClearanceValidationStatus.Rejected, missingEvidence.Validation.Status);
        Assert.IsTrue(missingEvidence.Validation.Failures.Contains(ClearanceValidationFailure.RunwayNotClear), "缺少预期失败项。");
        Assert.IsTrue(missingEvidence.Validation.Failures.Contains(ClearanceValidationFailure.RadioNotVerified), "缺少预期失败项。");

        var unsupportedIntent = await new HostClearanceReviewWorkspace().ReviewAsync(
            ValidTakeoffJson.Replace("RequestTakeoff", "CheckIn"));
        Assert.IsTrue(unsupportedIntent.Evaluated, unsupportedIntent.Message);
        Assert.IsNotNull(unsupportedIntent.Validation);
        Assert.AreEqual(ClearanceValidationStatus.Rejected, unsupportedIntent.Validation.Status);
        Assert.IsTrue(unsupportedIntent.Validation.Failures.Contains(ClearanceValidationFailure.UnsupportedIntent), "缺少预期失败项。");
    }

    [TestMethod]
    public async Task MalformedRequestAndInvalidSessionSetupAreHostErrors()
    {
        var workspace = new HostClearanceReviewWorkspace();

        var missingStation = await workspace.ReviewAsync(
            ValidTakeoffJson.Replace("\"Tower\"", "\"Unknown\""));
        Assert.IsFalse(missingStation.Evaluated);
        Assert.IsNull(missingStation.Validation);
        StringAssert.Contains(missingStation.Message, "当前席位");

        var malformed = await workspace.ReviewAsync("{");
        Assert.IsFalse(malformed.Evaluated);
        Assert.IsNull(malformed.Validation);
        StringAssert.Contains(malformed.Message, "JSON");

        var missingObservationTime = await workspace.ReviewAsync(
            ValidTakeoffJson.Replace("\"metarObservedAtUtc\": \"2026-12-25T12:00:00Z\",",
                string.Empty));
        Assert.IsFalse(missingObservationTime.Evaluated);
        StringAssert.Contains(missingObservationTime.Message, "metarObservedAtUtc");
    }

    [TestMethod]
    public async Task ReviewFileReadsRequestAndReportsMissingFile()
    {
        var workspace = new HostClearanceReviewWorkspace();
        var path = WriteRequest(ValidTakeoffJson);
        try
        {
            var result = await workspace.ReviewFileAsync(path);
            Assert.IsTrue(result.Evaluated, result.Message);
            Assert.IsNotNull(result.Validation);
            Assert.AreEqual(ClearanceValidationStatus.ValidatedForControllerReview,
                result.Validation.Status);

            var missing = await workspace.ReviewFileAsync(path + ".missing");
            Assert.IsFalse(missing.Evaluated);
            StringAssert.Contains(missing.Message, "未找到");
        }
        finally
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    private static string WriteRequest(string json)
    {
        var folder = Path.Combine(Path.GetTempPath(),
            "ChineseAiAtc-clearance-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "request.json");
        File.WriteAllText(path, json);
        return path;
    }
}
