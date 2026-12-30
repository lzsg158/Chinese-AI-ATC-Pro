using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Material derived internally for one accepted flight plan. Ordinary users
/// never fill airport record IDs, ACC claims, navigation-version labels or a
/// reviewed-catalogue JSON by hand; every field is either taken from the plan,
/// resolved from the verified mapping ledger / formal frequency plan, or
/// reported as a blocking issue. The generated catalogue is project-internal
/// deterministic material, not an independent external review, and navigation
/// identity remains unvalidated.
/// </summary>
public sealed record HostAutomaticRouteMaterial(
    bool IsReady,
    string? OriginAirportRecordId,
    string? DestinationAirportRecordId,
    string NavigationVersion,
    string? DeparturePositionId,
    string? ApproachPositionId,
    RoutePlan? Route,
    IReadOnlyList<FormalRouteSegmentClaim> Claims,
    string? CatalogJson,
    string? CatalogSha256,
    IReadOnlyList<FormalRouteIssue> Issues)
{
    public string Provenance =>
        "project-auto-material-v1（内部自动生成，非独立外部审核；导航身份未验证）";
}

public sealed class HostAutomaticRouteMaterialWorkspace
{
    public const double MaxWaypointCityDistanceKm = 600.0;
    private const string AttributionSource = "project-auto-geometry-v1";
    private const string CoverageVersion = "AUTO-COV-1";

    private readonly FrequencyPlan? _plan;
    private readonly IReadOnlyList<MsfsAirportMappingEntry> _mappings;
    private readonly string? _loadError;

    public HostAutomaticRouteMaterialWorkspace(
        FrequencyPlan? plan,
        IEnumerable<MsfsAirportMappingEntry>? mappings,
        string? loadError = null)
    {
        _plan = plan;
        _mappings = mappings?.Where(m => m is not null).ToArray()
            ?? Array.Empty<MsfsAirportMappingEntry>();
        _loadError = loadError;
    }

    public static HostAutomaticRouteMaterialWorkspace Load(
        string? dataDirectory = null,
        string? userLedgerPath = null)
    {
        try
        {
            var directory = dataDirectory ?? HostCoverageWorkspace.DefaultDataDirectory;
            var plan = FrequencyPlanJson.Deserialize(
                File.ReadAllText(Path.Combine(directory, "frequency-plan.json")));
            var catalog = AirportCatalogJson.Deserialize(
                File.ReadAllText(Path.Combine(directory, "airport-catalog.json")));
            var bundled = MsfsAirportMappingLedgerJson.Deserialize(
                File.ReadAllText(Path.Combine(directory, "msfs-airport-mapping.json")));
            var active = HostAirportMappingLedgerStore.LoadActive(
                catalog, bundled, out _, userLedgerPath);
            return new HostAutomaticRouteMaterialWorkspace(plan, active.AirportMappings);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or InvalidDataException or NotSupportedException
            or ArgumentException or SecurityException)
        {
            return new HostAutomaticRouteMaterialWorkspace(
                null, null, $"自动材料数据加载失败：{error.Message}");
        }
    }

    public HostAutomaticRouteMaterial Prepare(SimBriefPlanResult? flightPlan)
    {
        var issues = new List<FormalRouteIssue>();
        void Issue(string code, string reason) =>
            issues.Add(new FormalRouteIssue(code, null, null, reason));

        var navigationVersion = NavigationVersionOf(flightPlan);
        HostAutomaticRouteMaterial Blocked(
            string? origin = null, string? destination = null,
            string? departure = null, string? approach = null, RoutePlan? route = null) =>
            new(false, origin, destination, navigationVersion, departure, approach,
                route, Array.Empty<FormalRouteSegmentClaim>(), null, null,
                issues.AsReadOnly());

        if (_plan is null)
        {
            Issue("AUTO_DATA_UNAVAILABLE", _loadError ?? "正式频率计划不可用，不能自动生成材料。");
            return Blocked();
        }
        if (flightPlan is null || !flightPlan.IsAccepted)
        {
            Issue("AUTO_PLAN_UNAVAILABLE", "没有已确认的飞行计划，不能自动生成材料。");
            return Blocked();
        }

        var origin = ResolveAirportRecordId(flightPlan.OriginAirportRecordId, flightPlan.OriginIcao);
        var destination = ResolveAirportRecordId(
            flightPlan.DestinationAirportRecordId, flightPlan.DestinationIcao);
        if (origin is null)
            Issue("AUTO_ORIGIN_UNRESOLVED",
                $"起飞机场 '{flightPlan.OriginIcao ?? "?"}' 在已核验映射中找不到唯一项目编号，不猜测。");
        if (destination is null)
            Issue("AUTO_DESTINATION_UNRESOLVED",
                $"目的机场 '{flightPlan.DestinationIcao ?? "?"}' 在已核验映射中找不到唯一项目编号，不猜测。");
        if (origin is null || destination is null)
            return Blocked(origin, destination);

        var departure = TerminalPosition(origin, departure: true);
        var approach = TerminalPosition(destination, departure: false);
        if (departure is null || approach is null)
        {
            Issue("AUTO_TERMINAL_UNRESOLVED",
                "正式频率计划缺少起飞离场或目的进近席位，不能自动生成完整材料。");
            return Blocked(origin, destination, departure, approach);
        }

        var built = SimBriefRoutePlanBuilder.Build(
            flightPlan, origin, destination, navigationVersion, departure, approach);
        if (!built.IsUsable || !built.IsComplete || built.Plan is null)
        {
            foreach (var issue in built.Issues)
                Issue(issue.Code, issue.Message);
            if (built.Issues.Count == 0)
                Issue("AUTO_ROUTE_INCOMPLETE", "飞行计划不能形成完整航线。");
            return Blocked(origin, destination, departure, approach);
        }

        var waypoints = AttributeWaypoints(built.Waypoints, issues);
        if (waypoints is null)
            return Blocked(origin, destination, departure, approach, built.Plan);

        var resolution = FlightPlanAccRouteResolver.Resolve(_plan, built.Plan, waypoints);
        if (!resolution.IsReady)
        {
            issues.AddRange(resolution.Issues);
            return Blocked(origin, destination, departure, approach, built.Plan);
        }

        var catalogJson = BuildCatalog(built.Plan, resolution.SectorChain, departure, approach);
        var sha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(catalogJson)));
        // Self-check through the same strict loader the release gate uses.
        if (ReviewedRouteCatalog.Load(Encoding.UTF8.GetBytes(catalogJson), sha, out var why) is null)
        {
            Issue("AUTO_CATALOG_INVALID", $"自动生成审核材料未通过严格校验：{why}");
            return Blocked(origin, destination, departure, approach, built.Plan);
        }

        return new HostAutomaticRouteMaterial(
            true, origin, destination, navigationVersion, departure, approach,
            built.Plan, resolution.Claims, catalogJson, sha,
            Array.Empty<FormalRouteIssue>());
    }

    private string? ResolveAirportRecordId(string? explicitRecordId, string? icao)
    {
        if (!string.IsNullOrWhiteSpace(explicitRecordId))
        {
            var id = explicitRecordId.Trim();
            return _plan!.Airports.Any(a => a.AirportRecordId == id) ? id : null;
        }
        var normalized = NormalizeIcao(icao);
        if (normalized is null)
            return null;
        var matches = _mappings
            .Where(m => m.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                && m.FacilityVerificationStatus == MsfsAirportFacilityVerificationStatuses.Verified
                && m.Facility is not null
                && NormalizeIcao(m.Facility.Icao) == normalized
                && !string.IsNullOrWhiteSpace(m.AirportRecordId))
            .Select(m => m.AirportRecordId.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private string? TerminalPosition(string airportRecordId, bool departure)
    {
        var airports = _plan!.Airports
            .Where(a => a.AirportRecordId == airportRecordId)
            .ToArray();
        if (airports.Length != 1)
            return null;
        var position = departure
            ? airports[0].Positions.Departure
            : airports[0].Positions.Approach;
        return position is { Enabled: true } && !string.IsNullOrWhiteSpace(position.Id)
            ? position.Id
            : null;
    }

    private IReadOnlyList<RouteWaypointClaim>? AttributeWaypoints(
        IReadOnlyList<RouteWaypointClaim> waypoints,
        List<FormalRouteIssue> issues)
    {
        var anchors = CityAnchors();
        if (anchors.Count == 0)
        {
            issues.Add(new FormalRouteIssue("AUTO_CITY_ANCHORS_UNAVAILABLE", null, null,
                "已核验机场坐标不足，不能自动划分区调责任城市。"));
            return null;
        }

        var result = new List<RouteWaypointClaim>(waypoints.Count);
        for (var i = 0; i < waypoints.Count; i++)
        {
            var waypoint = waypoints[i];
            if (waypoint.Latitude is null || waypoint.Longitude is null
                || !IsValidCoordinate(waypoint.Latitude.Value, waypoint.Longitude.Value))
            {
                issues.Add(new FormalRouteIssue("AUTO_WAYPOINT_COORDINATE_MISSING", i, null,
                    $"航路点 '{waypoint.FixId}' 没有合法坐标，不能自动划分区调责任，不猜测。"));
                return null;
            }
            var ranked = anchors
                .Select(a => (a.CityId, DistanceKm: HaversineKm(
                    waypoint.Latitude.Value, waypoint.Longitude.Value, a.Latitude, a.Longitude)))
                .OrderBy(x => x.DistanceKm)
                .ToArray();
            if (ranked[0].DistanceKm > MaxWaypointCityDistanceKm)
            {
                issues.Add(new FormalRouteIssue("AUTO_WAYPOINT_CITY_UNKNOWN", i, null,
                    $"航路点 '{waypoint.FixId}' 距最近责任城市 {ranked[0].DistanceKm:0} km，超出自动划分上限，不猜测。"));
                return null;
            }
            if (ranked.Length > 1 && Math.Abs(ranked[1].DistanceKm - ranked[0].DistanceKm) < 1.0)
            {
                issues.Add(new FormalRouteIssue("AUTO_WAYPOINT_CITY_AMBIGUOUS", i, null,
                    $"航路点 '{waypoint.FixId}' 与两个责任城市距离几乎相等，自动划分歧义，不取其一。"));
                return null;
            }
            result.Add(waypoint with
            {
                CityId = ranked[0].CityId,
                AttributionSource = AttributionSource
            });
        }
        return result.AsReadOnly();
    }

    private IReadOnlyList<(string CityId, double Latitude, double Longitude)> CityAnchors()
    {
        var cityByRecordId = _plan!.Airports
            .Where(a => !string.IsNullOrWhiteSpace(a.AirportRecordId)
                && !string.IsNullOrWhiteSpace(a.CityId))
            .GroupBy(a => a.AirportRecordId!, StringComparer.Ordinal)
            .Where(g => g.Select(a => a.CityId).Distinct(StringComparer.Ordinal).Count() == 1)
            .ToDictionary(g => g.Key, g => g.First().CityId, StringComparer.Ordinal);

        return _mappings
            .Where(m => m.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                && m.FacilityVerificationStatus == MsfsAirportFacilityVerificationStatuses.Verified
                && m.Facility is not null
                && IsValidCoordinate(m.Facility.Latitude, m.Facility.Longitude)
                && cityByRecordId.ContainsKey(m.AirportRecordId))
            .GroupBy(m => cityByRecordId[m.AirportRecordId], StringComparer.Ordinal)
            .Select(g => (
                CityId: g.Key,
                Latitude: g.Average(m => m.Facility!.Latitude),
                Longitude: g.Average(m => m.Facility!.Longitude)))
            .ToArray();
    }

    private string BuildCatalog(
        RoutePlan route,
        IReadOnlyList<ResolvedAccSectorLeg> chain,
        string departure,
        string approach)
    {
        var assignments = chain
            .OrderBy(leg => leg.LegIndex)
            .Select(leg => new RouteAssignment(
                leg.LegIndex, leg.SectorId, $"AUTO-{leg.SectorId}"))
            .ToArray();
        var frequencies = assignments
            .Select(a => new RouteFrequency(a.FrequencyId, a.PositionId, "project-authored-fictional"))
            .DistinctBy(f => f.FrequencyId)
            .ToArray();
        var edges = new List<RouteEdge> { new(departure, assignments[0].PositionId) };
        for (var i = 1; i < assignments.Length; i++)
        {
            if (assignments[i - 1].PositionId != assignments[i].PositionId)
                edges.Add(new RouteEdge(assignments[i - 1].PositionId, assignments[i].PositionId));
        }
        edges.Add(new RouteEdge(assignments[^1].PositionId, approach));
        var definition = new RouteCoverageDefinition(
            RouteCoverageValidator.GetRouteKey(route),
            CoverageVersion,
            _plan!.PlanVersion,
            assignments);
        return JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            coverageVersion = CoverageVersion,
            frequencyVersion = _plan.PlanVersion,
            definitions = new[] { definition },
            frequencies,
            edges = edges.Distinct().ToArray()
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    private static string NavigationVersionOf(SimBriefPlanResult? plan)
    {
        var cycle = plan?.AiracCycle?.Trim();
        return cycle is { Length: > 0 } && cycle.All(c => !char.IsWhiteSpace(c) && !char.IsControl(c))
            ? $"OFP-AIRAC-{cycle}-UNVERIFIED"
            : "OFP-NAV-UNVERIFIED";
    }

    private static string? NormalizeIcao(string? value)
    {
        var trimmed = value?.Trim().ToUpperInvariant();
        return trimmed is { Length: 4 } && trimmed.All(c => c is >= 'A' and <= 'Z')
            ? trimmed
            : null;
    }

    private static bool IsValidCoordinate(double latitude, double longitude) =>
        double.IsFinite(latitude) && double.IsFinite(longitude)
        && latitude is >= -90 and <= 90
        && longitude is >= -180 and <= 180;

    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusKm = 6371.0;
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0)
            * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * earthRadiusKm * Math.Asin(Math.Sqrt(a));
    }
}
