using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed record ManualFlightPlanInput(string? Callsign, string? OriginAirport,
    string? DestinationAirport, string? RouteText, string? CruiseAltitudeFeet,
    string? AlternateAirport = null, string? OriginIcao = null, string? DestinationIcao = null);

/// <summary>Only syntax, catalogue identity and optional declared simulator
/// query identifiers; never a clearance or verified navigation/airport identity.</summary>
public static class UnifiedFlightPlanValidation
{
    public static SimBriefPlanResult PreviewManual(ManualFlightPlanInput input, AirportCatalog? catalog)
    {
        ArgumentNullException.ThrowIfNull(input);
        var issues = new List<SimBriefPlanIssue>();
        void Issue(string code, string message) => issues.Add(new(code, message));
        var callsign = input.Callsign?.Trim().ToUpperInvariant();
        if (AirlineCallsignCatalog.TryNormalizeCallsign(callsign, out var canonical))
            callsign = canonical;
        if (!IsCallsign(callsign))
            Issue("CALLSIGN_INVALID", "呼号缺失或非法。");
        var validCatalog = catalog is not null && new AirportCatalogValidator().Validate(catalog).IsValid;
        if (!validCatalog)
            Issue("MANUAL_CATALOG_UNAVAILABLE", "机场目录缺失或校验失败。");
        AirportCatalogRecord? Resolve(string? raw, string code, string label, bool optional = false)
        {
            var value = raw?.Trim();
            if (string.IsNullOrEmpty(value))
            {
                if (!optional) Issue(code, $"{label}缺失，请选择目录中的机场。");
                return null;
            }
            if (!validCatalog) return null;
            var entries = catalog!.AirportRecords.Where(r => r.Id == value || r.AirportName == value).ToArray();
            if (entries.Length == 1) return entries[0];
            Issue(code, $"{label}不在当前机场目录或名称不唯一，请使用准确项目编号。");
            return null;
        }
        var origin = Resolve(input.OriginAirport, "ORIGIN_INVALID", "起飞机场");
        var destination = Resolve(input.DestinationAirport, "DESTINATION_INVALID", "目的地机场");
        var alternate = Resolve(input.AlternateAirport, "ALTERNATE_INVALID", "备降机场", true);
        if (origin is not null && origin.Id == destination?.Id)
            Issue("ORIGIN_EQUALS_DESTINATION", "起飞与目的地机场不能相同。");
        string? QueryIdent(string? raw, string code, string label)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var value = raw.Trim().ToUpperInvariant();
            if (value.Length == 4 && value[0] == 'Z' && value.All(char.IsAsciiLetterUpper))
                return value;
            Issue(code, $"{label} ICAO 查询码须为 Z 开头的四位英文字母；不确定可留空。");
            return null;
        }
        var originIcao = QueryIdent(input.OriginIcao, "MANUAL_ORIGIN_ICAO_INVALID", "起飞机场");
        var destinationIcao = QueryIdent(input.DestinationIcao, "MANUAL_DESTINATION_ICAO_INVALID", "目的地机场");
        if (originIcao is not null && originIcao == destinationIcao)
            Issue("MANUAL_ICAO_EQUALS_DESTINATION", "起飞与目的地 ICAO 查询码不能相同。");
        if (!int.TryParse(input.CruiseAltitudeFeet?.Trim(), NumberStyles.None,
                CultureInfo.InvariantCulture, out var altitude) || altitude is < 1000 or > 60000)
            Issue("CRUISE_ALTITUDE_INVALID", "巡航高度必须为 1000–60000 英尺的整数。");

        string[] tokens = [];
        SimBriefRouteParseResult? route = null;
        if (string.IsNullOrWhiteSpace(input.RouteText) || input.RouteText.Length > 32768)
            Issue("ROUTE_MISSING_OR_TOO_LONG", "航路缺失或超过长度限制。");
        else
        {
            tokens = input.RouteText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 512)
                Issue("ROUTE_TOO_MANY_TOKENS", "航路超过 512 项。");
            else
            {
                // Reuse existing strict route parser, without guessing procedure
                // expansion or treating connectors as route points.
                route = new SimBriefRouteParser().Parse(tokens);
                issues.AddRange(route.Issues);
                var pointCount = route.Elements.Count(e => e.Point is not null);
                if (pointCount < 2 || route.Legs.Count != pointCount - 1
                    || route.Elements.FirstOrDefault()?.Point is null
                    || route.Elements.LastOrDefault()?.Point is null
                    || route.Elements.Any(e => e.Kind == SimBriefRouteElementKind.Procedure)
                    || route.Legs.Any(l => l.From.Kind == l.To.Kind && l.From.Identifier == l.To.Identifier))
                    Issue("MANUAL_ROUTE_INCOMPLETE", "需至少两个连续且相邻不同的航点；航路/直飞符须位于航点之间，不支持未展开程序。");
            }
        }
        if (issues.Count > 0)
            return Reject(issues, SimBriefPlanSource.ManualInput);
        // Do not derive ICAO from the catalogue; only store declared query codes.
        // Do not infer
        // aircraft type, AIRAC, SID/STAR or navlog from manual text.
        return new SimBriefPlanResult
        {
            Source = SimBriefPlanSource.ManualInput,
            Status = SimBriefPlanStatus.ParsedWithWarnings,
            Callsign = callsign,
            OriginAirportRecordId = origin!.Id,
            DestinationAirportRecordId = destination!.Id,
            OriginIcao = originIcao,
            DestinationIcao = destinationIcao,
            AlternateAirportRecordId = alternate?.Id,
            CruiseAltitudeFeet = altitude,
            RouteTokens = Array.AsReadOnly(tokens),
            RouteAnalysis = route,
            Issues = originIcao is null || destinationIcao is null
                ? [new("MANUAL_NAVIGATION_UNVERIFIED", "仅目录身份与航路语法通过；游戏设施映射、导航身份、AIRAC 和机模未验证。"),
                    new("MANUAL_ICAO_LOOKUP_INCOMPLETE", "起降 ICAO 查询线索不全；实际许可仍需确认含完整 ICAO 的计划及实时身份。")]
                : [new("MANUAL_NAVIGATION_UNVERIFIED", "仅目录身份与航路语法通过；ICAO 为查询线索，游戏设施映射、导航身份、AIRAC 和机模未验证。")],
            Message = "手动计划预览已生成，未激活。"
        };
    }

    /// <summary>Strict new username-read path. Optional absent AIRAC, alternate
    /// and procedure names remain reported warnings. An absent navlog is allowed
    /// only when a complete route syntax supplies the points itself.</summary>
    public static SimBriefPlanResult ValidateSimBrief(SimBriefPlanResult plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.IsAccepted) return plan;
        var issues = new List<SimBriefPlanIssue>();
        if (!IsCallsign(plan.Callsign))
            issues.Add(new("CALLSIGN_INVALID", "计划呼号非法，不能设为当前计划。"));
        if (plan.RouteAnalysis is not { IsSyntaxValid: true } route
            || (plan.Navlog.Count < 2 && (route.Legs.Count < 1
                || route.Legs.Count != route.Elements.Count(e => e.Point is not null) - 1
                || route.Elements.FirstOrDefault()?.Point is null
                || route.Elements.LastOrDefault()?.Point is null))
            || route.Legs.Any(l => l.From.Kind == l.To.Kind && l.From.Identifier == l.To.Identifier))
            issues.Add(new("UNIFIED_ROUTE_INCOMPLETE", "航路语法有问题或缺少连续航点，不能设为当前计划。"));
        if (plan.Issues.Any(i => i.Code.StartsWith("SIMBRIEF_NAVLOG_", StringComparison.Ordinal)
            && i.Code != "SIMBRIEF_NAVLOG_MISSING")
            || plan.Navlog.Any(f => string.IsNullOrWhiteSpace(f.Identifier)
                || f.Identifier.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || char.IsSurrogate(c))))
            issues.Add(new("UNIFIED_NAVLOG_INVALID", "已提供的导航日志不完整或非法，未采用计划。"));
        if (issues.Count == 0) return plan;
        return plan with
        {
            Status = SimBriefPlanStatus.Rejected,
            Issues = plan.Issues.Concat(issues).ToArray(),
            Message = string.Join("；", issues.Select(i => i.Message)),
            ActuallyFetchedFromSimBrief = false
        };
    }

    private static bool IsCallsign(string? callsign) =>
        callsign is { Length: >= 2 and <= 12 }
        && char.IsAsciiLetterOrDigit(callsign[0]) && char.IsAsciiLetterOrDigit(callsign[^1])
        && callsign.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    private static SimBriefPlanResult Reject(List<SimBriefPlanIssue> issues, SimBriefPlanSource source) => new()
    {
        Source = source,
        Status = SimBriefPlanStatus.Rejected,
        Issues = issues.AsReadOnly(),
        Message = string.Join("；", issues.Select(i => i.Message))
    };
}
