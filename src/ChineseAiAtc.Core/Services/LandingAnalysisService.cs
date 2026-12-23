using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Offline MOD-34 landing-analysis engine. It segments on-ground transitions,
/// classifies bounce/go-around/next landings, reports every available or missing
/// observation, and scores only when a matching, evidenced rule set exists.
/// </summary>
public sealed class LandingAnalysisService
{
    private const double EarthRadiusMeters = 6_371_008.8;
    private const double DegreesToRadians = Math.PI / 180.0;

    /// <summary>Signed centerline deviation is positive to the right of the inbound centerline.</summary>
    public const string CenterlineSignConvention = "positive right of inbound centerline";

    public LandingAnalysisReport Analyze(LandingAnalysisRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Policy.IsValid)
            throw new ArgumentOutOfRangeException(
                nameof(request.Policy),
                "MaximumTransitionGapSeconds must be in (0, 60] and BounceWindowSeconds in (0, 120].");

        var issues = new List<LandingAnalysisIssue>();
        var samples = PrepareSamples(request, issues);
        var (geometry, geometryMissingReason) = ResolveGeometry(request, issues);
        var weather = BuildWeather(request);
        var preparedRules = PrepareRules(request.ScoringRules, request);
        if (preparedRules.UnavailableReason is not null
            && preparedRules.UnavailableReason != "NoRuleSet")
        {
            issues.Add(new LandingAnalysisIssue(
                "ScoringRulesUnavailable",
                preparedRules.UnavailableReason));
        }

        var touchdownIndices = FindTouchdowns(samples, request.Policy, issues);
        var goAroundIndices = FindGoArounds(samples);

        if (samples.Count > 0 && touchdownIndices.Count == 0)
            issues.Add(new LandingAnalysisIssue("NoTouchdownDetected", "No reliable airborne-to-ground transition was found."));

        var touchdowns = new List<LandingTouchdownReport>();
        var previousTouchdownIndex = -1;
        var groupNumber = 0;

        for (var touchdownOrdinal = 0; touchdownOrdinal < touchdownIndices.Count; touchdownOrdinal++)
        {
            var touchdownIndex = touchdownIndices[touchdownOrdinal];
            var previousAirborne = samples[touchdownIndex - 1];
            var touchdownSample = samples[touchdownIndex];
            var goAroundBetween = previousTouchdownIndex >= 0
                && goAroundIndices.Any(index => index > previousTouchdownIndex && index < touchdownIndex);

            LandingTouchdownKind kind;
            if (previousTouchdownIndex < 0)
            {
                kind = LandingTouchdownKind.Normal;
                groupNumber = 1;
            }
            else
            {
                var gap = (touchdownSample.TimestampUtc - samples[previousTouchdownIndex].TimestampUtc).TotalSeconds;
                if (gap > 0 && gap <= request.Policy.BounceWindowSeconds && !goAroundBetween)
                {
                    kind = LandingTouchdownKind.Bounce;
                }
                else
                {
                    kind = LandingTouchdownKind.SubsequentLanding;
                    groupNumber++;
                }
            }

            var nextTouchdownIndex = touchdownOrdinal + 1 < touchdownIndices.Count
                ? touchdownIndices[touchdownOrdinal + 1]
                : (int?)null;
            var goAroundAfter = goAroundIndices.Any(index =>
                index > touchdownIndex
                && (nextTouchdownIndex is null || index < nextTouchdownIndex.Value));

            var metrics = BuildMetrics(
                samples,
                touchdownIndex - 1,
                touchdownIndex,
                geometry,
                geometryMissingReason);
            var scoring = EvaluateScoring(metrics, preparedRules, request);

            touchdowns.Add(new LandingTouchdownReport
            {
                TouchdownNumber = touchdownOrdinal + 1,
                GroupNumber = groupNumber,
                Kind = kind,
                TouchdownTimestampUtc = touchdownSample.TimestampUtc,
                PreviousAirborneSample = previousAirborne,
                TouchdownSample = touchdownSample,
                EvidenceGapSeconds = Math.Max(
                    0,
                    (touchdownSample.TimestampUtc - previousAirborne.TimestampUtc).TotalSeconds),
                GoAroundAfterTouchdown = goAroundAfter,
                Metrics = metrics,
                Scoring = scoring
            });

            previousTouchdownIndex = touchdownIndex;
        }

        return new LandingAnalysisReport
        {
            FlightId = request.FlightId,
            Callsign = request.Callsign,
            AircraftType = request.AircraftType,
            AirportId = request.AirportId,
            RunwayDesignator = request.RunwayDesignator,
            RunwayGeometryAvailable = geometry is not null,
            Weather = weather,
            Touchdowns = touchdowns,
            GoArounds = goAroundIndices
                .Select(index => new LandingGoAroundReport
                {
                    SampleIndex = index,
                    TimestampUtc = samples[index].TimestampUtc,
                    Sample = samples[index]
                })
                .ToArray(),
            Issues = issues
        };
    }

    private static List<LandingAnalysisSample> PrepareSamples(
        LandingAnalysisRequest request,
        List<LandingAnalysisIssue> issues)
    {
        if (request.Samples is null)
        {
            issues.Add(new LandingAnalysisIssue("NoSamples", "No landing samples were supplied."));
            return [];
        }

        var samples = new List<LandingAnalysisSample>();
        foreach (var sample in request.Samples)
        {
            if (sample is null)
            {
                issues.Add(new LandingAnalysisIssue("NullSampleSkipped", "A null landing sample was skipped."));
                continue;
            }

            samples.Add(sample);
        }

        if (samples.Count == 0)
            issues.Add(new LandingAnalysisIssue("NoSamples", "No landing samples were supplied."));

        return samples
            .OrderBy(sample => sample.TimestampUtc)
            .ToList();
    }

    private static (LandingRunwayGeometry? Geometry, LandingMetricMissingReason MissingReason) ResolveGeometry(
        LandingAnalysisRequest request,
        List<LandingAnalysisIssue> issues)
    {
        var geometry = request.RunwayGeometry;
        if (geometry is null)
        {
            issues.Add(new LandingAnalysisIssue(
                "RunwayGeometryUnavailable",
                "No runway geometry was supplied; centerline and runway-coordinate metrics are not computed."));
            return (null, LandingMetricMissingReason.RunwayGeometryUnavailable);
        }

        if (!geometry.IsStructurallyValid)
        {
            issues.Add(new LandingAnalysisIssue(
                "RunwayGeometryInvalid",
                "Runway geometry is incomplete or invalid; centerline and runway-coordinate metrics are not computed."));
            return (null, LandingMetricMissingReason.RunwayGeometryInvalid);
        }

        if (!string.Equals(geometry.AirportId.Trim(), request.AirportId.Trim(), StringComparison.OrdinalIgnoreCase)
            || !string.Equals(geometry.RunwayDesignator.Trim(), request.RunwayDesignator.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new LandingAnalysisIssue(
                "RunwayGeometryMismatch",
                "Runway geometry belongs to a different airport or runway; it is not used."));
            return (null, LandingMetricMissingReason.RunwayGeometryMismatch);
        }

        return (geometry, LandingMetricMissingReason.None);
    }

    private static LandingWeatherContext BuildWeather(LandingAnalysisRequest request)
    {
        var observation = request.Weather;
        if (observation is null)
            return new LandingWeatherContext { UnavailableReason = "weather-not-supplied" };

        if (observation.Kind != WeatherObservationKind.AirportObservation)
            return new LandingWeatherContext
            {
                Observation = observation,
                UnavailableReason = "not-airport-observation"
            };

        if (string.IsNullOrWhiteSpace(observation.AirportId))
            return new LandingWeatherContext
            {
                Observation = observation,
                UnavailableReason = "airport-missing"
            };

        if (string.IsNullOrWhiteSpace(request.AirportId)
            || !string.Equals(observation.AirportId.Trim(), request.AirportId.Trim(), StringComparison.OrdinalIgnoreCase))
            return new LandingWeatherContext
            {
                Observation = observation,
                UnavailableReason = "airport-mismatch"
            };

        if (!observation.IsUsableForAtis)
            return new LandingWeatherContext
            {
                Observation = observation,
                UnavailableReason = $"weather-status-{observation.Status}"
            };

        return new LandingWeatherContext
        {
            Observation = observation,
            Usable = true
        };
    }

    private static List<int> FindTouchdowns(
        IReadOnlyList<LandingAnalysisSample> samples,
        LandingAnalysisPolicy policy,
        List<LandingAnalysisIssue> issues)
    {
        var touchdowns = new List<int>();
        for (var index = 1; index < samples.Count; index++)
        {
            var previous = samples[index - 1];
            var current = samples[index];
            if (previous.IsOnGround || !current.IsOnGround)
                continue;

            var gap = (current.TimestampUtc - previous.TimestampUtc).TotalSeconds;
            if (gap <= 0)
            {
                issues.Add(new LandingAnalysisIssue(
                    "TouchdownTransitionTimeNotIncreasing",
                    $"A ground transition at {current.TimestampUtc:O} does not advance time; it is not treated as a reliable touchdown."));
                continue;
            }

            if (gap > policy.MaximumTransitionGapSeconds)
            {
                issues.Add(new LandingAnalysisIssue(
                    "TouchdownTransitionGapExceeded",
                    $"A ground transition at {current.TimestampUtc:O} has a {gap:0.###}-second sample gap; it is not treated as a reliable touchdown."));
                continue;
            }

            touchdowns.Add(index);
        }

        return touchdowns;
    }

    private static List<int> FindGoArounds(IReadOnlyList<LandingAnalysisSample> samples)
    {
        var indices = new List<int>();
        for (var index = 0; index < samples.Count; index++)
        {
            if (samples[index].Phase != FlightPhase.GoAround)
                continue;

            if (index == 0 || samples[index - 1].Phase != FlightPhase.GoAround)
                indices.Add(index);
        }

        return indices;
    }

    private static LandingMetricReport[] BuildMetrics(
        IReadOnlyList<LandingAnalysisSample> samples,
        int previousIndex,
        int touchdownIndex,
        LandingRunwayGeometry? geometry,
        LandingMetricMissingReason geometryMissingReason)
    {
        var previous = samples[previousIndex];
        var touchdown = samples[touchdownIndex];
        var previousSource = DescribeSample(previousIndex, previous);
        var touchdownSource = DescribeSample(touchdownIndex, touchdown);

        var latitude = BuildDoubleMetric(
            LandingMetricKind.TouchdownLatitudeDegrees,
            touchdown.LatitudeDegrees,
            touchdownSource,
            -90,
            90);
        var longitude = BuildDoubleMetric(
            LandingMetricKind.TouchdownLongitudeDegrees,
            touchdown.LongitudeDegrees,
            touchdownSource,
            -180,
            180);

        var alongRunway = new LandingMetricReport
        {
            Kind = LandingMetricKind.AlongRunwayMeters,
            Unit = UnitFor(LandingMetricKind.AlongRunwayMeters),
            Availability = LandingMetricAvailability.Missing,
            MissingReason = geometryMissingReason,
            Source = "runway geometry unavailable"
        };
        var centerline = new LandingMetricReport
        {
            Kind = LandingMetricKind.CenterlineDeviationMeters,
            Unit = UnitFor(LandingMetricKind.CenterlineDeviationMeters),
            Availability = LandingMetricAvailability.Missing,
            MissingReason = geometryMissingReason,
            Source = "runway geometry unavailable"
        };

        if (geometry is not null)
        {
            var runwaySource = $"runway geometry {geometry.AirportId.Trim()}/{geometry.RunwayDesignator.Trim()} + {touchdownSource}";
            if (latitude.Availability == LandingMetricAvailability.Missing
                || longitude.Availability == LandingMetricAvailability.Missing)
            {
                var positionReason = latitude.MissingReason != LandingMetricMissingReason.None
                    ? latitude.MissingReason
                    : longitude.MissingReason;
                alongRunway = new LandingMetricReport
                {
                    Kind = LandingMetricKind.AlongRunwayMeters,
                    Unit = UnitFor(LandingMetricKind.AlongRunwayMeters),
                    Availability = LandingMetricAvailability.Missing,
                    MissingReason = positionReason,
                    Source = runwaySource
                };
                centerline = new LandingMetricReport
                {
                    Kind = LandingMetricKind.CenterlineDeviationMeters,
                    Unit = UnitFor(LandingMetricKind.CenterlineDeviationMeters),
                    Availability = LandingMetricAvailability.Missing,
                    MissingReason = positionReason,
                    Source = runwaySource
                };
            }
            else
            {
                var (along, cross) = ProjectToRunway(
                    touchdown.LatitudeDegrees!.Value,
                    touchdown.LongitudeDegrees!.Value,
                    geometry);
                alongRunway = new LandingMetricReport
                {
                    Kind = LandingMetricKind.AlongRunwayMeters,
                    Unit = UnitFor(LandingMetricKind.AlongRunwayMeters),
                    Value = along,
                    Availability = LandingMetricAvailability.Available,
                    Source = runwaySource
                };
                centerline = new LandingMetricReport
                {
                    Kind = LandingMetricKind.CenterlineDeviationMeters,
                    Unit = UnitFor(LandingMetricKind.CenterlineDeviationMeters),
                    Value = cross,
                    Availability = LandingMetricAvailability.Available,
                    Source = runwaySource
                };
            }
        }

        var pitch = SelectDouble(
            LandingMetricKind.PitchDegrees,
            touchdown.PitchDegrees,
            touchdownSource,
            previous.PitchDegrees,
            previousSource,
            -90,
            90);
        var roll = SelectDouble(
            LandingMetricKind.RollDegrees,
            touchdown.RollDegrees,
            touchdownSource,
            previous.RollDegrees,
            previousSource,
            -180,
            180);
        var gear = SelectFlag(
            LandingMetricKind.GearDown,
            touchdown.GearDown,
            touchdownSource,
            previous.GearDown,
            previousSource);
        var flaps = SelectDouble(
            LandingMetricKind.FlapsDegrees,
            touchdown.FlapsDegrees,
            touchdownSource,
            previous.FlapsDegrees,
            previousSource,
            0,
            100);
        var spoilers = SelectFlag(
            LandingMetricKind.SpoilersDeployed,
            touchdown.SpoilersDeployed,
            touchdownSource,
            previous.SpoilersDeployed,
            previousSource);

        return
        [
            new LandingMetricReport
            {
                Kind = LandingMetricKind.VerticalSpeedFpm,
                Unit = UnitFor(LandingMetricKind.VerticalSpeedFpm),
                Value = ValidateDouble(previous.VerticalSpeedFpm, -100_000, 100_000)
                    ? previous.VerticalSpeedFpm
                    : null,
                Availability = ValidateDouble(previous.VerticalSpeedFpm, -100_000, 100_000)
                    ? LandingMetricAvailability.Available
                    : LandingMetricAvailability.Missing,
                MissingReason = ValidateDouble(previous.VerticalSpeedFpm, -100_000, 100_000)
                    ? LandingMetricMissingReason.None
                    : (previous.VerticalSpeedFpm is null
                        ? LandingMetricMissingReason.NotObserved
                        : LandingMetricMissingReason.InvalidValue),
                Source = previousSource
            },
            BuildDoubleMetric(
                LandingMetricKind.GroundSpeedKnots,
                touchdown.GroundSpeedKnots,
                touchdownSource,
                0,
                1_000),
            pitch,
            roll,
            latitude,
            longitude,
            alongRunway,
            centerline,
            gear,
            flaps,
            spoilers
        ];
    }

    private static LandingMetricReport BuildDoubleMetric(
        LandingMetricKind kind,
        double? value,
        string source,
        double minimum,
        double maximum)
    {
        var valid = ValidateDouble(value, minimum, maximum);
        return new LandingMetricReport
        {
            Kind = kind,
            Unit = UnitFor(kind),
            Value = valid ? value : null,
            Availability = valid ? LandingMetricAvailability.Available : LandingMetricAvailability.Missing,
            MissingReason = valid
                ? LandingMetricMissingReason.None
                : (value is null
                    ? LandingMetricMissingReason.NotObserved
                    : LandingMetricMissingReason.InvalidValue),
            Source = source
        };
    }

    private static LandingMetricReport SelectDouble(
        LandingMetricKind kind,
        double? first,
        string firstSource,
        double? second,
        string secondSource,
        double minimum,
        double maximum)
    {
        if (first is not null)
            return BuildDoubleMetric(kind, first, firstSource, minimum, maximum);

        if (second is not null)
            return BuildDoubleMetric(kind, second, secondSource, minimum, maximum);

        return new LandingMetricReport
        {
            Kind = kind,
            Unit = UnitFor(kind),
            Availability = LandingMetricAvailability.Missing,
            MissingReason = LandingMetricMissingReason.NotObserved,
            Source = firstSource
        };
    }

    private static LandingMetricReport SelectFlag(
        LandingMetricKind kind,
        bool? first,
        string firstSource,
        bool? second,
        string secondSource)
    {
        if (first is not null)
            return BuildFlagMetric(kind, first, firstSource);

        if (second is not null)
            return BuildFlagMetric(kind, second, secondSource);

        return new LandingMetricReport
        {
            Kind = kind,
            Unit = UnitFor(kind),
            Availability = LandingMetricAvailability.Missing,
            MissingReason = LandingMetricMissingReason.NotObserved,
            Source = firstSource
        };
    }

    private static LandingMetricReport BuildFlagMetric(LandingMetricKind kind, bool? value, string source)
    {
        if (value is null)
            return new LandingMetricReport
            {
                Kind = kind,
                Unit = UnitFor(kind),
                Availability = LandingMetricAvailability.Missing,
                MissingReason = LandingMetricMissingReason.NotObserved,
                Source = source
            };

        return new LandingMetricReport
        {
            Kind = kind,
            Unit = UnitFor(kind),
            Value = value.Value ? 1 : 0,
            Availability = LandingMetricAvailability.Available,
            Source = source
        };
    }

    private static bool ValidateDouble(double? value, double minimum, double maximum) =>
        value is { } number && double.IsFinite(number) && number >= minimum && number <= maximum;

    private static string DescribeSample(int index, LandingAnalysisSample sample) =>
        $"sample[{index}] {sample.TimestampUtc.ToString("O", CultureInfo.InvariantCulture)} ({(sample.IsOnGround ? "ground" : "airborne")})";

    private static (double AlongRunwayMeters, double CrossRunwayMeters) ProjectToRunway(
        double latitudeDegrees,
        double longitudeDegrees,
        LandingRunwayGeometry geometry)
    {
        var meanLatitudeRadians = ((latitudeDegrees + geometry.ThresholdLatitudeDegrees) / 2.0) * DegreesToRadians;
        var northMeters = (latitudeDegrees - geometry.ThresholdLatitudeDegrees)
            * DegreesToRadians
            * EarthRadiusMeters;
        var eastMeters = (longitudeDegrees - geometry.ThresholdLongitudeDegrees)
            * DegreesToRadians
            * EarthRadiusMeters
            * Math.Cos(meanLatitudeRadians);

        var headingDegrees = geometry.TrueHeadingDegrees >= 360
            ? geometry.TrueHeadingDegrees - 360
            : geometry.TrueHeadingDegrees;
        var headingRadians = headingDegrees * DegreesToRadians;
        var along = northMeters * Math.Cos(headingRadians) + eastMeters * Math.Sin(headingRadians);
        var cross = eastMeters * Math.Cos(headingRadians) - northMeters * Math.Sin(headingRadians);
        return (along, cross);
    }

    private static string UnitFor(LandingMetricKind kind) => kind switch
    {
        LandingMetricKind.VerticalSpeedFpm => "ft/min",
        LandingMetricKind.GroundSpeedKnots => "kt",
        LandingMetricKind.PitchDegrees => "deg",
        LandingMetricKind.RollDegrees => "deg",
        LandingMetricKind.TouchdownLatitudeDegrees => "deg",
        LandingMetricKind.TouchdownLongitudeDegrees => "deg",
        LandingMetricKind.AlongRunwayMeters => "m",
        LandingMetricKind.CenterlineDeviationMeters => "m",
        LandingMetricKind.GearDown => "flag",
        LandingMetricKind.FlapsDegrees => "deg",
        LandingMetricKind.SpoilersDeployed => "flag",
        _ => string.Empty
    };

    private static PreparedRules PrepareRules(
        LandingScoringRuleSet? rules,
        LandingAnalysisRequest request)
    {
        if (rules is null)
            return new PreparedRules(null, [], "NoRuleSet");

        if (string.IsNullOrWhiteSpace(rules.RuleSetId)
            || string.IsNullOrWhiteSpace(rules.RuleVersion)
            || string.IsNullOrWhiteSpace(rules.AircraftType)
            || string.IsNullOrWhiteSpace(rules.RunwayDesignator)
            || rules.Rules is null
            || rules.Rules.Count == 0)
            return new PreparedRules(rules, [], "InvalidRuleSet");

        if (string.IsNullOrWhiteSpace(request.AircraftType)
            || string.IsNullOrWhiteSpace(request.RunwayDesignator))
            return new PreparedRules(rules, [], "AircraftOrRunwayMissing");

        if (!string.Equals(rules.AircraftType.Trim(), request.AircraftType.Trim(), StringComparison.OrdinalIgnoreCase))
            return new PreparedRules(rules, [], "AircraftMismatch");

        if (!string.Equals(rules.RunwayDesignator.Trim(), request.RunwayDesignator.Trim(), StringComparison.OrdinalIgnoreCase))
            return new PreparedRules(rules, [], "RunwayMismatch");

        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in rules.Rules)
        {
            if (rule is null
                || string.IsNullOrWhiteSpace(rule.Code)
                || !codes.Add(rule.Code)
                || !Enum.IsDefined(rule.Category)
                || !Enum.IsDefined(rule.Metric)
                || rule.Minimum is null && rule.Maximum is null
                || rule.Minimum is { } minimum && !double.IsFinite(minimum)
                || rule.Maximum is { } maximum && !double.IsFinite(maximum)
                || rule.Minimum is { } minimum2 && rule.Maximum is { } maximum2 && minimum2 > maximum2
                || !string.Equals(rule.Unit, UnitFor(rule.Metric), StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(rule.EvidenceReference))
                return new PreparedRules(rules, [], "InvalidRuleSet");
        }

        return new PreparedRules(rules, rules.Rules, null);
    }

    private static LandingScoringResult EvaluateScoring(
        IReadOnlyList<LandingMetricReport> metrics,
        PreparedRules prepared,
        LandingAnalysisRequest request)
    {
        if (prepared.UnavailableReason is not null)
        {
            return new LandingScoringResult
            {
                Status = LandingScoringStatus.Unavailable,
                UnavailableReason = prepared.UnavailableReason,
                RuleSetId = prepared.RuleSet?.RuleSetId ?? string.Empty,
                RuleVersion = prepared.RuleSet?.RuleVersion ?? string.Empty,
                AircraftType = prepared.RuleSet?.AircraftType ?? string.Empty,
                RunwayDesignator = prepared.RuleSet?.RunwayDesignator ?? string.Empty
            };
        }

        var ruleResults = new List<LandingRuleResult>();
        foreach (var rule in prepared.Rules)
        {
            var metric = metrics.First(report => report.Kind == rule.Metric);
            if (metric.Availability == LandingMetricAvailability.Missing)
            {
                ruleResults.Add(new LandingRuleResult
                {
                    Code = rule.Code,
                    Category = rule.Category,
                    Metric = rule.Metric,
                    Unit = rule.Unit,
                    Minimum = rule.Minimum,
                    Maximum = rule.Maximum,
                    Status = LandingRuleEvaluationStatus.Missing,
                    EvidenceReference = rule.EvidenceReference
                });
                continue;
            }

            var value = metric.Value!.Value;
            var passed = (rule.Minimum is null || value >= rule.Minimum.Value)
                && (rule.Maximum is null || value <= rule.Maximum.Value);
            ruleResults.Add(new LandingRuleResult
            {
                Code = rule.Code,
                Category = rule.Category,
                Metric = rule.Metric,
                Unit = rule.Unit,
                Minimum = rule.Minimum,
                Maximum = rule.Maximum,
                Value = value,
                Status = passed ? LandingRuleEvaluationStatus.Passed : LandingRuleEvaluationStatus.Failed,
                EvidenceReference = rule.EvidenceReference
            });
        }

        var safetyFailed = ruleResults.Any(result =>
            result.Category == LandingRuleCategory.Safety
            && result.Status == LandingRuleEvaluationStatus.Failed);

        if (ruleResults.Any(result => result.Status == LandingRuleEvaluationStatus.Missing))
        {
            return new LandingScoringResult
            {
                Status = LandingScoringStatus.Incomplete,
                RuleSetId = prepared.RuleSet!.RuleSetId,
                RuleVersion = prepared.RuleSet.RuleVersion,
                AircraftType = prepared.RuleSet.AircraftType,
                RunwayDesignator = prepared.RuleSet.RunwayDesignator,
                RuleResults = ruleResults,
                Passed = false,
                SafetyFailed = safetyFailed
            };
        }

        var layers = Enum.GetValues<LandingRuleCategory>()
            .Select(category => new LandingLayerScore
            {
                Category = category,
                PassedRules = ruleResults.Count(result =>
                    result.Category == category && result.Status == LandingRuleEvaluationStatus.Passed),
                FailedRules = ruleResults.Count(result =>
                    result.Category == category && result.Status == LandingRuleEvaluationStatus.Failed)
            })
            .Where(layer => layer.PassedRules + layer.FailedRules > 0)
            .Select(layer => layer with
            {
                Score = 100.0 * layer.PassedRules / (layer.PassedRules + layer.FailedRules),
                Passed = layer.FailedRules == 0
            })
            .ToArray();

        return new LandingScoringResult
        {
            Status = LandingScoringStatus.Complete,
            RuleSetId = prepared.RuleSet!.RuleSetId,
            RuleVersion = prepared.RuleSet.RuleVersion,
            AircraftType = prepared.RuleSet.AircraftType,
            RunwayDesignator = prepared.RuleSet.RunwayDesignator,
            RuleResults = ruleResults,
            Layers = layers,
            OverallScore = layers.Length == 0 ? null : layers.Min(layer => layer.Score),
            Passed = layers.Length > 0 && layers.All(layer => layer.Passed),
            SafetyFailed = safetyFailed
        };
    }

    private sealed record PreparedRules(
        LandingScoringRuleSet? RuleSet,
        IReadOnlyList<LandingScoringRule> Rules,
        string? UnavailableReason);
}
