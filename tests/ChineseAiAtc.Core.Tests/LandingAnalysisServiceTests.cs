using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class LandingAnalysisServiceTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 23, 1, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void Analyze_NormalTouchdown_ReportsMetricsWeatherAndScore()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0, vertical: -220, lat: 40.0001, lon: 116.0001),
                    Ground(1, vertical: 0, groundSpeed: 125, pitch: 2, roll: 1)
                ],
                geometry: Geometry(),
                rules: Rules(
                    Rule("GEAR", LandingRuleCategory.Safety, LandingMetricKind.GearDown, 1, 1, "flag"),
                    Rule("CENTERLINE", LandingRuleCategory.Trajectory, LandingMetricKind.CenterlineDeviationMeters, null, 15, "m"),
                    Rule("VS", LandingRuleCategory.Touchdown, LandingMetricKind.VerticalSpeedFpm, -300, 0, "ft/min"),
                    Rule("GS", LandingRuleCategory.Touchdown, LandingMetricKind.GroundSpeedKnots, 0, 160, "kt")),
                weather: Weather()));

        Assert.AreEqual(1, report.Touchdowns.Count);
        Assert.IsTrue(report.RunwayGeometryAvailable);
        Assert.IsTrue(report.Weather.Usable);
        Assert.IsNotNull(report.Weather.Observation);
        Assert.AreEqual("test-feed", report.Weather.Observation.Source);
        Assert.AreEqual(1013.2, report.Weather.Observation.QnhHectopascals!.Value, 0.001);

        var touchdown = report.Touchdowns[0];
        Assert.AreEqual(LandingTouchdownKind.Normal, touchdown.Kind);
        Assert.AreEqual(1, touchdown.GroupNumber);
        Assert.AreEqual(1.0, touchdown.EvidenceGapSeconds, 0.001);
        Assert.IsFalse(touchdown.GoAroundAfterTouchdown);

        var verticalSpeed = Metric(touchdown, LandingMetricKind.VerticalSpeedFpm);
        Assert.AreEqual(-220.0, verticalSpeed.Value!.Value, 0.001);
        Assert.AreEqual("ft/min", verticalSpeed.Unit);
        StringAssert.Contains(verticalSpeed.Source, "airborne");

        var groundSpeed = Metric(touchdown, LandingMetricKind.GroundSpeedKnots);
        Assert.AreEqual(125.0, groundSpeed.Value!.Value, 0.001);
        Assert.AreEqual("kt", groundSpeed.Unit);
        StringAssert.Contains(groundSpeed.Source, "ground");

        Assert.AreEqual(2.0, Metric(touchdown, LandingMetricKind.PitchDegrees).Value!.Value, 0.001);
        Assert.AreEqual(1.0, Metric(touchdown, LandingMetricKind.RollDegrees).Value!.Value, 0.001);
        Assert.AreEqual(1.0, Metric(touchdown, LandingMetricKind.GearDown).Value!.Value, 0.001);
        Assert.AreEqual(30.0, Metric(touchdown, LandingMetricKind.FlapsDegrees).Value!.Value, 0.001);
        Assert.AreEqual(1.0, Metric(touchdown, LandingMetricKind.SpoilersDeployed).Value!.Value, 0.001);
        Assert.AreEqual(40.0001, Metric(touchdown, LandingMetricKind.TouchdownLatitudeDegrees).Value!.Value, 0.000001);
        Assert.AreEqual(116.0001, Metric(touchdown, LandingMetricKind.TouchdownLongitudeDegrees).Value!.Value, 0.000001);
        Assert.AreEqual(8.52, Metric(touchdown, LandingMetricKind.CenterlineDeviationMeters).Value!.Value, 0.1);
        Assert.AreEqual(11.12, Metric(touchdown, LandingMetricKind.AlongRunwayMeters).Value!.Value, 0.1);
        Assert.AreEqual("m", Metric(touchdown, LandingMetricKind.CenterlineDeviationMeters).Unit);
        Assert.AreEqual(LandingMetricAvailability.Available,
            Metric(touchdown, LandingMetricKind.CenterlineDeviationMeters).Availability);

        Assert.AreEqual(LandingScoringStatus.Complete, touchdown.Scoring.Status);
        Assert.IsTrue(touchdown.Scoring.Passed);
        Assert.IsFalse(touchdown.Scoring.SafetyFailed);
        Assert.AreEqual(100.0, touchdown.Scoring.OverallScore!.Value, 0.001);
        Assert.AreEqual("1.0", touchdown.Scoring.RuleVersion);
        Assert.AreEqual(3, touchdown.Scoring.Layers.Count);
    }

    [TestMethod]
    public void Analyze_CenterlineSignRotatesWithRunwayHeading()
    {
        var geometry = Geometry() with
        {
            TrueHeadingDegrees = 90
        };
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0, lat: 40.0000, lon: 116.0000),
                    Ground(1, lat: 39.9999, lon: 116.0000)
                ],
                geometry: geometry));

        var centerline = Metric(report.Touchdowns[0], LandingMetricKind.CenterlineDeviationMeters);
        Assert.AreEqual(11.12, centerline.Value!.Value, 0.1);
        Assert.AreEqual(0.0, Metric(report.Touchdowns[0], LandingMetricKind.AlongRunwayMeters).Value!.Value, 0.1);
    }

    [TestMethod]
    public void Analyze_BounceWithinWindow_IsSeparateTouchdownInTheSameGroup()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(1),
                    Airborne(2),
                    Ground(3)
                ],
                geometry: Geometry()));

        Assert.AreEqual(2, report.Touchdowns.Count);
        Assert.AreEqual(LandingTouchdownKind.Normal, report.Touchdowns[0].Kind);
        Assert.AreEqual(LandingTouchdownKind.Bounce, report.Touchdowns[1].Kind);
        Assert.AreEqual(1, report.Touchdowns[0].GroupNumber);
        Assert.AreEqual(1, report.Touchdowns[1].GroupNumber);
        Assert.AreEqual(0, report.GoArounds.Count);
    }

    [TestMethod]
    public void Analyze_GoAroundThenLanding_RecordsSubsequentLandingAndGoAround()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(1),
                    Airborne(2, phase: FlightPhase.GoAround, vertical: 0),
                    Airborne(25, phase: FlightPhase.Approach),
                    Ground(26)
                ],
                geometry: Geometry()));

        Assert.AreEqual(1, report.GoArounds.Count);
        Assert.AreEqual(2, report.Touchdowns.Count);
        Assert.AreEqual(LandingTouchdownKind.Normal, report.Touchdowns[0].Kind);
        Assert.IsTrue(report.Touchdowns[0].GoAroundAfterTouchdown);
        Assert.AreEqual(LandingTouchdownKind.SubsequentLanding, report.Touchdowns[1].Kind);
        Assert.IsFalse(report.Touchdowns[1].GoAroundAfterTouchdown);
        Assert.AreEqual(2, report.Touchdowns[1].GroupNumber);
    }

    [TestMethod]
    public void Analyze_GoAroundWithoutTouchdown_IsReportedWithoutTouchdown()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0, phase: FlightPhase.Approach),
                    Airborne(1, phase: FlightPhase.GoAround)
                ]));

        Assert.AreEqual(0, report.Touchdowns.Count);
        Assert.AreEqual(1, report.GoArounds.Count);
        Assert.IsTrue(report.Issues.Any(issue => issue.Code == "NoTouchdownDetected"));
    }

    [TestMethod]
    public void Analyze_MissingRunwayGeometry_DoesNotComputeCenterlineOrRunwayCoordinates()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(1)
                ],
                geometry: null,
                rules: Rules(
                    Rule("VS", LandingRuleCategory.Touchdown, LandingMetricKind.VerticalSpeedFpm, -300, 0, "ft/min"),
                    Rule("GS", LandingRuleCategory.Touchdown, LandingMetricKind.GroundSpeedKnots, 0, 160, "kt"))));

        Assert.IsFalse(report.RunwayGeometryAvailable);
        Assert.IsTrue(report.Issues.Any(issue => issue.Code == "RunwayGeometryUnavailable"));
        var centerline = Metric(report.Touchdowns[0], LandingMetricKind.CenterlineDeviationMeters);
        Assert.AreEqual(LandingMetricAvailability.Missing, centerline.Availability);
        Assert.AreEqual(LandingMetricMissingReason.RunwayGeometryUnavailable, centerline.MissingReason);
        Assert.IsNull(centerline.Value);
        Assert.AreEqual(LandingMetricAvailability.Missing,
            Metric(report.Touchdowns[0], LandingMetricKind.AlongRunwayMeters).Availability);
        Assert.AreEqual(LandingMetricAvailability.Available,
            Metric(report.Touchdowns[0], LandingMetricKind.TouchdownLatitudeDegrees).Availability);
        Assert.AreEqual(LandingScoringStatus.Complete, report.Touchdowns[0].Scoring.Status);
    }

    [TestMethod]
    public void Analyze_GeometryForAnotherRunway_IsNotUsed()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(1)
                ],
                geometry: Geometry() with { RunwayDesignator = "18R" }));

        Assert.IsFalse(report.RunwayGeometryAvailable);
        Assert.IsTrue(report.Issues.Any(issue => issue.Code == "RunwayGeometryMismatch"));
        Assert.AreEqual(
            LandingMetricMissingReason.RunwayGeometryMismatch,
            Metric(report.Touchdowns[0], LandingMetricKind.CenterlineDeviationMeters).MissingReason);
    }

    [TestMethod]
    public void Analyze_RequiredObservationMissing_ReportsAvailableMetricsAndIncompleteScore()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0, pitch: null),
                    Ground(1, pitch: null)
                ],
                geometry: Geometry(),
                rules: Rules(
                    Rule("PITCH", LandingRuleCategory.Trajectory, LandingMetricKind.PitchDegrees, null, 10, "deg"),
                    Rule("VS", LandingRuleCategory.Touchdown, LandingMetricKind.VerticalSpeedFpm, -300, 0, "ft/min"))));

        var pitch = Metric(report.Touchdowns[0], LandingMetricKind.PitchDegrees);
        Assert.AreEqual(LandingMetricAvailability.Missing, pitch.Availability);
        Assert.AreEqual(LandingMetricMissingReason.NotObserved, pitch.MissingReason);
        Assert.AreEqual(LandingScoringStatus.Incomplete, report.Touchdowns[0].Scoring.Status);
        Assert.IsNull(report.Touchdowns[0].Scoring.OverallScore);
        Assert.IsFalse(report.Touchdowns[0].Scoring.Passed);
        Assert.AreEqual(LandingRuleEvaluationStatus.Missing,
            report.Touchdowns[0].Scoring.RuleResults.Single(result => result.Code == "PITCH").Status);
        Assert.AreEqual(LandingRuleEvaluationStatus.Passed,
            report.Touchdowns[0].Scoring.RuleResults.Single(result => result.Code == "VS").Status);
    }

    [TestMethod]
    public void Analyze_GeometryRequiredByRuleButMissing_MakesScoreIncomplete()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(1)
                ],
                rules: Rules(
                    Rule("CENTERLINE", LandingRuleCategory.Trajectory, LandingMetricKind.CenterlineDeviationMeters, null, 15, "m"),
                    Rule("VS", LandingRuleCategory.Touchdown, LandingMetricKind.VerticalSpeedFpm, -300, 0, "ft/min"))));

        Assert.AreEqual(LandingScoringStatus.Incomplete, report.Touchdowns[0].Scoring.Status);
        Assert.AreEqual(LandingRuleEvaluationStatus.Missing,
            report.Touchdowns[0].Scoring.RuleResults.Single(result => result.Code == "CENTERLINE").Status);
    }

    [TestMethod]
    public void Analyze_SafetyFailure_IsNotOffsetByGoodTouchdown()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0, vertical: -50),
                    Ground(1, vertical: 0, gear: false)
                ],
                geometry: Geometry(),
                rules: Rules(
                    Rule("GEAR", LandingRuleCategory.Safety, LandingMetricKind.GearDown, 1, 1, "flag"),
                    Rule("VS", LandingRuleCategory.Touchdown, LandingMetricKind.VerticalSpeedFpm, -300, 0, "ft/min"))));

        var scoring = report.Touchdowns[0].Scoring;
        Assert.AreEqual(LandingScoringStatus.Complete, scoring.Status);
        Assert.IsTrue(scoring.SafetyFailed);
        Assert.IsFalse(scoring.Passed);
        Assert.AreEqual(0.0, scoring.OverallScore!.Value, 0.001);
    }

    [TestMethod]
    public void Analyze_TrajectoryFailure_IsNotOffsetByGoodTouchdown()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0, vertical: -50, lat: 40.0002, lon: 116.0002),
                    Ground(1, vertical: 0, lat: 40.0002, lon: 116.0002)
                ],
                geometry: Geometry(),
                rules: Rules(
                    Rule("CENTERLINE", LandingRuleCategory.Trajectory, LandingMetricKind.CenterlineDeviationMeters, null, 15, "m"),
                    Rule("VS", LandingRuleCategory.Touchdown, LandingMetricKind.VerticalSpeedFpm, -300, 0, "ft/min"))));

        var scoring = report.Touchdowns[0].Scoring;
        Assert.AreEqual(LandingScoringStatus.Complete, scoring.Status);
        Assert.IsFalse(scoring.SafetyFailed);
        Assert.IsFalse(scoring.Passed);
        Assert.AreEqual(0.0, scoring.OverallScore!.Value, 0.001);
    }

    [TestMethod]
    public void Analyze_RuleSetForAnotherAircraft_MakesScoreUnavailable()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(1)
                ],
                geometry: Geometry(),
                rules: Rules(
                    Rule("VS", LandingRuleCategory.Touchdown, LandingMetricKind.VerticalSpeedFpm, -300, 0, "ft/min")) with
                {
                    AircraftType = "OTHER-TYPE"
                }));

        Assert.AreEqual(LandingScoringStatus.Unavailable, report.Touchdowns[0].Scoring.Status);
        Assert.AreEqual("AircraftMismatch", report.Touchdowns[0].Scoring.UnavailableReason);
        Assert.IsTrue(report.Issues.Any(issue => issue.Code == "ScoringRulesUnavailable"));
        Assert.AreEqual(LandingMetricAvailability.Available,
            Metric(report.Touchdowns[0], LandingMetricKind.VerticalSpeedFpm).Availability);
    }

    [TestMethod]
    public void Analyze_RuleSetWithoutEvidence_IsUnavailable()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(1)
                ],
                geometry: Geometry(),
                rules: Rules(
                    Rule("VS", LandingRuleCategory.Touchdown, LandingMetricKind.VerticalSpeedFpm, -300, 0, "ft/min") with
                    {
                        EvidenceReference = " "
                    })));

        Assert.AreEqual(LandingScoringStatus.Unavailable, report.Touchdowns[0].Scoring.Status);
        Assert.AreEqual("InvalidRuleSet", report.Touchdowns[0].Scoring.UnavailableReason);
        Assert.IsTrue(report.Issues.Any(issue => issue.Code == "ScoringRulesUnavailable"));
    }

    [TestMethod]
    public void Analyze_RuleSetForAnotherRunway_IsUnavailable()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(1)
                ],
                geometry: Geometry(),
                rules: Rules(
                    Rule("VS", LandingRuleCategory.Touchdown, LandingMetricKind.VerticalSpeedFpm, -300, 0, "ft/min")) with
                {
                    RunwayDesignator = "18R"
                }));

        Assert.AreEqual(LandingScoringStatus.Unavailable, report.Touchdowns[0].Scoring.Status);
        Assert.AreEqual("RunwayMismatch", report.Touchdowns[0].Scoring.UnavailableReason);
        Assert.IsTrue(report.Issues.Any(issue => issue.Code == "ScoringRulesUnavailable"));
    }

    [TestMethod]
    public void Analyze_NoRuleSet_ReportsMetricsButScoreUnavailable()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(1)
                ],
                geometry: Geometry()));

        Assert.AreEqual(1, report.Touchdowns.Count);
        Assert.AreEqual(LandingScoringStatus.Unavailable, report.Touchdowns[0].Scoring.Status);
        Assert.AreEqual("NoRuleSet", report.Touchdowns[0].Scoring.UnavailableReason);
        Assert.IsNull(report.Touchdowns[0].Scoring.OverallScore);
    }

    [TestMethod]
    public void Analyze_TransitionGapTooLarge_DoesNotInventTouchdown()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0),
                    Ground(10)
                ],
                policy: new LandingAnalysisPolicy { MaximumTransitionGapSeconds = 5 }));

        Assert.AreEqual(0, report.Touchdowns.Count);
        Assert.IsTrue(report.Issues.Any(issue => issue.Code == "TouchdownTransitionGapExceeded"));
    }

    [TestMethod]
    public void Analyze_InvalidObservationValue_IsMarkedMissingInsteadOfCoerced()
    {
        var report = new LandingAnalysisService().Analyze(
            Request(
                [
                    Airborne(0, vertical: double.NaN, pitch: 200),
                    Ground(1, pitch: 200, lat: 200, lon: 116.0001)
                ],
                geometry: Geometry()));

        Assert.AreEqual(LandingMetricMissingReason.InvalidValue,
            Metric(report.Touchdowns[0], LandingMetricKind.VerticalSpeedFpm).MissingReason);
        Assert.AreEqual(LandingMetricMissingReason.InvalidValue,
            Metric(report.Touchdowns[0], LandingMetricKind.PitchDegrees).MissingReason);
        Assert.AreEqual(LandingMetricMissingReason.InvalidValue,
            Metric(report.Touchdowns[0], LandingMetricKind.TouchdownLatitudeDegrees).MissingReason);
        Assert.AreEqual(LandingMetricMissingReason.InvalidValue,
            Metric(report.Touchdowns[0], LandingMetricKind.CenterlineDeviationMeters).MissingReason);
        Assert.IsNull(Metric(report.Touchdowns[0], LandingMetricKind.VerticalSpeedFpm).Value);
    }

    [TestMethod]
    public void Analyze_WeatherContext_MarksUnavailableOrMismatchedObservations()
    {
        var service = new LandingAnalysisService();
        var samples = new[] { Airborne(0), Ground(1) };

        var missing = service.Analyze(Request(samples, geometry: Geometry(), weather: null));
        Assert.IsFalse(missing.Weather.Usable);
        Assert.AreEqual("weather-not-supplied", missing.Weather.UnavailableReason);

        var local = service.Analyze(Request(
            samples,
            geometry: Geometry(),
            weather: Weather() with { Kind = WeatherObservationKind.LocalAmbient }));
        Assert.IsFalse(local.Weather.Usable);
        Assert.AreEqual("not-airport-observation", local.Weather.UnavailableReason);
        Assert.IsNotNull(local.Weather.Observation);

        var mismatched = service.Analyze(Request(
            samples,
            geometry: Geometry(),
            weather: Weather() with { AirportId = "ZGGG" }));
        Assert.IsFalse(mismatched.Weather.Usable);
        Assert.AreEqual("airport-mismatch", mismatched.Weather.UnavailableReason);

        var expired = service.Analyze(Request(
            samples,
            geometry: Geometry(),
            weather: Weather() with { Status = WeatherObservationStatus.Expired }));
        Assert.IsFalse(expired.Weather.Usable);
        Assert.AreEqual("weather-status-Expired", expired.Weather.UnavailableReason);
    }

    [TestMethod]
    public void Analyze_EmptySamples_ReportsNoSamples()
    {
        var report = new LandingAnalysisService().Analyze(Request([], geometry: Geometry()));

        Assert.AreEqual(0, report.Touchdowns.Count);
        Assert.AreEqual(0, report.GoArounds.Count);
        Assert.IsTrue(report.Issues.Any(issue => issue.Code == "NoSamples"));
    }

    private static LandingAnalysisRequest Request(
        IReadOnlyList<LandingAnalysisSample> samples,
        LandingRunwayGeometry? geometry = null,
        LandingScoringRuleSet? rules = null,
        StructuredWeatherObservation? weather = null,
        LandingAnalysisPolicy? policy = null) =>
        new()
        {
            FlightId = "flight-test",
            Callsign = "CCA1234",
            AircraftType = "TEST-A320",
            AirportId = "ZBAA",
            RunwayDesignator = "36L",
            RunwayGeometry = geometry,
            Weather = weather,
            Samples = samples,
            ScoringRules = rules,
            Policy = policy ?? new LandingAnalysisPolicy()
        };

    private static LandingRunwayGeometry Geometry() => new()
    {
        AirportId = "ZBAA",
        RunwayDesignator = "36L",
        ThresholdLatitudeDegrees = 40,
        ThresholdLongitudeDegrees = 116,
        TrueHeadingDegrees = 0,
        LengthMeters = 3_000,
        WidthMeters = 60
    };

    private static StructuredWeatherObservation Weather() => new()
    {
        Kind = WeatherObservationKind.AirportObservation,
        Status = WeatherObservationStatus.Available,
        Source = "test-feed",
        ObservedAt = BaseTime,
        AirportId = "ZBAA",
        QnhHectopascals = 1013.2,
        Issues = []
    };

    private static LandingScoringRuleSet Rules(params LandingScoringRule[] rules) => new()
    {
        RuleSetId = "test-rule-set",
        RuleVersion = "1.0",
        AircraftType = "TEST-A320",
        RunwayDesignator = "36L",
        Rules = rules
    };

    private static LandingScoringRule Rule(
        string code,
        LandingRuleCategory category,
        LandingMetricKind metric,
        double? minimum,
        double? maximum,
        string unit) => new()
    {
        Code = code,
        Category = category,
        Metric = metric,
        Minimum = minimum,
        Maximum = maximum,
        Unit = unit,
        EvidenceReference = "project-test-evidence"
    };

    private static LandingAnalysisSample Airborne(
        int second,
        double? vertical = -200,
        double? pitch = 5,
        double? roll = 0,
        double? lat = 40.0001,
        double? lon = 116.0001,
        double? groundSpeed = 130,
        bool? gear = true,
        double? flaps = 30,
        bool? spoilers = false,
        FlightPhase phase = FlightPhase.Landing) => new()
    {
        TimestampUtc = BaseTime.AddSeconds(second),
        Phase = phase,
        IsOnGround = false,
        VerticalSpeedFpm = vertical,
        GroundSpeedKnots = groundSpeed,
        PitchDegrees = pitch,
        RollDegrees = roll,
        LatitudeDegrees = lat,
        LongitudeDegrees = lon,
        GearDown = gear,
        FlapsDegrees = flaps,
        SpoilersDeployed = spoilers
    };

    private static LandingAnalysisSample Ground(
        int second,
        double? vertical = 0,
        double? pitch = 2,
        double? roll = 1,
        double? lat = 40.0001,
        double? lon = 116.0001,
        double? groundSpeed = 125,
        bool? gear = true,
        double? flaps = 30,
        bool? spoilers = true,
        FlightPhase phase = FlightPhase.Landing) => new()
    {
        TimestampUtc = BaseTime.AddSeconds(second),
        Phase = phase,
        IsOnGround = true,
        VerticalSpeedFpm = vertical,
        GroundSpeedKnots = groundSpeed,
        PitchDegrees = pitch,
        RollDegrees = roll,
        LatitudeDegrees = lat,
        LongitudeDegrees = lon,
        GearDown = gear,
        FlapsDegrees = flaps,
        SpoilersDeployed = spoilers
    };

    private static LandingMetricReport Metric(LandingTouchdownReport touchdown, LandingMetricKind kind) =>
        touchdown.Metrics.Single(metric => metric.Kind == kind);
}
