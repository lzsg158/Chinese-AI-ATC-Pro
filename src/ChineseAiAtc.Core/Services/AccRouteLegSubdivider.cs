using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// One synthetic handoff point inserted inside an original long leg where
/// the sampled responsibility city changes. The point is the first sample
/// unambiguously inside the new city (sample spacing at most 50 km), not a
/// claimed exact sector boundary.
/// </summary>
public sealed record AccHandoffPoint(
    int OriginalLegIndex,
    int ExpandedLegIndex,
    string FromCityId,
    string ToCityId,
    string FixId,
    double Latitude,
    double Longitude,
    double DistanceFromLegStartKm);

/// <summary>
/// Result of subdividing long route legs at ACC responsibility changes.
/// On failure <see cref="Route"/> is null and no partial chain is exposed.
/// </summary>
public sealed record AccRouteSubdivisionResult(
    bool IsReady,
    RoutePlan? Route,
    IReadOnlyList<RouteWaypointClaim> Waypoints,
    IReadOnlyList<AccHandoffPoint> Handoffs,
    IReadOnlyList<FormalRouteIssue> Issues);

/// <summary>
/// PC-07: a long leg whose great-circle path crosses another responsibility
/// city must hand off mid-leg instead of staying with the start city's
/// sector for the whole leg. Each leg with coordinates is sampled along the
/// great circle at most <see cref="MaxSampleSpacingKm"/> apart; every sample
/// is attributed with the same anchor rule as the automatic material layer
/// (nearest city anchor within its radius, near-equal distances ambiguous).
/// Where the attributed city changes, a synthetic fix splits the leg so the
/// existing <see cref="FlightPlanAccRouteResolver"/> and catalogue see an
/// ordinary expanded leg chain. Illegal coordinates, missing anchors,
/// over-distance or ambiguous samples fail closed — nothing is guessed.
/// A crossing inside the final sample interval hands off at the leg end fix,
/// so the boundary resolution is bounded by the sample spacing.
/// </summary>
public static class AccRouteLegSubdivider
{
    public const double MaxSampleSpacingKm = 50.0;
    public const double DefaultAmbiguityToleranceKm = 1.0;

    // Hard caps so malformed input cannot expand without bound.
    private const int MaxExpandedLegs = 10000;
    private const double EarthRadiusKm = 6371.0;

    public static AccRouteSubdivisionResult Subdivide(
        RoutePlan? route,
        IReadOnlyList<RouteWaypointClaim?>? waypoints,
        IReadOnlyList<CityAccAnchor?>? anchors,
        string attributionSource = "project-auto-geometry-v1",
        double sampleSpacingKm = MaxSampleSpacingKm,
        double ambiguityToleranceKm = DefaultAmbiguityToleranceKm)
    {
        var issues = new List<FormalRouteIssue>();
        void Issue(string code, int? leg, string reason) =>
            issues.Add(new FormalRouteIssue(code, leg, null, reason));

        AccRouteSubdivisionResult Blocked() => new(
            false, null,
            Array.Empty<RouteWaypointClaim>(),
            Array.Empty<AccHandoffPoint>(),
            issues.AsReadOnly());

        if (!double.IsFinite(sampleSpacingKm)
            || sampleSpacingKm <= 0 || sampleSpacingKm > MaxSampleSpacingKm)
        {
            Issue("AUTO_SUBDIVIDE_SPACING_INVALID", null,
                $"航段采样间距须为 (0, {MaxSampleSpacingKm:0}] km 内的有限值，实际为 {sampleSpacingKm}，拒绝细分。");
            return Blocked();
        }
        if (!double.IsFinite(ambiguityToleranceKm) || ambiguityToleranceKm < 0)
        {
            Issue("AUTO_SUBDIVIDE_TOLERANCE_INVALID", null,
                $"归属歧义容差须为非负有限值，实际为 {ambiguityToleranceKm}，拒绝细分。");
            return Blocked();
        }
        if (string.IsNullOrWhiteSpace(attributionSource))
        {
            Issue("AUTO_SUBDIVIDE_SOURCE_REQUIRED", null,
                "航段细分归属缺少可信来源标识，拒绝生成无来源归属。");
            return Blocked();
        }
        if (route is null || route.Legs is null || route.Legs.Count == 0)
        {
            Issue("INVALID_ROUTE", null, "路线缺少有序航段，不能细分航段。");
            return Blocked();
        }
        if (waypoints is null || waypoints.Count != route.Legs.Count + 1)
        {
            Issue("WAYPOINT_COUNT_MISMATCH", null,
                $"航路点数量须为航段数+1（{route.Legs.Count + 1}），实际为 {waypoints?.Count ?? 0}，不补猜缺失航路点。");
            return Blocked();
        }

        var anchorList = ValidateAnchors(anchors, Issue);
        if (anchorList is null)
            return Blocked();

        // ---- Validate waypoints and attribute both endpoints of every leg ----
        var endpointCities = new string?[waypoints.Count];
        for (var i = 0; i < waypoints.Count; i++)
        {
            var waypoint = waypoints[i];
            var expectedFix = i == 0 ? route.Legs[0].FromFixId : route.Legs[i - 1].ToFixId;
            if (waypoint is null || string.IsNullOrWhiteSpace(waypoint.FixId))
            {
                Issue("INVALID_WAYPOINT", i, $"第 {i} 个航路点为空或缺少标识。");
                continue;
            }
            if (!string.Equals(waypoint.FixId, expectedFix, StringComparison.Ordinal))
            {
                Issue("WAYPOINT_ROUTE_MISMATCH", i,
                    $"航路点 {i} '{waypoint.FixId}' 与航段端点 '{expectedFix}' 不一致，不按错位航路细分。");
                continue;
            }
            if (waypoint.Latitude is null || waypoint.Longitude is null
                || !IsValidCoordinate(waypoint.Latitude.Value, waypoint.Longitude.Value))
            {
                Issue("AUTO_WAYPOINT_COORDINATE_MISSING", i,
                    $"航路点 '{waypoint.FixId}' 没有合法坐标，不能采样细分，不猜测。");
                continue;
            }
            var city = Attribute(
                waypoint.Latitude.Value, waypoint.Longitude.Value,
                anchorList, ambiguityToleranceKm,
                out var failureCode, out var failureReason, out _, out _);
            if (city is null)
            {
                Issue(failureCode!, i,
                    $"航路点 '{waypoint.FixId}' {failureReason}");
                continue;
            }
            if (!string.IsNullOrWhiteSpace(waypoint.CityId)
                && !string.Equals(waypoint.CityId, city, StringComparison.Ordinal))
            {
                Issue("AUTO_WAYPOINT_CITY_CONFLICT", i,
                    $"航路点 '{waypoint.FixId}' 既有归属 '{waypoint.CityId}' 与锚点归属 '{city}' 冲突，不取其一。");
                continue;
            }
            endpointCities[i] = city;
        }
        if (issues.Count != 0)
            return Blocked();

        // ---- Sample each leg and split where responsibility changes ----
        var usedFixIds = new HashSet<string>(
            waypoints.Select(w => w!.FixId), StringComparer.Ordinal);
        var expandedLegs = new List<RouteLeg>();
        var expandedWaypoints = new List<RouteWaypointClaim>
        {
            waypoints[0]! with
            {
                CityId = endpointCities[0],
                AttributionSource = attributionSource
            }
        };
        var handoffs = new List<AccHandoffPoint>();

        for (var leg = 0; leg < route.Legs.Count; leg++)
        {
            var from = waypoints[leg]!;
            var to = waypoints[leg + 1]!;
            var legLengthKm = HaversineKm(
                from.Latitude!.Value, from.Longitude!.Value,
                to.Latitude!.Value, to.Longitude!.Value);
            var intervals = legLengthKm <= sampleSpacingKm
                ? 1
                : (int)Math.Ceiling(legLengthKm / sampleSpacingKm);
            if (expandedLegs.Count + intervals > MaxExpandedLegs)
            {
                Issue("AUTO_SUBDIVIDE_TOO_LARGE", leg,
                    $"航段 {leg} 细分后航段总数将超过上限 {MaxExpandedLegs}，拒绝无界展开。");
                return Blocked();
            }

            var currentCity = endpointCities[leg]!;
            var currentFixId = from.FixId;
            for (var step = 1; step < intervals; step++)
            {
                var fraction = (double)step / intervals;
                if (!TryInterpolate(
                        from.Latitude.Value, from.Longitude.Value,
                        to.Latitude.Value, to.Longitude.Value,
                        fraction, out var sampleLat, out var sampleLon))
                {
                    Issue("AUTO_SUBDIVIDE_PATH_AMBIGUOUS", leg,
                        $"航段 {leg} 两端近对跖点，大圆路径不唯一，拒绝猜测航路。");
                    return Blocked();
                }
                var sampleCity = Attribute(
                    sampleLat, sampleLon, anchorList, ambiguityToleranceKm,
                    out var failureCode, out var failureReason,
                    out var nearestCity, out var secondCity);
                if (sampleCity is null)
                {
                    // Boundary zone between the current responsibility city
                    // and the next one: do not guess the exact crossing.
                    // Responsibility stays with the current city until the
                    // first unambiguous sample; ambiguity between two other
                    // cities, or over-distance, still fails closed.
                    if (failureCode == "AUTO_WAYPOINT_CITY_AMBIGUOUS"
                        && (nearestCity == currentCity || secondCity == currentCity))
                        continue;
                    Issue(failureCode!, leg,
                        $"航段 {leg} 距起点约 {legLengthKm * fraction:0} km 的采样点{failureReason}");
                    return Blocked();
                }
                if (string.Equals(sampleCity, currentCity, StringComparison.Ordinal))
                    continue;

                var fixId = UniqueFixId($"AUTO-X{leg}-{step}", usedFixIds);
                expandedLegs.Add(new RouteLeg(currentFixId, fixId)
                {
                    AltitudeBandId = route.Legs[leg].AltitudeBandId
                });
                expandedWaypoints.Add(new RouteWaypointClaim(
                    fixId, sampleCity, sampleLat, sampleLon, attributionSource));
                handoffs.Add(new AccHandoffPoint(
                    leg, expandedLegs.Count, currentCity, sampleCity, fixId,
                    sampleLat, sampleLon, legLengthKm * fraction));
                currentCity = sampleCity;
                currentFixId = fixId;
            }

            expandedLegs.Add(new RouteLeg(currentFixId, to.FixId)
            {
                AltitudeBandId = route.Legs[leg].AltitudeBandId
            });
            expandedWaypoints.Add(to with
            {
                CityId = endpointCities[leg + 1],
                AttributionSource = attributionSource
            });
        }

        var expandedRoute = route with { Legs = expandedLegs.AsReadOnly() };
        return new AccRouteSubdivisionResult(
            true, expandedRoute, expandedWaypoints.AsReadOnly(),
            handoffs.AsReadOnly(), Array.Empty<FormalRouteIssue>());
    }

    private static List<CityAccAnchor>? ValidateAnchors(
        IReadOnlyList<CityAccAnchor?>? anchors,
        Action<string, int?, string> issue)
    {
        if (anchors is null || anchors.Count == 0)
        {
            issue("AUTO_CITY_ANCHORS_UNAVAILABLE", null,
                "没有责任城市锚点，不能采样划分区调责任。");
            return null;
        }
        var result = new List<CityAccAnchor>(anchors.Count);
        var seenCities = new HashSet<string>(StringComparer.Ordinal);
        var valid = true;
        foreach (var anchor in anchors)
        {
            if (anchor is null || string.IsNullOrWhiteSpace(anchor.CityId)
                || !IsValidCoordinate(anchor.Latitude, anchor.Longitude)
                || !double.IsFinite(anchor.RadiusKm) || anchor.RadiusKm <= 0)
            {
                issue("INVALID_CITY_ANCHOR", null,
                    "城市锚点缺少城市、合法坐标或正有限半径，拒绝使用。");
                valid = false;
                continue;
            }
            if (!seenCities.Add(anchor.CityId))
            {
                issue("INVALID_CITY_ANCHOR", null,
                    $"城市 '{anchor.CityId}' 有多个锚点，归属基准不唯一，拒绝使用。");
                valid = false;
                continue;
            }
            result.Add(anchor);
        }
        return valid && result.Count > 0 ? result : null;
    }

    /// <summary>
    /// Same rule as the automatic material layer: nearest anchor wins only
    /// inside its radius, and a second city at a near-equal distance makes
    /// the attribution ambiguous instead of picking one.
    /// </summary>
    private static string? Attribute(
        double latitude, double longitude,
        IReadOnlyList<CityAccAnchor> anchors,
        double ambiguityToleranceKm,
        out string? failureCode, out string? failureReason,
        out string? nearestCity, out string? secondCity)
    {
        var ranked = anchors
            .Select(a => (a.CityId, a.RadiusKm, DistanceKm: HaversineKm(
                latitude, longitude, a.Latitude, a.Longitude)))
            .OrderBy(x => x.DistanceKm)
            .ThenBy(x => x.CityId, StringComparer.Ordinal)
            .ToArray();
        nearestCity = ranked[0].CityId;
        secondCity = ranked.Length > 1 ? ranked[1].CityId : null;
        if (ranked[0].DistanceKm > ranked[0].RadiusKm)
        {
            failureCode = "AUTO_WAYPOINT_CITY_UNKNOWN";
            failureReason =
                $"距最近责任城市 {ranked[0].DistanceKm:0} km，超出自动划分上限 {ranked[0].RadiusKm:0} km，不猜测。";
            return null;
        }
        if (ranked.Length > 1
            && ranked[1].DistanceKm - ranked[0].DistanceKm < ambiguityToleranceKm)
        {
            failureCode = "AUTO_WAYPOINT_CITY_AMBIGUOUS";
            failureReason =
                $"与两个责任城市（{ranked[0].CityId}、{ranked[1].CityId}）距离几乎相等，自动划分歧义，不取其一。";
            return null;
        }
        failureCode = null;
        failureReason = null;
        return ranked[0].CityId;
    }

    private static string UniqueFixId(string baseId, HashSet<string> usedFixIds)
    {
        var candidate = baseId;
        var suffix = 2;
        while (!usedFixIds.Add(candidate))
            candidate = $"{baseId}-{suffix++}";
        return candidate;
    }

    /// <summary>Great-circle (slerp) interpolation; false near antipodal endpoints.</summary>
    private static bool TryInterpolate(
        double lat1, double lon1, double lat2, double lon2, double fraction,
        out double latitude, out double longitude)
    {
        latitude = 0;
        longitude = 0;
        var phi1 = DegreesToRadians(lat1);
        var lambda1 = DegreesToRadians(lon1);
        var phi2 = DegreesToRadians(lat2);
        var lambda2 = DegreesToRadians(lon2);
        var x1 = Math.Cos(phi1) * Math.Cos(lambda1);
        var y1 = Math.Cos(phi1) * Math.Sin(lambda1);
        var z1 = Math.Sin(phi1);
        var x2 = Math.Cos(phi2) * Math.Cos(lambda2);
        var y2 = Math.Cos(phi2) * Math.Sin(lambda2);
        var z2 = Math.Sin(phi2);
        var dot = Math.Clamp(x1 * x2 + y1 * y2 + z1 * z2, -1.0, 1.0);
        var omega = Math.Acos(dot);
        var sinOmega = Math.Sin(omega);
        if (sinOmega < 1e-9)
            return omega < Math.PI / 2; // identical endpoints: no interior sample needed
        var a = Math.Sin((1 - fraction) * omega) / sinOmega;
        var b = Math.Sin(fraction * omega) / sinOmega;
        var x = a * x1 + b * x2;
        var y = a * y1 + b * y2;
        var z = a * z1 + b * z2;
        latitude = RadiansToDegrees(Math.Atan2(z, Math.Sqrt(x * x + y * y)));
        longitude = RadiansToDegrees(Math.Atan2(y, x));
        return IsValidCoordinate(latitude, longitude);
    }

    private static bool IsValidCoordinate(double latitude, double longitude) =>
        double.IsFinite(latitude) && double.IsFinite(longitude)
        && latitude is >= -90 and <= 90
        && longitude is >= -180 and <= 180;

    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLon = DegreesToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2))
            * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180.0;
    private static double RadiansToDegrees(double radians) => radians * 180.0 / Math.PI;
}
