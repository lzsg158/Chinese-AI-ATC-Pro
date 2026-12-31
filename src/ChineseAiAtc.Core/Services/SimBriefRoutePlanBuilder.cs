using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R17.04 offline route normalization: converts an accepted OFP into the shared
/// RoutePlan model so coverage/ACC resolution can run on the same leg sequence.
/// Fix identifiers come only from the plan or its navlog, with a deterministic
/// occurrence suffix for repeated names. OFP navigation identity, procedure
/// validity and city attribution are never claimed here; callers must keep
/// NavigationIdentityValidated false and obtain trusted attribution separately.
/// </summary>
public sealed record RoutePlanBuildResult(
    RoutePlan? Plan,
    IReadOnlyList<RouteWaypointClaim> Waypoints,
    IReadOnlyList<SimBriefPlanIssue> Issues,
    bool IsComplete)
{
    public bool IsUsable => Plan is not null;
    /// <summary>Always false: no trusted navigation database is consulted.</summary>
    public bool NavigationIdentityValidated => false;
}

public static class SimBriefRoutePlanBuilder
{
    private const string FixPrefix = "FIX:";
    private const string CoordinatePrefix = "COORD:";

    public static RoutePlanBuildResult Build(
        SimBriefPlanResult? plan,
        string? originAirportId,
        string? destinationAirportId,
        string? navigationVersion,
        string? departurePositionId = null,
        string? approachPositionId = null)
    {
        return BuildCore(
            plan,
            originAirportId,
            destinationAirportId,
            navigationVersion,
            departurePositionId,
            approachPositionId,
            includeRoutePlan: true);
    }

    /// <summary>
    /// 仅从已接受的 SimBrief 离线计划提取归一化航点声明，不构造
    /// RoutePlan，也不接收或猜测机场项目编号；用于机场项目编号缺失时
    /// 保留 SimBrief 作为导航源，同时避免用 ICAO 冒充机场项目编号。
    /// </summary>
    public static RoutePlanBuildResult BuildNavigation(
        SimBriefPlanResult? plan,
        string? navigationVersion)
    {
        return BuildCore(
            plan,
            originAirportId: null,
            destinationAirportId: null,
            navigationVersion,
            departurePositionId: null,
            approachPositionId: null,
            includeRoutePlan: false);
    }

    private static RoutePlanBuildResult BuildCore(
        SimBriefPlanResult? plan,
        string? originAirportId,
        string? destinationAirportId,
        string? navigationVersion,
        string? departurePositionId,
        string? approachPositionId,
        bool includeRoutePlan)
    {
        var issues = new List<SimBriefPlanIssue>();
        RoutePlanBuildResult Failed() => new(null, [], issues.AsReadOnly(), false);

        if (includeRoutePlan)
        {
            if (!IsId(originAirportId) || !IsId(destinationAirportId))
            {
                issues.Add(new("ROUTE_AIRPORTS_INVALID",
                    "起降机场项目编号缺失或非法，不能形成航线。"));
                return Failed();
            }
            if (originAirportId == destinationAirportId)
            {
                issues.Add(new("ROUTE_AIRPORTS_SAME",
                    "起飞与目的机场相同，需独立计划，不能作为普通航线。"));
                return Failed();
            }
        }
        if (!IsId(navigationVersion))
        {
            issues.Add(new("ROUTE_NAVIGATION_VERSION_REQUIRED",
                "必须指定本次使用的导航解析版本，不能从 AIRAC 名称猜测。"));
            return Failed();
        }
        if ((departurePositionId is null) != (approachPositionId is null))
        {
            issues.Add(new("ROUTE_TERMINALS_REQUIRED",
                "离场与进近席位必须成对指定，或同时不指定（仅检查区调段）。"));
            return Failed();
        }
        if (departurePositionId is not null && (!IsId(departurePositionId) || !IsId(approachPositionId)))
        {
            issues.Add(new("ROUTE_TERMINALS_INVALID",
                "离场或进近席位编号非法。"));
            return Failed();
        }
        if (plan is null || !plan.IsAccepted)
        {
            issues.Add(new("ROUTE_PLAN_UNAVAILABLE",
                "没有已接受的飞行计划，不能形成航线。"));
            return Failed();
        }

        // Calculated OFP markers remain in the displayed navlog/TOD estimate,
        // but must not become navigation facility identity claims.
        IReadOnlyList<SimBriefNavlogFix> navlog = (plan.Navlog ?? [])
            .Where(fix => fix is null || !fix.IsPlanningMarker).ToArray();
        var routeLegs = plan.RouteAnalysis?.Legs ?? [];
        if (navlog.Count == 0 && routeLegs.Count == 0)
        {
            issues.Add(new("ROUTE_POINTS_UNAVAILABLE",
                "计划既无导航日志航点也无结构化航路航段，不能补猜航线。"));
            return Failed();
        }

        RoutePlanBuildResult BuildFromNavlog()
        {
            var identifiers = new List<string>(navlog.Count);
            var points = new List<SimBriefRoutePoint>(navlog.Count);
            var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var fix in navlog)
            {
                if (fix is null || !IsId(fix.Identifier))
                {
                    issues.Add(new("ROUTE_FIX_INVALID",
                        "导航日志存在缺少标识或标识非法的航点，不能跳过或猜测。"));
                    return Failed();
                }
                var key = FixPrefix + fix.Identifier;
                occurrences.TryGetValue(key, out var count);
                count++;
                occurrences[key] = count;
                identifiers.Add(count == 1 ? key : $"{key}#{count}");
                points.Add(new SimBriefRoutePoint
                {
                    Identifier = fix.Identifier,
                    Kind = SimBriefRoutePointKind.Fix,
                    LatitudeDegrees = fix.LatitudeDegrees,
                    LongitudeDegrees = fix.LongitudeDegrees
                });
            }

            if (identifiers.Count < 2)
            {
                issues.Add(new("ROUTE_POINTS_INSUFFICIENT",
                    "导航日志少于两个航点，不能形成航段。"));
                return Failed();
            }

            // Restrictions are only carried by the structured route analysis.
            // Attach them to the exactly matching navlog leg; never guess one.
            var bands = new string?[identifiers.Count - 1];
            var bandConflicts = new bool[identifiers.Count - 1];
            var routeIdentifiers = BuildRouteIdentifiers(routeLegs, issues,
                out var routePointsConnected);
            if (!routePointsConnected)
                return Failed();
            for (var i = 0; i < routeLegs.Count; i++)
            {
                var restriction = routeLegs[i].Restriction?.RawToken;
                if (restriction is null)
                    continue;
                if (!IsId(restriction))
                {
                    issues.Add(new("ROUTE_RESTRICTION_INVALID",
                        $"航路第 {i + 1} 段的限制 token 无法作为标识，未猜测高度带。"));
                    continue;
                }
                var match = -1;
                for (var j = 0; j < identifiers.Count - 1; j++)
                {
                    if (identifiers[j] != routeIdentifiers[i].From
                        || identifiers[j + 1] != routeIdentifiers[i].To)
                        continue;
                    if (match != -1)
                    {
                        match = -2;
                        break;
                    }
                    match = j;
                }
                if (match >= 0)
                {
                    if (bandConflicts[match])
                        continue;
                    if (bands[match] is null)
                        bands[match] = restriction;
                    else if (bands[match] != restriction)
                    {
                        bands[match] = null;
                        bandConflicts[match] = true;
                        issues.Add(new("ROUTE_BAND_CONFLICT",
                            $"航路第 {match + 1} 段存在冲突的高度带限制，未选择其一。"));
                    }
                }
                else if (match == -2)
                    issues.Add(new("ROUTE_BAND_AMBIGUOUS",
                        $"航路第 {i + 1} 段的限制可对应多个导航日志航段，未绑定高度带。"));
                else
                    issues.Add(new("ROUTE_BAND_UNMATCHED",
                        $"航路第 {i + 1} 段的限制找不到对应导航日志航段，未写入高度带。"));
            }

            var claims = new List<RouteWaypointClaim>(navlog.Count);
            for (var i = 0; i < navlog.Count; i++)
            {
                var fix = navlog[i];
                var lat = fix.LatitudeDegrees;
                var lon = fix.LongitudeDegrees;
                if ((lat is null) != (lon is null))
                {
                    issues.Add(new("ROUTE_COORDINATE_INCOMPLETE",
                        $"航点 {identifiers[i]} 坐标不完整，未使用该坐标。"));
                    lat = null;
                    lon = null;
                }
                claims.Add(new RouteWaypointClaim(identifiers[i], null, lat, lon, null));
            }

            var complete = issues.Count == 0;
            var legs = new List<RouteLeg>(identifiers.Count - 1);
            for (var i = 0; i < identifiers.Count - 1; i++)
                legs.Add(new RouteLeg(identifiers[i], identifiers[i + 1])
                {
                    AltitudeBandId = bands[i]
                });
            var route = includeRoutePlan
                ? new RoutePlan(
                    originAirportId!,
                    destinationAirportId!,
                    navigationVersion!,
                    legs.AsReadOnly())
                {
                    DeparturePositionId = departurePositionId,
                    ApproachPositionId = approachPositionId
                }
                : null;
            return new(route, claims.AsReadOnly(), issues.AsReadOnly(), complete);
        }

        if (navlog.Count > 0)
            return BuildFromNavlog();

        // No navlog: use the structured route-leg sequence, but SID/STAR
        // procedures are opaque names and are not expanded into fixes.
        if (!(plan.RouteAnalysis?.IsSyntaxValid ?? false))
        {
            issues.Add(new("ROUTE_SYNTAX_INVALID",
                "航路语法未通过，不能形成航线。"));
            return Failed();
        }
        if (plan.Sid is not null || plan.Star is not null
            || plan.RouteAnalysis!.Sid.IsProvided || plan.RouteAnalysis.Star.IsProvided)
        {
            issues.Add(new("ROUTE_PROCEDURE_NOT_EXPANDED",
                "计划只提供 SID/STAR 名称而没有导航日志，程序航点未展开；已保留声明，不猜测程序内容。"));
        }
        var routeIds = BuildRouteIdentifiers(routeLegs, issues, out var connected);
        if (!connected)
            return Failed();
        if (routeLegs.Count < 1)
        {
            issues.Add(new("ROUTE_POINTS_INSUFFICIENT",
                "没有可用的航段，不能形成航线。"));
            return Failed();
        }

        var pointClaims = new List<RouteWaypointClaim>(routeLegs.Count + 1);
        for (var i = 0; i < routeLegs.Count; i++)
        {
            var leg = routeLegs[i];
            var from = routeIds[i].From;
            var to = routeIds[i].To;
            if (i == 0)
                pointClaims.Add(Claim(leg.From, from, issues));
            pointClaims.Add(Claim(leg.To, to, issues));
        }
        var planLegs = new List<RouteLeg>(routeLegs.Count);
        for (var i = 0; i < routeLegs.Count; i++)
        {
            var band = routeLegs[i].Restriction?.RawToken;
            if (band is not null && !IsId(band))
            {
                issues.Add(new("ROUTE_RESTRICTION_INVALID",
                    $"航路第 {i + 1} 段的限制 token 无法作为标识，未猜测高度带。"));
                band = null;
            }
            planLegs.Add(new RouteLeg(routeIds[i].From, routeIds[i].To)
            {
                AltitudeBandId = band
            });
        }

        var resultPlan = includeRoutePlan
            ? new RoutePlan(
                originAirportId!,
                destinationAirportId!,
                navigationVersion!,
                planLegs.AsReadOnly())
            {
                DeparturePositionId = departurePositionId,
                ApproachPositionId = approachPositionId
            }
            : null;
        return new(resultPlan, pointClaims.AsReadOnly(), issues.AsReadOnly(),
            issues.Count == 0);
    }

    private static RouteWaypointClaim Claim(SimBriefRoutePoint point, string id,
        List<SimBriefPlanIssue> issues)
    {
        var (lat, lon) = ClaimCoordinates(point.LatitudeDegrees,
            point.LongitudeDegrees, id, issues);
        return new RouteWaypointClaim(id, null, lat, lon, null);
    }

    private static (double? Latitude, double? Longitude) ClaimCoordinates(
        double? latitude, double? longitude, string id,
        List<SimBriefPlanIssue> issues)
    {
        if (latitude is null && longitude is null)
            return (null, null);
        if (latitude is null || longitude is null
            || !double.IsFinite(latitude.Value) || !double.IsFinite(longitude.Value)
            || latitude < -90 || latitude > 90 || longitude < -180 || longitude > 180)
        {
            issues.Add(new("ROUTE_COORDINATE_INCOMPLETE",
                $"航点 {id} 坐标不完整或超出合法范围，未使用该坐标。"));
            return (null, null);
        }
        return (latitude, longitude);
    }

    private static List<(string From, string To)> BuildRouteIdentifiers(
        IReadOnlyList<SimBriefRouteLeg> legs, List<SimBriefPlanIssue> issues,
        out bool connected)
    {
        connected = false;
        var result = new List<(string From, string To)>(legs.Count);
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        SimBriefRoutePoint? previousTo = null;
        string? previousId = null;
        foreach (var leg in legs)
        {
            if (leg is null || leg.From is null || leg.To is null)
            {
                issues.Add(new("ROUTE_LEG_INVALID",
                    "航路存在空航段或空航点，不能形成连续航线。"));
                return result;
            }
            if (previousTo is not null
                && (previousTo.Kind != leg.From.Kind
                    || !string.Equals(previousTo.Identifier, leg.From.Identifier,
                        StringComparison.Ordinal)))
            {
                issues.Add(new("ROUTE_LEGS_DISCONNECTED",
                    "航段序列不连续，不能补连缺段。"));
                return result;
            }
            if (leg.From.Kind == leg.To.Kind
                && string.Equals(leg.From.Identifier, leg.To.Identifier,
                    StringComparison.Ordinal))
            {
                issues.Add(new("ROUTE_LEG_SELF_LOOP",
                    "航段起点与终点为同一航点，不能作为有效航段。"));
                return result;
            }
            var from = previousId ?? PointId(leg.From, occurrences);
            var to = PointId(leg.To, occurrences);
            if (from is null || to is null)
            {
                issues.Add(new("ROUTE_FIX_INVALID",
                    "航路点缺少标识或标识非法，不能跳过或猜测。"));
                return result;
            }
            result.Add((from, to));
            previousTo = leg.To;
            previousId = to;
        }
        connected = true;
        return result;
    }

    private static string? PointId(SimBriefRoutePoint? point,
        Dictionary<string, int> occurrences)
    {
        if (point is null || !IsId(point.Identifier))
            return null;
        var prefix = point.Kind == SimBriefRoutePointKind.Coordinate
            ? CoordinatePrefix : FixPrefix;
        var key = prefix + point.Identifier;
        occurrences.TryGetValue(key, out var count);
        count++;
        occurrences[key] = count;
        return count == 1 ? key : $"{key}#{count}";
    }

    private static bool IsId(string? value) =>
        !string.IsNullOrEmpty(value)
        && !value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || char.IsSurrogate(c));
}
