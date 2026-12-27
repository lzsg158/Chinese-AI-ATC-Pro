using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed record FlightPlanAccRouteResolution(
    bool IsReady,
    IReadOnlyList<ResolvedAccSectorLeg> SectorChain,
    IReadOnlyList<FormalRouteSegmentClaim> Claims,
    FormalRouteResolution? FormalResolution,
    IReadOnlyList<FormalRouteIssue> Issues);

/// <summary>
/// R17.04 offline remainder: ACC handoff follows the flight-plan route,
/// leg by leg, instead of the hub-spoke ring. Waypoints carry trusted
/// city attribution (or coordinates resolved only against caller-supplied
/// anchors); unknown or conflicting attribution fails closed — never a
/// guessed nearest city. The resulting per-leg claims and route-derived
/// ACC adjacency are handed to <see cref="FormalFrequencyRouteResolver"/>
/// so airport chains, combined APRON/GND seats and frequency checks are
/// reused unchanged. No real navigation data, COM or MSFS is touched.
/// </summary>
public static class FlightPlanAccRouteResolver
{
    // A waypoint may drift slightly off the direct line; beyond this the
    // route is moving away from the destination (hub detour).
    private const double DetourToleranceKm = 50.0;

    public static FlightPlanAccRouteResolution Resolve(
        FrequencyPlan? plan,
        RoutePlan? route,
        IReadOnlyList<RouteWaypointClaim?>? waypoints,
        IReadOnlyList<CityAccAnchor?>? anchors = null,
        IReadOnlyList<string?>? sectorClaims = null)
    {
        var issues = new List<FormalRouteIssue>();
        void Issue(string code, int? leg, string? positionId, string reason) =>
            issues.Add(new FormalRouteIssue(code, leg, positionId, reason));

        FlightPlanAccRouteResolution Blocked() => new(
            false,
            Array.Empty<ResolvedAccSectorLeg>(),
            Array.Empty<FormalRouteSegmentClaim>(),
            null,
            issues.AsReadOnly());

        if (plan is null)
        {
            Issue("PLAN_REQUIRED", null, null, "缺少正式频率计划，不能解析航路区调链。");
            return Blocked();
        }
        if (route is null || route.Legs is null || route.Legs.Count == 0)
        {
            Issue("INVALID_ROUTE", null, null, "飞行计划路线缺少有序航段，不能逐段解析区调。");
            return Blocked();
        }
        if (waypoints is null || waypoints.Count != route.Legs.Count + 1)
        {
            Issue("WAYPOINT_COUNT_MISMATCH", null, null,
                $"航路点数量须为航段数+1（{route.Legs.Count + 1}），实际为 {waypoints?.Count ?? 0}，不补猜缺失航路点。");
            return Blocked();
        }
        if (sectorClaims is not null && sectorClaims.Count != route.Legs.Count)
        {
            Issue("ACC_SECTOR_CLAIM_COUNT_MISMATCH", null, null,
                $"区调扇区声明数量须与航段数一致（{route.Legs.Count}），实际为 {sectorClaims.Count}，不补猜缺失扇区。");
            return Blocked();
        }

        var cities = new Dictionary<string, FrequencyCity>(StringComparer.Ordinal);
        foreach (var city in plan.Cities ?? [])
        {
            if (city is null || string.IsNullOrWhiteSpace(city.Id))
                continue;
            if (!cities.TryAdd(city.Id, city))
                Issue("DUPLICATE_CITY", null, null, $"城市/服务区 '{city.Id}' 在正式计划中重复。");
        }

        var anchorList = new List<CityAccAnchor>();
        foreach (var anchor in anchors ?? [])
        {
            if (anchor is null || string.IsNullOrWhiteSpace(anchor.CityId)
                || !IsValidCoordinate(anchor.Latitude, anchor.Longitude)
                || !(anchor.RadiusKm > 0))
            {
                Issue("INVALID_CITY_ANCHOR", null, null, "城市锚点缺少城市、合法坐标或正半径，拒绝使用。");
                continue;
            }
            anchorList.Add(anchor);
        }

        // ---- Resolve every waypoint to exactly one city, fail-closed ----
        var waypointCities = new string?[waypoints.Count];
        var seenFixCities = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < waypoints.Count; i++)
        {
            var waypoint = waypoints[i];
            var expectedFix = i == 0 ? route.Legs[0].FromFixId : route.Legs[i - 1].ToFixId;
            if (waypoint is null || string.IsNullOrWhiteSpace(waypoint.FixId))
            {
                Issue("INVALID_WAYPOINT", i, null, $"第 {i} 个航路点为空或缺少标识。");
                continue;
            }
            if (!string.Equals(waypoint.FixId, expectedFix, StringComparison.Ordinal))
            {
                Issue("WAYPOINT_ROUTE_MISMATCH", i, null,
                    $"航路点 {i} '{waypoint.FixId}' 与飞行计划航段端点 '{expectedFix}' 不一致，不按错位航路解析。");
                continue;
            }
            var hasCoordinate = waypoint.Latitude is not null && waypoint.Longitude is not null;
            if ((waypoint.Latitude is null) != (waypoint.Longitude is null)
                || (hasCoordinate && !IsValidCoordinate(waypoint.Latitude!.Value, waypoint.Longitude!.Value)))
            {
                Issue("INVALID_WAYPOINT_COORDINATE", i, null,
                    $"航路点 '{waypoint.FixId}' 坐标不完整或超出合法范围。");
                continue;
            }

            string? cityId = null;
            if (!string.IsNullOrWhiteSpace(waypoint.CityId))
            {
                if (string.IsNullOrWhiteSpace(waypoint.AttributionSource))
                    Issue("WAYPOINT_ATTRIBUTION_UNTRUSTED", i, null,
                        $"航路点 '{waypoint.FixId}' 的城市归属 '{waypoint.CityId}' 没有可信来源，不采信。");
                else if (!cities.ContainsKey(waypoint.CityId))
                    Issue("WAYPOINT_CITY_UNKNOWN", i, null,
                        $"航路点 '{waypoint.FixId}' 归属城市 '{waypoint.CityId}' 不在正式频率计划中，未知归属不猜。");
                else
                    cityId = waypoint.CityId;
            }
            else if (hasCoordinate && anchorList.Count > 0)
            {
                if (string.IsNullOrWhiteSpace(waypoint.AttributionSource))
                {
                    Issue("WAYPOINT_ATTRIBUTION_UNTRUSTED", i, null,
                        $"航路点 '{waypoint.FixId}' 坐标没有可信来源，不用坐标猜城市。");
                }
                else
                {
                    var hits = anchorList
                        .Select(a => (Anchor: a, DistanceKm: HaversineKm(
                            waypoint.Latitude!.Value, waypoint.Longitude!.Value,
                            a.Latitude, a.Longitude)))
                        .Where(h => h.DistanceKm <= h.Anchor.RadiusKm)
                        .OrderBy(h => h.DistanceKm)
                        .ToArray();
                    var hitCities = hits.Select(h => h.Anchor.CityId)
                        .Distinct(StringComparer.Ordinal).ToArray();
                    if (hitCities.Length == 0)
                        Issue("WAYPOINT_CITY_UNKNOWN", i, null,
                            $"航路点 '{waypoint.FixId}' 不在任何可信城市锚点半径内，归属未知不猜。");
                    else if (hitCities.Length > 1)
                        Issue("WAYPOINT_CITY_CONFLICT", i, null,
                            $"航路点 '{waypoint.FixId}' 同时落入多个城市锚点（{string.Join("、", hitCities)}），归属冲突，不取最近。");
                    else
                        cityId = hitCities[0];
                }
            }
            else
            {
                Issue("WAYPOINT_CITY_UNKNOWN", i, null,
                    $"航路点 '{waypoint.FixId}' 没有可信城市归属，区调责任未知，不猜。");
            }

            if (cityId is null)
                continue;
            if (seenFixCities.TryGetValue(waypoint.FixId, out var earlierCity)
                && !string.Equals(earlierCity, cityId, StringComparison.Ordinal))
            {
                Issue("WAYPOINT_CITY_CONFLICT", i, null,
                    $"航路点 '{waypoint.FixId}' 两次出现归属冲突（{earlierCity} 与 {cityId}），不取其一。");
                continue;
            }
            seenFixCities[waypoint.FixId] = cityId;
            waypointCities[i] = cityId;
        }

        if (issues.Count != 0)
            return Blocked();

        // ---- Per-leg responsible sector: explicit claim or deterministic primary ----
        var chain = new List<ResolvedAccSectorLeg>();
        var claims = new List<FormalRouteSegmentClaim>();
        for (var leg = 0; leg < route.Legs.Count; leg++)
        {
            var city = cities[waypointCities[leg]!];
            var allSectors = (city.AccSectors ?? [])
                .Where(sector => sector is not null)
                .ToArray();
            FrequencyAccSector? selected = null;
            var usedDefaultPrimary = false;
            string? selectionBasis = null;
            var claimedId = sectorClaims?[leg];
            if (!string.IsNullOrWhiteSpace(claimedId))
            {
                claimedId = claimedId.Trim();
                var claimed = allSectors.FirstOrDefault(sector =>
                    string.Equals(sector.Id, claimedId, StringComparison.OrdinalIgnoreCase));
                if (claimed is null)
                {
                    var existsElsewhere = (plan.Cities ?? [])
                        .Where(otherCity => otherCity is not null
                            && !string.Equals(otherCity.Id, city.Id, StringComparison.OrdinalIgnoreCase))
                        .SelectMany(otherCity => otherCity.AccSectors ?? [])
                        .Any(sector => sector is not null
                            && string.Equals(sector.Id, claimedId, StringComparison.OrdinalIgnoreCase));
                    if (existsElsewhere)
                        Issue("ACC_SECTOR_NOT_IN_CITY", leg, claimedId,
                            $"航段 {leg} 声明的扇区 '{claimedId}' 不属于城市/服务区 '{city.Id}'。");
                    else
                        Issue("ACC_SECTOR_UNKNOWN", leg, claimedId,
                            $"航段 {leg} 声明的扇区 '{claimedId}' 不在正式频率计划中。");
                    continue;
                }

                if (!claimed.Enabled)
                {
                    Issue("ACC_SECTOR_DISABLED", leg, claimed.Id,
                        $"航段 {leg} 声明的扇区 '{claimed.Id}' 已禁用，不自动改用其他扇区。");
                    continue;
                }
                if (claimed.Frequency is not { Enabled: true })
                {
                    Issue("ACC_SECTOR_UNAVAILABLE", leg, claimed.Id,
                        $"航段 {leg} 声明的扇区 '{claimed.Id}' 频率已停用，不自动改用其他扇区。");
                    continue;
                }
                if (!FrequencyPlanValidator.IsValidFrequencyAssignment(claimed.Frequency, out var frequencyError))
                {
                    Issue("ACC_SECTOR_UNAVAILABLE", leg, claimed.Id,
                        $"航段 {leg} 声明的扇区 '{claimed.Id}' 频率不可用（{frequencyError}），不自动改用其他扇区。");
                    continue;
                }

                selected = claimed;
                selectionBasis = $"显式声明扇区 {claimed.Id}";
            }
            else
            {
                var primaryId = $"ACC-{city.Id}";
                var primary = allSectors.FirstOrDefault(sector =>
                    string.Equals(sector.Id, primaryId, StringComparison.OrdinalIgnoreCase));
                if (primary is not null)
                {
                    if (!primary.Enabled)
                    {
                        Issue("ACC_PRIMARY_SECTOR_DISABLED", leg, primary.Id,
                            $"城市/服务区 '{city.Id}' 的主扇区 '{primary.Id}' 已禁用，航段 {leg} 不自动改用其他扇区。");
                        continue;
                    }
                    if (primary.Frequency is not { Enabled: true })
                    {
                        Issue("ACC_PRIMARY_SECTOR_UNAVAILABLE", leg, primary.Id,
                            $"城市/服务区 '{city.Id}' 的主扇区 '{primary.Id}' 频率已停用，航段 {leg} 不自动改用其他扇区。");
                        continue;
                    }
                    if (!FrequencyPlanValidator.IsValidFrequencyAssignment(primary.Frequency, out var primaryFrequencyError))
                    {
                        Issue("ACC_PRIMARY_SECTOR_UNAVAILABLE", leg, primary.Id,
                            $"城市/服务区 '{city.Id}' 的主扇区 '{primary.Id}' 频率不可用（{primaryFrequencyError}），航段 {leg} 不自动改用其他扇区。");
                        continue;
                    }

                    selected = primary;
                    if (allSectors.Length > 1)
                    {
                        usedDefaultPrimary = true;
                        selectionBasis = $"多扇区城市采用默认主扇区 {primary.Id}（默认主扇区，未确定具体扇区）";
                    }
                }
                else
                {
                    var usable = allSectors
                        .Where(sector => sector.Enabled
                            && sector.Frequency is { Enabled: true }
                            && FrequencyPlanValidator.IsValidFrequencyAssignment(sector.Frequency, out _))
                        .ToArray();
                    if (usable.Length == 0)
                    {
                        Issue("ACC_SECTOR_MISSING", leg, null,
                            $"城市/服务区 '{city.Id}' 没有启用的 ACC 扇区，航段 {leg} 无责任席。");
                        continue;
                    }
                    if (allSectors.Length > 1 || usable.Length > 1)
                    {
                        Issue("ACC_PRIMARY_SECTOR_MISSING", leg, null,
                            $"城市/服务区 '{city.Id}' 有多个 ACC 扇区但缺少主扇区 '{primaryId}'，航段 {leg} 不取第一条或其他扇区。");
                        continue;
                    }

                    selected = usable[0];
                }
            }

            if (selected is null)
                continue;
            chain.Add(new ResolvedAccSectorLeg(
                leg, route.Legs[leg].FromFixId, route.Legs[leg].ToFixId,
                city.Id, city.Name, selected.Id, selected.Name,
                selected.Frequency.FrequencyMHz)
            {
                UsedDefaultPrimarySector = usedDefaultPrimary,
                SelectionBasis = selectionBasis,
            });
            claims.Add(new FormalRouteSegmentClaim(leg, selected.Id));
        }
        if (issues.Count != 0)
            return Blocked();

        // ---- Route reasonableness ----
        // Same sector re-entered after leaving it: loop / hub-ring detour.
        var visitedSectors = new HashSet<string>(StringComparer.Ordinal);
        string? previousSector = null;
        foreach (var leg in chain)
        {
            if (leg.SectorId != previousSector)
            {
                if (!visitedSectors.Add(leg.SectorId))
                    Issue("SECTOR_REENTRY_LOOP", leg.LegIndex, leg.SectorId,
                        $"航段 {leg.LegIndex} 重新进入已离开的区调扇区 '{leg.SectorId}'，交接链回环，拒绝。");
                previousSector = leg.SectorId;
            }
        }
        // Distinct sectors sharing one frequency in the chain.
        foreach (var group in chain.GroupBy(l => l.FrequencyMHz))
        {
            var distinct = group.Select(l => l.SectorId)
                .Distinct(StringComparer.Ordinal).ToArray();
            if (distinct.Length > 1)
                Issue("ACC_FREQUENCY_CONFLICT", null, null,
                    $"交接链中扇区 {string.Join("、", distinct)} 共用频率 {group.Key:0.000} MHz，频率不唯一。");
        }
        // Geographic progress when every waypoint carries trusted coordinates:
        // distance to the destination waypoint must not grow materially.
        if (waypoints.All(w => w!.Latitude is not null && w.Longitude is not null))
        {
            var destination = waypoints[^1]!;
            var previousDistance = double.MaxValue;
            for (var i = 0; i < waypoints.Count - 1; i++)
            {
                var waypoint = waypoints[i]!;
                var distance = HaversineKm(
                    waypoint.Latitude!.Value, waypoint.Longitude!.Value,
                    destination.Latitude!.Value, destination.Longitude!.Value);
                if (i > 0 && distance > previousDistance + DetourToleranceKm)
                    Issue("ROUTE_DETOUR", i, null,
                        $"航路点 '{waypoint.FixId}' 距目的地比前一航路点远 {distance - previousDistance:0} km，" +
                        "路线明显绕远（疑似枢纽环绕行），拒绝按此链交接。");
                previousDistance = distance;
            }
        }
        if (issues.Count != 0)
            return Blocked();

        // ---- Reuse formal resolver for airport chain / seats / frequencies ----
        var derivedHandoffs = new HashSet<(string, string)>();
        for (var i = 1; i < chain.Count; i++)
        {
            if (chain[i - 1].SectorId != chain[i].SectorId)
                derivedHandoffs.Add((chain[i - 1].SectorId, chain[i].SectorId));
        }
        var formal = FormalFrequencyRouteResolver.Resolve(plan, route, claims, derivedHandoffs);
        if (!formal.IsReady)
        {
            return new FlightPlanAccRouteResolution(
                false,
                Array.Empty<ResolvedAccSectorLeg>(),
                Array.Empty<FormalRouteSegmentClaim>(),
                formal,
                formal.Issues);
        }

        return new FlightPlanAccRouteResolution(
            true, chain.AsReadOnly(), claims.AsReadOnly(), formal,
            Array.Empty<FormalRouteIssue>());
    }

    private static bool IsValidCoordinate(double latitude, double longitude) =>
        double.IsFinite(latitude) && double.IsFinite(longitude)
        && latitude is >= -90 and <= 90
        && longitude is >= -180 and <= 180;

    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusKm = 6371.0;
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLon = DegreesToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2))
            * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * earthRadiusKm * Math.Asin(Math.Sqrt(a));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180.0;
}
