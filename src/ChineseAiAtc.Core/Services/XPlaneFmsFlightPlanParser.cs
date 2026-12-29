using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Offline reader for the public X-Plane FMS v3 text flight-plan format
/// (header I / 1100 Version / CYCLE / ADEP / ADES / NUMENR followed by
/// "type ident via altitude latitude longitude" rows). Only this explicit text
/// subset is read: protected aircraft modules, binary FMS databases and live
/// simulator navigation are never accessed, and navigation identity is not
/// validated. Missing or malformed rows are reported as issues rather than
/// invented.
/// </summary>
public static class XPlaneFmsFlightPlanParser
{
    public const int MaxFileBytes = 2 * 1024 * 1024;
    public const int MaxWaypoints = 500;

    public const string Disclosure =
        "离线解析 X-Plane FMS v3 文本文件；不连接机模、FMS、SimConnect 或导航数据库，不验证导航身份/AIRAC；"
        + "不推断巡航高度、跑道或程序，缺失字段只报告不补造。";

    public static FlightPlanImportResult ParseFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return FlightPlanImportResult.Rejected("FMS_FILE_REQUIRED", "请选择本地 FMS 文件。");
        if (!File.Exists(path))
            return FlightPlanImportResult.Rejected("FMS_FILE_NOT_FOUND", "找不到所选 FMS 文件。");
        long length;
        try { length = new FileInfo(path).Length; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { return FlightPlanImportResult.Rejected("FMS_FILE_READ", "无法读取 FMS 文件信息。"); }
        if (length > MaxFileBytes)
            return FlightPlanImportResult.Rejected("FMS_TOO_LARGE", "FMS 文件超过 2 MiB 上限，未读取。");
        string text;
        try { text = File.ReadAllText(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { return FlightPlanImportResult.Rejected("FMS_FILE_READ", "无法读取 FMS 文件；文件可能被占用。"); }
        return Parse(text);
    }

    public static FlightPlanImportResult Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return FlightPlanImportResult.Rejected("FMS_EMPTY", "FMS 文件为空。");
        if (System.Text.Encoding.UTF8.GetByteCount(text) > MaxFileBytes)
            return FlightPlanImportResult.Rejected("FMS_TOO_LARGE", "FMS 文本超过 2 MiB 上限。");

        var raw = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var lines = new List<(int Number, string Text)>();
        for (int i = 0; i < raw.Length; i++)
        {
            var line = raw[i].Trim().TrimStart('\uFEFF');
            if (line.Length > 0) lines.Add((i + 1, line));
        }
        if (lines.Count == 0)
            return FlightPlanImportResult.Rejected("FMS_EMPTY", "FMS 文件为空。");

        var issues = new List<string>();
        int index = 0;
        if (lines[index].Text == "I" || lines[index].Text == "I 3")
        {
            index++;
        }
        if (index >= lines.Count || !lines[index].Text.StartsWith("1100 Version", StringComparison.Ordinal))
            return FlightPlanImportResult.Rejected("FMS_VERSION_UNSUPPORTED", "仅支持 X-Plane 1100 Version 的 FMS v3 文本文件。");
        index++;

        string? cycle = null;
        string? adep = null;
        string? ades = null;
        int? numenr = null;
        for (; index < lines.Count; index++)
        {
            var line = lines[index].Text;
            if (line.StartsWith("CYCLE ", StringComparison.Ordinal))
            {
                var value = line[6..].Trim();
                if (value.Length is >= 4 and <= 8 && value.All(char.IsAsciiDigit)) cycle = value;
                else issues.Add($"FMS_CYCLE_INVALID:{lines[index].Number}");
            }
            else if (line.StartsWith("ADEP ", StringComparison.Ordinal))
            {
                adep = line[5..].Trim();
                if (adep.Length == 0) adep = null;
            }
            else if (line.StartsWith("ADES ", StringComparison.Ordinal))
            {
                ades = line[5..].Trim();
                if (ades.Length == 0) ades = null;
            }
            else if (line.StartsWith("NUMENR ", StringComparison.Ordinal))
            {
                if (int.TryParse(line[7..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 0)
                {
                    numenr = n;
                    index++;
                    break;
                }
                return FlightPlanImportResult.Rejected("FMS_NUMENR_INVALID", "NUMENR 不是有效的航路点数量。");
            }
        }

        if (cycle is null) issues.Add("FMS_CYCLE_MISSING");
        if (adep is null) issues.Add("FMS_ORIGIN_MISSING");
        if (ades is null) issues.Add("FMS_DESTINATION_MISSING");
        if (numenr is null)
            return FlightPlanImportResult.Rejected("FMS_NUMENR_MISSING", "FMS 文件缺少 NUMENR 区块。");
        if (numenr > MaxWaypoints)
            return FlightPlanImportResult.Rejected("FMS_TOO_MANY_WAYPOINTS", "FMS 航路点超过 500 个上限，未读取。");

        var rows = lines.Skip(index).Where(l => !IsProcedureLine(l.Text)).ToList();
        if (rows.Count != numenr)
        {
            issues.Add("FMS_WAYPOINTS_COUNT_MISMATCH");
        }

        var waypoints = new List<FlightPlanWaypoint?>();
        foreach (var row in rows.Take(numenr!.Value))
        {
            var parts = row.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 6)
            {
                issues.Add($"FMS_WAYPOINT_INVALID:{row.Number}");
                continue;
            }
            var ident = parts[1].Trim();
            if (ident.Length == 0 || ident.Length > 64)
            {
                issues.Add($"FMS_WAYPOINT_INVALID:{row.Number}");
                continue;
            }
            if (!double.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                || !double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)
                || lat < -90 || lat > 90 || lon < -180 || lon > 180)
            {
                issues.Add($"FMS_WAYPOINT_POSITION_INVALID:{ident}");
                continue;
            }
            waypoints.Add(new FlightPlanWaypoint(ident, lat, lon));
        }
        if (waypoints.Count == 0)
            return FlightPlanImportResult.Rejected("FMS_WAYPOINTS_MISSING", "FMS 文件中没有可用的航路点行。");

        var snapshot = new FlightPlanNavigationSnapshot
        {
            OriginIcao = adep,
            DestinationIcao = ades,
            OrderedWaypoints = waypoints,
            CruiseAltitudeFeet = null,
            DepartureRunway = null,
            ArrivalRunway = null,
            AiracCycle = cycle
        };
        var message = "已解析本地 FMS v3 文本；" + Disclosure;
        return new FlightPlanImportResult
        {
            IsAccepted = true,
            Snapshot = snapshot,
            Issues = issues,
            Message = message
        };
    }

    private static bool IsProcedureLine(string line)
    {
        var head = line.Split(' ', 2)[0];
        return head is "SID" or "STAR" or "APP" or "DEP" or "ARR";
    }
}
