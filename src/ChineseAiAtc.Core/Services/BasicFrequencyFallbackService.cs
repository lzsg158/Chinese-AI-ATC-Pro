using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Phase 1A offline basic fallback. It fills only missing airport seats,
/// frequencies, centers, or handoff edges from a deterministic, project-authored
/// generic pool. Complete formal plan values stay on the existing formal path.
/// This service is read-only, never scans MSFS, never uses the network, and
/// never touches COM radios, Bridge, or third-party aircraft data.
/// </summary>
public static class BasicFrequencyFallbackService
{
    public const string FormalPlanSource = "正式计划";
    public const string BasicFallbackSource = "基础兜底";
    public const string DegradedSource = "降级";
    public const string FallbackOrigin = "project-authored-fictional";
    public const string FallbackFrequencyNote =
        "project-authored-fictional 基础兜底通用频率池（非真实频率）";

    private static readonly BasicFallbackPoolRole[] PoolArray =
    [
        new(AtcStation.ClearanceDelivery, "DEL", "BASIC-FALLBACK-DEL",
            "基础兜底放行", 126.500m, 25m, RadioUnit.COM1, FallbackOrigin),
        new(AtcStation.Apron, "APRON", "BASIC-FALLBACK-APRON",
            "基础兜底机坪", 126.600m, 25m, RadioUnit.COM1, FallbackOrigin),
        new(AtcStation.Ground, "GND", "BASIC-FALLBACK-GND",
            "基础兜底地面", 126.700m, 25m, RadioUnit.COM1, FallbackOrigin),
        new(AtcStation.Tower, "TWR", "BASIC-FALLBACK-TWR",
            "基础兜底塔台", 126.800m, 25m, RadioUnit.COM1, FallbackOrigin),
        new(AtcStation.Departure, "DEP", "BASIC-FALLBACK-DEP",
            "基础兜底离场", 126.900m, 25m, RadioUnit.COM1, FallbackOrigin),
        new(AtcStation.Approach, "APP", "BASIC-FALLBACK-APP",
            "基础兜底进近", 127.000m, 25m, RadioUnit.COM1, FallbackOrigin),
        new(AtcStation.Center, "CTR", "BASIC-FALLBACK-CTR",
            "基础兜底区调", 127.100m, 25m, RadioUnit.COM1, FallbackOrigin)
    ];

    public static IReadOnlyList<BasicFallbackPoolRole> Pool { get; } =
        Array.AsReadOnly(PoolArray);

    /// <summary>
    /// Resolve one airport/center seat. If the formal plan has an enabled seat
    /// with a usable frequency, it is returned unchanged on the formal path;
    /// otherwise the project-authored fallback role is returned with an explicit
    /// source and issue code.
    /// </summary>
    public static BasicFallbackPositionResult ResolvePosition(
        FrequencyPlan? plan,
        string? airportRecordId,
        AtcStation station) =>
        ResolvePositionCore(plan, airportRecordId, station).Result;

    /// <summary>
    /// Resolve an ordered departure or arrival handoff chain. Missing seats,
    /// frequencies, centers, and handoff routes are filled independently so a
    /// caller is never blocked. A complete formal chain remains on the formal
    /// path and reports <see cref="BasicFallbackResolutionStatus.FormalPlan"/>.
    /// </summary>
    public static BasicFallbackChainResult ResolveOrderedChain(
        FrequencyPlan? plan,
        string? airportRecordId,
        bool arrival = false)
    {
        var stations = arrival
            ? new[]
            {
                AtcStation.Center,
                AtcStation.Approach,
                AtcStation.Tower,
                AtcStation.Ground,
                AtcStation.Apron
            }
            : new[]
            {
                AtcStation.ClearanceDelivery,
                AtcStation.Apron,
                AtcStation.Ground,
                AtcStation.Tower,
                AtcStation.Departure,
                AtcStation.Center
            };

        var outcomes = new List<(BasicFallbackPositionResult Result, bool IsDegraded)>();
        foreach (var station in stations)
            outcomes.Add(ResolvePositionCore(plan, airportRecordId, station));

        var positions = outcomes.Select(item => item.Result).ToList();
        var handoffs = new List<BasicFallbackHandoffResult>();
        var issues = new List<string>();

        foreach (var outcome in outcomes)
        {
            if (outcome.Result.IssueCode is not null)
                AddIssue(issues, outcome.Result.IssueCode, outcome.Result.Reason);
        }

        for (var index = 0; index < positions.Count - 1; index++)
        {
            var from = positions[index];
            var to = positions[index + 1];
            var formalEdge = !from.UsedFallback
                && !to.UsedFallback
                && plan is not null
                && HasFormalRoute(plan, from.PositionId, to.PositionId);

            if (formalEdge)
            {
                handoffs.Add(new BasicFallbackHandoffResult(
                    from.PositionId,
                    to.PositionId,
                    false,
                    FormalPlanSource,
                    null,
                    null));
                continue;
            }

            var issueCode = from.UsedFallback || to.UsedFallback
                ? "HANDOFF_ENDPOINT_FALLBACK"
                : "HANDOFF_ROUTE_MISSING";
            var reason = issueCode == "HANDOFF_ROUTE_MISSING"
                ? $"正式计划缺少交接路线 {from.PositionId}->{to.PositionId}，已使用基础兜底有序默认链。"
                : $"交接端点 {from.PositionId}->{to.PositionId} 使用基础兜底，交接路线相应使用基础兜底。";
            handoffs.Add(new BasicFallbackHandoffResult(
                from.PositionId,
                to.PositionId,
                true,
                BasicFallbackSource,
                issueCode,
                reason));
            AddIssue(issues, issueCode, reason);
        }

        var degraded = outcomes.Any(item => item.IsDegraded);
        var usedFallback = positions.Any(item => item.UsedFallback)
            || handoffs.Any(item => item.UsedFallback);
        var status = degraded
            ? BasicFallbackResolutionStatus.Degraded
            : usedFallback
                ? BasicFallbackResolutionStatus.BasicFallback
                : BasicFallbackResolutionStatus.FormalPlan;
        var source = status == BasicFallbackResolutionStatus.FormalPlan
            ? FormalPlanSource
            : BasicFallbackSource;

        return new BasicFallbackChainResult(
            status,
            source,
            airportRecordId,
            positions.ToArray(),
            handoffs.ToArray(),
            issues.ToArray());
    }

    private static (BasicFallbackPositionResult Result, bool IsDegraded) ResolvePositionCore(
        FrequencyPlan? plan,
        string? airportRecordId,
        AtcStation station)
    {
        var role = FindRole(station);
        if (role is null)
        {
            var unsupported = new BasicFallbackPositionResult(
                BasicFallbackResolutionStatus.Degraded,
                DegradedSource,
                station,
                string.Empty,
                string.Empty,
                station.ToString(),
                new FrequencyAssignment { Enabled = false },
                false,
                "UNSUPPORTED_STATION",
                $"席位 '{station}' 不在基础兜底角色池中，未伪造席位或频率。");
            return (unsupported, true);
        }

        if (plan is null)
        {
            return (FallbackPosition(
                station,
                role,
                string.Empty,
                BasicFallbackResolutionStatus.Degraded,
                "PLAN_MISSING",
                "缺少正式频率计划，已使用项目原创基础兜底通用角色池与频率池。"), true);
        }

        var airport = FindAirport(plan, airportRecordId);
        if (airport is null)
        {
            return (FallbackPosition(
                station,
                role,
                string.Empty,
                BasicFallbackResolutionStatus.Degraded,
                "AIRPORT_NOT_FOUND",
                $"机场 '{airportRecordId}' 不在正式频率计划中，已使用基础兜底；不依赖 MSFS 映射或扫描。"), true);
        }

        if (station == AtcStation.Center)
            return ResolveCenter(plan, airport, role);

        var position = GetAirportPosition(airport, station);
        if (position is null)
        {
            return (FallbackPosition(
                station,
                role,
                string.Empty,
                BasicFallbackResolutionStatus.BasicFallback,
                "AIRPORT_POSITION_MISSING",
                $"机场 '{airportRecordId}' 缺少 {station} 专属席位，已使用基础兜底。"), false);
        }

        if (!position.Enabled)
        {
            return (FallbackPosition(
                station,
                role,
                position.Id,
                BasicFallbackResolutionStatus.BasicFallback,
                "AIRPORT_POSITION_DISABLED",
                $"机场 '{airportRecordId}' 的 {station} 专属席位未启用，已使用基础兜底。"), false);
        }

        if (!IsUsableFrequency(position.Frequency))
        {
            return (FallbackPosition(
                station,
                role,
                position.Id,
                BasicFallbackResolutionStatus.BasicFallback,
                "AIRPORT_FREQUENCY_UNAVAILABLE",
                $"机场 '{airportRecordId}' 的 {station} 频率不可用，已使用基础兜底。"), false);
        }

        var displayName = string.IsNullOrWhiteSpace(position.DisplayName)
            ? role.DisplayName
            : position.DisplayName;
        return (new BasicFallbackPositionResult(
            BasicFallbackResolutionStatus.FormalPlan,
            FormalPlanSource,
            station,
            position.Id,
            position.Id,
            displayName,
            CloneFrequency(position.Frequency),
            false,
            null,
            null), false);
    }

    private static (BasicFallbackPositionResult Result, bool IsDegraded) ResolveCenter(
        FrequencyPlan plan,
        FrequencyAirport airport,
        BasicFallbackPoolRole role)
    {
        if (string.IsNullOrWhiteSpace(airport.CityId))
        {
            return (FallbackPosition(
                AtcStation.Center,
                role,
                string.Empty,
                BasicFallbackResolutionStatus.Degraded,
                "AIRPORT_CITY_MISSING",
                $"机场 '{airport.AirportRecordId ?? airport.Id}' 未关联城市/服务区，已使用基础兜底区调。"), true);
        }

        var city = plan.Cities.FirstOrDefault(item =>
            string.Equals(item.Id, airport.CityId, StringComparison.Ordinal));
        if (city is null)
        {
            return (FallbackPosition(
                AtcStation.Center,
                role,
                string.Empty,
                BasicFallbackResolutionStatus.Degraded,
                "AIRPORT_CITY_MISSING",
                $"机场 '{airport.AirportRecordId ?? airport.Id}' 的城市/服务区 '{airport.CityId}' 不在正式计划中，已使用基础兜底区调。"), true);
        }

        var sectors = city.AccSectors ?? new List<FrequencyAccSector>();
        var usableSectors = sectors
            .Where(sector => sector.Enabled && IsUsableFrequency(sector.Frequency))
            .OrderBy(sector => sector.Id, StringComparer.Ordinal)
            .ToList();
        var primaryId = $"ACC-{city.Id}";
        var primary = sectors.FirstOrDefault(sector =>
            string.Equals(sector.Id, primaryId, StringComparison.OrdinalIgnoreCase));
        if (primary is not null)
        {
            var isPrimaryUsable = primary.Enabled && IsUsableFrequency(primary.Frequency);
            if (isPrimaryUsable)
            {
                var primaryDisplayName = string.IsNullOrWhiteSpace(primary.Name)
                    ? role.DisplayName
                    : primary.Name;
                var primaryReason = sectors.Count > 1
                    ? $"多扇区城市采用默认主扇区 {primary.Id}（默认主扇区，未确定具体扇区）。"
                    : null;
                return (new BasicFallbackPositionResult(
                    BasicFallbackResolutionStatus.FormalPlan,
                    FormalPlanSource,
                    AtcStation.Center,
                    primary.Id,
                    primary.Id,
                    primaryDisplayName,
                    CloneFrequency(primary.Frequency),
                    false,
                    null,
                    primaryReason), false);
            }

            var primaryIssueCode = primary.Enabled
                ? "AIRPORT_CENTER_UNAVAILABLE"
                : "AIRPORT_CENTER_MISSING";
            var reasonText = primary.Enabled
                ? $"城市/服务区 '{city.Id}' 的主扇区 '{primary.Id}' 频率不可用，已使用基础兜底区调（默认主扇区，未确定具体扇区；不自动改用其他扇区）。"
                : $"城市/服务区 '{city.Id}' 的主扇区 '{primary.Id}' 已禁用，已使用基础兜底区调（默认主扇区，未确定具体扇区；不自动改用其他扇区）。";
            return (FallbackPosition(
                AtcStation.Center,
                role,
                primary.Id,
                BasicFallbackResolutionStatus.BasicFallback,
                primaryIssueCode,
                reasonText), false);
        }

        if (usableSectors.Count == 0)
        {
            var issueCode = sectors.Any(sector => sector.Enabled)
                ? "AIRPORT_CENTER_UNAVAILABLE"
                : "AIRPORT_CENTER_MISSING";
            var reason = issueCode == "AIRPORT_CENTER_MISSING"
                ? $"城市/服务区 '{city.Id}' 缺少可用区调席位，已使用基础兜底区调。"
                : $"城市/服务区 '{city.Id}' 的区调席位或频率不可用，已使用基础兜底区调。";
            return (FallbackPosition(
                AtcStation.Center,
                role,
                sectors.FirstOrDefault()?.Id ?? string.Empty,
                BasicFallbackResolutionStatus.BasicFallback,
                issueCode,
                reason), false);
        }

        if (usableSectors.Count > 1)
        {
            return (FallbackPosition(
                AtcStation.Center,
                role,
                string.Empty,
                BasicFallbackResolutionStatus.BasicFallback,
                "AIRPORT_CENTER_AMBIGUOUS",
                $"城市/服务区 '{city.Id}' 存在多个可用区调席位，未猜测责任席，已使用基础兜底区调。"), false);
        }

        var sector = usableSectors[0];
        var displayName = string.IsNullOrWhiteSpace(sector.Name)
            ? role.DisplayName
            : sector.Name;
        return (new BasicFallbackPositionResult(
            BasicFallbackResolutionStatus.FormalPlan,
            FormalPlanSource,
            AtcStation.Center,
            sector.Id,
            sector.Id,
            displayName,
            CloneFrequency(sector.Frequency),
            false,
            null,
            null), false);
    }

    private static BasicFallbackPositionResult FallbackPosition(
        AtcStation station,
        BasicFallbackPoolRole role,
        string requestedPositionId,
        BasicFallbackResolutionStatus status,
        string issueCode,
        string reason) =>
        new(
            status,
            BasicFallbackSource,
            station,
            requestedPositionId,
            role.PositionId,
            role.DisplayName,
            new FrequencyAssignment
            {
                FrequencyMHz = role.FrequencyMHz,
                SpacingKHz = role.SpacingKHz,
                Enabled = true,
                RadioUnit = role.RadioUnit,
                Notes = FallbackFrequencyNote
            },
            true,
            issueCode,
            reason);

    private static BasicFallbackPoolRole? FindRole(AtcStation station)
    {
        foreach (var role in PoolArray)
        {
            if (role.Station == station)
                return role;
        }

        return null;
    }

    private static FrequencyAirport? FindAirport(FrequencyPlan plan, string? airportRecordId)
    {
        if (string.IsNullOrWhiteSpace(airportRecordId))
            return null;

        return plan.Airports.FirstOrDefault(airport =>
                   string.Equals(airport.AirportRecordId, airportRecordId, StringComparison.Ordinal))
               ?? plan.Airports.FirstOrDefault(airport =>
                   string.Equals(airport.Id, airportRecordId, StringComparison.Ordinal));
    }

    private static FrequencyPosition? GetAirportPosition(
        FrequencyAirport airport,
        AtcStation station) =>
        station switch
        {
            AtcStation.ClearanceDelivery => airport.Positions.ClearanceDelivery,
            AtcStation.Apron => airport.Positions.Apron,
            AtcStation.Ground => airport.Positions.Ground,
            AtcStation.Tower => airport.Positions.Tower,
            AtcStation.Departure => airport.Positions.Departure,
            AtcStation.Approach => airport.Positions.Approach,
            _ => null
        };

    private static bool IsUsableFrequency(FrequencyAssignment? frequency) =>
        frequency is not null
        && frequency.Enabled
        && frequency.FrequencyMHz >= 118m
        && frequency.FrequencyMHz <= 136.990m
        && frequency.SpacingKHz > 0m;

    private static FrequencyAssignment CloneFrequency(FrequencyAssignment frequency) =>
        new()
        {
            FrequencyMHz = frequency.FrequencyMHz,
            SpacingKHz = frequency.SpacingKHz,
            Enabled = frequency.Enabled,
            RadioUnit = frequency.RadioUnit,
            Notes = frequency.Notes
        };

    private static bool HasFormalRoute(FrequencyPlan plan, string fromPositionId, string toPositionId) =>
        plan.HandoffRoutes.Any(route =>
            string.Equals(route.FromPositionId, fromPositionId, StringComparison.Ordinal)
            && string.Equals(route.ToPositionId, toPositionId, StringComparison.Ordinal));

    private static void AddIssue(List<string> issues, string? code, string? reason)
    {
        if (string.IsNullOrWhiteSpace(code))
            return;

        var message = string.IsNullOrWhiteSpace(reason)
            ? code
            : $"{code}: {reason}";
        if (!issues.Contains(message, StringComparer.Ordinal))
            issues.Add(message);
    }
}
