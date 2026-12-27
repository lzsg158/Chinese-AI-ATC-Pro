using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic, offline validator for the real ATC airspace data layer.
/// It never contacts the network and never modifies the existing frequency plan.
/// </summary>
public static class RealAtcAirspaceValidator
{
    public const string ExpectedOrigin = "project-authored-fictional";
    private const string ProjectAirportIdPattern = @"^CN-APT-[0-9]+$";
    private static readonly Regex ProjectAirportIdRegex = new(ProjectAirportIdPattern, RegexOptions.CultureInvariant);

    public static AtcAirspaceValidationResult Validate(
        AtcAirspacePlan? plan,
        FrequencyPlan? existingFrequencyPlan = null)
    {
        var issues = new List<AtcAirspaceIssue>();
        if (plan is null)
        {
            Add(issues, "AIRSPACE_PLAN_MISSING", "现实 ATC 管制区划数据为空。", "plan");
            return new AtcAirspaceValidationResult(false, issues);
        }

        if (plan.SchemaVersion != 1)
            Add(issues, "SCHEMA_VERSION_UNSUPPORTED", $"仅支持 schemaVersion=1，实际为 {plan.SchemaVersion}。", "schemaVersion");
        if (string.IsNullOrWhiteSpace(plan.PlanId))
            Add(issues, "PLAN_ID_MISSING", "planId 不能为空。", "planId");
        if (string.IsNullOrWhiteSpace(plan.PlanVersion))
            Add(issues, "PLAN_VERSION_MISSING", "planVersion 不能为空。", "planVersion");
        if (!string.Equals(plan.Origin, ExpectedOrigin, StringComparison.Ordinal))
            Add(issues, "PLAN_ORIGIN_NOT_PROJECT", $"origin 必须为 {ExpectedOrigin}，不得导入真实频率数据。", "origin");
        if (string.IsNullOrWhiteSpace(plan.Disclaimer))
            Add(issues, "PLAN_DISCLAIMER_MISSING", "disclaimer 不能为空，需说明数据边界。", "disclaimer");

        var units = plan.Units ?? [];
        var frequencies = plan.Frequencies ?? [];
        var segments = plan.Segments ?? [];
        var routes = plan.Routes ?? [];

        var existingValues = CollectExistingFrequencies(existingFrequencyPlan);
        ValidateUnits(units, issues);
        ValidateFrequencies(frequencies, existingValues, issues);
        ValidateSegments(segments, units, frequencies, issues);
        ValidateRoutes(routes, segments, units, issues);

        return new AtcAirspaceValidationResult(issues.Count == 0, issues);
    }

    private static void ValidateUnits(List<AtcAirspaceUnit> units, List<AtcAirspaceIssue> issues)
    {
        var byId = new Dictionary<string, AtcAirspaceUnit>(StringComparer.Ordinal);
        foreach (var unit in units)
        {
            if (unit is null)
            {
                Add(issues, "UNIT_NULL", "units 中存在空项。", "units");
                continue;
            }

            if (string.IsNullOrWhiteSpace(unit.Id))
            {
                Add(issues, "UNIT_ID_MISSING", "管制单位 id 不能为空。", "units");
                continue;
            }
            if (!byId.TryAdd(unit.Id, unit))
                Add(issues, "DUPLICATE_UNIT_ID", $"管制单位 ID 重复：{unit.Id}。", $"units[{unit.Id}]");

            if (!Enum.IsDefined(unit.Kind))
                Add(issues, "UNIT_KIND_INVALID", $"管制单位 {unit.Id} 的类型非法。", $"units[{unit.Id}].kind");
            if (string.IsNullOrWhiteSpace(unit.RealName))
                Add(issues, "UNIT_NAME_MISSING", $"管制单位 {unit.Id} 缺少真实名称。", $"units[{unit.Id}].realName");
            else
            {
                if (unit.RealName.Contains("模拟", StringComparison.Ordinal))
                    Add(issues, "UNIT_NAME_FORBIDDEN_TEXT", $"对外单位名称不得包含“模拟”等字样：{unit.RealName}。", $"units[{unit.Id}].realName");
                if (unit.RealName.Contains("城市级", StringComparison.Ordinal)
                    || unit.RealName.Contains("服务区", StringComparison.Ordinal))
                    Add(issues, "CITY_ACC_IMPERSONATION", $"禁止把城市级 ACC 服务区网络冒充现实管制单位：{unit.RealName}。", $"units[{unit.Id}].realName");
            }
            if (string.IsNullOrWhiteSpace(unit.Region))
                Add(issues, "UNIT_REGION_MISSING", $"管制单位 {unit.Id} 缺少所属区域。", $"units[{unit.Id}].region");
            if (!IsPublicSourceUrl(unit.SourceUrl))
                Add(issues, "UNIT_SOURCE_INVALID", $"管制单位 {unit.Id} 的 sourceUrl 必须是公开 http/https 链接。", $"units[{unit.Id}].sourceUrl");
            if (unit.Id.StartsWith("ACC-CN-CITY", StringComparison.OrdinalIgnoreCase)
                || unit.SourceUrl.Contains("frequency-plan", StringComparison.OrdinalIgnoreCase)
                || unit.SourceUrl.Contains("city-node", StringComparison.OrdinalIgnoreCase)
                || unit.SourceUrl.Contains("data/", StringComparison.OrdinalIgnoreCase))
                Add(issues, "CITY_ACC_IMPERSONATION", $"禁止把城市级 ACC 服务区网络或项目频率目录冒充现实管制单位：{unit.Id}。", $"units[{unit.Id}]");
        }

        foreach (var unit in units)
        {
            if (unit is null || string.IsNullOrWhiteSpace(unit.Id))
                continue;
            if (string.IsNullOrWhiteSpace(unit.ParentUnitId))
            {
                if (unit.Kind != AtcAirspaceUnitKind.Administration)
                    Add(issues, "UNIT_PARENT_MISSING", $"管制单位 {unit.Id} 缺少父级单位。", $"units[{unit.Id}].parentUnitId");
                continue;
            }
            if (string.Equals(unit.ParentUnitId, unit.Id, StringComparison.Ordinal))
                Add(issues, "UNIT_PARENT_CYCLE", $"管制单位 {unit.Id} 的父级不能是自身。", $"units[{unit.Id}].parentUnitId");
            else if (!byId.TryGetValue(unit.ParentUnitId, out var parent))
                Add(issues, "UNIT_PARENT_NOT_FOUND", $"管制单位 {unit.Id} 的父级 {unit.ParentUnitId} 不存在。", $"units[{unit.Id}].parentUnitId");
            else if (parent.Kind != AtcAirspaceUnitKind.Administration)
                Add(issues, "UNIT_PARENT_NOT_ADMIN", $"管制单位 {unit.Id} 的父级 {unit.ParentUnitId} 必须是所属管理机构。", $"units[{unit.Id}].parentUnitId");
        }
    }

    private static void ValidateFrequencies(
        List<AtcAirspaceFrequency> frequencies,
        HashSet<decimal> existingValues,
        List<AtcAirspaceIssue> issues)
    {
        var byId = new Dictionary<string, AtcAirspaceFrequency>(StringComparer.Ordinal);
        var values = new HashSet<decimal>();
        foreach (var frequency in frequencies)
        {
            if (frequency is null)
            {
                Add(issues, "FREQUENCY_NULL", "frequencies 中存在空项。", "frequencies");
                continue;
            }
            if (string.IsNullOrWhiteSpace(frequency.Id))
            {
                Add(issues, "FREQUENCY_ID_MISSING", "频率 id 不能为空。", "frequencies");
                continue;
            }
            if (!byId.TryAdd(frequency.Id, frequency))
                Add(issues, "DUPLICATE_FREQUENCY_ID", $"频率 ID 重复：{frequency.Id}。", $"frequencies[{frequency.Id}]");

            var normalized = NormalizeFrequency(frequency.FrequencyMHz);
            if (normalized < 118.000m || normalized > 136.975m)
                Add(issues, "FREQUENCY_OUT_OF_RANGE", $"频率 {frequency.FrequencyMHz} 超出 118.000–136.975 MHz。", $"frequencies[{frequency.Id}]");
            if (frequency.SpacingKHz <= 0m
                || (normalized * 1000m) % frequency.SpacingKHz != 0m)
                Add(issues, "FREQUENCY_GRID_INVALID", $"频率 {frequency.FrequencyMHz} 与间隔 {frequency.SpacingKHz} kHz 不对齐。", $"frequencies[{frequency.Id}]");
            if (!values.Add(normalized))
                Add(issues, "DUPLICATE_FREQUENCY_VALUE", $"新层频率重复：{frequency.FrequencyMHz}。", $"frequencies[{frequency.Id}]");
            if (IsReservedFrequency(normalized))
                Add(issues, "RESERVED_FREQUENCY", $"不得分配保留/应急频点：{frequency.FrequencyMHz}。", $"frequencies[{frequency.Id}]");
            if (!string.Equals(frequency.Origin, ExpectedOrigin, StringComparison.Ordinal))
                Add(issues, "FREQUENCY_ORIGIN_NOT_PROJECT", $"频率 {frequency.Id} 的 origin 必须为 {ExpectedOrigin}，不得导入真实频率。", $"frequencies[{frequency.Id}].origin");
            if (existingValues.Contains(normalized))
                Add(issues, "FREQUENCY_CONFLICTS_WITH_2A2_PLAN", $"新层频率 {frequency.FrequencyMHz} 与现有 2A-2 频率计划冲突。", $"frequencies[{frequency.Id}]");
        }
    }

    private static void ValidateSegments(
        List<AtcAirspaceSegment> segments,
        List<AtcAirspaceUnit> units,
        List<AtcAirspaceFrequency> frequencies,
        List<AtcAirspaceIssue> issues)
    {
        var unitIds = units.Where(u => u is not null).Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
        var unitById = units.Where(u => u is not null && !string.IsNullOrWhiteSpace(u.Id))
            .GroupBy(u => u.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var frequencyIds = frequencies.Where(f => f is not null).Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        var segmentIds = new HashSet<string>(StringComparer.Ordinal);
        var usedFrequencies = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var segment in segments)
        {
            if (segment is null)
            {
                Add(issues, "SEGMENT_NULL", "segments 中存在空项。", "segments");
                continue;
            }
            if (string.IsNullOrWhiteSpace(segment.Id))
            {
                Add(issues, "SEGMENT_ID_MISSING", "内部移交段 id 不能为空。", "segments");
                continue;
            }
            if (!segmentIds.Add(segment.Id))
                Add(issues, "DUPLICATE_SEGMENT_ID", $"内部移交段 ID 重复：{segment.Id}。", $"segments[{segment.Id}]");
            if (!unitIds.Contains(segment.UnitId))
                Add(issues, "SEGMENT_UNIT_NOT_FOUND", $"内部移交段 {segment.Id} 引用的单位 {segment.UnitId} 不存在。", $"segments[{segment.Id}].unitId");
            else if (unitById.TryGetValue(segment.UnitId, out var unit) && unit.Kind == AtcAirspaceUnitKind.Administration)
                Add(issues, "SEGMENT_ADMIN_UNIT_FORBIDDEN", $"内部移交段 {segment.Id} 不得引用管理机构作为管制单位。", $"segments[{segment.Id}].unitId");
            if (!frequencyIds.Contains(segment.FrequencyId))
                Add(issues, "SEGMENT_FREQUENCY_NOT_FOUND", $"内部移交段 {segment.Id} 引用的频率 {segment.FrequencyId} 不存在。", $"segments[{segment.Id}].frequencyId");
            else if (!usedFrequencies.TryAdd(segment.FrequencyId, segment.Id))
                Add(issues, "FREQUENCY_ASSIGNED_MULTIPLE_TIMES", $"频率 {segment.FrequencyId} 被多个移交段复用（{usedFrequencies[segment.FrequencyId]}, {segment.Id}）。", $"segments[{segment.Id}].frequencyId");
        }
    }

    private static void ValidateRoutes(
        List<AtcAirspaceRoute> routes,
        List<AtcAirspaceSegment> segments,
        List<AtcAirspaceUnit> units,
        List<AtcAirspaceIssue> issues)
    {
        var segmentById = new Dictionary<string, AtcAirspaceSegment>(StringComparer.Ordinal);
        foreach (var segment in segments.Where(s => s is not null && !string.IsNullOrWhiteSpace(s.Id)))
            segmentById.TryAdd(segment.Id, segment);
        var unitById = new Dictionary<string, AtcAirspaceUnit>(StringComparer.Ordinal);
        foreach (var unit in units.Where(u => u is not null && !string.IsNullOrWhiteSpace(u.Id)))
            unitById.TryAdd(unit.Id, unit);

        var routeIds = new HashSet<string>(StringComparer.Ordinal);
        var endpointPairs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var route in routes)
        {
            if (route is null)
            {
                Add(issues, "ROUTE_NULL", "routes 中存在空项。", "routes");
                continue;
            }
            if (string.IsNullOrWhiteSpace(route.Id))
            {
                Add(issues, "ROUTE_ID_MISSING", "航线 ID 不能为空。", "routes");
                continue;
            }
            if (!routeIds.Add(route.Id))
                Add(issues, "DUPLICATE_ROUTE_ID", $"航线 ID 重复：{route.Id}。", $"routes[{route.Id}]");

            var originValid = IsProjectAirportId(route.OriginAirportId);
            var destinationValid = IsProjectAirportId(route.DestinationAirportId);
            if (!originValid)
                Add(issues, "ROUTE_AIRPORT_ID_NOT_PROJECT", $"航线 {route.Id} 起点必须使用项目机场 ID，不得用 ICAO 冒充：{route.OriginAirportId}。", $"routes[{route.Id}].originAirportId");
            if (!destinationValid)
                Add(issues, "ROUTE_AIRPORT_ID_NOT_PROJECT", $"航线 {route.Id} 终点必须使用项目机场 ID，不得用 ICAO 冒充：{route.DestinationAirportId}。", $"routes[{route.Id}].destinationAirportId");
            if (originValid && destinationValid)
            {
                if (string.Equals(route.OriginAirportId, route.DestinationAirportId, StringComparison.Ordinal))
                    Add(issues, "ROUTE_SELF_LOOP", $"航线 {route.Id} 起降机场不能相同。", $"routes[{route.Id}]");
                if (!endpointPairs.Add($"{route.OriginAirportId}>{route.DestinationAirportId}"))
                    Add(issues, "DUPLICATE_ROUTE_ENDPOINT_PAIR", $"起降机场组合重复：{route.OriginAirportId}→{route.DestinationAirportId}。", $"routes[{route.Id}]");
            }

            var segmentIds = route.SegmentIds ?? [];
            if (segmentIds.Count == 0)
            {
                Add(issues, "ROUTE_EMPTY_CHAIN", $"航线 {route.Id} 管制链为空。", $"routes[{route.Id}].segmentIds");
                continue;
            }
            var seenSegments = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < segmentIds.Count; i++)
            {
                var segmentId = segmentIds[i];
                if (string.IsNullOrWhiteSpace(segmentId))
                {
                    Add(issues, "ROUTE_SEGMENT_ID_MISSING", $"航线 {route.Id} 第 {i + 1} 段缺少移交段 ID。", $"routes[{route.Id}].segmentIds[{i}]");
                    continue;
                }
                if (!seenSegments.Add(segmentId))
                    Add(issues, "ROUTE_DUPLICATE_SEGMENT", $"航线 {route.Id} 重复引用移交段 {segmentId}。", $"routes[{route.Id}].segmentIds[{i}]");
                if (!segmentById.TryGetValue(segmentId, out var segment))
                {
                    Add(issues, "ROUTE_SEGMENT_NOT_FOUND", $"航线 {route.Id} 第 {i + 1} 段 {segmentId} 不存在。", $"routes[{route.Id}].segmentIds[{i}]");
                    continue;
                }
                if (unitById.TryGetValue(segment.UnitId, out var unit) && unit.Kind == AtcAirspaceUnitKind.Administration)
                    Add(issues, "ROUTE_ADMIN_UNIT_FORBIDDEN", $"航线 {route.Id} 第 {i + 1} 段不得为管理机构。", $"routes[{route.Id}].segmentIds[{i}]");
            }
        }
    }

    private static HashSet<decimal> CollectExistingFrequencies(FrequencyPlan? plan)
    {
        var values = new HashSet<decimal>();
        if (plan is null)
            return values;
        foreach (var airport in plan.Airports ?? [])
        {
            if (airport?.Positions is null)
                continue;
            AddIfPresent(values, airport.Positions.ClearanceDelivery?.Frequency.FrequencyMHz);
            AddIfPresent(values, airport.Positions.Ground?.Frequency.FrequencyMHz);
            AddIfPresent(values, airport.Positions.Tower?.Frequency.FrequencyMHz);
            AddIfPresent(values, airport.Positions.Departure?.Frequency.FrequencyMHz);
            AddIfPresent(values, airport.Positions.Approach?.Frequency.FrequencyMHz);
            AddIfPresent(values, airport.Positions.Apron?.Frequency.FrequencyMHz);
        }
        foreach (var city in plan.Cities ?? [])
        {
            foreach (var sector in city?.AccSectors ?? [])
                AddIfPresent(values, sector?.Frequency.FrequencyMHz);
        }
        return values;
    }

    private static void AddIfPresent(HashSet<decimal> values, decimal? value)
    {
        if (value.HasValue && value.Value > 0m)
            values.Add(NormalizeFrequency(value.Value));
    }

    private static bool IsPublicSourceUrl(string? sourceUrl)
    {
        if (!Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri))
            return false;
        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsProjectAirportId(string? airportId) =>
        !string.IsNullOrWhiteSpace(airportId) && ProjectAirportIdRegex.IsMatch(airportId);

    private static bool IsReservedFrequency(decimal frequencyMHz)
    {
        var mhz = NormalizeFrequency(frequencyMHz);
        return mhz == 121.500m
            || mhz == 122.800m
            || mhz == 123.450m
            || (mhz >= 126.500m && mhz <= 127.100m);
    }

    private static decimal NormalizeFrequency(decimal frequencyMHz) =>
        Math.Round(frequencyMHz, 3, MidpointRounding.AwayFromZero);

    private static void Add(List<AtcAirspaceIssue> issues, string code, string message, string? path = null) =>
        issues.Add(new AtcAirspaceIssue(code, message, path));
}
