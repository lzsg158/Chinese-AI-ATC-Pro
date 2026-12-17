using System.Globalization;
using System.Text.RegularExpressions;

namespace ChineseAiAtc.Core.Services;

public enum MetarVisibilityComparison { Exact, AtLeast, LessThan }
public enum MetarRunwayVisualRangeTrend { Upward, Downward, NoChange }

public sealed record MetarWindObservation(
    int? DirectionDegreesTrue, double SpeedKnots, double? GustKnots,
    int? VariableFromDegreesTrue, int? VariableToDegreesTrue, string Raw);
public sealed record MetarVisibilityObservation(
    double Meters, MetarVisibilityComparison Comparison, string Raw);
public sealed record MetarRunwayVisualRange(
    string Runway, double MinimumMeters, MetarVisibilityComparison MinimumComparison,
    double? MaximumMeters, MetarVisibilityComparison? MaximumComparison,
    MetarRunwayVisualRangeTrend? Trend, string Raw);
public sealed record MetarCloudLayer(
    string Amount, int? BaseFeet, string? ConvectiveType, bool HeightUnknown);

public sealed record MetarObservation(
    string RawReport, string ReportType, string StationId,
    int DayOfMonth, int HourUtc, int MinuteUtc,
    bool IsAutomated, bool IsCorrected, bool Cavok,
    MetarWindObservation? Wind, MetarVisibilityObservation? Visibility,
    IReadOnlyList<MetarRunwayVisualRange> RunwayVisualRanges,
    IReadOnlyList<string> PresentWeatherCodes,
    IReadOnlyList<MetarCloudLayer> CloudLayers,
    IReadOnlyList<string> SkyConditionMarkers,
    int? CeilingFeet, bool CeilingUnknown,
    int? TemperatureCelsius, int? DewPointCelsius,
    double? AltimeterHpa, string? Remarks,
    IReadOnlyList<string> UnparsedTokens)
{
    public bool HasUnparsedTokens => UnparsedTokens.Count > 0;
}

public sealed record MetarReportParseResult(bool Success, string? Error, MetarObservation? Observation);

/// <summary>
/// Source-independent METAR/SPECI parser for a simulator-provided metarString.
/// It does not fetch weather or determine operational limits. Missing or unfamiliar
/// groups remain null/unparsed instead of being guessed.
/// </summary>
public static class MetarReportParser
{
    private const double StatuteMileMeters = 1609.344;
    private const double FeetMeters = 0.3048;
    private const double InchesHgToHpa = 33.8638866667;

    private static readonly Regex StationPattern =
        new(@"^[A-Z0-9]{4}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex TimePattern =
        new(@"^(?<day>\d{2})(?<hour>\d{2})(?<minute>\d{2})Z$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex WindPattern =
        new(@"^(?<direction>\d{3}|VRB)(?<speed>\d{2,3})(?:G(?<gust>\d{2,3}))?(?<unit>KT|MPS|KMH)$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex VariableWindPattern =
        new(@"^(?<from>\d{3})V(?<to>\d{3})$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex SmVisibilityPattern =
        new(@"^(?<qualifier>[MP]?)(?<value>\d+\s+\d+/\d+|\d+/\d+|\d+(?:\.\d+)?)SM$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex RvrPattern =
        new(@"^R(?<runway>\d{2}[LCR]?)/(?<minQualifier>[MP]?)(?<minimum>\d{4})(?:V(?<maxQualifier>[MP]?)(?<maximum>\d{4}))?(?<unit>FT)?(?:/(?<slashTrend>[UDN])|(?<trend>[UDN]))?$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex CloudPattern =
        new(@"^(?<amount>FEW|SCT|BKN|OVC|VV)(?<height>\d{3}|///)(?<convective>CB|TCU)?$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex TemperaturePattern =
        new(@"^(?<temperature>M?\d{2}|//)/(?<dewpoint>M?\d{2}|//)$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly string[] WeatherDescriptors =
        ["MI", "PR", "BC", "DR", "BL", "SH", "TS", "FZ"];
    private static readonly string[] WeatherPhenomena =
        ["DZ", "RA", "SN", "SG", "IC", "PL", "GR", "GS", "UP", "BR",
         "FG", "FU", "VA", "DU", "SA", "HZ", "PY", "SQ", "FC", "SS", "DS"];

    public static MetarReportParseResult Parse(string? rawReport)
    {
        if (string.IsNullOrWhiteSpace(rawReport))
            return Failure("METAR report is empty.");

        var tokens = rawReport.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 2)
            return Failure("METAR report is missing its station or observation time.");

        var hasReportType = tokens[0].ToUpperInvariant() is "METAR" or "SPECI";
        var reportType = hasReportType ? tokens[0].ToUpperInvariant() : "METAR";
        var stationIndex = hasReportType ? 1 : 0;
        var timeIndex = stationIndex + 1;
        if (tokens.Length <= timeIndex)
            return Failure("METAR report is missing its observation time.");

        var station = tokens[stationIndex].ToUpperInvariant();
        if (!StationPattern.IsMatch(station))
            return Failure("Invalid four-character station identifier.");

        if (!TryParseObservationTime(tokens[timeIndex], out var day, out var hour, out var minute))
            return Failure("Invalid DDHHMMZ observation time.");

        var isAutomated = false;
        var isCorrected = false;
        var cavok = false;
        var hasExplicitVisibility = false;
        MetarWindObservation? wind = null;
        MetarVisibilityObservation? visibility = null;
        int? variableFrom = null;
        int? variableTo = null;
        var runwayVisualRanges = new List<MetarRunwayVisualRange>();
        var weatherCodes = new List<string>();
        var cloudLayers = new List<MetarCloudLayer>();
        var skyMarkers = new List<string>();
        int? temperature = null;
        int? dewpoint = null;
        double? altimeter = null;
        string? remarks = null;
        var unparsed = new List<string>();

        for (var index = timeIndex + 1; index < tokens.Length; index++)
        {
            var token = tokens[index].ToUpperInvariant();
            if (token == "RMK")
            {
                remarks = index + 1 < tokens.Length
                    ? string.Join(' ', tokens[(index + 1)..])
                    : string.Empty;
                break;
            }
            if (token == "NIL") return Failure("METAR report is marked NIL.");
            if (token == "AUTO") { isAutomated = true; continue; }
            if (token == "COR") { isCorrected = true; continue; }

            if (token == "CAVOK")
            {
                if (hasExplicitVisibility || runwayVisualRanges.Count > 0)
                    return Failure("CAVOK conflicts with separate prevailing visibility or runway visual range groups.");

                cavok = true;
                visibility = new MetarVisibilityObservation(
                    10_000, MetarVisibilityComparison.AtLeast, token);
                skyMarkers.Add(token);
                continue;
            }

            if (TryParseWind(token, out var parsedWind))
            {
                if (wind is null) wind = parsedWind;
                else unparsed.Add(token);
                continue;
            }

            var variableMatch = VariableWindPattern.Match(token);
            if (variableMatch.Success
                && int.TryParse(variableMatch.Groups["from"].Value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var from)
                && int.TryParse(variableMatch.Groups["to"].Value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var to)
                && from <= 360 && to <= 360)
            {
                variableFrom = from;
                variableTo = to;
                continue;
            }

            if (TryParseRunwayVisualRange(token, out var rvr))
            {
                if (cavok)
                    return Failure("CAVOK conflicts with a separate runway visual range group.");
                runwayVisualRanges.Add(rvr);
                continue;
            }

            if (TryParseVisibility(token, index + 1 < tokens.Length ? tokens[index + 1] : null,
                    out var parsedVisibility, out var consumed))
            {
                if (cavok)
                    return Failure("CAVOK conflicts with a separate prevailing visibility group.");

                if (visibility is null) visibility = parsedVisibility;
                else unparsed.Add(parsedVisibility.Raw);
                hasExplicitVisibility = true;
                index += consumed - 1;
                continue;
            }

            if (TryParseCloud(token, out var cloud, out var skyMarker))
            {
                if (cloud is not null) cloudLayers.Add(cloud);
                if (skyMarker is not null) skyMarkers.Add(skyMarker);
                continue;
            }

            if (TryParseTemperature(token, out var parsedTemperature, out var parsedDewpoint))
            {
                if (temperature is null && dewpoint is null)
                {
                    temperature = parsedTemperature;
                    dewpoint = parsedDewpoint;
                }
                else unparsed.Add(token);
                continue;
            }

            if (TryParseAltimeter(token, out var parsedAltimeter))
            {
                if (altimeter is null) altimeter = parsedAltimeter;
                else unparsed.Add(token);
                continue;
            }

            if (IsWeatherCode(token))
            {
                weatherCodes.Add(token);
                continue;
            }

            unparsed.Add(token);
        }

        if (variableFrom is not null && wind is null)
            unparsed.Add($"{variableFrom.Value:000}V{variableTo!.Value:000}");

        if (cavok && (weatherCodes.Count > 0 || cloudLayers.Count > 0))
            return Failure("CAVOK conflicts with separate present-weather or cloud groups.");

        if (wind is not null)
            wind = wind with
            {
                VariableFromDegreesTrue = variableFrom,
                VariableToDegreesTrue = variableTo
            };

        var ceilingLayers = cloudLayers
            .Where(layer => layer.Amount is "BKN" or "OVC" or "VV")
            .ToArray();
        var ceilingUnknown = ceilingLayers.Any(layer => layer.HeightUnknown);
        int? ceilingFeet = ceilingUnknown
            ? null
            : ceilingLayers.Where(layer => layer.BaseFeet is not null)
                .Select(layer => layer.BaseFeet!.Value)
                .DefaultIfEmpty()
                .Min();
        if (ceilingFeet == 0 && !ceilingLayers.Any(layer => layer.BaseFeet == 0))
            ceilingFeet = null;

        var observation = new MetarObservation(
            rawReport.Trim(), reportType, station, day, hour, minute,
            isAutomated, isCorrected, cavok, wind, visibility,
            Array.AsReadOnly(runwayVisualRanges.ToArray()),
            Array.AsReadOnly(weatherCodes.ToArray()),
            Array.AsReadOnly(cloudLayers.ToArray()),
            Array.AsReadOnly(skyMarkers.ToArray()),
            ceilingFeet, ceilingUnknown, temperature, dewpoint, altimeter,
            remarks, Array.AsReadOnly(unparsed.ToArray()));

        return new MetarReportParseResult(true, null, observation);
    }

    private static bool TryParseObservationTime(string token, out int day, out int hour, out int minute)
    {
        day = hour = minute = 0;
        var match = TimePattern.Match(token);
        if (!match.Success
            || !int.TryParse(match.Groups["day"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out day)
            || !int.TryParse(match.Groups["hour"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out hour)
            || !int.TryParse(match.Groups["minute"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out minute))
            return false;
        return day is >= 1 and <= 31 && hour is >= 0 and <= 23 && minute is >= 0 and <= 59;
    }

    private static bool TryParseWind(string token, out MetarWindObservation wind)
    {
        wind = null!;
        var match = WindPattern.Match(token);
        if (!match.Success) return false;

        var directionText = match.Groups["direction"].Value;
        int? direction = directionText == "VRB"
            ? null
            : int.Parse(directionText, CultureInfo.InvariantCulture);
        if (direction is > 360) return false;

        var speedRaw = int.Parse(match.Groups["speed"].Value, CultureInfo.InvariantCulture);
        var gustRaw = match.Groups["gust"].Success
            ? int.Parse(match.Groups["gust"].Value, CultureInfo.InvariantCulture)
            : (int?)null;
        var unit = match.Groups["unit"].Value;
        var speed = ToKnots(speedRaw, unit);
        double? gust = gustRaw is null ? null : ToKnots(gustRaw.Value, unit);
        if (!double.IsFinite(speed) || speed is < 0 or > 300
            || gust is not null && (!double.IsFinite(gust.Value)
                || gust.Value < speed || gust.Value > 300))
            return false;

        wind = new MetarWindObservation(direction, speed, gust, null, null, token);
        return true;
    }

    private static double ToKnots(double value, string unit) => unit switch
    {
        "KT" => value,
        "MPS" => value * 1.9438444924406,
        "KMH" => value / 1.852,
        _ => double.NaN
    };

    private static bool TryParseVisibility(
        string token, string? nextToken,
        out MetarVisibilityObservation visibility, out int consumed)
    {
        visibility = null!;
        consumed = 1;
        if (token.Length == 4 && token.All(char.IsAsciiDigit))
        {
            var meters = int.Parse(token, CultureInfo.InvariantCulture);
            visibility = meters == 9999
                ? new MetarVisibilityObservation(10_000, MetarVisibilityComparison.AtLeast, token)
                : new MetarVisibilityObservation(meters, MetarVisibilityComparison.Exact, token);
            return true;
        }

        var raw = token;
        if (!token.EndsWith("SM", StringComparison.Ordinal)
            && nextToken is not null
            && nextToken.EndsWith("SM", StringComparison.Ordinal)
            && token.All(char.IsAsciiDigit))
        {
            raw = token + " " + nextToken;
            consumed = 2;
        }

        var match = SmVisibilityPattern.Match(raw);
        if (!match.Success
            || !TryParseFractionOrMixed(match.Groups["value"].Value, out var statuteMiles)
            || !double.IsFinite(statuteMiles) || statuteMiles < 0 || statuteMiles > 100)
            return false;

        var comparison = match.Groups["qualifier"].Value switch
        {
            "P" => MetarVisibilityComparison.AtLeast,
            "M" => MetarVisibilityComparison.LessThan,
            _ => MetarVisibilityComparison.Exact
        };
        visibility = new MetarVisibilityObservation(statuteMiles * StatuteMileMeters, comparison, raw);
        return true;
    }

    private static bool TryParseFractionOrMixed(string value, out double result)
    {
        result = 0;
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2)
        {
            if (!double.TryParse(parts[0], NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var whole)
                || !TryParseFraction(parts[1], out var fraction))
                return false;
            result = whole + fraction;
            return true;
        }
        if (parts.Length != 1) return false;
        if (parts[0].Contains('/')) return TryParseFraction(parts[0], out result);
        return double.TryParse(parts[0], NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out result);
    }

    private static bool TryParseFraction(string value, out double result)
    {
        result = 0;
        var parts = value.Split('/');
        if (parts.Length != 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var numerator)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var denominator)
            || numerator <= 0
            || denominator <= 0
            || numerator >= denominator)
            return false;
        result = (double)numerator / denominator;
        return true;
    }

    private static bool TryParseRunwayVisualRange(string token, out MetarRunwayVisualRange rvr)
    {
        rvr = null!;
        var match = RvrPattern.Match(token);
        if (!match.Success) return false;

        var runway = match.Groups["runway"].Value;
        if (!int.TryParse(runway.AsSpan(0, 2), NumberStyles.None,
                CultureInfo.InvariantCulture, out var runwayNumber)
            || runwayNumber is < 1 or > 36)
            return false;

        var minimum = int.Parse(match.Groups["minimum"].Value, CultureInfo.InvariantCulture);
        var hasMaximum = match.Groups["maximum"].Success;
        var maximum = hasMaximum
            ? int.Parse(match.Groups["maximum"].Value, CultureInfo.InvariantCulture)
            : (int?)null;
        var minComparison = ParseComparison(match.Groups["minQualifier"].Value);
        var maxComparison = hasMaximum
            ? ParseComparison(match.Groups["maxQualifier"].Value)
            : (MetarVisibilityComparison?)null;
        if (maximum is not null
            && minComparison == MetarVisibilityComparison.Exact
            && maxComparison == MetarVisibilityComparison.Exact
            && maximum.Value < minimum)
            return false;

        var feet = match.Groups["unit"].Success;
        var scale = feet ? FeetMeters : 1.0;
        var trendToken = match.Groups["slashTrend"].Success
            ? match.Groups["slashTrend"].Value
            : match.Groups["trend"].Value;
        var trend = trendToken switch
        {
            "U" => MetarRunwayVisualRangeTrend.Upward,
            "D" => MetarRunwayVisualRangeTrend.Downward,
            "N" => MetarRunwayVisualRangeTrend.NoChange,
            _ => (MetarRunwayVisualRangeTrend?)null
        };
        rvr = new MetarRunwayVisualRange(
            match.Groups["runway"].Value,
            minimum * scale,
            minComparison,
            maximum is null ? null : maximum.Value * scale,
            maxComparison,
            trend,
            token);
        return true;
    }

    private static MetarVisibilityComparison ParseComparison(string qualifier) => qualifier switch
    {
        "M" => MetarVisibilityComparison.LessThan,
        "P" => MetarVisibilityComparison.AtLeast,
        _ => MetarVisibilityComparison.Exact
    };

    private static bool TryParseCloud(string token, out MetarCloudLayer? cloud, out string? skyMarker)
    {
        cloud = null;
        skyMarker = null;
        if (token is "SKC" or "CLR" or "NSC" or "NCD")
        {
            skyMarker = token;
            return true;
        }
        var match = CloudPattern.Match(token);
        if (!match.Success) return false;

        var heightText = match.Groups["height"].Value;
        var heightUnknown = heightText == "///";
        var baseFeet = heightUnknown
            ? (int?)null
            : int.Parse(heightText, CultureInfo.InvariantCulture) * 100;
        cloud = new MetarCloudLayer(
            match.Groups["amount"].Value,
            baseFeet,
            match.Groups["convective"].Success ? match.Groups["convective"].Value : null,
            heightUnknown);
        return true;
    }

    private static bool TryParseTemperature(string token, out int? temperature, out int? dewpoint)
    {
        temperature = dewpoint = null;
        var match = TemperaturePattern.Match(token);
        if (!match.Success) return false;
        temperature = ParseSignedTemperature(match.Groups["temperature"].Value);
        dewpoint = ParseSignedTemperature(match.Groups["dewpoint"].Value);
        return true;
    }

    private static int? ParseSignedTemperature(string value)
    {
        if (value == "//") return null;
        var negative = value.StartsWith('M');
        var number = int.Parse(negative ? value[1..] : value, CultureInfo.InvariantCulture);
        return negative ? -number : number;
    }

    private static bool TryParseAltimeter(string token, out double altimeterHpa)
    {
        altimeterHpa = 0;
        if (token.Length != 5
            || !int.TryParse(token[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var raw))
            return false;
        if (token[0] == 'Q') altimeterHpa = raw;
        else if (token[0] == 'A') altimeterHpa = raw / 100.0 * InchesHgToHpa;
        else return false;
        return double.IsFinite(altimeterHpa) && altimeterHpa is >= 800 and <= 1100;
    }

    private static bool IsWeatherCode(string token)
    {
        var value = token;
        if (value.StartsWith('+') || value.StartsWith('-')) value = value[1..];
        if (value.StartsWith("VC", StringComparison.Ordinal)) value = value[2..];

        string? descriptor = null;
        foreach (var candidate in WeatherDescriptors)
        {
            if (!value.StartsWith(candidate, StringComparison.Ordinal)) continue;
            descriptor = candidate;
            value = value[candidate.Length..];
            break;
        }
        if (value.Length == 0) return descriptor is "TS" or "SH";

        var count = 0;
        while (value.Length > 0)
        {
            var found = false;
            foreach (var phenomenon in WeatherPhenomena)
            {
                if (!value.StartsWith(phenomenon, StringComparison.Ordinal)) continue;
                value = value[phenomenon.Length..];
                count++;
                found = true;
                break;
            }
            if (!found) return false;
        }
        return count > 0;
    }

    private static MetarReportParseResult Failure(string error) => new(false, error, null);
}
