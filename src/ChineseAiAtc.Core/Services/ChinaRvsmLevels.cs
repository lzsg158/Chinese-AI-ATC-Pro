using System.Globalization;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 中国米制 RVSM 高度层辅助。移植自 OpenFrequency china_airspace.py（MIT）。
/// 高度层表与边界仅供演示与话术核对，不代表 CAAC AIP 现行规定。
/// </summary>
public static class ChinaRvsmLevels
{
    public const double LonMin = 73.0;
    public const double LonMax = 135.5;
    public const double LatMin = 18.0;
    public const double LatMax = 54.0;
    private const double FeetPerMetre = 3.28084;

    public static readonly IReadOnlyList<int> EastboundLevelsMetres = new[]
    {
        8400, 8900, 9400, 9900, 10400, 10900, 11400, 11900, 12500
    };

    public static readonly IReadOnlyList<int> WestboundLevelsMetres = new[]
    {
        8600, 9100, 9600, 10100, 10600, 11100, 11600, 12100
    };

    public static readonly IReadOnlyList<int> LowerEastboundMetres = new[]
    {
        900, 1200, 1500, 1800, 2100, 2400, 2700, 3000,
        3600, 4200, 4800, 5400, 6000, 6600, 7200, 7800, 8100
    };

    public static readonly IReadOnlyList<int> LowerWestboundMetres = new[]
    {
        600, 900, 1200, 1500, 1800, 2100, 2400, 2700, 3000,
        3600, 4200, 4800, 5400, 6000, 6600, 7200, 7800, 8400
    };

    private static readonly Regex ShortMetric = new(@"^[Mm](\d{3})$", RegexOptions.Compiled);
    private static readonly Regex FullMetric = new(@"^[Mm](\d{4,5})$", RegexOptions.Compiled);
    private static readonly Regex SuffixMetric = new(@"^(\d{3,5})[Mm米]$", RegexOptions.Compiled);
    private static readonly Regex FlightLevelRegex = new(@"^[Ff][Ll](\d{2,3})$", RegexOptions.Compiled);

    public static bool IsInChinaAirspace(double latitude, double longitude) =>
        latitude >= LatMin && latitude <= LatMax && longitude >= LonMin && longitude <= LonMax;

    public static int MetresToFeet(double metres) =>
        (int)Math.Round(metres * FeetPerMetre / 100d) * 100;

    public static int FeetToMetres(double feet) =>
        (int)Math.Round(feet / FeetPerMetre / 100d) * 100;

    public static int FlightLevelToMetres(int flightLevel) =>
        FeetToMetres(flightLevel * 100d);

    public static IReadOnlyList<int> LevelsForTrack(double trackDegrees)
    {
        var normalized = ((trackDegrees % 360d) + 360d) % 360d;
        return normalized < 180d ? EastboundLevelsMetres : WestboundLevelsMetres;
    }

    public static IReadOnlyList<int> LowerLevelsForTrack(double trackDegrees)
    {
        var normalized = ((trackDegrees % 360d) + 360d) % 360d;
        return normalized < 180d ? LowerEastboundMetres : LowerWestboundMetres;
    }

    public static int NearestLevel(double altitudeMetres, double trackDegrees)
    {
        var levels = LevelsForTrack(trackDegrees);
        var best = levels[0];
        var bestDiff = double.MaxValue;
        foreach (var level in levels)
        {
            var diff = Math.Abs(level - altitudeMetres);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = level;
            }
        }
        return best;
    }

    public static MetricAltitude? ParseAltitudeString(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var text = input.Trim();

        var match = ShortMetric.Match(text);
        if (match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var shortMetres))
        {
            var metres = shortMetres * 10;
            return new MetricAltitude(metres, MetresToFeet(metres), true, text);
        }

        match = FullMetric.Match(text);
        if (match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fullMetres))
            return new MetricAltitude(fullMetres, MetresToFeet(fullMetres), true, text);

        match = SuffixMetric.Match(text);
        if (match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var suffixMetres))
            return new MetricAltitude(suffixMetres, MetresToFeet(suffixMetres), true, text);

        match = FlightLevelRegex.Match(text);
        if (match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var flightLevel))
            return new MetricAltitude(null, flightLevel * 100, false, text);

        return null;
    }

    public static IReadOnlyList<RvsmLevel> ToLevels(IReadOnlyList<int> levelsMetres) =>
        levelsMetres.Select(metres =>
        {
            var feet = MetresToFeet(metres);
            return new RvsmLevel(metres, feet, $"M{metres / 10}", $"FL{Math.Round(feet / 100d)}");
        }).ToList();

    public static string BuildPromptBlock(double? trackDegrees = null)
    {
        var lines = new List<string>
        {
            "=== 中国米制 RVSM 空域（演示用） ===",
            "中国空域使用米制高度：管制引导与复诵优先使用“米/M”，不要用英尺或 FL。",
            "格式：M840 = 8400 米（缩写），或 8400 米。",
            string.Empty,
            "RVSM 高度层（按磁航线半圆规则）："
        };
        if (trackDegrees is not null)
        {
            var direction = (((trackDegrees.Value % 360d) + 360d) % 360d) < 180d
                ? "东向（000–179°）"
                : "西向（180–359°）";
            lines.Add($"  {direction}: " + string.Join("、", LevelsForTrack(trackDegrees.Value).Select(m => $"M{m / 10}")));
        }
        else
        {
            lines.Add("  东向（000–179°）: " + string.Join("、", EastboundLevelsMetres.Select(m => $"M{m / 10}")));
            lines.Add("  西向（180–359°）: " + string.Join("、", WestboundLevelsMetres.Select(m => $"M{m / 10}")));
        }
        lines.Add("注意：此表与简化边界仅供演示与话术核对，不代表 CAAC AIP 现行规定。");
        return string.Join(Environment.NewLine, lines);
    }
}
