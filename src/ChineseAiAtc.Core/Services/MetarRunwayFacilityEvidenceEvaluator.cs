using System.Text.Json;

namespace ChineseAiAtc.Core.Services;

public enum MetarRunwayFacilityEvidenceStatus
{
    Unknown,
    ObservationAvailable
}

public enum MetarRunwayFacilityEvidenceReason
{
    FacilityUnavailableOrStale,
    FacilityEvidenceMismatch,
    RunwayDataIncomplete,
    RunwayDesignatorInvalid,
    RunwayNotFound,
    RunwayAmbiguous,
    RvrObservationUnavailable,
    ObservationAvailable
}

public sealed record MetarRunwayFacilityEvidenceAssessment(
    MetarRunwayFacilityEvidenceStatus Status,
    MetarRunwayFacilityEvidenceReason Reason,
    string? AirportRecordId,
    string? AirportIdent,
    string? RequestedRunway,
    string? PhysicalRunway,
    int? RunwayFacilityIndex,
    MetarRunwayVisualRange? Observation,
    MetarRunwayVisualRangeAssessmentReason? RvrReason,
    DateTimeOffset? ReportTimeUtc,
    TimeSpan? ReportAge)
{
    public bool IsAvailable =>
        Status == MetarRunwayFacilityEvidenceStatus.ObservationAvailable;
}

/// <summary>
/// Binds one METAR RVR group to exactly one physical runway in the current,
/// reviewed airport-facility batch. The facility receiver is responsible for
/// validating the approved mapping, scenery evidence, process, generation and
/// batch completeness. This evaluator adds exact runway identity matching.
/// It does not establish METAR source authenticity or operational minima.
/// </summary>
public static class MetarRunwayFacilityEvidenceEvaluator
{
    private readonly record struct RunwayEnd(int Number, int Designator)
    {
        public string Label
        {
            get
            {
                var number = Number switch
                {
                    37 => "N",
                    38 => "NE",
                    39 => "E",
                    40 => "SE",
                    41 => "S",
                    42 => "SW",
                    43 => "W",
                    44 => "NW",
                    _ => Number.ToString("00", System.Globalization.CultureInfo.InvariantCulture)
                };
                var suffix = Designator switch
                {
                    0 => "",
                    1 => "L",
                    2 => "R",
                    3 => "C",
                    4 => "W",
                    5 => "A",
                    6 => "B",
                    _ => "?"
                };
                return number + suffix;
            }
        }

        public bool IsValid =>
            Number is >= 1 and <= 44
            && Designator is >= 0 and <= 6
            && (Number <= 36 || Designator == 0);
    }

    private sealed record PhysicalRunway(
        int Index,
        RunwayEnd Primary,
        RunwayEnd Secondary)
    {
        public string Label => $"{Primary.Label}/{Secondary.Label}";
    }

    public static MetarRunwayFacilityEvidenceAssessment Evaluate(
        LiveAirportFacilityReceiver? receiver,
        LiveAirportEvidence? currentEvidence,
        string? rawReport,
        string? requestedRunway,
        DateTimeOffset now,
        MetarFreshnessPolicy? freshnessPolicy)
    {
        if (receiver is null || currentEvidence is null)
            return Unknown(MetarRunwayFacilityEvidenceReason.FacilityUnavailableOrStale);

        var facility = receiver.Current(currentEvidence);
        if (facility is null)
            return Unknown(MetarRunwayFacilityEvidenceReason.FacilityUnavailableOrStale);

        if (facility.Evidence != currentEvidence
            || currentEvidence.ProcessInstance == Guid.Empty
            || string.IsNullOrWhiteSpace(currentEvidence.AirportRecordId)
            || !IsAirportIdent(facility.Icao))
            return Unknown(MetarRunwayFacilityEvidenceReason.FacilityEvidenceMismatch);

        if (!TryParseRequestedRunway(requestedRunway, out var requestedEnd))
            return Unknown(MetarRunwayFacilityEvidenceReason.RunwayDesignatorInvalid);

        if (!TryReadRunways(facility, out var runways))
            return Unknown(MetarRunwayFacilityEvidenceReason.RunwayDataIncomplete);

        var matches = runways
            .Where(runway => runway.Primary == requestedEnd || runway.Secondary == requestedEnd)
            .ToArray();

        if (matches.Length == 0)
            return Unknown(MetarRunwayFacilityEvidenceReason.RunwayNotFound);
        if (matches.Length != 1)
            return Unknown(MetarRunwayFacilityEvidenceReason.RunwayAmbiguous);

        var rvr = MetarRunwayVisualRangeEvaluator.Evaluate(
            rawReport, facility.Icao, requestedEnd.Label, now, freshnessPolicy);
        if (!rvr.IsAvailable)
        {
            return new MetarRunwayFacilityEvidenceAssessment(
                MetarRunwayFacilityEvidenceStatus.Unknown,
                MetarRunwayFacilityEvidenceReason.RvrObservationUnavailable,
                currentEvidence.AirportRecordId,
                facility.Icao,
                requestedEnd.Label,
                matches[0].Label,
                matches[0].Index,
                null,
                rvr.Reason,
                null,
                null);
        }

        return new MetarRunwayFacilityEvidenceAssessment(
            MetarRunwayFacilityEvidenceStatus.ObservationAvailable,
            MetarRunwayFacilityEvidenceReason.ObservationAvailable,
            currentEvidence.AirportRecordId,
            facility.Icao,
            requestedEnd.Label,
            matches[0].Label,
            matches[0].Index,
            rvr.Observation,
            null,
            rvr.ReportTimeUtc,
            rvr.ReportAge);
    }

    private static bool IsAirportIdent(string? value) =>
        value is { Length: 4 }
        && value.All(character =>
            char.IsAsciiLetterOrDigit(character)
            && character is not (>= 'a' and <= 'z'));

    private static bool TryParseRequestedRunway(string? value, out RunwayEnd runway)
    {
        runway = default;
        if (value is not { Length: 2 or 3 })
            return false;

        var normalized = value.ToUpperInvariant();
        if (!int.TryParse(normalized.AsSpan(0, 2),
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out var number))
            return false;

        var designator = normalized.Length == 2
            ? 0
            : normalized[2] switch
            {
                'L' => 1,
                'R' => 2,
                'C' => 3,
                _ => -1
            };

        var candidate = new RunwayEnd(number, designator);
        if (!candidate.IsValid || number > 36 || designator > 3)
            return false;

        runway = candidate;
        return true;
    }

    private static bool TryReadRunways(
        LiveAirportFacilityBatch facility,
        out List<PhysicalRunway> runways)
    {
        runways = [];
        JsonElement? airportRoot = null;
        var runwayRows = new List<JsonElement>();

        foreach (var row in facility.Rows)
        {
            if (row.ValueKind != JsonValueKind.Object
                || !row.TryGetProperty("kind", out var kindElement)
                || kindElement.ValueKind != JsonValueKind.String)
                return false;

            var kind = kindElement.GetString();
            if (kind == "airport")
            {
                if (airportRoot is not null)
                    return false;
                airportRoot = row;
            }
            else if (kind == "runway")
            {
                runwayRows.Add(row);
            }
        }

        if (airportRoot is null
            || !TryString(airportRoot.Value, "reportedIcao", out var reportedIcao)
            || !TryString(airportRoot.Value, "region", out var region)
            || !string.Equals(reportedIcao, facility.Icao, StringComparison.Ordinal)
            || !string.Equals(region, facility.Region, StringComparison.Ordinal)
            || !TryInt(airportRoot.Value, "runways", out var expectedRunways)
            || expectedRunways is < 0 or > 1000
            || runwayRows.Count != expectedRunways)
            return false;

        var indices = new HashSet<int>();
        foreach (var row in runwayRows)
        {
            if (!TryInt(row, "index", out var index)
                || index < 0 || index >= expectedRunways
                || !indices.Add(index)
                || !TryInt(row, "primaryNumber", out var primaryNumber)
                || !TryInt(row, "primaryDesignator", out var primaryDesignator)
                || !TryInt(row, "secondaryNumber", out var secondaryNumber)
                || !TryInt(row, "secondaryDesignator", out var secondaryDesignator))
                return false;

            var primary = new RunwayEnd(primaryNumber, primaryDesignator);
            var secondary = new RunwayEnd(secondaryNumber, secondaryDesignator);
            if (!primary.IsValid || !secondary.IsValid || primary == secondary)
                return false;

            runways.Add(new PhysicalRunway(index, primary, secondary));
        }

        if (indices.Count != expectedRunways)
            return false;

        runways.Sort((left, right) => left.Index.CompareTo(right.Index));
        return true;
    }

    private static bool TryString(JsonElement element, string property, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(property, out var item)
            || item.ValueKind != JsonValueKind.String)
            return false;
        value = item.GetString() ?? string.Empty;
        return value.Length > 0;
    }

    private static bool TryInt(JsonElement element, string property, out int value)
    {
        value = 0;
        return element.TryGetProperty(property, out var item)
            && item.TryGetInt32(out value);
    }

    private static MetarRunwayFacilityEvidenceAssessment Unknown(
        MetarRunwayFacilityEvidenceReason reason) =>
        new(
            MetarRunwayFacilityEvidenceStatus.Unknown,
            reason,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null);
}
