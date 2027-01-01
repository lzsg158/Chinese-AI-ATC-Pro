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

    /// <summary>PC-07 OFP AIRAC assessment. Non-blocking diagnostics stay in
    /// <see cref="Issues"/> even when the material is ready, so callers must
    /// key on <see cref="IsReady"/>, not on an empty issue list.</summary>
    public HostNavigationCompatibilityAssessment? Navigation { get; init; }

    /// <summary>Mid-leg ACC handoff points inserted by leg subdivision (PC-07).</summary>
    public IReadOnlyList<AccHandoffPoint> Handoffs { get; init; } =
        Array.Empty<AccHandoffPoint>();

    /// <summary>Full-plan ACC sector coverage audit at preparation time (PC-07).</summary>
    public AccSectorCoverageAuditReport? SectorCoverageAudit { get; init; }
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

    public HostAutomaticRouteMaterial Prepare(
        SimBriefPlanResult? flightPlan,
        IEnumerable<AiracCycleEvidence?>? referenceCycles = null,
        HostLivePlanAirportPair? liveAirports = null, bool requireLiveAirportIdentity = false)
    {
        var issues = new List<FormalRouteIssue>();
        void Issue(string code, string reason) =>
            issues.Add(new FormalRouteIssue(code, null, null, reason));

        // PC-07: assess the OFP AIRAC cycle before any material is derived.
        // A present-but-illegal cycle (or malformed reference evidence)
        // fail-closes; a missing cycle or a cycle difference is a diagnostic
        // that keeps the route and stays labelled UNVERIFIED.
        var navigation = HostNavigationCompatibility.Assess(flightPlan, referenceCycles);
        var navigationVersion = navigation.NavigationVersion;
        HostAutomaticRouteMaterial Blocked(
            string? origin = null, string? destination = null,
            string? departure = null, string? approach = null, RoutePlan? route = null) =>
            new(false, origin, destination, navigationVersion, departure, approach,
                route, Array.Empty<FormalRouteSegmentClaim>(), null, null,
                issues.AsReadOnly()) { Navigation = navigation };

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

        issues.AddRange(navigation.Issues);
        if (navigation.IsBlocking)
            return Blocked();

        // A live endpoint is distinct from independently reviewed city anchors.
        // Do not use the two observed points to invent sector geometry.
        var origin = requireLiveAirportIdentity
            ? liveAirports?.Origin.RecordId
            : ResolveAirportRecordId(flightPlan.OriginAirportRecordId, flightPlan.OriginIcao);
        var destination = requireLiveAirportIdentity
            ? liveAirports?.Destination.RecordId
            : ResolveAirportRecordId(flightPlan.DestinationAirportRecordId, flightPlan.DestinationIcao);
        bool EndpointMatches(HostLiveAirportBinding endpoint, string? declared, string? selected) =>
            !string.IsNullOrWhiteSpace(endpoint.Icao) && !string.IsNullOrWhiteSpace(endpoint.RecordId)
            && (!string.IsNullOrWhiteSpace(declared)
                ? string.Equals(endpoint.Icao, declared, StringComparison.OrdinalIgnoreCase)
                    && (selected is null || selected == endpoint.RecordId)
                : flightPlan.Source == SimBriefPlanSource.ManualInput && selected == endpoint.RecordId);
        if (requireLiveAirportIdentity && (liveAirports is null
            || !EndpointMatches(liveAirports.Origin, flightPlan.OriginIcao, flightPlan.OriginAirportRecordId)
            || !EndpointMatches(liveAirports.Destination, flightPlan.DestinationIcao, flightPlan.DestinationAirportRecordId)
            || origin == destination
            || string.Equals(liveAirports.Origin.Icao, liveAirports.Destination.Icao, StringComparison.OrdinalIgnoreCase)))
        {
            Issue("AUTO_LIVE_AIRPORT_IDENTITY_UNAVAILABLE", "当前飞行计划尚无完整实时机场身份；不回退历史映射。");
            return Blocked();
        }
        if (requireLiveAirportIdentity && liveAirports is { } observed
            && _mappings.Any(m => m.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                && m.FacilityVerificationStatus == MsfsAirportFacilityVerificationStatuses.Verified
                && m.Facility is not null && new[] { observed.Origin, observed.Destination }.Any(b =>
                    string.Equals(m.Facility.Icao, b.Icao, StringComparison.OrdinalIgnoreCase)
                    && m.AirportRecordId != b.RecordId)))
        {
            Issue("AUTO_REVIEWED_ANCHOR_IDENTITY_CONFLICT",
                "历史已审核地理锚点与当前实时机场身份冲突；不混用两套身份，请核对锚点。");
            return Blocked(origin, destination);
        }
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

        // PC-07: sample long legs along the great circle so a leg crossing
        // another responsibility city hands off mid-leg instead of staying
        // with the start city's sector for the whole leg.
        var subdivision = AccRouteLegSubdivider.Subdivide(
            built.Plan, built.Waypoints, CityAnchors(), AttributionSource);
        if (!subdivision.IsReady || subdivision.Route is null)
        {
            issues.AddRange(subdivision.Issues);
            return Blocked(origin, destination, departure, approach, built.Plan)
                with { SectorCoverageAudit = AuditSectorCoverage() };
        }
        var expandedRoute = subdivision.Route;

        var resolution = FlightPlanAccRouteResolver.Resolve(
            _plan, expandedRoute, subdivision.Waypoints);
        if (!resolution.IsReady)
        {
            issues.AddRange(resolution.Issues);
            return Blocked(origin, destination, departure, approach, expandedRoute)
                with { SectorCoverageAudit = AuditSectorCoverage() };
        }

        var catalogJson = BuildCatalog(expandedRoute, resolution.SectorChain, departure, approach);
        var sha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(catalogJson)));
        // Self-check through the same strict loader the release gate uses.
        if (ReviewedRouteCatalog.Load(Encoding.UTF8.GetBytes(catalogJson), sha, out var why) is null)
        {
            Issue("AUTO_CATALOG_INVALID", $"自动生成审核材料未通过严格校验：{why}");
            return Blocked(origin, destination, departure, approach, expandedRoute)
                with { SectorCoverageAudit = AuditSectorCoverage() };
        }

        // Ready material still carries the navigation diagnostic (missing
        // FMS/MSFS evidence or a cycle difference) so the release result can
        // present it truthfully instead of implying verified compatibility.
        return new HostAutomaticRouteMaterial(
            true, origin, destination, navigationVersion, departure, approach,
            expandedRoute, resolution.Claims, catalogJson, sha,
            issues.AsReadOnly())
        {
            Navigation = navigation,
            Handoffs = subdivision.Handoffs,
            SectorCoverageAudit = AuditSectorCoverage()
        };
    }

    /// <summary>
    /// PC-07 full-plan ACC sector coverage audit over every city and
    /// airport in the loaded frequency plan. Read-only; reports gaps
    /// instead of inventing sectors or frequencies.
    /// </summary>
    public AccSectorCoverageAuditReport AuditSectorCoverage() =>
        AccSectorCoverageAuditor.Audit(_plan);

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

    private IReadOnlyList<CityAccAnchor> CityAnchors()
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
            .Select(g => new CityAccAnchor(
                g.Key,
                g.Average(m => m.Facility!.Latitude),
                g.Average(m => m.Facility!.Longitude),
                MaxWaypointCityDistanceKm))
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

}
