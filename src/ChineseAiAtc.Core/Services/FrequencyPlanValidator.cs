using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Validates catalogue structure, references, radio compatibility and frequency reuse.
/// A frequency is fictional project data; the band/raster checks are technical radio constraints.
/// </summary>
public sealed class FrequencyPlanValidator
{
    private const decimal MinimumComFrequencyMHz = 118.000m;
    private const decimal MaximumComFrequencyMHz = 136.990m;

    public FrequencyPlanValidationResult Validate(FrequencyPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var issues = new List<FrequencyPlanIssue>();
        void Add(
            string code,
            string path,
            string message,
            FrequencyPlanIssueSeverity severity = FrequencyPlanIssueSeverity.Error) =>
            issues.Add(new FrequencyPlanIssue(code, severity, path, message));

        if (plan.SchemaVersion is not (1 or 2))
            Add("SCHEMA_VERSION_UNSUPPORTED", "schemaVersion", "当前仅支持 schemaVersion=1 或 2。");
        if (string.IsNullOrWhiteSpace(plan.PlanId))
            Add("PLAN_ID_REQUIRED", "planId", "频率目录必须具有 planId。");
        if (string.IsNullOrWhiteSpace(plan.PlanVersion))
            Add("PLAN_VERSION_REQUIRED", "planVersion", "频率目录必须具有 planVersion。");
        if (!string.Equals(plan.Origin, "project-authored-fictional", StringComparison.Ordinal))
            Add("NON_FICTIONAL_ORIGIN", "origin", "频率数据必须标记为项目原创模拟数据。");
        if (plan.UpdatedAt == default)
            Add("UPDATED_AT_REQUIRED", "updatedAt", "必须提供目录更新时间。");

        if (plan.Airports.Count == 0 || plan.Cities.Count == 0)
            Add(
                "CATALOGUE_NOT_POPULATED",
                "airports",
                "频率主目录尚未填充全国机场/城市数据；当前只能视为目录骨架。",
                FrequencyPlanIssueSeverity.Warning);

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var airportRecordIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddId(string id, string path)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                Add("ID_REQUIRED", path, "ID 不能为空。");
                return;
            }

            if (!ids.Add(id))
                Add("DUPLICATE_ID", path, $"ID '{id}' 在目录中重复。");
        }

        foreach (var region in plan.Regions)
        {
            AddId(region.Id, $"regions/{region.Id}/id");
            if (string.IsNullOrWhiteSpace(region.Name))
                Add("REGION_NAME_REQUIRED", $"regions/{region.Id}/name", "管制区域名称不能为空。");
        }

        foreach (var city in plan.Cities)
        {
            AddId(city.Id, $"cities/{city.Id}/id");
            if (string.IsNullOrWhiteSpace(city.Name))
                Add("CITY_NAME_REQUIRED", $"cities/{city.Id}/name", "城市名称不能为空。");
        }

        foreach (var airport in plan.Airports)
        {
            AddId(airport.Id, $"airports/{airport.Id}/id");
            if (string.IsNullOrWhiteSpace(airport.Name))
                Add("AIRPORT_NAME_REQUIRED", $"airports/{airport.Id}/name", "机场名称不能为空。");
            if (plan.SchemaVersion == 2)
            {
                if (string.IsNullOrWhiteSpace(airport.AirportRecordId))
                    Add("AIRPORT_RECORD_ID_REQUIRED", $"airports/{airport.Id}/airportRecordId",
                        "schemaVersion=2 的机场必须提供项目机场目录 ID。");
                else if (!airportRecordIds.Add(airport.AirportRecordId))
                    Add("DUPLICATE_AIRPORT_RECORD_ID", $"airports/{airport.Id}/airportRecordId",
                        $"项目机场目录 ID '{airport.AirportRecordId}' 在计划中重复。");
            }
            AddAirportPositionIds(airport, AddId);
        }

        foreach (var city in plan.Cities)
        {
            foreach (var sector in city.AccSectors)
            {
                AddId(sector.Id, $"cities/{city.Id}/accSectors/{sector.Id}/id");
                if (string.IsNullOrWhiteSpace(sector.Name))
                    Add("SECTOR_NAME_REQUIRED", $"cities/{city.Id}/accSectors/{sector.Id}/name", "区调扇区名称不能为空。");
            }
        }

        foreach (var route in plan.HandoffRoutes)
            AddId(route.Id, $"handoffRoutes/{route.Id}/id");

        var regions = plan.Regions.ToDictionarySafe(item => item.Id);
        var cities = plan.Cities.ToDictionarySafe(item => item.Id);
        var airportById = plan.Airports.ToDictionarySafe(item => item.Id);
        var catalog = new FrequencyPlanCatalog(plan);
        var positions = catalog.Positions.ToDictionarySafe(item => item.Id);
        var sectors = plan.Cities.SelectMany(city => city.AccSectors)
            .ToDictionarySafe(item => item.Id);
        var routes = plan.HandoffRoutes
            .Select(route => (From: route.FromPositionId.ToUpperInvariant(), To: route.ToPositionId.ToUpperInvariant()))
            .ToHashSet();

        foreach (var region in plan.Regions)
        {
            foreach (var cityId in region.CityIds)
            {
                if (!cities.TryGetValue(cityId, out var city))
                    Add("UNKNOWN_CITY_REFERENCE", $"regions/{region.Id}/cityIds", $"找不到城市 '{cityId}'。");
                else if (!string.Equals(city.RegionId, region.Id, StringComparison.OrdinalIgnoreCase))
                    Add("REGION_CITY_MISMATCH", $"regions/{region.Id}/cityIds", $"城市 '{cityId}' 的 regionId 与当前区域不一致。");
            }
        }

        foreach (var city in plan.Cities)
        {
            if (!regions.ContainsKey(city.RegionId))
                Add("UNKNOWN_REGION_REFERENCE", $"cities/{city.Id}/regionId", $"找不到管制区域 '{city.RegionId}'。");

            foreach (var positionId in city.TerminalPositionIds)
            {
                if (!positions.TryGetValue(positionId, out var position)
                    || position.IsAccSector)
                    Add("UNKNOWN_TERMINAL_POSITION", $"cities/{city.Id}/terminalPositionIds", $"找不到机场终端席位 '{positionId}'。");
                else if (!string.Equals(position.CityId, city.Id, StringComparison.OrdinalIgnoreCase))
                    Add("TERMINAL_POSITION_CITY_MISMATCH", $"cities/{city.Id}/terminalPositionIds", $"席位 '{positionId}' 不属于当前城市。");
            }

            var primarySectorId = $"ACC-{city.Id}";
            if (plan.SchemaVersion == 2)
            {
                var primarySector = city.AccSectors.FirstOrDefault(sector =>
                    string.Equals(sector.Id, primarySectorId, StringComparison.OrdinalIgnoreCase));
                if (primarySector is null)
                    Add("ACC_PRIMARY_SECTOR_MISSING", $"cities/{city.Id}/accSectors",
                        $"schemaVersion=2 城市/服务区 '{city.Id}' 必须包含主扇区 '{primarySectorId}'。");
                else if (!primarySector.Enabled)
                    Add("ACC_PRIMARY_SECTOR_DISABLED", $"cities/{city.Id}/accSectors/{primarySector.Id}/enabled",
                        $"主扇区 '{primarySector.Id}' 必须启用。");
            }

            var citySectorIds = city.AccSectors
                .Select(sector => sector.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var sector in city.AccSectors)
            {
                ValidateFrequency(
                    sector.Frequency,
                    sector.Enabled,
                    $"cities/{city.Id}/accSectors/{sector.Id}/frequency",
                    Add);

                if (plan.SchemaVersion == 2 && !IsValidCitySectorId(city.Id, sector.Id))
                    Add("ACC_SECTOR_ID_CITY_MISMATCH", $"cities/{city.Id}/accSectors/{sector.Id}/id",
                        $"扇区 '{sector.Id}' 不属于城市 '{city.Id}'；主扇区应为 '{primarySectorId}'，新增扇区应为 '{primarySectorId}-S{{n}}'。");

                var adjacentSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var adjacentId in sector.AdjacentSectorIds)
                {
                    if (!adjacentSet.Add(adjacentId))
                    {
                        Add("DUPLICATE_ADJACENT_SECTOR", $"cities/{city.Id}/accSectors/{sector.Id}/adjacentSectorIds",
                            $"相邻扇区 '{adjacentId}' 重复。");
                        continue;
                    }

                    if (string.Equals(adjacentId, sector.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        Add("SELF_ADJACENT_SECTOR", $"cities/{city.Id}/accSectors/{sector.Id}/adjacentSectorIds",
                            "扇区不能与自身相邻。");
                        continue;
                    }

                    if (!sectors.TryGetValue(adjacentId, out var adjacentSector))
                    {
                        Add("UNKNOWN_ADJACENT_SECTOR", $"cities/{city.Id}/accSectors/{sector.Id}/adjacentSectorIds", $"找不到相邻扇区 '{adjacentId}'。");
                        continue;
                    }

                    if (plan.SchemaVersion == 2
                        && !adjacentSector.AdjacentSectorIds.Contains(sector.Id, StringComparer.OrdinalIgnoreCase))
                    {
                        Add("ASYMMETRIC_ADJACENT_SECTOR", $"cities/{city.Id}/accSectors/{sector.Id}/adjacentSectorIds",
                            $"相邻关系 '{sector.Id}' → '{adjacentId}' 必须对称。");
                    }
                }

                if (plan.SchemaVersion == 2)
                {
                    foreach (var sameCitySectorId in citySectorIds)
                    {
                        if (!string.Equals(sameCitySectorId, sector.Id, StringComparison.OrdinalIgnoreCase)
                            && !adjacentSet.Contains(sameCitySectorId))
                        {
                            Add("SAME_CITY_SECTORS_NOT_ADJACENT",
                                $"cities/{city.Id}/accSectors/{sector.Id}/adjacentSectorIds",
                                $"同一城市/服务区扇区 '{sector.Id}' 与 '{sameCitySectorId}' 必须互相相邻。");
                        }
                    }
                }

                foreach (var targetId in sector.HandoffTargetSectorIds)
                {
                    if (!sectors.ContainsKey(targetId))
                        Add("UNKNOWN_SECTOR_HANDOFF_TARGET", $"cities/{city.Id}/accSectors/{sector.Id}/handoffTargetSectorIds", $"找不到目标区调扇区 '{targetId}'。");
                    else
                    {
                        if (plan.SchemaVersion == 2 && !adjacentSet.Contains(targetId))
                            Add("HANDOFF_TARGET_NOT_ADJACENT", $"cities/{city.Id}/accSectors/{sector.Id}/handoffTargetSectorIds",
                                $"交接目标 '{targetId}' 必须是相邻扇区。");

                        if (plan.SchemaVersion == 2
                            && !routes.Contains((sector.Id.ToUpperInvariant(), targetId.ToUpperInvariant())))
                            Add("SECTOR_HANDOFF_WITHOUT_ROUTE", $"cities/{city.Id}/accSectors/{sector.Id}/handoffTargetSectorIds",
                                $"交接目标 '{targetId}' 没有对应的 handoffRoutes 记录。");
                    }
                }
            }

            if (plan.SchemaVersion == 2)
                ValidateMultiSectorFrequencies(city, sectors, Add);
        }

        if (plan.SchemaVersion == 2)
        {
            var primaryAssignments = plan.Cities
                .Select(city => (CityId: city.Id, Sector: city.AccSectors.FirstOrDefault(sector =>
                    string.Equals(sector.Id, $"ACC-{city.Id}", StringComparison.OrdinalIgnoreCase))))
                .Where(item => item.Sector is not null)
                .GroupBy(item => item.Sector!.Frequency.FrequencyMHz)
                .Where(group => group.Count() > 1);
            foreach (var group in primaryAssignments)
            {
                var primaryIds = string.Join(", ", group.Select(item => item.Sector!.Id));
                foreach (var item in group)
                    Add("DUPLICATE_PRIMARY_ACC_FREQUENCY",
                        $"cities/{item.CityId}/accSectors/{item.Sector!.Id}/frequency/frequencyMHz",
                        $"主扇区频率 {group.Key:0.000} MHz 必须全局唯一，重复：{primaryIds}。");
            }
        }

        foreach (var airport in plan.Airports)
        {
            if (!cities.ContainsKey(airport.CityId))
                Add("UNKNOWN_AIRPORT_CITY", $"airports/{airport.Id}/cityId", $"找不到所属城市 '{airport.CityId}'。");
            if (plan.SchemaVersion == 1 && string.IsNullOrWhiteSpace(airport.SimAirportIdent))
                Add("SIM_AIRPORT_IDENT_REQUIRED", $"airports/{airport.Id}/simAirportIdent", "v1 频率计划必须提供模拟器机场标识。");
            if (airport.Positions is null)
            {
                Add("AIRPORT_POSITIONS_REQUIRED", $"airports/{airport.Id}/positions", "机场必须配置席位对象。");
                continue;
            }

            ValidateAirportPosition(airport, airport.Positions.ClearanceDelivery, "clearanceDelivery", true, AtcStation.ClearanceDelivery, Add);
            ValidateAirportPosition(airport, airport.Positions.Ground, "ground", true, AtcStation.Ground, Add);
            ValidateAirportPosition(airport, airport.Positions.Tower, "tower", true, AtcStation.Tower, Add);
            ValidateAirportPosition(airport, airport.Positions.Departure, "departure", true, AtcStation.Departure, Add);
            ValidateAirportPosition(airport, airport.Positions.Approach, "approach", true, AtcStation.Approach, Add);
            ValidateAirportPosition(airport, airport.Positions.Apron, "apron", false, AtcStation.Apron, Add);
        }

        foreach (var position in catalog.Positions.Where(item => !item.IsAccSector))
        {
            if (position.AirportId is null
                || !airportById.TryGetValue(position.AirportId, out var airport))
                continue;

            var source = FindAirportPosition(airport, position.Id);
            if (source is null)
                continue;

            foreach (var combinedId in source.CombinedWithPositionIds)
            {
                if (!positions.TryGetValue(combinedId, out var combinedPosition) || combinedPosition.IsAccSector)
                    Add("UNKNOWN_COMBINED_POSITION", $"positions/{position.Id}/combinedWithPositionIds", $"找不到机场席位 '{combinedId}'。");
                else if (!string.Equals(combinedPosition.CityId, position.CityId, StringComparison.OrdinalIgnoreCase))
                    Add("COMBINED_POSITION_CITY_MISMATCH", $"positions/{position.Id}/combinedWithPositionIds", $"合并席位 '{combinedId}' 不属于同一城市。");
                else if (!string.Equals(combinedPosition.AirportId, position.AirportId, StringComparison.OrdinalIgnoreCase))
                    Add("COMBINED_POSITION_AIRPORT_MISMATCH", $"positions/{position.Id}/combinedWithPositionIds", $"合并席位 '{combinedId}' 不属于同一机场。");
            }

            foreach (var targetId in source.HandoffTargetPositionIds)
                if (!positions.ContainsKey(targetId))
                    Add("UNKNOWN_POSITION_HANDOFF_TARGET", $"positions/{position.Id}/handoffTargetPositionIds", $"找不到交接目标 '{targetId}'。");
                else if (!plan.HandoffRoutes.Any(route =>
                    string.Equals(route.FromPositionId, position.Id, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(route.ToPositionId, targetId, StringComparison.OrdinalIgnoreCase)))
                    Add("HANDOFF_TARGET_WITHOUT_ROUTE", $"positions/{position.Id}/handoffTargetPositionIds", $"目标 '{targetId}' 没有对应的 handoffRoutes 记录。");
        }

        foreach (var route in plan.HandoffRoutes)
        {
            if (string.Equals(route.FromPositionId, route.ToPositionId, StringComparison.OrdinalIgnoreCase))
                Add("SELF_HANDOFF_ROUTE", $"handoffRoutes/{route.Id}", "交接路线不能指向自身。");
            if (!positions.ContainsKey(route.FromPositionId))
                Add("UNKNOWN_HANDOFF_SOURCE", $"handoffRoutes/{route.Id}/fromPositionId", $"找不到起始席位 '{route.FromPositionId}'。");
            if (!positions.ContainsKey(route.ToPositionId))
                Add("UNKNOWN_HANDOFF_TARGET", $"handoffRoutes/{route.Id}/toPositionId", $"找不到目标席位 '{route.ToPositionId}'。");
        }

        ValidateApronGroundMerge(plan, Add);
        ValidateCombinedPositionGroups(plan, Add);
        ValidateFrequencyReuse(plan, catalog.Positions, Add);

        return new FrequencyPlanValidationResult(issues);
    }

    public static bool IsValidFrequencyAssignment(FrequencyAssignment? assignment, out string error)
    {
        if (assignment is null)
        {
            error = "未配置频率。";
            return false;
        }

        if (assignment.FrequencyMHz < MinimumComFrequencyMHz
            || assignment.FrequencyMHz > MaximumComFrequencyMHz)
        {
            error = $"频率必须位于 {MinimumComFrequencyMHz:0.000}–{MaximumComFrequencyMHz:0.000} MHz。";
            return false;
        }

        var kHzFromBandStart = (assignment.FrequencyMHz - MinimumComFrequencyMHz) * 1000m;
        if (kHzFromBandStart != decimal.Truncate(kHzFromBandStart))
        {
            error = "频率最多支持 0.001 MHz 精度。";
            return false;
        }

        if (assignment.SpacingKHz == 25m)
        {
            if (kHzFromBandStart % 25m != 0m)
            {
                error = "该频率不在 25 kHz 频道栅格上。";
                return false;
            }
        }
        else if (assignment.SpacingKHz == 8.33m)
        {
            var remainder = kHzFromBandStart % 25m;
            if (remainder is not (0m or 5m or 10m or 15m))
            {
                error = "该频率不是受支持的 8.33 kHz 频道标称值。";
                return false;
            }
        }
        else
        {
            error = "频道间隔只支持 25 kHz 或 8.33 kHz。";
            return false;
        }

        var radioUnit = assignment.RadioUnit;
        if (radioUnit is null)
        {
            error = "频率赋值必须指定 COM1、COM2 或 COM3。";
            return false;
        }

        if (!Enum.IsDefined(radioUnit.Value))
        {
            error = "无线电设备编号无效。";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static void ValidateFrequency(
        FrequencyAssignment? assignment,
        bool positionEnabled,
        string path,
        Action<string, string, string, FrequencyPlanIssueSeverity> add)
    {
        if (assignment is null)
        {
            add("FREQUENCY_REQUIRED", path, "席位必须配置频率。", FrequencyPlanIssueSeverity.Error);
            return;
        }

        if (!IsValidFrequencyAssignment(assignment, out var error))
            add("INVALID_FREQUENCY", path, error, FrequencyPlanIssueSeverity.Error);

        if (positionEnabled && !assignment.Enabled)
            add("ENABLED_POSITION_WITH_DISABLED_FREQUENCY", path, "席位已启用，但其频率被标记为停用。", FrequencyPlanIssueSeverity.Error);
    }

    private static void ValidateAirportPosition(
        FrequencyAirport airport,
        FrequencyPosition? position,
        string key,
        bool required,
        AtcStation station,
        Action<string, string, string, FrequencyPlanIssueSeverity> add)
    {
        var path = $"airports/{airport.Id}/positions/{key}";
        if (position is null)
        {
            if (required)
                add("REQUIRED_AIRPORT_POSITION_MISSING", path, $"机场缺少必需的 {station} 席位。", FrequencyPlanIssueSeverity.Error);
            return;
        }

        if (string.IsNullOrWhiteSpace(position.DisplayName))
            add("POSITION_NAME_REQUIRED", $"{path}/displayName", "席位显示名称不能为空。", FrequencyPlanIssueSeverity.Error);

        ValidateFrequency(position.Frequency, position.Enabled, $"{path}/frequency", add);
    }

    private static void AddAirportPositionIds(
        FrequencyAirport airport,
        Action<string, string> addId)
    {
        if (airport.Positions is null)
            return;

        Add(airport.Positions.ClearanceDelivery, "clearanceDelivery");
        Add(airport.Positions.Ground, "ground");
        Add(airport.Positions.Apron, "apron");
        Add(airport.Positions.Tower, "tower");
        Add(airport.Positions.Departure, "departure");
        Add(airport.Positions.Approach, "approach");

        void Add(FrequencyPosition? position, string key)
        {
            if (position is not null)
                addId(position.Id, $"airports/{airport.Id}/positions/{key}/id");
        }
    }

    private static FrequencyPosition? FindAirportPosition(FrequencyAirport airport, string positionId)
    {
        if (airport.Positions is null)
            return null;

        return new[]
        {
            airport.Positions.ClearanceDelivery,
            airport.Positions.Ground,
            airport.Positions.Apron,
            airport.Positions.Tower,
            airport.Positions.Departure,
            airport.Positions.Approach
        }.FirstOrDefault(position =>
            position is not null
            && string.Equals(position.Id, positionId, StringComparison.OrdinalIgnoreCase));
    }


    // V02: an APRON seat record that declares a merge must merge with the
    // same airport's GND seat only, as an exact mutual pair. An APRON seat
    // with no merge declaration stays an independent record; this check
    // never invents a merge or a simulator source for it.
    private static void ValidateApronGroundMerge(
        FrequencyPlan plan,
        Action<string, string, string, FrequencyPlanIssueSeverity> add)
    {
        foreach (var airport in plan.Airports)
        {
            if (airport.Positions?.Apron is not { } apron)
                continue;

            var apronPath = $"airports/{airport.Id}/positions/apron/combinedWithPositionIds";
            var apronCombined = apron.CombinedWithPositionIds ?? [];
            if (apronCombined.Distinct(StringComparer.OrdinalIgnoreCase).Count() != apronCombined.Count)
                add("APRON_COMBINED_DUPLICATE", apronPath,
                    $"机坪席位 '{apron.Id}' 的合并声明存在重复项。", FrequencyPlanIssueSeverity.Error);
            if (apronCombined.Contains(apron.Id, StringComparer.OrdinalIgnoreCase))
                add("APRON_COMBINED_WITH_SELF", apronPath,
                    $"机坪席位 '{apron.Id}' 不能与自身合并。", FrequencyPlanIssueSeverity.Error);

            var ground = airport.Positions.Ground;
            if (ground is null)
            {
                if (apronCombined.Count != 0)
                    add("APRON_MERGED_WITHOUT_GROUND", apronPath,
                        $"机场 '{airport.Id}' 缺少地面席位，机坪席位 '{apron.Id}' 的合并声明无对应 GND 记录。",
                        FrequencyPlanIssueSeverity.Error);
                continue;
            }

            var groundCombined = ground.CombinedWithPositionIds ?? [];
            var mergeDeclared = apronCombined.Contains(ground.Id, StringComparer.OrdinalIgnoreCase)
                || groundCombined.Contains(apron.Id, StringComparer.OrdinalIgnoreCase);
            if (apronCombined.Count != 0
                && !(apronCombined.Count == 1
                    && string.Equals(apronCombined[0], ground.Id, StringComparison.OrdinalIgnoreCase)))
                add("APRON_MERGE_NOT_GROUND_ONLY", apronPath,
                    $"机坪席位 '{apron.Id}' 声明合并时只能并入本机场地面席位 '{ground.Id}'，不能并入其他席位。",
                    FrequencyPlanIssueSeverity.Error);
            if (mergeDeclared
                && !(groundCombined.Count == 1
                    && string.Equals(groundCombined[0], apron.Id, StringComparison.OrdinalIgnoreCase)))
                add("GROUND_MERGE_NOT_APRON_ONLY",
                    $"airports/{airport.Id}/positions/ground/combinedWithPositionIds",
                    $"地面席位 '{ground.Id}' 与机坪席位 '{apron.Id}' 合并时只能声明该机坪席位，不能同时并入其他席位或重复声明。",
                    FrequencyPlanIssueSeverity.Error);
        }
    }

    private static void ValidateCombinedPositionGroups(
        FrequencyPlan plan,
        Action<string, string, string, FrequencyPlanIssueSeverity> add)
    {
        var sourceById = new Dictionary<string, (FrequencyAirport Airport, FrequencyPosition Position)>(
            StringComparer.OrdinalIgnoreCase);
        foreach (var airport in plan.Airports)
        {
            if (airport.Positions is null)
                continue;
            foreach (var position in new[]
                     {
                         airport.Positions.ClearanceDelivery,
                         airport.Positions.Ground,
                         airport.Positions.Apron,
                         airport.Positions.Tower,
                         airport.Positions.Departure,
                         airport.Positions.Approach
                     })
            {
                if (position is not null && !string.IsNullOrWhiteSpace(position.Id))
                    sourceById.TryAdd(position.Id, (airport, position));
            }
        }

        var adjacency = sourceById.Keys.ToDictionary(
            id => id,
            _ => new List<string>(),
            StringComparer.OrdinalIgnoreCase);
        foreach (var (_, position) in sourceById.Values)
        {
            foreach (var combinedId in position.CombinedWithPositionIds)
            {
                if (!sourceById.ContainsKey(combinedId))
                    continue;
                adjacency[position.Id].Add(combinedId);
                adjacency[combinedId].Add(position.Id);
            }
        }

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var startId in adjacency.Keys)
        {
            if (!visited.Add(startId))
                continue;

            var component = new List<string>();
            var queue = new Queue<string>();
            queue.Enqueue(startId);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                component.Add(id);
                foreach (var next in adjacency[id])
                    if (visited.Add(next))
                        queue.Enqueue(next);
            }

            if (component.Count <= 1)
                continue;

            var first = sourceById[component[0]];
            foreach (var id in component)
            {
                var current = sourceById[id];
                if (!string.Equals(current.Airport.Id, first.Airport.Id, StringComparison.OrdinalIgnoreCase))
                    add(
                        "COMBINED_POSITION_AIRPORT_MISMATCH",
                        $"positions/{id}/combinedWithPositionIds",
                        $"合并席位 '{id}' 与组内其他席位不属于同一机场。",
                        FrequencyPlanIssueSeverity.Error);
                if (!current.Position.Enabled)
                    add(
                        "COMBINED_POSITION_DISABLED",
                        $"positions/{id}/combinedWithPositionIds",
                        $"合并席位 '{id}' 必须处于启用状态。",
                        FrequencyPlanIssueSeverity.Error);
                foreach (var otherId in component)
                {
                    if (string.Equals(id, otherId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!current.Position.CombinedWithPositionIds.Contains(otherId, StringComparer.OrdinalIgnoreCase))
                        add(
                            "COMBINED_POSITION_NOT_MUTUAL",
                            $"positions/{id}/combinedWithPositionIds",
                            $"合并席位 '{id}' 未与组内席位 '{otherId}' 互认。",
                            FrequencyPlanIssueSeverity.Error);
                }

                if (current.Position.Frequency.FrequencyMHz != first.Position.Frequency.FrequencyMHz
                    || current.Position.Frequency.SpacingKHz != first.Position.Frequency.SpacingKHz
                    || current.Position.Frequency.RadioUnit != first.Position.Frequency.RadioUnit)
                    add(
                        "COMBINED_POSITION_FREQUENCY_MISMATCH",
                        $"positions/{id}/frequency",
                        $"合并席位 '{id}' 必须与组内其他席位使用相同的频率、间隔和 COM 设备。",
                        FrequencyPlanIssueSeverity.Error);
            }
        }
    }

    private static void ValidateFrequencyReuse(
        FrequencyPlan plan,
        IEnumerable<FrequencyPositionInfo> positions,
        Action<string, string, string, FrequencyPlanIssueSeverity> add)
    {
        var combinedPairs = new HashSet<(string First, string Second)>();
        foreach (var airport in plan.Airports)
        {
            if (airport.Positions is null)
                continue;

            AddCombined(airport.Positions.ClearanceDelivery);
            AddCombined(airport.Positions.Ground);
            AddCombined(airport.Positions.Apron);
            AddCombined(airport.Positions.Tower);
            AddCombined(airport.Positions.Departure);
            AddCombined(airport.Positions.Approach);

            void AddCombined(FrequencyPosition? position)
            {
                if (position is null)
                    return;

                foreach (var combinedId in position.CombinedWithPositionIds)
                    combinedPairs.Add(NormalizePair(position.Id, combinedId));
            }
        }

        var activeAssignments = positions
            .Where(position => position.IsEnabled)
            .Where(position => !(plan.SchemaVersion == 2 && position.IsAccSector))
            .GroupBy(position => (position.RegionId, position.Frequency.FrequencyMHz));

        foreach (var group in activeAssignments.Where(group => group.Count() > 1))
        {
            var members = group.ToList();
            var intentionallyCombined = members.All(first =>
                members.All(second =>
                    string.Equals(first.Id, second.Id, StringComparison.OrdinalIgnoreCase)
                    || combinedPairs.Contains(NormalizePair(first.Id, second.Id))));

            if (intentionallyCombined)
                continue;

            var ids = string.Join(", ", members.Select(position => position.Id));
            foreach (var position in members)
            {
                add(
                    "DUPLICATE_FREQUENCY_IN_REGION",
                    $"positions/{position.Id}/frequency/frequencyMHz",
                    $"管制区域 '{group.Key.RegionId}' 内频率 {group.Key.FrequencyMHz:0.000} MHz 重复分配：{ids}。若为合并席位，请在 combinedWithPositionIds 中明确声明。",
                    FrequencyPlanIssueSeverity.Error);
            }
        }
    }

    private static bool IsValidCitySectorId(string cityId, string sectorId)
    {
        var primaryId = $"ACC-{cityId}";
        if (string.Equals(sectorId, primaryId, StringComparison.OrdinalIgnoreCase))
            return true;

        var prefix = $"{primaryId}-S";
        return sectorId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(sectorId[prefix.Length..], out var index)
            && index >= 2;
    }

    private static void ValidateMultiSectorFrequencies(
        FrequencyCity city,
        IReadOnlyDictionary<string, FrequencyAccSector> sectors,
        Action<string, string, string, FrequencyPlanIssueSeverity> add)
    {
        foreach (var group in city.AccSectors
            .GroupBy(sector => sector.Frequency.FrequencyMHz)
            .Where(group => group.Count() > 1))
        {
            var ids = string.Join(", ", group.Select(sector => sector.Id));
            foreach (var sector in group)
                add(
                    "DUPLICATE_SAME_CITY_ACC_FREQUENCY",
                    $"cities/{city.Id}/accSectors/{sector.Id}/frequency/frequencyMHz",
                    $"同一城市/服务区扇区频率 {group.Key:0.000} MHz 不得重复：{ids}。",
                    FrequencyPlanIssueSeverity.Error);
        }

        foreach (var sector in city.AccSectors)
        {
            foreach (var adjacentId in sector.AdjacentSectorIds)
            {
                if (!sectors.TryGetValue(adjacentId, out var adjacent)
                    || string.Compare(sector.Id, adjacentId, StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                if (sector.Frequency.FrequencyMHz == adjacent.Frequency.FrequencyMHz)
                {
                    add(
                        "DUPLICATE_ADJACENT_ACC_FREQUENCY",
                        $"cities/{city.Id}/accSectors/{sector.Id}/frequency/frequencyMHz",
                        $"相邻扇区 '{sector.Id}' 与 '{adjacent.Id}' 不得使用相同频率 {sector.Frequency.FrequencyMHz:0.000} MHz。",
                        FrequencyPlanIssueSeverity.Error);
                }
            }
        }
    }

    private static (string First, string Second) NormalizePair(string first, string second)
    {
        var normalizedFirst = first.ToUpperInvariant();
        var normalizedSecond = second.ToUpperInvariant();
        return string.CompareOrdinal(normalizedFirst, normalizedSecond) <= 0
            ? (normalizedFirst, normalizedSecond)
            : (normalizedSecond, normalizedFirst);
    }
}
