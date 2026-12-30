using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostLandingAnalysisWorkspaceTests
{
    private static readonly string ValidRequestJson = """
        {
          "FlightId": "T-1",
          "Callsign": "CES123",
          "AircraftType": "A320",
          "AirportId": "ZSPD",
          "RunwayDesignator": "34L",
          "Samples": [
            {
              "TimestampUtc": "2026-12-25T01:00:00Z",
              "Phase": "Approach",
              "IsOnGround": false,
              "AltitudeFeet": 120,
              "HeightAboveGroundFeet": 70,
              "VerticalSpeedFpm": -650,
              "GroundSpeedKnots": 132,
              "PitchDegrees": 3.5,
              "RollDegrees": 0.5,
              "LatitudeDegrees": 31.1440,
              "LongitudeDegrees": 121.8050
            },
            {
              "TimestampUtc": "2026-12-25T01:00:01Z",
              "Phase": "Landing",
              "IsOnGround": true,
              "AltitudeFeet": 15,
              "HeightAboveGroundFeet": 0,
              "VerticalSpeedFpm": -280,
              "GroundSpeedKnots": 126,
              "PitchDegrees": 2.0,
              "RollDegrees": 1.2,
              "LatitudeDegrees": 31.1442,
              "LongitudeDegrees": 121.8052
            }
          ]
        }
        """;

    [TestMethod]
    public void AnalyzeFileReportsObservedValuesAndExplicitMissingMetrics()
    {
        var path = WriteRequest(ValidRequestJson);
        try
        {
            var result = new HostLandingAnalysisWorkspace().AnalyzeFile(path);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.IsNull(result.Error);
            var report = result.Report;
            Assert.IsNotNull(report);
            Assert.AreEqual("CES123", report.Callsign);
            Assert.AreEqual(1, report.Touchdowns.Count);
            var touchdown = report.Touchdowns[0];
            Assert.AreEqual(LandingTouchdownKind.Normal, touchdown.Kind);

            var verticalSpeed = Metric(touchdown, LandingMetricKind.VerticalSpeedFpm);
            Assert.AreEqual(LandingMetricAvailability.Available, verticalSpeed.Availability);
            Assert.AreEqual(-650, verticalSpeed.Value);

            var groundSpeed = Metric(touchdown, LandingMetricKind.GroundSpeedKnots);
            Assert.AreEqual(126, groundSpeed.Value);

            foreach (var metric in new[]
                     {
                         LandingMetricKind.GearDown,
                         LandingMetricKind.FlapsDegrees,
                         LandingMetricKind.SpoilersDeployed
                     })
            {
                var missing = Metric(touchdown, metric);
                Assert.AreEqual(LandingMetricAvailability.Missing, missing.Availability);
                Assert.IsNull(missing.Value);
                Assert.AreEqual(LandingMetricMissingReason.NotObserved, missing.MissingReason);
            }

            var centerline = Metric(touchdown, LandingMetricKind.CenterlineDeviationMeters);
            Assert.AreEqual(LandingMetricAvailability.Missing, centerline.Availability);
            Assert.AreEqual(LandingMetricMissingReason.RunwayGeometryUnavailable, centerline.MissingReason);
            Assert.AreEqual(LandingScoringStatus.Unavailable, touchdown.Scoring.Status);
            Assert.AreEqual("NoRuleSet", touchdown.Scoring.UnavailableReason);
            Assert.IsFalse(report.Weather.Usable);
        }
        finally
        {
            Cleanup(path);
        }
    }

    [TestMethod]
    public void AnalyzeFileUsesSuppliedMatchingRulesAndMarksMissingRule()
    {
        var rules = """
              "ScoringRules": {
                "RuleSetId": "A320-ZSPD-34L-test",
                "RuleVersion": "1",
                "AircraftType": "A320",
                "RunwayDesignator": "34L",
                "Rules": [
                  {
                    "Code": "VS-RANGE",
                    "Category": "Safety",
                    "Metric": "VerticalSpeedFpm",
                    "Minimum": -800,
                    "Maximum": -50,
                    "Unit": "ft/min",
                    "EvidenceReference": "test rule"
                  },
                  {
                    "Code": "FLAPS-REQUIRED",
                    "Category": "Trajectory",
                    "Metric": "FlapsDegrees",
                    "Minimum": 15,
                    "Unit": "deg",
                    "EvidenceReference": "test rule"
                  }
                ]
              },
        """;
        var json = ValidRequestJson.Replace("\"RunwayDesignator\": \"34L\",",
            "\"RunwayDesignator\": \"34L\",\n" + rules);
        var path = WriteRequest(json);
        try
        {
            var result = new HostLandingAnalysisWorkspace().AnalyzeFile(path);

            Assert.IsTrue(result.Succeeded, result.Error);
            var scoring = result.Report!.Touchdowns[0].Scoring;
            Assert.AreEqual(LandingScoringStatus.Incomplete, scoring.Status);
            Assert.AreEqual("A320-ZSPD-34L-test", scoring.RuleSetId);
            Assert.IsFalse(scoring.Passed);
            Assert.IsFalse(scoring.SafetyFailed);
            var vertical = scoring.RuleResults.Single(rule => rule.Code == "VS-RANGE");
            Assert.AreEqual(LandingRuleEvaluationStatus.Passed, vertical.Status);
            Assert.AreEqual(-650, vertical.Value);
            var flaps = scoring.RuleResults.Single(rule => rule.Code == "FLAPS-REQUIRED");
            Assert.AreEqual(LandingRuleEvaluationStatus.Missing, flaps.Status);
        }
        finally
        {
            Cleanup(path);
        }
    }

    [TestMethod]
    public void AnalyzeFileRejectsUnreadableUnsafeAndEmptyRequests()
    {
        var workspace = new HostLandingAnalysisWorkspace();
        var missing = workspace.AnalyzeFile(Path.Combine(
            Path.GetTempPath(), "ChineseAiAtc-missing-" + Guid.NewGuid().ToString("N") + ".json"));
        Assert.IsFalse(missing.Succeeded);
        Assert.IsNotNull(missing.Error);
        Assert.IsNull(missing.Report);

        var blank = workspace.AnalyzeFile("");
        Assert.IsFalse(blank.Succeeded);
        Assert.IsNull(blank.Report);

        var malformed = WriteRequest("{ not json");
        var noSamples = WriteRequest("{ \"Samples\": [] }");
        var nullPolicy = WriteRequest("{ \"Policy\": null, \"Samples\": [ { \"TimestampUtc\": \"2026-12-25T01:00:00Z\" } ] }");
        var nullSample = WriteRequest("{ \"Samples\": [ null ] }");
        try
        {
            Assert.IsFalse(workspace.AnalyzeFile(malformed).Succeeded);
            var emptyResult = workspace.AnalyzeFile(noSamples);
            Assert.IsFalse(emptyResult.Succeeded);
            StringAssert.Contains(emptyResult.Error, "不包含");
            StringAssert.Contains(workspace.AnalyzeFile(nullPolicy).Error, "时间策略");
            StringAssert.Contains(workspace.AnalyzeFile(nullSample).Error, "空采样");
        }
        finally
        {
            Cleanup(malformed);
            Cleanup(noSamples);
            Cleanup(nullPolicy);
            Cleanup(nullSample);
        }
    }

    [TestMethod]
    public void AnalyzeFileReadsEmptySamplesFromLocalFlightRecord()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ChineseAiAtc-tests-" + Guid.NewGuid().ToString("N"));
        var recordsDirectory = Path.Combine(folder, "flights");
        Directory.CreateDirectory(recordsDirectory);
        try
        {
            var recorder = new HostCrewEventRecorder(recordsDirectory);
            recorder.Begin("FLT-LAND", "CES1234", FlightPhase.Landing);
            recorder.RecordStatusObserved("FLT-LAND", FlightPhase.Landing, new AircraftSnapshot
            {
                Callsign = "CES1234",
                Latitude = 31.1440,
                Longitude = 121.8050,
                AltitudeFeet = 50,
                GroundSpeedKnots = 130,
                VerticalSpeedFpm = -300,
                IsOnGround = false
            });
            recorder.RecordStatusObserved("FLT-LAND", FlightPhase.Landing, new AircraftSnapshot
            {
                Callsign = "CES1234",
                Latitude = 31.1442,
                Longitude = 121.8052,
                AltitudeFeet = 12,
                GroundSpeedKnots = 124,
                VerticalSpeedFpm = 0,
                IsOnGround = true
            });
            recorder.End();

            var requestPath = Path.Combine(folder, "request.json");
            File.WriteAllText(requestPath, """
                {
                  "FlightId": "FLT-LAND",
                  "AircraftType": "A320",
                  "Samples": []
                }
                """);
            var result = new HostLandingAnalysisWorkspace(
                new HostFlightRecordWorkspace(recordsDirectory)).AnalyzeFile(requestPath);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.AreEqual("request+flight-record", result.Source);
            var report = result.Report;
            Assert.IsNotNull(report);
            Assert.AreEqual("CES1234", report.Callsign);
            Assert.AreEqual(1, report.Touchdowns.Count);
            Assert.AreEqual(-300, Metric(report.Touchdowns[0], LandingMetricKind.VerticalSpeedFpm).Value);
            Assert.AreEqual(124, Metric(report.Touchdowns[0], LandingMetricKind.GroundSpeedKnots).Value);
            var pitch = Metric(report.Touchdowns[0], LandingMetricKind.PitchDegrees);
            Assert.AreEqual(LandingMetricAvailability.Missing, pitch.Availability);
            Assert.AreEqual(LandingMetricMissingReason.NotObserved, pitch.MissingReason);
            var flaps = Metric(report.Touchdowns[0], LandingMetricKind.FlapsDegrees);
            Assert.AreEqual(LandingMetricAvailability.Missing, flaps.Availability);

            // The normal product entry no longer needs the request JSON.
            var latest = new HostLandingAnalysisWorkspace(
                new HostFlightRecordWorkspace(recordsDirectory)).AnalyzeLatestRecordedLanding();
            Assert.IsTrue(latest.Succeeded, latest.Error);
            Assert.AreEqual("latest-flight-record", latest.Source);
            Assert.IsNotNull(latest.Report);
            Assert.AreEqual("FLT-LAND", latest.Report.FlightId);
            Assert.AreEqual(1, latest.Report.Touchdowns.Count);
            Assert.IsFalse(latest.Report.RunwayGeometryAvailable);
            Assert.AreEqual(LandingMetricAvailability.Missing,
                Metric(latest.Report.Touchdowns[0], LandingMetricKind.PitchDegrees).Availability);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void AnalyzeFileRejectsOversizedRequest()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ChineseAiAtc-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "oversized.json");
        try
        {
            File.WriteAllText(path, new string(' ', HostLandingAnalysisWorkspace.MaximumRequestBytes + 1));
            var result = new HostLandingAnalysisWorkspace().AnalyzeFile(path);
            Assert.IsFalse(result.Succeeded);
            Assert.IsNull(result.Report);
            StringAssert.Contains(result.Error, "上限");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static LandingMetricReport Metric(LandingTouchdownReport touchdown, LandingMetricKind kind) =>
        touchdown.Metrics.Single(metric => metric.Kind == kind);

    private static string WriteRequest(string json)
    {
        var folder = Path.Combine(Path.GetTempPath(), "ChineseAiAtc-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "request.json");
        File.WriteAllText(path, json);
        return path;
    }

    private static void Cleanup(string path)
    {
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }
}
