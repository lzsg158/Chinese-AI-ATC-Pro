using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// PC-07 full-plan audit of the self-built ACC sector coverage. Traverses
/// every city and airport in the frequency plan and reports, in
/// deterministic order: cities with no sector or no usable sector, missing
/// or disabled primary sectors (<c>ACC-{cityId}</c>, the deterministic
/// default the route resolver relies on), disabled or invalid sector
/// frequencies, frequency conflicts inside one city or between declared
/// adjacent/handoff sectors, duplicate IDs, and airports whose city
/// attribution is missing, unknown or without a usable sector. The audit
/// only reads plan data; it never invents a sector, frequency or city.
/// </summary>
public static class AccSectorCoverageAuditor
{
    public static AccSectorCoverageAuditReport Audit(FrequencyPlan? plan)
    {
        var issues = new List<AccSectorCoverageIssue>();
        void Add(
            string code, AccSectorCoverageIssueSeverity severity,
            string? cityId, string? airportId, string? sectorId,
            decimal? frequencyMHz, string message) =>
            issues.Add(new AccSectorCoverageIssue(
                code, severity, cityId, airportId, sectorId, frequencyMHz, message));

        if (plan is null)
        {
            Add("PLAN_REQUIRED", AccSectorCoverageIssueSeverity.Error,
                null, null, null, null, "缺少正式频率计划，不能审计区调扇区覆盖。");
            return Report(0, 0, 0, 0, 0, 0, issues);
        }

        var cities = (plan.Cities ?? []).ToArray();
        var airports = (plan.Airports ?? []).ToArray();
        var regions = (plan.Regions ?? []).ToArray();

        // ---- City identity ----
        var cityById = new Dictionary<string, FrequencyCity>(StringComparer.OrdinalIgnoreCase);
        foreach (var city in cities)
        {
            if (city is null || string.IsNullOrWhiteSpace(city.Id))
            {
                Add("CITY_ID_MISSING", AccSectorCoverageIssueSeverity.Error,
                    null, null, null, null, "城市/服务区记录缺少标识，无法归属扇区与机场。");
                continue;
            }
            if (!cityById.TryAdd(city.Id, city))
            {
                Add("DUPLICATE_CITY", AccSectorCoverageIssueSeverity.Error,
                    city.Id, null, null, null,
                    $"城市/服务区 '{city.Id}' 在正式计划中重复，归属不唯一。");
            }
        }

        var regionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var region in regions)
        {
            if (region is null || string.IsNullOrWhiteSpace(region.Id))
                continue;
            regionIds.Add(region.Id);
            foreach (var cityId in region.CityIds ?? [])
            {
                if (string.IsNullOrWhiteSpace(cityId) || !cityById.ContainsKey(cityId))
                {
                    Add("REGION_CITY_UNKNOWN", AccSectorCoverageIssueSeverity.Error,
                        string.IsNullOrWhiteSpace(cityId) ? null : cityId, null, null, null,
                        $"区域 '{region.Id}' 引用了未知城市/服务区 '{cityId ?? "?"}'。");
                }
            }
        }

        // ---- Per-city sectors ----
        var sectorOwner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var allSectors = new List<(string CityId, FrequencyAccSector Sector)>();
        var usableByCity = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var city in cities)
        {
            if (city is null || string.IsNullOrWhiteSpace(city.Id))
                continue;
            if (!string.IsNullOrWhiteSpace(city.RegionId)
                && regionIds.Count > 0 && !regionIds.Contains(city.RegionId))
            {
                Add("CITY_REGION_UNKNOWN", AccSectorCoverageIssueSeverity.Warning,
                    city.Id, null, null, null,
                    $"城市/服务区 '{city.Id}' 的区域 '{city.RegionId}' 不在正式计划中。");
            }

            var sectors = (city.AccSectors ?? []).ToArray();
            if (sectors.Length == 0)
            {
                Add("CITY_NO_ACC_SECTOR", AccSectorCoverageIssueSeverity.Error,
                    city.Id, null, null, null,
                    $"城市/服务区 '{city.Id}' 没有任何 ACC 扇区，航段经过时无责任席。");
                usableByCity[city.Id] = 0;
                continue;
            }

            var usable = 0;
            foreach (var sector in sectors)
            {
                if (sector is null || string.IsNullOrWhiteSpace(sector.Id))
                {
                    Add("SECTOR_ID_MISSING", AccSectorCoverageIssueSeverity.Error,
                        city.Id, null, null, null,
                        $"城市/服务区 '{city.Id}' 有缺少标识的 ACC 扇区记录。");
                    continue;
                }
                if (!sectorOwner.TryAdd(sector.Id, city.Id))
                {
                    Add("DUPLICATE_SECTOR", AccSectorCoverageIssueSeverity.Error,
                        city.Id, null, sector.Id, null,
                        $"ACC 扇区 '{sector.Id}' 在正式计划中重复（另属 '{sectorOwner[sector.Id]}'）。");
                }
                allSectors.Add((city.Id, sector));

                if (!sector.Enabled)
                {
                    Add("SECTOR_DISABLED", AccSectorCoverageIssueSeverity.Warning,
                        city.Id, null, sector.Id, sector.Frequency?.FrequencyMHz,
                        $"ACC 扇区 '{sector.Id}' 已禁用，不计入可用覆盖。");
                    continue;
                }
                if (sector.Frequency is not { Enabled: true })
                {
                    Add("SECTOR_FREQUENCY_DISABLED", AccSectorCoverageIssueSeverity.Error,
                        city.Id, null, sector.Id, sector.Frequency?.FrequencyMHz,
                        $"ACC 扇区 '{sector.Id}' 已启用但频率停用，席位不可用。");
                    continue;
                }
                if (!FrequencyPlanValidator.IsValidFrequencyAssignment(
                        sector.Frequency, out var frequencyError))
                {
                    Add("SECTOR_FREQUENCY_INVALID", AccSectorCoverageIssueSeverity.Error,
                        city.Id, null, sector.Id, sector.Frequency.FrequencyMHz,
                        $"ACC 扇区 '{sector.Id}' 频率不可用（{frequencyError}）。");
                    continue;
                }
                usable++;
            }
            usableByCity[city.Id] = usable;
            if (usable == 0)
            {
                Add("CITY_NO_USABLE_ACC_SECTOR", AccSectorCoverageIssueSeverity.Error,
                    city.Id, null, null, null,
                    $"城市/服务区 '{city.Id}' 没有启用的可用 ACC 扇区，航段经过时无责任席。");
            }

            // Primary sector: the resolver's deterministic default. Missing
            // primary with several sectors blocks resolution; with a single
            // usable sector it still resolves, so that case is a warning.
            var primaryId = $"ACC-{city.Id}";
            var primary = sectors.FirstOrDefault(sector => sector is not null
                && string.Equals(sector.Id, primaryId, StringComparison.OrdinalIgnoreCase));
            if (primary is null)
            {
                Add("PRIMARY_SECTOR_MISSING",
                    sectors.Length > 1
                        ? AccSectorCoverageIssueSeverity.Error
                        : AccSectorCoverageIssueSeverity.Warning,
                    city.Id, null, primaryId, null,
                    sectors.Length > 1
                        ? $"城市/服务区 '{city.Id}' 有多个 ACC 扇区但缺少主扇区 '{primaryId}'，默认责任席无法确定。"
                        : $"城市/服务区 '{city.Id}' 缺少主扇区 '{primaryId}'，仅靠唯一扇区兜底。");
            }
            else if (!primary.Enabled)
            {
                Add("PRIMARY_SECTOR_DISABLED", AccSectorCoverageIssueSeverity.Error,
                    city.Id, null, primary.Id, primary.Frequency?.FrequencyMHz,
                    $"城市/服务区 '{city.Id}' 的主扇区 '{primary.Id}' 已禁用，默认责任席不可用，不自动改用其他扇区。");
            }
            else if (primary.Frequency is not { Enabled: true }
                || !FrequencyPlanValidator.IsValidFrequencyAssignment(primary.Frequency, out _))
            {
                Add("PRIMARY_SECTOR_FREQUENCY_UNAVAILABLE",
                    AccSectorCoverageIssueSeverity.Error,
                    city.Id, null, primary.Id, primary.Frequency?.FrequencyMHz,
                    $"城市/服务区 '{city.Id}' 的主扇区 '{primary.Id}' 频率停用或不可用，默认责任席不可用。");
            }
        }

        // ---- Frequency conflicts ----
        // Same city: two usable sectors on one frequency cannot be told apart.
        foreach (var group in allSectors
            .Where(x => IsUsable(x.Sector))
            .GroupBy(x => (x.CityId, x.Sector.Frequency.FrequencyMHz)))
        {
            var ids = group.Select(x => x.Sector.Id)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(id => id, StringComparer.Ordinal).ToArray();
            if (ids.Length > 1)
            {
                Add("FREQUENCY_CONFLICT_SAME_CITY", AccSectorCoverageIssueSeverity.Error,
                    group.Key.CityId, null, null, group.Key.FrequencyMHz,
                    $"城市/服务区 '{group.Key.CityId}' 的扇区 {string.Join("、", ids)} 共用频率 {group.Key.FrequencyMHz:0.000} MHz，频率不唯一。");
            }
        }
        // Declared adjacent/handoff neighbours on one frequency: a handoff
        // between them would be indistinguishable on the radio.
        var usableBySectorId = new Dictionary<string, (string CityId, FrequencyAccSector Sector)>(
            StringComparer.OrdinalIgnoreCase);
        foreach (var entry in allSectors.Where(x => IsUsable(x.Sector)))
            usableBySectorId.TryAdd(entry.Sector.Id, entry);
        var reportedPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (cityId, sector) in allSectors.Where(x => IsUsable(x.Sector)))
        {
            var neighbours = (sector.AdjacentSectorIds ?? [])
                .Concat(sector.HandoffTargetSectorIds ?? []);
            foreach (var neighbourId in neighbours)
            {
                if (string.IsNullOrWhiteSpace(neighbourId)
                    || string.Equals(neighbourId, sector.Id, StringComparison.OrdinalIgnoreCase)
                    || !usableBySectorId.TryGetValue(neighbourId, out var neighbour)
                    || neighbour.Sector.Frequency.FrequencyMHz != sector.Frequency.FrequencyMHz
                    || string.Equals(neighbour.CityId, cityId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var pair = string.Compare(sector.Id, neighbour.Sector.Id, StringComparison.Ordinal) < 0
                    ? $"{sector.Id}|{neighbour.Sector.Id}"
                    : $"{neighbour.Sector.Id}|{sector.Id}";
                if (!reportedPairs.Add(pair))
                    continue;
                Add("FREQUENCY_CONFLICT_ADJACENT", AccSectorCoverageIssueSeverity.Error,
                    cityId, null, sector.Id, sector.Frequency.FrequencyMHz,
                    $"相邻/交接扇区 '{sector.Id}' 与 '{neighbour.Sector.Id}' 共用频率 {sector.Frequency.FrequencyMHz:0.000} MHz，交接时频率不唯一。");
            }
        }

        // ---- Airports ----
        var airportIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var recordIds = new HashSet<string>(StringComparer.Ordinal);
        var airportsWithKnownCity = 0;
        foreach (var airport in airports)
        {
            if (airport is null || string.IsNullOrWhiteSpace(airport.Id))
            {
                Add("AIRPORT_ID_MISSING", AccSectorCoverageIssueSeverity.Error,
                    null, null, null, null, "机场记录缺少标识，无法核对城市归属。");
                continue;
            }
            if (!airportIds.Add(airport.Id))
            {
                Add("DUPLICATE_AIRPORT", AccSectorCoverageIssueSeverity.Error,
                    airport.CityId, airport.Id, null, null,
                    $"机场 '{airport.Id}' 在正式计划中重复。");
            }
            if (string.IsNullOrWhiteSpace(airport.AirportRecordId))
            {
                Add("AIRPORT_RECORD_ID_MISSING", AccSectorCoverageIssueSeverity.Error,
                    airport.CityId, airport.Id, null, null,
                    $"机场 '{airport.Id}' 缺少项目机场编号，无法与映射账本对应。");
            }
            else if (!recordIds.Add(airport.AirportRecordId.Trim()))
            {
                Add("DUPLICATE_AIRPORT_RECORD", AccSectorCoverageIssueSeverity.Error,
                    airport.CityId, airport.Id, null, null,
                    $"机场 '{airport.Id}' 的项目机场编号 '{airport.AirportRecordId}' 与其他机场重复。");
            }

            if (string.IsNullOrWhiteSpace(airport.CityId)
                || !cityById.ContainsKey(airport.CityId))
            {
                Add("AIRPORT_CITY_UNKNOWN", AccSectorCoverageIssueSeverity.Error,
                    string.IsNullOrWhiteSpace(airport.CityId) ? null : airport.CityId,
                    airport.Id, null, null,
                    $"机场 '{airport.Id}' 的城市归属 '{airport.CityId ?? "?"}' 不在正式计划中，区调责任未知。");
                continue;
            }
            airportsWithKnownCity++;
            if (!usableByCity.TryGetValue(airport.CityId, out var usable) || usable == 0)
            {
                Add("AIRPORT_CITY_NO_USABLE_SECTOR", AccSectorCoverageIssueSeverity.Error,
                    airport.CityId, airport.Id, null, null,
                    $"机场 '{airport.Id}' 所属城市/服务区 '{airport.CityId}' 没有可用 ACC 扇区。");
            }
        }

        return Report(
            cities.Count(c => c is not null && !string.IsNullOrWhiteSpace(c.Id)),
            airports.Count(a => a is not null && !string.IsNullOrWhiteSpace(a.Id)),
            allSectors.Count,
            allSectors.Count(x => IsUsable(x.Sector)),
            usableByCity.Count(x => x.Value > 0),
            airportsWithKnownCity,
            issues);
    }

    private static bool IsUsable(FrequencyAccSector sector) =>
        sector.Enabled
        && sector.Frequency is { Enabled: true }
        && FrequencyPlanValidator.IsValidFrequencyAssignment(sector.Frequency, out _);

    private static AccSectorCoverageAuditReport Report(
        int cityCount, int airportCount, int sectorCount, int usableSectorCount,
        int citiesWithUsableSector, int airportsWithKnownCity,
        List<AccSectorCoverageIssue> issues)
    {
        var sorted = issues
            .OrderBy(i => i.Code, StringComparer.Ordinal)
            .ThenBy(i => i.CityId ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(i => i.AirportId ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(i => i.SectorId ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(i => i.FrequencyMHz ?? 0m)
            .ThenBy(i => i.Message, StringComparer.Ordinal)
            .ToArray();
        return new AccSectorCoverageAuditReport(
            sorted.All(i => i.Severity != AccSectorCoverageIssueSeverity.Error),
            cityCount, airportCount, sectorCount, usableSectorCount,
            citiesWithUsableSector, airportsWithKnownCity, sorted);
    }
}
