using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Project-authored Chinese terminal/boarding broadcast text. It never
/// fabricates airline names, flight numbers, gates, cities or airports:
/// incomplete requests fall back to a generic announcement.
/// </summary>
public sealed class TerminalAnnouncementService
{
    public const int MaxAirportRecordIdLength = 64;
    public const int MaxAirportNameLength = 80;
    public const int MaxAirlineNameLength = 40;
    public const int MaxFlightNumberLength = 12;
    public const int MaxPlaceNameLength = 40;
    public const int MaxGateLength = 12;
    public const int MaxFieldCount = 5;

    public TerminalAnnouncementBuildResult Build(TerminalAnnouncementRequest? request)
    {
        if (request is null)
            return Rejected("TERMINAL_REQUEST_NULL", "候机楼广播请求为空。");
        if (!Enum.IsDefined(request.Scenario))
            return Rejected("TERMINAL_SCENARIO_INVALID", "候机楼广播场景无效。");

        var airportRecordId = request.AirportRecordId?.Trim() ?? string.Empty;
        var airportName = request.AirportName?.Trim() ?? string.Empty;
        var issues = new List<string>();
        if (airportRecordId.Length == 0 || airportRecordId.Length > MaxAirportRecordIdLength)
            issues.Add("TERMINAL_AIRPORT_RECORD_INVALID");
        if (airportName.Length == 0 || airportName.Length > MaxAirportNameLength)
            issues.Add("TERMINAL_AIRPORT_NAME_INVALID");
        if (issues.Count > 0)
            return Rejected(issues[0], "机场记录或名称无效，无法生成候机楼广播。");

        var airline = Clean(request.AirlineName, MaxAirlineNameLength, "AirlineName", issues);
        var flight = Clean(request.FlightNumber, MaxFlightNumberLength, "FlightNumber", issues);
        var otherCity = Clean(request.OtherCity, MaxPlaceNameLength, "OtherCity", issues);
        var otherAirport = Clean(request.OtherAirportName, MaxPlaceNameLength, "OtherAirportName", issues);
        var gate = request.Scenario == TerminalAnnouncementScenario.Arrival
            ? null
            : Clean(request.Gate, MaxGateLength, "Gate", issues);
        if (issues.Count > 0)
            return Rejected(issues[0], "广播字段过长，无法生成候机楼广播。");

        var missing = new List<string>();
        if (airline is null) missing.Add("AirlineName");
        if (flight is null) missing.Add("FlightNumber");
        if (otherCity is null) missing.Add("OtherCity");
        if (otherAirport is null) missing.Add("OtherAirportName");
        if (request.Scenario != TerminalAnnouncementScenario.Arrival && gate is null)
            missing.Add("Gate");
        if (missing.Count > MaxFieldCount)
            return Rejected("TERMINAL_FIELDS_INVALID", "广播字段无效。");

        var generic = missing.Count > 0;
        var text = generic
            ? GenericText(airportName, request.Scenario)
            : FullText(airportName, request.Scenario, airline!, flight!, otherCity!, otherAirport!, gate);
        return new TerminalAnnouncementBuildResult
        {
            IsAccepted = true,
            Text = text,
            IsGeneric = generic,
            MissingFields = missing,
            Issues = issues,
            Message = generic
                ? "已生成不含未确认航班/登机口信息的通用候机楼广播。"
                : "已生成候机楼广播。"
        };
    }

    private static string? Clean(string? value, int maxLength, string field, List<string> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            issues.Add($"TERMINAL_{field.ToUpperInvariant()}_TOO_LONG");
            return null;
        }
        return trimmed;
    }

    private static string FullText(
        string airportName,
        TerminalAnnouncementScenario scenario,
        string airline,
        string flight,
        string otherCity,
        string otherAirport,
        string? gate)
    {
        var prefix = $"女士们、先生们，{airportName}候机楼广播：";
        return scenario switch
        {
            TerminalAnnouncementScenario.BoardingStarted =>
                prefix + $"乘坐{airline}{flight}次航班前往{otherCity}{otherAirport}的旅客，现在开始登机。" +
                $"请携带好随身物品和登机牌，前往{gate}登机。",
            TerminalAnnouncementScenario.FinalCall =>
                prefix + $"乘坐{airline}{flight}次航班前往{otherCity}{otherAirport}的旅客请注意，" +
                $"您乘坐的航班即将起飞，请尚未登机的旅客尽快前往{gate}登机，航班舱门即将关闭。",
            TerminalAnnouncementScenario.Arrival =>
                prefix + $"从{otherCity}{otherAirport}飞来的{airline}{flight}次航班已经到达。" +
                "请到行李提取处领取行李，感谢您的配合。",
            _ => string.Empty
        };
    }

    private static string GenericText(
        string airportName,
        TerminalAnnouncementScenario scenario)
    {
        var prefix = $"女士们、先生们，{airportName}候机楼广播：";
        return scenario switch
        {
            TerminalAnnouncementScenario.BoardingStarted =>
                prefix + "请各位旅客留意候机楼显示屏和登机口广播，携带好随身物品，按照登机牌信息有序登机。",
            TerminalAnnouncementScenario.FinalCall =>
                prefix + "请尚未登机的旅客尽快前往登机口，航班即将关闭舱门，感谢配合。",
            TerminalAnnouncementScenario.Arrival =>
                prefix + "有航班已经到达，请到达旅客前往行李提取处领取行李，或向候机楼工作人员咨询到达信息。",
            _ => string.Empty
        };
    }

    private static TerminalAnnouncementBuildResult Rejected(string code, string message) =>
        new()
        {
            IsAccepted = false,
            Issues = [code],
            Message = message
        };
}
