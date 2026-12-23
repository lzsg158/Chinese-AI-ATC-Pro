using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R17.04 offline sub-scope: resolve one already-parsed route, leg by leg,
/// against the formal project frequency plan (schema v2 / plan 0.4.0).
/// The caller supplies the responsible position for every enroute leg;
/// this resolver never guesses a route, a nearest city or a first match,
/// and never touches a real COM radio or MSFS. Frequencies, airport /
/// terminal / ACC positions, APRON+GND combined groups and handoff edges
/// all come from the formal plan itself.
/// </summary>
public sealed record FormalRouteSegmentClaim(int LegIndex, string? PositionId);

public enum FormalRouteSegmentKind
{
    AirportDeparture,
    Enroute,
    AirportArrival
}

/// <summary>One blocking problem. Code is stable; Reason is human-readable Chinese.</summary>
public sealed record FormalRouteIssue(
    string Code,
    int? LegIndex,
    string? PositionId,
    string Reason);

public sealed record ResolvedFormalRouteSegment(
    FormalRouteSegmentKind Kind,
    int? LegIndex,
    string PositionId,
    string DisplayName,
    AtcStation Station,
    string? AirportRecordId,
    string CityId,
    decimal FrequencyMHz,
    decimal SpacingKHz,
    RadioUnit? RadioUnit,
    bool IsCombinedPosition,
    IReadOnlyList<string> CombinedWithPositionIds,
    bool RequiresRetuneFromPrevious);

public sealed record FormalRouteHandoff(
    string FromPositionId,
    string ToPositionId,
    string? HandoffRouteId,
    bool RequiresRetune,
    bool IsCombinedApronGroundHandoff);

public sealed record FormalRouteResolution(
    bool IsReady,
    string PlanId,
    string PlanVersion,
    string RouteKey,
    IReadOnlyList<ResolvedFormalRouteSegment> Segments,
    IReadOnlyList<FormalRouteHandoff> Handoffs,
    IReadOnlyList<FormalRouteIssue> Issues);

public static class FormalFrequencyRouteResolver
{
    public const string FormalPlanVersion = "0.4.0";
    public const int FormalSchemaVersion = 2;
    private const string FictionalOrigin = "project-authored-fictional";

    private sealed record PositionEntry(
        string Id,
        string DisplayName,
        AtcStation Station,
        string? AirportRecordId,
        string CityId,
        FrequencyAssignment Frequency,
        bool Enabled,
        IReadOnlyList<string> CombinedWithPositionIds);

    public static FormalRouteResolution Resolve(
        FrequencyPlan? plan,
        RoutePlan? route,
        IReadOnlyList<FormalRouteSegmentClaim?>? claims,
        IReadOnlySet<(string FromPositionId, string ToPositionId)>? routeDerivedAccHandoffs = null)
    {
        var issues = new List<FormalRouteIssue>();
        void Issue(string code, int? leg, string? positionId, string reason) =>
            issues.Add(new FormalRouteIssue(code, leg, positionId, reason));

        var routeKey = RouteCoverageValidator.GetRouteKey(route);
        FormalRouteResolution Blocked() => new(
            false,
            plan?.PlanId ?? string.Empty,
            plan?.PlanVersion ?? string.Empty,
            routeKey,
            Array.Empty<ResolvedFormalRouteSegment>(),
            Array.Empty<FormalRouteHandoff>(),
            issues.AsReadOnly());

        if (plan is null)
        {
            Issue("PLAN_REQUIRED", null, null, "缺少正式频率计划，不能解析路线责任席。");
            return Blocked();
        }
        if (plan.SchemaVersion != FormalSchemaVersion)
            Issue("PLAN_SCHEMA_MISMATCH", null, null,
                $"正式频率计划须为 schemaVersion={FormalSchemaVersion}，实际为 {plan.SchemaVersion}。");
        if (!string.Equals(plan.PlanVersion, FormalPlanVersion, StringComparison.Ordinal))
            Issue("PLAN_VERSION_MISMATCH", null, null,
                $"正式频率计划须为 planVersion={FormalPlanVersion}，实际为 '{plan.PlanVersion}'，不按其他版本解析。");
        if (!string.Equals(plan.Origin, FictionalOrigin, StringComparison.Ordinal))
            Issue("PLAN_ORIGIN_INVALID", null, null, "频率计划未标记为项目原创模拟数据，拒绝使用。");

        // Structural nulls must be reported, never crash the resolver or the
        // plan validator (which assumes populated collections).
        var structural = CollectStructuralIssues(plan);
        foreach (var path in structural)
            Issue("PLAN_STRUCTURE_INVALID", null, null, $"正式频率计划结构不完整：{path} 为空。");
        if (structural.Count != 0)
            return Blocked();

        var validation = new FrequencyPlanValidator().Validate(plan);
        foreach (var item in validation.Issues)
            Issue(
                item.Severity == FrequencyPlanIssueSeverity.Error
                    ? "PLAN_INVALID"
                    : "PLAN_VALIDATION_WARNING",
                null, null,
                $"正式频率计划校验{(item.Severity == FrequencyPlanIssueSeverity.Error ? "错误" : "警告")} " +
                $"{item.Code}（{item.Path}）：{item.Message}");

        if (route is null || routeKey.Length == 0)
        {
            Issue("INVALID_ROUTE", null, null,
                "路线缺少有效的起降机场、导航版本或有序航段，或航段不连续。");
            return Blocked();
        }
        if (claims is null)
        {
            Issue("CLAIMS_REQUIRED", null, null, "缺少逐段责任席声明，不能猜测每段由谁负责。");
            return Blocked();
        }

        // ---- Indexes over the formal plan (duplicates are conflicts) ----
        var cities = new Dictionary<string, FrequencyCity>(StringComparer.Ordinal);
        foreach (var city in plan.Cities)
        {
            if (!cities.TryAdd(city.Id, city))
                Issue("DUPLICATE_CITY", null, null, $"城市/服务区 '{city.Id}' 在正式计划中重复。");
        }

        var airportsByRecordId = new Dictionary<string, FrequencyAirport>(StringComparer.Ordinal);
        foreach (var airport in plan.Airports)
        {
            if (string.IsNullOrWhiteSpace(airport.AirportRecordId))
                continue; // validator already reported it
            if (!airportsByRecordId.TryAdd(airport.AirportRecordId, airport))
                Issue("AMBIGUOUS_AIRPORT", null, null,
                    $"机场目录 ID '{airport.AirportRecordId}' 在正式计划中重复，不能取第一条。");
        }

        var positions = new Dictionary<string, PositionEntry>(StringComparer.Ordinal);
        void AddPosition(PositionEntry entry)
        {
            if (string.IsNullOrWhiteSpace(entry.Id))
                return; // validator already reported it
            if (!positions.TryAdd(entry.Id, entry))
                Issue("DUPLICATE_POSITION", null, entry.Id,
                    $"席位 '{entry.Id}' 在正式计划中重复，责任席不唯一。");
        }

        foreach (var airport in plan.Airports)
        {
            void AddAirportPosition(FrequencyPosition? position, AtcStation station)
            {
                if (position is null)
                    return;
                AddPosition(new PositionEntry(
                    position.Id, position.DisplayName, station,
                    airport.AirportRecordId, airport.CityId,
                    position.Frequency, position.Enabled,
                    position.CombinedWithPositionIds.AsReadOnly()));
            }

            AddAirportPosition(airport.Positions.ClearanceDelivery, AtcStation.ClearanceDelivery);
            AddAirportPosition(airport.Positions.Apron, AtcStation.Apron);
            AddAirportPosition(airport.Positions.Ground, AtcStation.Ground);
            AddAirportPosition(airport.Positions.Tower, AtcStation.Tower);
            AddAirportPosition(airport.Positions.Departure, AtcStation.Departure);
            AddAirportPosition(airport.Positions.Approach, AtcStation.Approach);
        }
        foreach (var city in plan.Cities)
        {
            foreach (var sector in city.AccSectors)
            {
                AddPosition(new PositionEntry(
                    sector.Id, sector.Name, AtcStation.Center,
                    null, city.Id, sector.Frequency, sector.Enabled,
                    Array.Empty<string>()));
            }
        }

        var edges = new Dictionary<(string From, string To), List<FrequencyHandoffRoute>>();
        foreach (var edge in plan.HandoffRoutes)
        {
            var key = (edge.FromPositionId, edge.ToPositionId);
            if (!edges.TryGetValue(key, out var list))
                edges[key] = list = new List<FrequencyHandoffRoute>();
            list.Add(edge);
        }

        // ---- Airport chains from the formal plan ----
        FrequencyAirport? FindAirport(string recordId, string role)
        {
            if (airportsByRecordId.TryGetValue(recordId, out var airport))
                return airport;
            Issue("UNKNOWN_AIRPORT", null, null,
                $"{role}机场 '{recordId}' 不在正式频率计划 0.4.0 中（按 airportRecordId 精确匹配，不猜测）。");
            return null;
        }

        var origin = FindAirport(route.OriginAirportId, "起飞");
        var destination = FindAirport(route.DestinationAirportId, "降落");

        PositionEntry? AirportSeat(FrequencyAirport? airport, AtcStation station, string role)
        {
            if (airport is null)
                return null;
            var position = station switch
            {
                AtcStation.ClearanceDelivery => airport.Positions.ClearanceDelivery,
                AtcStation.Apron => airport.Positions.Apron,
                AtcStation.Ground => airport.Positions.Ground,
                AtcStation.Tower => airport.Positions.Tower,
                AtcStation.Departure => airport.Positions.Departure,
                AtcStation.Approach => airport.Positions.Approach,
                _ => null
            };
            if (position is null || !positions.TryGetValue(position.Id, out var entry))
            {
                Issue("MISSING_AIRPORT_POSITION", null, position?.Id,
                    $"{role}机场 '{airport.AirportRecordId}' 缺少 {station} 席位，机场交接链缺段。");
                return null;
            }
            return entry;
        }

        var departureChain = new[]
        {
            AirportSeat(origin, AtcStation.ClearanceDelivery, "起飞"),
            AirportSeat(origin, AtcStation.Apron, "起飞"),
            AirportSeat(origin, AtcStation.Ground, "起飞"),
            AirportSeat(origin, AtcStation.Tower, "起飞"),
            AirportSeat(origin, AtcStation.Departure, "起飞")
        };
        var arrivalChain = new[]
        {
            AirportSeat(destination, AtcStation.Approach, "降落"),
            AirportSeat(destination, AtcStation.Tower, "降落"),
            AirportSeat(destination, AtcStation.Ground, "降落"),
            AirportSeat(destination, AtcStation.Apron, "降落")
        };

        // Caller-supplied terminal ids, when present, must agree with the plan.
        var departureSeat = departureChain[^1];
        var arrivalSeat = arrivalChain[0];
        if (route.DeparturePositionId is not null && departureSeat is not null &&
            !string.Equals(route.DeparturePositionId, departureSeat.Id, StringComparison.Ordinal))
            Issue("TERMINAL_MISMATCH", null, route.DeparturePositionId,
                $"路线声明的离场席 '{route.DeparturePositionId}' 与正式计划中起飞机场离场席 '{departureSeat.Id}' 冲突。");
        if (route.ApproachPositionId is not null && arrivalSeat is not null &&
            !string.Equals(route.ApproachPositionId, arrivalSeat.Id, StringComparison.Ordinal))
            Issue("TERMINAL_MISMATCH", null, route.ApproachPositionId,
                $"路线声明的进近席 '{route.ApproachPositionId}' 与正式计划中降落机场进近席 '{arrivalSeat.Id}' 冲突。");

        // Terminal seats must be referenced by their city/service node.
        void CheckTerminalReference(FrequencyAirport? airport, PositionEntry? seat, string role)
        {
            if (airport is null || seat is null)
                return;
            if (!cities.TryGetValue(airport.CityId, out var city))
            {
                Issue("UNKNOWN_CITY", null, seat.Id,
                    $"{role}机场 '{airport.AirportRecordId}' 的城市/服务区 '{airport.CityId}' 不在正式计划中。");
                return;
            }
            if (!city.TerminalPositionIds.Contains(seat.Id, StringComparer.Ordinal))
                Issue("TERMINAL_REFERENCE_MISSING", null, seat.Id,
                    $"城市/服务区 '{city.Id}' 的 terminalPositionIds 未引用{role}终端席 '{seat.Id}'。");
        }
        CheckTerminalReference(origin, departureSeat, "离场");
        CheckTerminalReference(destination, arrivalSeat, "进近");

        // APRON/GND combined group: mutual, same frequency/spacing/radio.
        void CheckCombinedPair(PositionEntry? apron, PositionEntry? ground, string role)
        {
            if (apron is null || ground is null)
                return;
            var mutual = apron.CombinedWithPositionIds.Contains(ground.Id, StringComparer.Ordinal)
                && ground.CombinedWithPositionIds.Contains(apron.Id, StringComparer.Ordinal);
            var sameChannel = apron.Frequency.FrequencyMHz == ground.Frequency.FrequencyMHz
                && apron.Frequency.SpacingKHz == ground.Frequency.SpacingKHz
                && apron.Frequency.RadioUnit == ground.Frequency.RadioUnit;
            if (!mutual || !sameChannel)
                Issue("COMBINED_POSITION_CONFLICT", null, apron.Id,
                    $"{role}机场 APRON '{apron.Id}' 与 GND '{ground.Id}' 并席声明冲突：" +
                    $"双向互认={mutual}，同频/同间隔/同电台={sameChannel}。");
        }
        CheckCombinedPair(departureChain[1], departureChain[2], "起飞");
        CheckCombinedPair(arrivalChain[3], arrivalChain[2], "降落");

        // ---- Per-leg responsible positions ----
        var legCount = route.Legs.Count;
        var claimed = new PositionEntry?[legCount];
        var claimSeen = new bool[legCount];
        foreach (var claim in claims)
        {
            if (claim is null)
            {
                Issue("INVALID_CLAIM", null, null, "逐段责任席声明中存在空记录。");
                continue;
            }
            if (claim.LegIndex < 0 || claim.LegIndex >= legCount)
            {
                Issue("OUT_OF_RANGE", claim.LegIndex, claim.PositionId,
                    $"航段编号 {claim.LegIndex} 超出路线航段范围 0..{legCount - 1}。");
                continue;
            }
            if (claimSeen[claim.LegIndex])
            {
                Issue("DUPLICATE_CLAIM", claim.LegIndex, claim.PositionId,
                    $"航段 {claim.LegIndex} 有多条责任席声明，责任席冲突，不能取第一条。");
                continue;
            }
            claimSeen[claim.LegIndex] = true;
            if (string.IsNullOrWhiteSpace(claim.PositionId))
            {
                Issue("UNKNOWN_POSITION", claim.LegIndex, claim.PositionId,
                    $"航段 {claim.LegIndex} 未声明责任席。");
                continue;
            }
            if (!positions.TryGetValue(claim.PositionId, out var entry))
            {
                Issue("UNKNOWN_POSITION", claim.LegIndex, claim.PositionId,
                    $"航段 {claim.LegIndex} 的责任席 '{claim.PositionId}' 不在正式频率计划 0.4.0 中，未知责任席。");
                continue;
            }
            if (entry.Station != AtcStation.Center)
            {
                Issue("WRONG_STATION_KIND", claim.LegIndex, claim.PositionId,
                    $"航段 {claim.LegIndex} 的责任席 '{claim.PositionId}' 是 {entry.Station} 席位，" +
                    "航路航段责任席必须是 ACC 区调席；机场/终端席由正式计划的机场链提供。");
                continue;
            }
            claimed[claim.LegIndex] = entry;
        }
        for (var i = 0; i < legCount; i++)
        {
            if (!claimSeen[i])
                Issue("MISSING_SEGMENT", i, null,
                    $"航段 {i}（{route.Legs[i].FromFixId}→{route.Legs[i].ToFixId}）没有责任席声明，路线缺段。");
        }

        // ---- Assemble the full chain and validate every seat + handoff ----
        var chain = new List<(FormalRouteSegmentKind Kind, int? LegIndex, PositionEntry Entry)>();
        foreach (var seat in departureChain)
            if (seat is not null)
                chain.Add((FormalRouteSegmentKind.AirportDeparture, null, seat));
        for (var i = 0; i < legCount; i++)
            if (claimed[i] is not null)
                chain.Add((FormalRouteSegmentKind.Enroute, i, claimed[i]!));
        foreach (var seat in arrivalChain)
            if (seat is not null)
                chain.Add((FormalRouteSegmentKind.AirportArrival, null, seat));

        foreach (var (kind, legIndex, entry) in chain)
        {
            if (!entry.Enabled || !entry.Frequency.Enabled)
                Issue("POSITION_DISABLED", legIndex, entry.Id,
                    $"责任席 '{entry.Id}' 或其频率在正式计划中未启用，不能承担{(kind == FormalRouteSegmentKind.Enroute ? $"航段 {legIndex}" : "机场链")}管制。");
            if (!FrequencyPlanValidator.IsValidFrequencyAssignment(entry.Frequency, out var error))
                Issue("FREQUENCY_INVALID", legIndex, entry.Id,
                    $"责任席 '{entry.Id}' 的正式计划频率无效：{error}");
        }

        var handoffs = new List<FormalRouteHandoff>();
        var segments = new List<ResolvedFormalRouteSegment>();
        for (var i = 0; i < chain.Count; i++)
        {
            var (kind, legIndex, entry) = chain[i];
            var requiresRetune = false;
            if (i > 0)
            {
                var previous = chain[i - 1].Entry;
                var combinedPair =
                    previous.CombinedWithPositionIds.Contains(entry.Id, StringComparer.Ordinal)
                    && entry.CombinedWithPositionIds.Contains(previous.Id, StringComparer.Ordinal);
                var sameChannel = previous.Frequency.FrequencyMHz == entry.Frequency.FrequencyMHz
                    && previous.Frequency.SpacingKHz == entry.Frequency.SpacingKHz
                    && previous.Frequency.RadioUnit == entry.Frequency.RadioUnit;
                requiresRetune = !sameChannel;

                if (previous.Id == entry.Id)
                {
                    // Same responsible seat across adjacent legs: no handoff,
                    // no retune; the legs stay separate segments.
                }
                else
                {
                    if (sameChannel && !combinedPair)
                        Issue("FREQUENCY_CONFLICT", legIndex, entry.Id,
                            $"相邻责任席 '{previous.Id}' 与 '{entry.Id}' 使用同一频率 " +
                            $"{entry.Frequency.FrequencyMHz:0.000} MHz 却不是并席组，交接频道冲突。");
                    if (!edges.TryGetValue((previous.Id, entry.Id), out var matched))
                    {
                        // R17.04: ACC→ACC adjacency proven by the flight-plan
                        // waypoint sequence itself (caller-validated) is a
                        // route-derived handoff; the hub-spoke plan edges are
                        // not the only lawful enroute chain. Airport/terminal
                        // transitions never qualify.
                        if (previous.Station == AtcStation.Center
                            && entry.Station == AtcStation.Center
                            && routeDerivedAccHandoffs is not null
                            && routeDerivedAccHandoffs.Contains((previous.Id, entry.Id)))
                            handoffs.Add(new FormalRouteHandoff(
                                previous.Id, entry.Id, null, requiresRetune, false));
                        else
                            Issue("MISSING_HANDOFF_EDGE", legIndex, entry.Id,
                                $"正式计划中缺少交接路线 '{previous.Id}' → '{entry.Id}'，该交接无依据，不猜测替代席位。");
                    }
                    else if (matched.Count > 1)
                        Issue("AMBIGUOUS_HANDOFF_EDGE", legIndex, entry.Id,
                            $"正式计划中交接路线 '{previous.Id}' → '{entry.Id}' 有 {matched.Count} 条，交接冲突。");
                    else
                        handoffs.Add(new FormalRouteHandoff(
                            previous.Id, entry.Id, matched[0].Id,
                            requiresRetune, combinedPair));
                }
            }

            segments.Add(new ResolvedFormalRouteSegment(
                kind, legIndex, entry.Id, entry.DisplayName, entry.Station,
                entry.AirportRecordId, entry.CityId,
                entry.Frequency.FrequencyMHz, entry.Frequency.SpacingKHz,
                entry.Frequency.RadioUnit,
                entry.CombinedWithPositionIds.Count > 0,
                entry.CombinedWithPositionIds,
                requiresRetune));
        }

        if (issues.Count != 0)
            return Blocked();

        return new FormalRouteResolution(
            true, plan.PlanId, plan.PlanVersion, routeKey,
            segments.AsReadOnly(), handoffs.AsReadOnly(),
            Array.Empty<FormalRouteIssue>());
    }

    private static List<string> CollectStructuralIssues(FrequencyPlan plan)
    {
        var paths = new List<string>();
        void CheckList<T>(IReadOnlyList<T>? list, string path)
        {
            if (list is null)
            {
                paths.Add(path);
                return;
            }
            for (var i = 0; i < list.Count; i++)
                if (list[i] is null)
                    paths.Add($"{path}[{i}]");
        }

        CheckList(plan.Regions, "regions");
        CheckList(plan.Cities, "cities");
        CheckList(plan.Airports, "airports");
        CheckList(plan.HandoffRoutes, "handoffRoutes");
        if (paths.Count != 0)
            return paths;

        foreach (var region in plan.Regions)
            CheckList(region.CityIds, $"regions/{region.Id}/cityIds");
        foreach (var city in plan.Cities)
        {
            CheckList(city.TerminalPositionIds, $"cities/{city.Id}/terminalPositionIds");
            CheckList(city.AccSectors, $"cities/{city.Id}/accSectors");
            if (city.AccSectors is null)
                continue;
            foreach (var sector in city.AccSectors)
            {
                if (sector is null)
                    continue;
                if (sector.Frequency is null)
                    paths.Add($"cities/{city.Id}/accSectors/{sector.Id}/frequency");
                CheckList(sector.AdjacentSectorIds,
                    $"cities/{city.Id}/accSectors/{sector.Id}/adjacentSectorIds");
                CheckList(sector.HandoffTargetSectorIds,
                    $"cities/{city.Id}/accSectors/{sector.Id}/handoffTargetSectorIds");
            }
        }
        foreach (var airport in plan.Airports)
        {
            if (airport.Positions is null)
            {
                paths.Add($"airports/{airport.Id}/positions");
                continue;
            }
            var seats = new[]
            {
                airport.Positions.ClearanceDelivery, airport.Positions.Apron,
                airport.Positions.Ground, airport.Positions.Tower,
                airport.Positions.Departure, airport.Positions.Approach
            };
            foreach (var seat in seats)
            {
                if (seat is null)
                    continue;
                if (seat.Frequency is null)
                    paths.Add($"airports/{airport.Id}/positions/{seat.Id}/frequency");
                CheckList(seat.CombinedWithPositionIds,
                    $"airports/{airport.Id}/positions/{seat.Id}/combinedWithPositionIds");
                CheckList(seat.HandoffTargetPositionIds,
                    $"airports/{airport.Id}/positions/{seat.Id}/handoffTargetPositionIds");
            }
        }
        return paths;
    }
}
