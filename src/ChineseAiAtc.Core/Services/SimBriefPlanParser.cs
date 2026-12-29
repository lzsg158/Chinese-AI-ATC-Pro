using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// MOD-12 offline SimBrief plan parsing (R06.01/R06.03). No network fetch:
/// unauthorized/expired/revoked authorization rejects before parsing, the
/// credential is only an opaque reference, and missing or invalid fields
/// are rejected or explicitly annotated, never guessed.
/// </summary>
public sealed class SimBriefPlanParser
{
    /// <summary>Single authorization prerequisite check shared by offline parsing
    /// and the network transport gate; a rejection must happen before any request.</summary>
    public static SimBriefPlanIssue? ValidateAuthorization(SimBriefAuthorization? authorization,
        DateTimeOffset evaluationTimeUtc)
    {
        if (authorization is null || !Enum.IsDefined(authorization.State)
            || authorization.State != SimBriefAuthorizationState.Authorized)
            return new("SIMBRIEF_NOT_AUTHORIZED",
                "SimBrief 未授权或授权状态未知，已拒绝读取计划。");
        if (string.IsNullOrWhiteSpace(authorization.CredentialReferenceId))
            return new("SIMBRIEF_CREDENTIAL_REFERENCE_MISSING",
                "SimBrief 授权缺少凭据引用，已拒绝读取计划。");
        if (authorization.ExpiresAtUtc is { } expiry)
        {
            if (expiry.Offset != TimeSpan.Zero)
                return new("SIMBRIEF_EXPIRY_NOT_UTC", "SimBrief 授权到期时间不是 UTC，已拒绝。");
            if (expiry <= evaluationTimeUtc)
                return new("SIMBRIEF_AUTHORIZATION_EXPIRED", "SimBrief 授权已过期，已拒绝读取计划。");
        }
        return null;
    }

    public SimBriefPlanResult Parse(SimBriefAuthorization? authorization,
        SimBriefPlanPayload? payload, DateTimeOffset evaluationTimeUtc)
    {
        if (ValidateAuthorization(authorization, evaluationTimeUtc) is { } authorizationIssue)
            return Reject([authorizationIssue]);
        return ParsePayload(payload);
    }

    // Shared field validation. The username-read provider calls this only after
    // explicit per-request consent; the legacy authorization API remains intact.
    internal static SimBriefPlanResult ParsePayload(SimBriefPlanPayload? payload)
    {
        var issues = new List<SimBriefPlanIssue>();
        if (payload is null)
        {
            issues.Add(new("SIMBRIEF_PAYLOAD_MISSING", "SimBrief 计划数据缺失，已拒绝。"));
            return Reject(issues);
        }
        if (!Enum.IsDefined(payload.Source) || payload.Source is SimBriefPlanSource.Unknown or SimBriefPlanSource.ManualInput)
        {
            issues.Add(new("SIMBRIEF_SOURCE_UNKNOWN", "SimBrief 计划来源未知，已拒绝。"));
            return Reject(issues);
        }

        var fatal = false;
        string? Required(string? value, string code, string label, Func<string, bool> valid)
        {
            var v = value?.Trim();
            if (string.IsNullOrEmpty(v) || !valid(v))
            {
                issues.Add(new(code, $"{label}缺失或非法，已拒绝解析。"));
                fatal = true;
                return null;
            }
            return v;
        }
        static bool Icao(string v) => v.Length == 4 && v.All(char.IsAsciiLetterUpper);
        static bool Alnum(string v) => v.Length is >= 2 and <= 12
            && v.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

        var callsign = Required(payload.Callsign, "CALLSIGN_INVALID", "呼号", Alnum);
        var aircraft = Required(payload.AircraftType, "AIRCRAFT_TYPE_INVALID", "机型", Alnum);
        var origin = Required(payload.OriginIcao, "ORIGIN_INVALID", "起飞机场", Icao);
        var destination = Required(payload.DestinationIcao, "DESTINATION_INVALID", "目的机场", Icao);
        if (origin is not null && origin == destination)
        {
            issues.Add(new("ORIGIN_EQUALS_DESTINATION", "起飞与目的机场相同，计划冲突，已拒绝。"));
            fatal = true;
        }

        string? alternate = null;
        if (string.IsNullOrWhiteSpace(payload.AlternateIcao))
            issues.Add(new("ALTERNATE_MISSING", "备降机场未提供，已标注缺失，不猜测。"));
        else if (!Icao(payload.AlternateIcao.Trim()))
        {
            issues.Add(new("ALTERNATE_INVALID", "备降机场非法，已拒绝解析。"));
            fatal = true;
        }
        else alternate = payload.AlternateIcao.Trim();

        int? cruise = null;
        if (payload.CruiseAltitudeFeet is not { } altitude
            || !double.IsFinite(altitude) || altitude != Math.Truncate(altitude)
            || altitude < 1000 || altitude > 60000)
        {
            issues.Add(new("CRUISE_ALTITUDE_INVALID", "巡航高度缺失或非法，已拒绝解析。"));
            fatal = true;
        }
        else cruise = (int)altitude;

        var route = new List<string>();
        if (payload.RouteTokens is null || payload.RouteTokens.Count is 0 or > 512)
        {
            issues.Add(new("ROUTE_MISSING", "航路缺失，已拒绝解析。"));
            fatal = true;
        }
        else
        {
            foreach (var token in payload.RouteTokens)
            {
                var t = token?.Trim();
                if (string.IsNullOrEmpty(t) || t.Length > 64 || !t.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '/' or '.' or '+'))
                {
                    issues.Add(new("ROUTE_TOKEN_INVALID", "航路含缺失或非法航点，已拒绝解析，不静默跳过。"));
                    fatal = true;
                    break;
                }
                route.Add(t);
            }
        }

        string? Optional(string? value, string code, string label)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                issues.Add(new(code, $"{label}未提供，已标注缺失，不猜测。"));
                return null;
            }
            var v = value.Trim();
            if (!Alnum(v))
            {
                issues.Add(new(code + "_INVALID", $"{label}非法，已拒绝解析。"));
                fatal = true;
                return null;
            }
            return v;
        }
        var sid = Optional(payload.Sid, "SID_MISSING", "SID");
        var star = Optional(payload.Star, "STAR_MISSING", "STAR");
        var cycle = payload.AiracCycle?.Trim();
        if (string.IsNullOrWhiteSpace(cycle))
        {
            cycle = null;
            issues.Add(new("AIRAC_CYCLE_MISSING", "AIRAC 周期缺失，不能判定导航兼容。"));
        }
        else if (!AiracCompatibilityEvaluator.IsValidCycle(cycle))
        {
            cycle = null;
            issues.Add(new("AIRAC_CYCLE_INVALID", "AIRAC 周期格式非法，不能判定导航兼容。"));
        }

        SimBriefRouteParseResult? routeAnalysis = null;
        if (!fatal && route.Count > 0)
        {
            routeAnalysis = new SimBriefRouteParser().Parse(route, sid, star);
            issues.AddRange(routeAnalysis.Issues);
        }

        if (fatal) return Reject(issues);
        var warnings = issues.Count > 0;
        return new SimBriefPlanResult
        {
            Status = warnings ? SimBriefPlanStatus.ParsedWithWarnings : SimBriefPlanStatus.Parsed,
            Source = payload.Source,
            Callsign = callsign, AircraftType = aircraft,
            OriginIcao = origin, DestinationIcao = destination, AlternateIcao = alternate,
            CruiseAltitudeFeet = cruise, RouteTokens = route, RouteAnalysis = routeAnalysis,
            Sid = sid, Star = star, AiracCycle = cycle,
            ActuallyFetchedFromSimBrief = false,
            Issues = issues,
            Message = payload.Source == SimBriefPlanSource.SyntheticFixture
                ? "已解析合成样本计划（非 SimBrief 真实读取）。"
                : "已解析离线提供的计划（未接 SimBrief 网络读取）。"
        };
    }

    private static SimBriefPlanResult Reject(List<SimBriefPlanIssue> issues) => new()
    {
        Status = SimBriefPlanStatus.Rejected,
        Issues = issues,
        Message = string.Join("；", issues.Select(i => i.Message))
    };
}
