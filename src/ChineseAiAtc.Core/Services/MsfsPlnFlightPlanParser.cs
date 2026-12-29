using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Offline reader for an operator-selected MSFS .pln (AceXML) flight-plan file.
/// This is intentionally not an MSFS world-navigation adapter: it does not call
/// SimConnect, query a navigation database, validate AIRAC identity, read
/// protected aircraft files, or fill in airports/waypoints/procedures that are
/// absent from the file. The result is only a normalized navigation snapshot
/// for the existing four-source flight-plan confirmation workspace.
/// </summary>
public sealed class MsfsPlnFlightPlanParser
{
    public const int MaxFileBytes = 2 * 1024 * 1024;
    public const int MaxWaypoints = 500;
    public const string Disclosure =
        "本地 MSFS .pln 文件（操作员选择，离线解析）；未连接 MSFS 世界导航，未验证导航数据库身份或 AIRAC 周期。";

    private static readonly Regex DmsCoordinate = new(
        @"(?<hemi>[NSEW])\s*(?<deg>\d{1,3})\s*°\s*(?<min>\d{1,2})\s*'\s*(?<sec>\d{1,2}(?:\.\d+)?)\s*""",
        RegexOptions.CultureInvariant);

    private static readonly Regex DecimalCoordinate = new(
        @"(?<hemi>[NSEW])\s*(?<deg>\d{1,3}(?:\.\d+)?)",
        RegexOptions.CultureInvariant);

    /// <summary>Parses .pln XML text. Missing airports/runways are reported, not invented.</summary>
    public FlightPlanImportResult Parse(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            return FlightPlanImportResult.Rejected("PLN_EMPTY", "MSFS .pln 内容为空。");
        if (xml.Length > MaxFileBytes)
            return FlightPlanImportResult.Rejected("PLN_TOO_LARGE", $"MSFS .pln 内容超过 {MaxFileBytes} 字符上限。");

        XDocument document;
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaxFileBytes,
                IgnoreComments = true,
                IgnoreWhitespace = true
            };
            using var reader = XmlReader.Create(new StringReader(xml), settings);
            document = XDocument.Load(reader);
        }
        catch (Exception error) when (error is XmlException or InvalidOperationException or IOException)
        {
            return FlightPlanImportResult.Rejected("PLN_XML_INVALID", $"无法解析 MSFS .pln XML：{error.Message}");
        }

        var plan = document.Descendants().FirstOrDefault(element =>
            string.Equals(element.Name.LocalName, "FlightPlan.FlightPlan", StringComparison.OrdinalIgnoreCase));
        plan ??= document.Descendants().FirstOrDefault(element =>
            string.Equals(element.Name.LocalName, "FlightPlan", StringComparison.OrdinalIgnoreCase)
            && element.Descendants().Any(child => string.Equals(child.Name.LocalName, "ATCWaypoint", StringComparison.OrdinalIgnoreCase)));
        if (plan is null)
            return FlightPlanImportResult.Rejected("PLN_PLAN_MISSING", "文件中未找到 MSFS 飞行计划节点（FlightPlan.FlightPlan）。");

        var issues = new List<string>();
        var origin = Field(plan, "DepartureID");
        var destination = Field(plan, "DestinationID");
        if (origin is null)
            issues.Add("PLN_ORIGIN_MISSING");
        if (destination is null)
            issues.Add("PLN_DESTINATION_MISSING");

        int? cruise = null;
        var cruiseText = Field(plan, "CruisingAlt");
        if (cruiseText is not null)
        {
            if (int.TryParse(cruiseText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                && parsed is >= 0 and <= 60000)
                cruise = parsed;
            else
                issues.Add("PLN_CRUISE_ALTITUDE_INVALID");
        }

        var departureRunway = Field(plan, "DepartureRunway");
        var arrivalRunway = Field(plan, "ArrivalRunway");
        if (departureRunway is { Length: > 16 })
        {
            issues.Add("PLN_DEPARTURE_RUNWAY_INVALID");
            departureRunway = null;
        }
        if (arrivalRunway is { Length: > 16 })
        {
            issues.Add("PLN_ARRIVAL_RUNWAY_INVALID");
            arrivalRunway = null;
        }

        var waypoints = new List<FlightPlanWaypoint?>();
        foreach (var element in plan.Descendants()
                     .Where(child => string.Equals(child.Name.LocalName, "ATCWaypoint", StringComparison.OrdinalIgnoreCase)))
        {
            if (waypoints.Count >= MaxWaypoints)
            {
                issues.Add("PLN_TOO_MANY_WAYPOINTS");
                break;
            }

            var id = element.Attribute("id")?.Value?.Trim();
            if (string.IsNullOrEmpty(id))
            {
                issues.Add("PLN_WAYPOINT_ID_MISSING");
                continue;
            }

            var position = element.Descendants().FirstOrDefault(child =>
                string.Equals(child.Name.LocalName, "WorldPosition", StringComparison.OrdinalIgnoreCase))?.Value?.Trim();
            double? latitude = null;
            double? longitude = null;
            if (!string.IsNullOrEmpty(position))
            {
                if (TryParseWorldPosition(position, out var lat, out var lon))
                {
                    latitude = lat;
                    longitude = lon;
                }
                else
                {
                    issues.Add($"PLN_WAYPOINT_POSITION_INVALID:{id}");
                }
            }

            waypoints.Add(new FlightPlanWaypoint(id, latitude, longitude));
        }

        if (waypoints.Count == 0)
            return FlightPlanImportResult.Rejected("PLN_WAYPOINTS_MISSING", "MSFS .pln 中没有 ATCWaypoint 航路点。");

        var snapshot = new FlightPlanNavigationSnapshot
        {
            OriginIcao = origin,
            DestinationIcao = destination,
            OrderedWaypoints = waypoints,
            CruiseAltitudeFeet = cruise,
            DepartureRunway = departureRunway,
            ArrivalRunway = arrivalRunway,
            AiracCycle = null
        };
        return new FlightPlanImportResult
        {
            IsAccepted = true,
            Snapshot = snapshot,
            Issues = issues,
            Message = $"已读取 {waypoints.Count} 个航路点。" + (issues.Count > 0 ? $" 问题码：{string.Join("、", issues)}。" : string.Empty) + Disclosure
        };
    }

    /// <summary>Reads a local .pln file chosen by the operator.</summary>
    public FlightPlanImportResult ParseFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return FlightPlanImportResult.Rejected("PLN_FILE_REQUIRED", "未选择 MSFS .pln 文件。");
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
                return FlightPlanImportResult.Rejected("PLN_FILE_NOT_FOUND", "所选 MSFS .pln 文件不存在。");
            if (info.Length > MaxFileBytes)
                return FlightPlanImportResult.Rejected("PLN_TOO_LARGE", $"所选 MSFS .pln 超过 {MaxFileBytes / 1024} KiB 上限。");
            return Parse(File.ReadAllText(path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return FlightPlanImportResult.Rejected("PLN_FILE_READ", $"无法读取 MSFS .pln 文件：{error.Message}");
        }
    }

    private static string? Field(XElement plan, string name)
    {
        var value = plan.Elements().FirstOrDefault(element =>
            string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase))?.Value?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static bool TryParseWorldPosition(string text, out double latitude, out double longitude)
    {
        latitude = 0;
        longitude = 0;
        var matches = DmsCoordinate.Matches(text);
        double? lat = null;
        double? lon = null;
        if (matches.Count == 2)
        {
            if (TryDmsValue(matches[0], out var first, out var firstHemi)
                && TryDmsValue(matches[1], out var second, out var secondHemi)
                && TryAssign(first, firstHemi, second, secondHemi, out lat, out lon))
            {
                latitude = lat!.Value;
                longitude = lon!.Value;
                return true;
            }
            return false;
        }

        matches = DecimalCoordinate.Matches(text);
        if (matches.Count != 2)
            return false;
        if (!TryDecimalValue(matches[0], out var value1, out var hemi1)
            || !TryDecimalValue(matches[1], out var value2, out var hemi2)
            || !TryAssign(value1, hemi1, value2, hemi2, out lat, out lon))
            return false;
        latitude = lat!.Value;
        longitude = lon!.Value;
        return true;
    }

    private static bool TryAssign(double first, char firstHemi, double second, char secondHemi, out double? latitude, out double? longitude)
    {
        latitude = null;
        longitude = null;
        if (firstHemi is 'N' or 'S' && secondHemi is 'E' or 'W')
        {
            latitude = firstHemi == 'S' ? -first : first;
            longitude = secondHemi == 'W' ? -second : second;
        }
        else if (firstHemi is 'E' or 'W' && secondHemi is 'N' or 'S')
        {
            latitude = secondHemi == 'S' ? -second : second;
            longitude = firstHemi == 'W' ? -first : first;
        }
        else
            return false;

        return latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;
    }

    private static bool TryDmsValue(Match match, out double value, out char hemisphere)
    {
        value = 0;
        hemisphere = match.Groups["hemi"].Value[0];
        if (!int.TryParse(match.Groups["deg"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var deg)
            || !int.TryParse(match.Groups["min"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var min)
            || !double.TryParse(match.Groups["sec"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var sec)
            || min is < 0 or >= 60 || sec is < 0 or >= 60)
            return false;
        value = deg + min / 60.0 + sec / 3600.0;
        return true;
    }

    private static bool TryDecimalValue(Match match, out double value, out char hemisphere)
    {
        value = 0;
        hemisphere = match.Groups["hemi"].Value[0];
        return double.TryParse(match.Groups["deg"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
