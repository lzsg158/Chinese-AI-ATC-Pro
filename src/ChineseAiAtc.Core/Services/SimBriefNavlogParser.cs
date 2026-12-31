using System.Globalization;
using System.Xml.Linq;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Parses the OFP navlog as supplied by SimBrief. This is parsing,
/// not navigation validation: identifiers and coordinates are never checked
/// against FMS/MSFS data and no missing value is inferred.</summary>
public static class SimBriefNavlogParser
{
    public const int MaximumFixes = 5000;

    public static SimBriefNavlogParseResult Parse(XElement? navlog)
    {
        var issues = new List<SimBriefPlanIssue>();
        var fixes = new List<SimBriefNavlogFix>();
        if (navlog is null || !navlog.Elements("fix").Any())
        {
            issues.Add(new("SIMBRIEF_NAVLOG_MISSING", "OFP 未提供导航日志；不推断航路点或坐标。"));
            return new() { Issues = issues };
        }

        var index = 0;
        foreach (var element in navlog.Elements("fix"))
        {
            index++;
            if (fixes.Count >= MaximumFixes)
            {
                issues.Add(new("SIMBRIEF_NAVLOG_TRUNCATED",
                    $"导航日志超过 {MaximumFixes} 点，其余内容未解析；计划未被修改。"));
                break;
            }

            var identifier = Read(element, "ident");
            if (string.IsNullOrWhiteSpace(identifier))
            {
                issues.Add(new("SIMBRIEF_NAVLOG_FIX_IDENT_MISSING",
                    $"导航日志第 {index} 点缺少标识，已报告且不猜测。"));
                continue;
            }
            if (identifier.Length > 32 || identifier.Any(char.IsControl))
            {
                issues.Add(new("SIMBRIEF_NAVLOG_FIX_IDENT_INVALID",
                    $"导航日志第 {index} 点标识格式无效，已报告且不猜测。"));
                continue;
            }

            var latitude = ParseCoordinate(element, "pos_lat", -90, 90, index, "纬度", issues);
            var longitude = ParseCoordinate(element, "pos_long", -180, 180, index, "经度", issues);
            fixes.Add(new SimBriefNavlogFix
            {
                Identifier = identifier,
                Name = Read(element, "name"),
                PointType = Read(element, "type"),
                LatitudeDegrees = latitude,
                LongitudeDegrees = longitude,
                ViaAirway = Read(element, "via_airway"),
                PlannedAltitudeFeet = OptionalNumber(element, "altitude_feet", -2000, 100000),
                PlannedIndicatedAirspeedKnots = OptionalNumber(element, "ind_airspeed", 1, 1500),
                PlannedElapsedTimeRaw = Read(element, "time_total"),
                Stage = Read(element, "stage"),
                IsProcedure = Read(element, "is_sid_star") switch
                {
                    "1" => true, "0" => false, _ => null
                }
            });
        }

        return new() { Fixes = fixes, Issues = issues };
    }

    private static double? ParseCoordinate(XElement fix, string field, double minimum,
        double maximum, int index, string label, List<SimBriefPlanIssue> issues)
    {
        var raw = Read(fix, field);
        if (raw is null)
        {
            issues.Add(new("SIMBRIEF_NAVLOG_FIX_COORDINATE_MISSING",
                $"导航日志第 {index} 点缺少{label}，保留为空值且不推断。"));
            return null;
        }
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || double.IsNaN(value) || double.IsInfinity(value)
            || value < minimum || value > maximum)
        {
            issues.Add(new("SIMBRIEF_NAVLOG_FIX_COORDINATE_INVALID",
                $"导航日志第 {index} 点{label}无效，保留为空值且不猜测。"));
            return null;
        }
        return value;
    }

    private static double? OptionalNumber(XElement element, string field, double min, double max) =>
        double.TryParse(Read(element, field), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
            && double.IsFinite(n) && n >= min && n <= max ? n : null;

    private static string? Read(XElement element, string field)
    {
        var value = element.Element(field)?.Value.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
