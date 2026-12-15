using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 第一阶段采用确定性规则识别常见中文无线电意图。
/// 后续 AI/NLU 可以提供候选意图，但最终仍需经过规则校验。
/// </summary>
public sealed class AtcIntentParser
{
    private static readonly Regex AltitudeRegex = new(
        @"(?:高度|海拔|报告高度)\s*(?<value>\d{2,6})\s*(?<unit>米|公尺|英尺|尺|ft|feet)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SpeedRegex = new(
        @"(?:速度|空速|地速)\s*(?<value>\d{1,3})\s*(?:节|kt|kts)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HeadingRegex = new(
        @"(?:航向|磁航向)\s*(?<value>\d{1,3})\s*(?:度)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RunwayRegex = new(
        @"(?:跑道\s*(?<number>\d{1,2}|[零〇一二两三四五六七八九]{1,2})\s*(?<suffix>左|右|中|L|R|C)?\s*(?:号)?|(?<number2>\d{1,2}|[零〇一二两三四五六七八九]{1,2})\s*(?<suffix2>左|右|中|L|R|C)?\s*(?:号)?\s*跑道)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex AirlineCallsignRegex = new(
        @"(?<callsign>(?:国航|中国国际航空|东航|中国东方航空|南航|中国南方航空|海航|海南航空|川航|四川航空|厦航|厦门航空|深航|深圳航空|山航|山东航空|春秋|春秋航空|吉祥|吉祥航空)\s*\d{3,4}[A-Z]?)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex LatinCallsignRegex = new(
        @"\b(?<callsign>[A-Z]{2,3}\s?\d{1,4}[A-Z]?)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public AtcRequest Parse(string text, AircraftSnapshot? aircraft = null)
    {
        var raw = text ?? string.Empty;
        var normalized = Normalize(raw);

        var station = DetectStation(normalized);
        var intent = DetectIntent(normalized, out var confidence);

        var callsign = aircraft?.Callsign;
        if (string.IsNullOrWhiteSpace(callsign) || callsign == "未知呼号")
        {
            callsign = FindCallsign(normalized) ?? "未知呼号";
        }

        return new AtcRequest
        {
            RawText = raw,
            Callsign = callsign,
            Station = station,
            Intent = intent,
            ReportedAltitudeFeet = ParseAltitudeFeet(normalized),
            ReportedSpeedKnots = ParseNumber(SpeedRegex, normalized),
            ReportedHeadingDegrees = ParseNumber(HeadingRegex, normalized),
            ReportedRunway = ParseRunway(normalized),
            Confidence = confidence
        };
    }

    private static string Normalize(string value) =>
        Regex.Replace(value.Trim().Replace('，', ',').Replace('。', ' '), @"\s+", " ");

    private static AtcStation DetectStation(string text)
    {
        if (text.Contains("放行") || text.Contains("clearance", StringComparison.OrdinalIgnoreCase))
            return AtcStation.ClearanceDelivery;
        if (text.Contains("机坪") || text.Contains("apron", StringComparison.OrdinalIgnoreCase))
            return AtcStation.Apron;
        if (text.Contains("地面") || text.Contains("ground", StringComparison.OrdinalIgnoreCase))
            return AtcStation.Ground;
        if (text.Contains("塔台") || text.Contains("tower", StringComparison.OrdinalIgnoreCase))
            return AtcStation.Tower;
        if (text.Contains("离场") || text.Contains("departure", StringComparison.OrdinalIgnoreCase))
            return AtcStation.Departure;
        if (text.Contains("进近") || text.Contains("approach", StringComparison.OrdinalIgnoreCase))
            return AtcStation.Approach;
        if (text.Contains("区调") || text.Contains("区域") || text.Contains("center", StringComparison.OrdinalIgnoreCase))
            return AtcStation.Center;
        return AtcStation.Unknown;
    }

    private static AtcIntent DetectIntent(string text, out double confidence)
    {
        if (ContainsAny(text, "复飞", "go around", "go-around"))
            return Set(AtcIntent.GoAround, 0.98, out confidence);
        if (ContainsAny(text, "推出开车", "申请推出", "请求推出", "推出", "开车"))
            return Set(AtcIntent.RequestPushback, 0.95, out confidence);
        if (ContainsAny(text, "申请滑行", "请求滑行", "滑行"))
            return Set(AtcIntent.RequestTaxi, 0.93, out confidence);
        if (ContainsAny(text, "申请着陆", "请求着陆", "申请落地", "请求落地", "着陆申请", "进近申请"))
            return Set(AtcIntent.RequestLanding, 0.94, out confidence);
        if (ContainsAny(text, "准备起飞", "准备好起飞", "起飞准备好", "ready for departure"))
            return Set(AtcIntent.ReadyForDeparture, 0.94, out confidence);
        if (ContainsAny(text, "申请起飞", "请求起飞", "可以起飞吗", "起飞许可", "request takeoff"))
            return Set(AtcIntent.RequestTakeoff, 0.95, out confidence);
        if (ContainsAny(text, "报告高度", "高度", "海拔"))
            return Set(AtcIntent.ReportAltitude, 0.88, out confidence);
        if (ContainsAny(text, "报告速度", "速度", "空速", "地速"))
            return Set(AtcIntent.ReportSpeed, 0.88, out confidence);
        if (ContainsAny(text, "建立联系", "首次联系", "呼叫", "在频率上", "联系"))
            return Set(AtcIntent.CheckIn, 0.82, out confidence);

        confidence = 0.10;
        return AtcIntent.Unknown;
    }

    private static AtcIntent Set(AtcIntent intent, double value, out double confidence)
    {
        confidence = value;
        return intent;
    }

    private static bool ContainsAny(string text, params string[] phrases) =>
        phrases.Any(p => text.Contains(p, StringComparison.OrdinalIgnoreCase));

    private static string? FindCallsign(string text)
    {
        var airline = AirlineCallsignRegex.Match(text);
        if (airline.Success)
            return Regex.Replace(airline.Groups["callsign"].Value, @"\s+", "").ToUpperInvariant();

        var latin = LatinCallsignRegex.Match(text);
        return latin.Success
            ? Regex.Replace(latin.Groups["callsign"].Value, @"\s+", "").ToUpperInvariant()
            : null;
    }

    private static int? ParseNumber(Regex regex, string text)
    {
        var match = regex.Match(text);
        return match.Success && int.TryParse(match.Groups["value"].Value, out var value)
            ? value
            : null;
    }

    private static int? ParseAltitudeFeet(string text)
    {
        var match = AltitudeRegex.Match(text);
        if (!match.Success || !int.TryParse(match.Groups["value"].Value, out var value))
            return null;

        var unit = match.Groups["unit"].Value.ToLowerInvariant();
        return unit is "米" or "公尺"
            ? (int)Math.Round(value * 3.28084)
            : value;
    }

    private static string? ParseRunway(string text)
    {
        var match = RunwayRegex.Match(text);
        if (!match.Success)
            return null;

        var rawNumber = match.Groups["number"].Success
            ? match.Groups["number"].Value
            : match.Groups["number2"].Value;
        var rawSuffix = match.Groups["suffix"].Success
            ? match.Groups["suffix"].Value
            : match.Groups["suffix2"].Value;

        var normalizedNumber = NormalizeRunwayNumber(rawNumber);
        if (!int.TryParse(normalizedNumber, out var runwayNumber) || runwayNumber is < 1 or > 36)
            return null;

        var suffix = rawSuffix.ToUpperInvariant() switch
        {
            "左" or "L" => "L",
            "右" or "R" => "R",
            "中" or "C" => "C",
            _ => string.Empty
        };

        return $"{runwayNumber:00}{suffix}";
    }

    private static string NormalizeRunwayNumber(string value)
    {
        if (value.All(char.IsDigit))
            return value;

        return new string(value.Select(character => character switch
        {
            '零' or '〇' => '0',
            '一' => '1',
            '二' or '两' => '2',
            '三' => '3',
            '四' => '4',
            '五' => '5',
            '六' => '6',
            '七' => '7',
            '八' => '8',
            '九' => '9',
            _ => character
        }).ToArray());
    }
}
