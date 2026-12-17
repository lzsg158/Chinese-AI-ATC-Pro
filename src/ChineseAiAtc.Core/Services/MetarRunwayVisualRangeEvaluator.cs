namespace ChineseAiAtc.Core.Services;

public enum MetarRunwayVisualRangeAssessmentStatus
{
    Unknown,
    ObservationAvailable
}

public enum MetarRunwayVisualRangeAssessmentReason
{
    PolicyInvalid,
    EvaluationTimeInvalid,
    AirportIdentInvalid,
    RunwayDesignatorInvalid,
    ReportInvalid,
    AirportStationMismatch,
    ReportTimeInvalid,
    ReportFuture,
    ReportStale,
    RunwayGroupMissing,
    DuplicateRunwayGroup,
    ObservationAvailable
}

/// <summary>
/// A fresh, syntactically valid RVR group for one requested runway in a METAR
/// whose station matches the expected airport identifier. This is an observation
/// qualification only; it does not establish source authenticity, runway existence
/// at the airport, or compliance with any operating minima.
/// </summary>
public sealed record MetarRunwayVisualRangeAssessment(
    MetarRunwayVisualRangeAssessmentStatus Status,
    MetarRunwayVisualRangeAssessmentReason Reason,
    string? AirportIdent,
    string? Runway,
    MetarRunwayVisualRange? Observation,
    DateTimeOffset? ReportTimeUtc,
    TimeSpan? ReportAge)
{
    public bool IsAvailable =>
        Status == MetarRunwayVisualRangeAssessmentStatus.ObservationAvailable;
}

/// <summary>
/// Selects one exact runway-specific RVR group from a fresh METAR/SPECI report.
/// The caller must supply an explicit freshness policy. No operating minima or
/// source-authenticity assumptions are introduced.
/// </summary>
public static class MetarRunwayVisualRangeEvaluator
{
    public static MetarRunwayVisualRangeAssessment Evaluate(
        string? rawReport,
        string? expectedAirportIdent,
        string? requestedRunway,
        DateTimeOffset now,
        MetarFreshnessPolicy? freshnessPolicy)
    {
        if (freshnessPolicy is null
            || freshnessPolicy.MaximumAge <= TimeSpan.Zero
            || freshnessPolicy.MaximumAge > TimeSpan.FromDays(31))
            return Unknown(MetarRunwayVisualRangeAssessmentReason.PolicyInvalid);

        if (now == default)
            return Unknown(MetarRunwayVisualRangeAssessmentReason.EvaluationTimeInvalid);

        if (!IsAirportIdent(expectedAirportIdent))
            return Unknown(MetarRunwayVisualRangeAssessmentReason.AirportIdentInvalid);

        if (!TryNormalizeRunway(requestedRunway, out var normalizedRunway))
            return Unknown(MetarRunwayVisualRangeAssessmentReason.RunwayDesignatorInvalid);

        var parsed = MetarReportParser.Parse(rawReport);
        if (!parsed.Success || parsed.Observation is null)
            return Unknown(MetarRunwayVisualRangeAssessmentReason.ReportInvalid);

        var report = parsed.Observation;
        if (!string.Equals(report.StationId, expectedAirportIdent, StringComparison.Ordinal))
            return Unknown(MetarRunwayVisualRangeAssessmentReason.AirportStationMismatch);

        var freshness = MetarReportFreshnessEvaluator.Evaluate(report, now, freshnessPolicy);
        switch (freshness.Status)
        {
            case MetarFreshnessStatus.Stale:
                return Unknown(MetarRunwayVisualRangeAssessmentReason.ReportStale);
            case MetarFreshnessStatus.FutureObservation:
                return Unknown(MetarRunwayVisualRangeAssessmentReason.ReportFuture);
            case MetarFreshnessStatus.InvalidPolicy:
                return Unknown(MetarRunwayVisualRangeAssessmentReason.PolicyInvalid);
            case MetarFreshnessStatus.InvalidReportTime:
                return Unknown(MetarRunwayVisualRangeAssessmentReason.ReportTimeInvalid);
            case MetarFreshnessStatus.Fresh:
                break;
            default:
                return Unknown(MetarRunwayVisualRangeAssessmentReason.ReportTimeInvalid);
        }

        var matches = report.RunwayVisualRanges
            .Where(item => string.Equals(
                item.Runway, normalizedRunway, StringComparison.Ordinal))
            .ToArray();

        if (matches.Length == 0)
            return Unknown(MetarRunwayVisualRangeAssessmentReason.RunwayGroupMissing);
        if (matches.Length != 1)
            return Unknown(MetarRunwayVisualRangeAssessmentReason.DuplicateRunwayGroup);

        return new MetarRunwayVisualRangeAssessment(
            MetarRunwayVisualRangeAssessmentStatus.ObservationAvailable,
            MetarRunwayVisualRangeAssessmentReason.ObservationAvailable,
            report.StationId,
            normalizedRunway,
            matches[0],
            freshness.ObservationTimeUtc,
            freshness.Age);
    }

    private static bool IsAirportIdent(string? value) =>
        value is { Length: 4 }
        && value.All(character =>
            char.IsAsciiLetterOrDigit(character)
            && character is not (>= 'a' and <= 'z'));

    private static bool TryNormalizeRunway(string? value, out string runway)
    {
        runway = string.Empty;
        if (value is not { Length: 2 or 3 })
            return false;

        var normalized = value.ToUpperInvariant();
        if (!int.TryParse(normalized.AsSpan(0, 2),
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out var number)
            || number is < 1 or > 36)
            return false;

        if (normalized.Length == 3 && normalized[2] is not ('L' or 'C' or 'R'))
            return false;

        runway = normalized;
        return true;
    }

    private static MetarRunwayVisualRangeAssessment Unknown(
        MetarRunwayVisualRangeAssessmentReason reason) =>
        new(
            MetarRunwayVisualRangeAssessmentStatus.Unknown,
            reason,
            null,
            null,
            null,
            null,
            null);
}
