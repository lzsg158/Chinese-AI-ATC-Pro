using System.Globalization;
using System.Xml.Linq;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 读取 SimBrief OFP XML 并转成现有 <see cref="SimBriefPlanPayload"/> 交给
/// <see cref="SimBriefPlanParser"/> 校验；附加解析 navlog 航路点。
/// 移植自 StormATC Infrastructure/SimBrief/SimBriefFlightPlanProvider.cs 的容错解析段（MIT）；
/// 不联网、不写缓存，未知字段忽略，缺失字段只记问题不猜测。
/// </summary>
public sealed class SimBriefOfpXmlReader
{
    public SimBriefPlanResult ReadXml(string xml, SimBriefPlanSource source = SimBriefPlanSource.OperatorProvided)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(xml);
        }
        catch (Exception ex) when (ex is System.Xml.XmlException or ArgumentException)
        {
            return Reject("SIMBRIEF_XML_INVALID", "SimBrief XML 无法解析，已拒绝。");
        }

        XElement? root = document.Root;
        if (root is null)
        {
            return Reject("SIMBRIEF_XML_INVALID", "SimBrief XML 为空，已拒绝。");
        }

        string? fetchStatus = Read(root.Element("fetch"), "status");
        if (fetchStatus is { Length: > 0 } && !fetchStatus.Equals("Success", StringComparison.OrdinalIgnoreCase))
        {
            return Reject("SIMBRIEF_FETCH_FAILED", $"SimBrief reported: {fetchStatus}");
        }

        XElement? general = root.Element("general");
        XElement? origin = root.Element("origin");
        XElement? destination = root.Element("destination");
        XElement? alternate = root.Element("alternate");
        XElement? aircraft = root.Element("aircraft");
        XElement? parameters = root.Element("params");

        string? atcCallsign = Read(general, "atc_callsign");
        string? airlineIcao = Read(general, "icao_airline");
        string? flightNumber = Read(general, "flight_number");
        string? callsign = atcCallsign
            ?? (airlineIcao is not null && flightNumber is not null ? airlineIcao + flightNumber : null)
            ?? Read(aircraft, "reg");

        string? routeText = Read(general, "route");
        string[] routeTokens = routeText is null
            ? Array.Empty<string>()
            : routeText.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var payload = new SimBriefPlanPayload
        {
            Source = source,
            Callsign = callsign,
            AircraftType = Read(aircraft, "icaocode") ?? Read(aircraft, "icao_code"),
            OriginIcao = Read(origin, "icao_code"),
            DestinationIcao = Read(destination, "icao_code"),
            AlternateIcao = Read(alternate, "icao_code"),
            CruiseAltitudeFeet = ParseDouble(Read(general, "initial_altitude")),
            RouteTokens = routeTokens,
            Sid = NormalizeProcedure(Read(general, "sid_ident")),
            Star = NormalizeProcedure(Read(general, "star_ident")),
            AiracCycle = Read(general, "airac") ?? Read(parameters, "nav_airac") ?? Read(root, "airac")
        };

        SimBriefPlanResult result = SimBriefPlanParser.ParsePayload(payload);
        var issues = new List<SimBriefPlanIssue>(result.Issues);
        List<SimBriefNavlogFix> navlog = ParseNavlog(root, issues);
        return result with { Navlog = navlog, Issues = issues };
    }

    private static List<SimBriefNavlogFix> ParseNavlog(XElement root, List<SimBriefPlanIssue> issues)
    {
        var fixes = new List<SimBriefNavlogFix>();
        XElement? navlog = root.Element("navlog");
        if (navlog is null)
        {
            issues.Add(new("NAVLOG_MISSING", "计划不含 navlog，航路点不可用。"));
            return fixes;
        }

        foreach (XElement fix in navlog.Elements("fix"))
        {
            string? identifier = Read(fix, "ident");
            if (identifier is null)
            {
                issues.Add(new("NAVLOG_FIX_IDENT_MISSING", "navlog 存在缺少 ident 的航路点，已跳过。"));
                continue;
            }

            double? latitude = ParseCoordinate(Read(fix, "pos_lat"), 90);
            double? longitude = ParseCoordinate(Read(fix, "pos_long"), 180);
            if ((latitude is null) != (longitude is null))
            {
                issues.Add(new("NAVLOG_COORDINATE_INVALID", $"航路点 {identifier} 坐标非法，已清空。"));
                latitude = null;
                longitude = null;
            }

            fixes.Add(new SimBriefNavlogFix
            {
                Identifier = identifier,
                Name = Read(fix, "name"),
                PointType = Read(fix, "type"),
                LatitudeDegrees = latitude,
                LongitudeDegrees = longitude,
                ViaAirway = Read(fix, "via_airway")
            });
        }

        return fixes;
    }

    private static SimBriefPlanResult Reject(string code, string message) => new()
    {
        Status = SimBriefPlanStatus.Rejected,
        Issues = [new SimBriefPlanIssue(code, message)],
        Message = message
    };

    private static string? Read(XElement? parent, string name)
    {
        string? value = parent?.Element(name)?.Value;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? NormalizeProcedure(string? value) =>
        value is null
        || value.Equals("DCT", StringComparison.OrdinalIgnoreCase)
        || value.Equals("NONE", StringComparison.OrdinalIgnoreCase)
            ? null
            : value;

    private static double? ParseDouble(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
            ? parsed
            : null;

    private static double? ParseCoordinate(string? value, double limit) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
        && Math.Abs(parsed) <= limit
            ? parsed
            : null;
}
