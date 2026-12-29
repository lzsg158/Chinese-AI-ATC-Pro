using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Phase 1B offline four-source flight plan confirmation (Core only).
/// It accepts only caller-provided, normalized inputs and never reads aircraft
/// files, MSFS/SimConnect, the network, Bridge/COM, or the current time. Project
/// ATC data is consulted only for seats/frequencies/handoffs and never invents
/// route waypoints or coordinates. Formal route resolution is attempted first;
/// the phase 1A basic fallback fills only missing ATC pieces.
/// </summary>
public static class FlightPlanConfirmationService
{
    public const string NavigationVerificationNote =
        "尚未经过导航数据库身份验证：本服务不查询真实航线/程序数据库，不声称航路点、程序或 AIRAC 在真实导航数据库中真实存在。";
    public const string DegradedGuidance =
        "导航源均不可用或输入为空/不完整：不阻断飞行。请由飞行员/操作员人工确认计划，必要时申请雷达引导或管制引导；无法确认时按人工/雷达引导降级执行。";
    public const string PendingGuidance =
        "计划尚未成为已确认计划：请由飞行员/操作员显式选择来源或确认，必要时人工编辑或申请雷达引导。";
    public const string UnknownNavigationVersion = "UNVERIFIED";

    private static readonly string[] ExpectedFields =
    [
        "originIcao",
        "destinationIcao",
        "orderedWaypoints",
        "cruiseAltitudeFeet",
        "departureRunway",
        "arrivalRunway",
        "airacCycle",
        "navigationVersion"
    ];

    private sealed record EvaluatedSource(
        FlightPlanSourceSnapshot Snapshot,
        RoutePlanBuildResult? SimBriefRouteResult);

    /// <summary>
    /// Confirm a flight plan from the four available sources. Null requests are
    /// treated as an empty request and always yield a non-throwing Degraded result.
    /// The method is a pure function of its argument (no clock, I/O or mutation).
    /// </summary>
    public static FlightPlanConfirmationResult Confirm(FlightPlanConfirmationRequest? request)
    {
        request ??= new FlightPlanConfirmationRequest();

        var simBrief = EvaluateSimBrief(request);
        var fms = EvaluateSnapshot(
            FlightPlanNavigationSourceKind.AircraftFms,
            "机模 FMS 快照",
            "本服务不读取机模内部或受保护数据；仅接收调用方提供的标准化快照。",
            request);
        var msfs = EvaluateSnapshot(
            FlightPlanNavigationSourceKind.MsfsWorldNavigation,
            "MSFS 世界导航快照",
            "本服务不连接 SimConnect/MSFS；仅接收调用方提供的标准化快照。",
            request);

        var evaluated = new[] { simBrief, fms, msfs };
        var sources = evaluated.Select(item => item.Snapshot).ToArray();
        var usable = evaluated.Where(item => item.Snapshot.IsUsable).ToArray();
        var provided = sources.Where(source => source.IsProvided).ToArray();
        var notProvidedSources = sources
            .Where(source => !source.IsProvided)
            .Select(source => source.Source)
            .ToArray();
        var partialSources = sources
            .Where(source => source.IsPartial)
            .Select(source => source.Source)
            .ToArray();

        var issues = new List<FlightPlanIssue>();
        foreach (var source in sources)
        {
            foreach (var issue in source.Issues)
                AddIssue(issues, issue);
            if (source.IsPartial)
            {
                var missing = source.MissingFields.Count == 0
                    ? "字段不完整或输入无效"
                    : string.Join(", ", source.MissingFields);
                AddIssue(
                    issues,
                    "SOURCE_PARTIAL",
                    $"{source.SourceLabel} 已提供但不可用，缺少/无效字段：{missing}。",
                    FlightPlanIssueSeverity.Warning,
                    source.Source);
            }
        }

        AddAiracIssues(issues, sources);

        var differences = BuildDifferences(usable.Select(item => item.Snapshot).ToArray());
        var hasSubstantiveDifferences = differences.Any(difference => difference.IsSubstantive);

        var requestedSelection = ResolveSelectedSource(request.SelectedSource, usable, issues);
        EvaluatedSource? selectedSource = requestedSelection is null
            ? null
            : usable.First(item => item.Snapshot.Source == requestedSelection.Value);
        string? degradationReason = null;
        FlightPlanConfirmationStatus status;
        var confirmed = false;

        if (usable.Length == 0)
        {
            status = FlightPlanConfirmationStatus.Degraded;
            degradationReason = BuildDegradationReason(provided, sources);
            AddIssue(
                issues,
                "NO_USABLE_NAVIGATION_SOURCE",
                "没有可用导航源；已返回人工/雷达引导降级结果，不阻断飞行。",
                FlightPlanIssueSeverity.Warning);
        }
        else
        {
            if (selectedSource is not null)
            {
                confirmed = true;
            }
            else if (request.SelectedSource is null
                && request.OperatorConfirmed
                && usable.Length == 1)
            {
                selectedSource = usable[0];
                confirmed = true;
            }

            if (confirmed)
            {
                status = FlightPlanConfirmationStatus.Confirmed;
            }
            else if (usable.Length >= 2 && !hasSubstantiveDifferences)
            {
                status = FlightPlanConfirmationStatus.Consistent;
            }
            else
            {
                status = FlightPlanConfirmationStatus.NeedsConfirmation;
            }

            if (!confirmed && usable.Length > 1)
            {
                AddIssue(
                    issues,
                    "SOURCE_SELECTION_REQUIRED",
                    $"存在 {usable.Length} 个可用导航源，必须由飞行员/操作员显式选择来源或人工确认后才能形成已确认计划。",
                    FlightPlanIssueSeverity.Warning);
            }
            else if (!confirmed)
            {
                AddIssue(
                    issues,
                    "EXPLICIT_CONFIRMATION_REQUIRED",
                    "计划尚未经飞行员/操作员显式确认，不自动视为已确认计划。",
                    FlightPlanIssueSeverity.Warning);
            }
        }

        var atcSource = selectedSource ?? (usable.Length == 1 ? usable[0] : null);
        var routePlan = BuildRoutePlanForAtc(request, atcSource);
        var atcBinding = BuildAtcBinding(request, routePlan);
        foreach (var issue in atcBinding.Issues)
            AddIssue(issues, issue);

        var selectedKind = selectedSource?.Snapshot.Source;
        var confirmedPlan = confirmed && selectedSource is not null
            ? BuildConfirmedSnapshot(selectedSource.Snapshot)
            : null;
        var requiresExplicitConfirmation = !confirmed;
        var requiresSourceSelection = !confirmed && usable.Length > 1;
        var requiresManualEditing = status == FlightPlanConfirmationStatus.Degraded
            || (!confirmed && (hasSubstantiveDifferences || usable.Length > 1));
        var isDegraded = status == FlightPlanConfirmationStatus.Degraded;

        return new FlightPlanConfirmationResult(
            status,
            confirmed,
            isDegraded,
            requiresExplicitConfirmation,
            requiresSourceSelection,
            requiresManualEditing,
            false,
            NavigationVerificationNote,
            sources,
            notProvidedSources,
            partialSources,
            differences,
            hasSubstantiveDifferences,
            issues,
            atcBinding,
            selectedKind,
            confirmedPlan,
            degradationReason ?? string.Empty,
            isDegraded ? DegradedGuidance : PendingGuidance,
            BuildSummary(status, usable, selectedSource?.Snapshot, differences, notProvidedSources, degradationReason));
    }

    private static EvaluatedSource EvaluateSimBrief(FlightPlanConfirmationRequest request)
    {
        const FlightPlanNavigationSourceKind kind = FlightPlanNavigationSourceKind.SimBrief;
        const string label = "SimBrief";
        var plan = request.SimBrief;
        if (plan is null || plan.Source == SimBriefPlanSource.ManualInput)
        {
            return new EvaluatedSource(
                MissingSource(kind, label, "SimBrief", plan?.Source == SimBriefPlanSource.ManualInput
                    ? "当前为手动计划，不能冒充 SimBrief；请使用飞行计划统一入口。"
                    : "未提供 SimBrief 离线计划。"),
                null);
        }

        var issues = new List<FlightPlanIssue>();
        void SourceIssue(string code, string message, FlightPlanIssueSeverity severity = FlightPlanIssueSeverity.Warning) =>
            AddIssue(issues, new FlightPlanIssue(code, message, severity, kind));

        var origin = NormalizeIcao(plan.OriginIcao);
        var destination = NormalizeIcao(plan.DestinationIcao);
        var navigationVersion = IsValidId(request.NavigationVersion)
            ? NormalizeId(request.NavigationVersion)
            : null;
        var builderOriginId = IsValidId(request.OriginAirportRecordId)
            ? NormalizeId(request.OriginAirportRecordId)
            : null;
        var builderDestinationId = IsValidId(request.DestinationAirportRecordId)
            ? NormalizeId(request.DestinationAirportRecordId)
            : null;
        var builderNavigationVersion = navigationVersion ?? UnknownNavigationVersion;

        if (!plan.IsAccepted)
        {
            SourceIssue(
                "SIMBRIEF_PLAN_REJECTED",
                "SimBrief 计划未被接受，不能形成可用导航源。",
                FlightPlanIssueSeverity.Error);
        }

        var build = builderOriginId is not null && builderDestinationId is not null
            ? SimBriefRoutePlanBuilder.Build(
                plan,
                builderOriginId,
                builderDestinationId,
                builderNavigationVersion)
            : SimBriefRoutePlanBuilder.BuildNavigation(
                plan,
                builderNavigationVersion);
        foreach (var buildIssue in build.Issues)
            SourceIssue(buildIssue.Code, buildIssue.Message);

        if (origin is null)
            SourceIssue("ORIGIN_MISSING", "SimBrief 计划缺少有效的起飞机场 ICAO。", FlightPlanIssueSeverity.Error);
        if (destination is null)
            SourceIssue("DESTINATION_MISSING", "SimBrief 计划缺少有效的降落机场 ICAO。", FlightPlanIssueSeverity.Error);
        if (origin is not null && destination is not null
            && string.Equals(origin, destination, StringComparison.OrdinalIgnoreCase))
        {
            SourceIssue("ROUTE_AIRPORTS_SAME", "起飞与降落机场相同，不能作为普通飞行计划。", FlightPlanIssueSeverity.Error);
        }

        var waypoints = build.Waypoints.Count > 0
            ? build.Waypoints
                .Select(waypoint => new FlightPlanWaypoint(
                    NormalizeSimBriefIdentifier(waypoint.FixId),
                    waypoint.Latitude,
                    waypoint.Longitude))
                .ToArray()
            : Array.Empty<FlightPlanWaypoint>();
        if (waypoints.Any(waypoint => !IsValidIdentifier(waypoint.Identifier)))
        {
            SourceIssue("WAYPOINT_IDENTIFIER_MISSING", "SimBrief 航路点存在空标识，保持未验证语义而不补造。", FlightPlanIssueSeverity.Error);
            waypoints = Array.Empty<FlightPlanWaypoint>();
        }

        var cruiseAltitude = NormalizeCruiseAltitude(plan.CruiseAltitudeFeet, SourceIssue);
        var airac = NormalizeAirac(plan.AiracCycle, SourceIssue);
        var usable = origin is not null
            && destination is not null
            && !string.Equals(origin, destination, StringComparison.OrdinalIgnoreCase)
            && waypoints.Length >= 2;
        if (!usable && build.IsUsable)
        {
            SourceIssue("SIMBRIEF_SOURCE_INCOMPLETE", "SimBrief 缺少起降机场或至少两个有效航路点，不能作为可用导航源。", FlightPlanIssueSeverity.Error);
        }

        var missingFields = BuildMissingFields(
            origin,
            destination,
            waypoints,
            cruiseAltitude,
            null,
            null,
            airac,
            navigationVersion);
        var snapshot = new FlightPlanSourceSnapshot(
            kind,
            "SIMBRIEF",
            label,
            true,
            usable,
            origin,
            destination,
            waypoints,
            cruiseAltitude,
            null,
            null,
            airac,
            navigationVersion,
            missingFields,
            issues,
            $"{plan.SourceDisclosure}；{plan.AiInvolvementDisclosure}；仅解析调用方提供的离线 OFP。");

        return new EvaluatedSource(snapshot, build);
    }

    private static EvaluatedSource EvaluateSnapshot(
        FlightPlanNavigationSourceKind kind,
        string label,
        string disclosure,
        FlightPlanConfirmationRequest request)
    {
        var snapshot = kind == FlightPlanNavigationSourceKind.AircraftFms
            ? request.AircraftFms
            : request.MsfsWorldNavigation;
        var sourceId = kind == FlightPlanNavigationSourceKind.AircraftFms
            ? "AIRCRAFT_FMS"
            : "MSFS_WORLD_NAV";

        if (snapshot is null)
        {
            return new EvaluatedSource(
                MissingSource(kind, label, sourceId, $"未提供 {label}。"),
                null);
        }

        var issues = new List<FlightPlanIssue>();
        void SourceIssue(string code, string message, FlightPlanIssueSeverity severity = FlightPlanIssueSeverity.Warning) =>
            AddIssue(issues, new FlightPlanIssue(code, message, severity, kind));

        var originRaw = NormalizeText(snapshot.OriginIcao);
        string? origin = null;
        if (originRaw is null)
        {
            SourceIssue("ORIGIN_MISSING", $"{label} 缺少起飞机场 ICAO。", FlightPlanIssueSeverity.Error);
        }
        else if (!IsValidIcao(originRaw))
        {
            SourceIssue("ORIGIN_INVALID", $"{label} 起飞机场 ICAO 非法；不猜测或补造机场。", FlightPlanIssueSeverity.Error);
        }
        else
        {
            origin = originRaw.ToUpperInvariant();
        }

        var destinationRaw = NormalizeText(snapshot.DestinationIcao);
        string? destination = null;
        if (destinationRaw is null)
        {
            SourceIssue("DESTINATION_MISSING", $"{label} 缺少降落机场 ICAO。", FlightPlanIssueSeverity.Error);
        }
        else if (!IsValidIcao(destinationRaw))
        {
            SourceIssue("DESTINATION_INVALID", $"{label} 降落机场 ICAO 非法；不猜测或补造机场。", FlightPlanIssueSeverity.Error);
        }
        else
        {
            destination = destinationRaw.ToUpperInvariant();
        }

        if (origin is not null && destination is not null
            && string.Equals(origin, destination, StringComparison.OrdinalIgnoreCase))
        {
            SourceIssue("ROUTE_AIRPORTS_SAME", $"{label} 起飞与降落机场相同，不能作为普通飞行计划。", FlightPlanIssueSeverity.Error);
        }

        var waypoints = new List<FlightPlanWaypoint>();
        var waypointInputInvalid = false;
        var rawWaypoints = snapshot.OrderedWaypoints;
        if (rawWaypoints is not null)
        {
            foreach (var rawWaypoint in rawWaypoints)
            {
                if (rawWaypoint is null)
                {
                    SourceIssue("WAYPOINT_IDENTIFIER_MISSING", $"{label} 航路点列表包含空项；不补造航路点。", FlightPlanIssueSeverity.Error);
                    waypointInputInvalid = true;
                    continue;
                }

                var identifier = NormalizeText(rawWaypoint.Identifier);
                if (identifier is null)
                {
                    SourceIssue("WAYPOINT_IDENTIFIER_MISSING", $"{label} 航路点标识为空；不补造航路点。", FlightPlanIssueSeverity.Error);
                    waypointInputInvalid = true;
                    continue;
                }

                var latitude = rawWaypoint.LatitudeDegrees;
                var longitude = rawWaypoint.LongitudeDegrees;
                if (latitude.HasValue != longitude.HasValue)
                {
                    SourceIssue("WAYPOINT_COORDINATE_INCOMPLETE", $"{label} 航路点 '{identifier}' 坐标不完整；保留为未知。");
                    latitude = null;
                    longitude = null;
                }
                else if (latitude.HasValue && longitude.HasValue
                    && (!IsValidLatitude(latitude.Value) || !IsValidLongitude(longitude.Value)))
                {
                    SourceIssue("WAYPOINT_COORDINATE_INVALID", $"{label} 航路点 '{identifier}' 坐标非法；保留为未知，不推断位置。");
                    latitude = null;
                    longitude = null;
                }

                waypoints.Add(new FlightPlanWaypoint(identifier, latitude, longitude));
            }
        }

        if (waypoints.Count < 2)
        {
            SourceIssue(
                waypointInputInvalid ? "WAYPOINTS_INSUFFICIENT" : "WAYPOINTS_MISSING",
                $"{label} 缺少至少两个有效有序航路点；不能自行构造航线。",
                FlightPlanIssueSeverity.Error);
        }

        var cruiseAltitude = NormalizeCruiseAltitude(snapshot.CruiseAltitudeFeet, SourceIssue);
        var departureRunway = NormalizeUpper(snapshot.DepartureRunway);
        var arrivalRunway = NormalizeUpper(snapshot.ArrivalRunway);
        var airac = NormalizeAirac(snapshot.AiracCycle, SourceIssue);
        var navigationVersion = IsValidId(request.NavigationVersion)
            ? NormalizeId(request.NavigationVersion)
            : null;

        var usable = origin is not null
            && destination is not null
            && !string.Equals(origin, destination, StringComparison.OrdinalIgnoreCase)
            && waypoints.Count >= 2
            && !waypointInputInvalid;
        var missingFields = BuildMissingFields(
            origin,
            destination,
            waypoints,
            cruiseAltitude,
            departureRunway,
            arrivalRunway,
            airac,
            navigationVersion);
        var source = new FlightPlanSourceSnapshot(
            kind,
            sourceId,
            label,
            true,
            usable,
            origin,
            destination,
            waypoints.ToArray(),
            cruiseAltitude,
            departureRunway,
            arrivalRunway,
            airac,
            navigationVersion,
            missingFields,
            issues,
            $"{disclosure} {label} 为调用方提供的标准化快照，导航数据库身份未验证。");

        return new EvaluatedSource(source, null);
    }

    private static FlightPlanSourceSnapshot MissingSource(
        FlightPlanNavigationSourceKind kind,
        string label,
        string sourceId,
        string disclosure) =>
        new(
            kind,
            sourceId,
            label,
            false,
            false,
            null,
            null,
            Array.Empty<FlightPlanWaypoint>(),
            null,
            null,
            null,
            null,
            null,
            ExpectedFields.ToArray(),
            Array.Empty<FlightPlanIssue>(),
            disclosure);

    private static IReadOnlyList<string> BuildMissingFields(
        string? origin,
        string? destination,
        IReadOnlyList<FlightPlanWaypoint> waypoints,
        int? cruiseAltitude,
        string? departureRunway,
        string? arrivalRunway,
        string? airac,
        string? navigationVersion)
    {
        var missing = new List<string>();
        if (origin is null) missing.Add("originIcao");
        if (destination is null) missing.Add("destinationIcao");
        if (waypoints.Count < 2) missing.Add("orderedWaypoints");
        if (cruiseAltitude is null) missing.Add("cruiseAltitudeFeet");
        if (departureRunway is null) missing.Add("departureRunway");
        if (arrivalRunway is null) missing.Add("arrivalRunway");
        if (airac is null) missing.Add("airacCycle");
        if (navigationVersion is null) missing.Add("navigationVersion");
        return missing;
    }

    private static int? NormalizeCruiseAltitude(
        int? value,
        Action<string, string, FlightPlanIssueSeverity> sourceIssue)
    {
        if (value is null)
            return null;
        if (!value.HasValue || value.Value <= 0 || value.Value > 60000)
        {
            sourceIssue(
                "CRUISE_ALTITUDE_INVALID",
                "巡航高度非法或超出可接受范围；保留为空，不猜测高度。",
                FlightPlanIssueSeverity.Warning);
            return null;
        }

        return value;
    }

    private static string? NormalizeAirac(
        string? value,
        Action<string, string, FlightPlanIssueSeverity> sourceIssue)
    {
        var text = NormalizeText(value);
        if (text is null)
            return null;
        if (text.Length != 4 || !text.All(char.IsDigit))
        {
            sourceIssue(
                "AIRAC_CYCLE_INVALID",
                "AIRAC 周期格式无效；保留未知状态，不作为硬拒绝。",
                FlightPlanIssueSeverity.Warning);
            return null;
        }

        return text;
    }

    private static void AddAiracIssues(
        List<FlightPlanIssue> issues,
        IReadOnlyList<FlightPlanSourceSnapshot> sources)
    {
        var provided = sources.Where(source => source.IsProvided).ToArray();
        if (provided.Length == 0)
            return;

        var unknown = provided.Where(source => source.AiracCycle is null).ToArray();
        if (unknown.Length > 0)
        {
            AddIssue(
                issues,
                "AIRAC_CYCLE_UNKNOWN",
                $"AIRAC 周期缺失或未知：{string.Join("、", unknown.Select(source => source.SourceLabel))}；作为非阻断警告记录。",
                FlightPlanIssueSeverity.Warning);
        }

        var cycles = provided
            .Where(source => source.AiracCycle is not null)
            .Select(source => source.AiracCycle!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (cycles.Length > 1)
        {
            AddIssue(
                issues,
                "AIRAC_CYCLE_MISMATCH",
                $"可用导航源 AIRAC 周期不一致（{string.Join(" / ", cycles)}）；不能自动认定导航身份，仅作非阻断警告。",
                FlightPlanIssueSeverity.Warning);
        }
    }

    private static FlightPlanNavigationSourceKind? ResolveSelectedSource(
        FlightPlanNavigationSourceKind? requestedSelection,
        IReadOnlyList<EvaluatedSource> usable,
        List<FlightPlanIssue> issues)
    {
        if (requestedSelection is null)
            return null;
        if (usable.Any(item => item.Snapshot.Source == requestedSelection.Value))
            return requestedSelection.Value;

        AddIssue(
            issues,
            "SELECTED_SOURCE_UNAVAILABLE",
            $"调用方选择的来源 {requestedSelection.Value} 不可用；不得以其他来源冒充该选择。",
            FlightPlanIssueSeverity.Warning,
            requestedSelection.Value);
        return null;
    }

    private static IReadOnlyList<FlightPlanDifference> BuildDifferences(
        IReadOnlyList<FlightPlanSourceSnapshot> usable)
    {
        var differences = new List<FlightPlanDifference>();
        for (var i = 0; i < usable.Count; i++)
        {
            for (var j = i + 1; j < usable.Count; j++)
            {
                var a = usable[i];
                var b = usable[j];
                CompareString(
                    differences,
                    "origin",
                    a,
                    b,
                    a.OriginIcao,
                    b.OriginIcao,
                    "起飞机场不一致");
                CompareString(
                    differences,
                    "destination",
                    a,
                    b,
                    a.DestinationIcao,
                    b.DestinationIcao,
                    "降落机场不一致");
                CompareWaypoints(differences, a, b);
                CompareOptionalInt(
                    differences,
                    "cruiseAltitudeFeet",
                    a,
                    b,
                    a.CruiseAltitudeFeet,
                    b.CruiseAltitudeFeet,
                    "巡航高度不一致");
                CompareOptionalString(
                    differences,
                    "departureRunway",
                    a,
                    b,
                    a.DepartureRunway,
                    b.DepartureRunway,
                    "起飞跑道不一致");
                CompareOptionalString(
                    differences,
                    "arrivalRunway",
                    a,
                    b,
                    a.ArrivalRunway,
                    b.ArrivalRunway,
                    "降落跑道不一致");
            }
        }

        return differences;
    }

    private static void CompareString(
        List<FlightPlanDifference> differences,
        string field,
        FlightPlanSourceSnapshot a,
        FlightPlanSourceSnapshot b,
        string? valueA,
        string? valueB,
        string message)
    {
        if (string.Equals(valueA, valueB, StringComparison.OrdinalIgnoreCase))
            return;
        differences.Add(new FlightPlanDifference(
            field,
            a.Source,
            b.Source,
            valueA ?? "(未提供)",
            valueB ?? "(未提供)",
            true,
            $"{message}：{a.SourceLabel}={valueA ?? "(未提供)"}，{b.SourceLabel}={valueB ?? "(未提供)"}。"));
    }

    private static void CompareOptionalString(
        List<FlightPlanDifference> differences,
        string field,
        FlightPlanSourceSnapshot a,
        FlightPlanSourceSnapshot b,
        string? valueA,
        string? valueB,
        string message)
    {
        if (valueA is null || valueB is null)
            return;
        CompareString(differences, field, a, b, valueA, valueB, message);
    }

    private static void CompareOptionalInt(
        List<FlightPlanDifference> differences,
        string field,
        FlightPlanSourceSnapshot a,
        FlightPlanSourceSnapshot b,
        int? valueA,
        int? valueB,
        string message)
    {
        if (valueA is null || valueB is null || valueA.Value == valueB.Value)
            return;
        var textA = valueA.Value.ToString(CultureInfo.InvariantCulture);
        var textB = valueB.Value.ToString(CultureInfo.InvariantCulture);
        differences.Add(new FlightPlanDifference(
            field,
            a.Source,
            b.Source,
            textA,
            textB,
            true,
            $"{message}：{a.SourceLabel}={textA} ft，{b.SourceLabel}={textB} ft。"));
    }

    private static void CompareWaypoints(
        List<FlightPlanDifference> differences,
        FlightPlanSourceSnapshot a,
        FlightPlanSourceSnapshot b)
    {
        var countEqual = a.OrderedWaypoints.Count == b.OrderedWaypoints.Count;
        var equal = countEqual && a.OrderedWaypoints
            .Zip(b.OrderedWaypoints)
            .All(pair => string.Equals(
                pair.First.Identifier,
                pair.Second.Identifier,
                StringComparison.OrdinalIgnoreCase));
        if (equal)
            return;

        differences.Add(new FlightPlanDifference(
            "orderedWaypoints",
            a.Source,
            b.Source,
            FormatWaypoints(a.OrderedWaypoints),
            FormatWaypoints(b.OrderedWaypoints),
            true,
            $"有序航路点不一致：{a.SourceLabel}={FormatWaypoints(a.OrderedWaypoints)}，{b.SourceLabel}={FormatWaypoints(b.OrderedWaypoints)}。"));
    }

    private static string FormatWaypoints(IReadOnlyList<FlightPlanWaypoint> waypoints) =>
        waypoints.Count == 0
            ? "(无)"
            : string.Join(" -> ", waypoints.Select(waypoint => waypoint.Identifier));

    private static RoutePlan? BuildRoutePlanForAtc(
        FlightPlanConfirmationRequest request,
        EvaluatedSource? source)
    {
        if (source is null)
            return null;
        if (!IsValidId(request.OriginAirportRecordId)
            || !IsValidId(request.DestinationAirportRecordId))
            return null;
        if (source.SimBriefRouteResult?.Plan is { } simBriefPlan)
            return simBriefPlan;
        if (source.Snapshot.Source == FlightPlanNavigationSourceKind.SimBrief)
            return null;

        var originId = NormalizeId(request.OriginAirportRecordId);
        var destinationId = NormalizeId(request.DestinationAirportRecordId);
        if (originId is null || destinationId is null
            || string.Equals(originId, destinationId, StringComparison.Ordinal)
            || source.Snapshot.OrderedWaypoints.Count < 2)
            return null;

        var legs = new List<RouteLeg>();
        for (var i = 0; i < source.Snapshot.OrderedWaypoints.Count - 1; i++)
        {
            var from = source.Snapshot.OrderedWaypoints[i].Identifier;
            var to = source.Snapshot.OrderedWaypoints[i + 1].Identifier;
            if (!IsValidIdentifier(from) || !IsValidIdentifier(to))
                return null;
            legs.Add(new RouteLeg(from, to));
        }

        return new RoutePlan(
            originId,
            destinationId,
            source.Snapshot.NavigationVersion ?? UnknownNavigationVersion,
            legs.ToArray());
    }

    private static FlightPlanAtcBinding BuildAtcBinding(
        FlightPlanConfirmationRequest request,
        RoutePlan? routePlan)
    {
        var issues = new List<FlightPlanIssue>();
        void AtcIssue(string code, string message, FlightPlanIssueSeverity severity = FlightPlanIssueSeverity.Warning) =>
            AddIssue(issues, new FlightPlanIssue(code, message, severity));

        var originId = IsValidId(request.OriginAirportRecordId)
            ? NormalizeId(request.OriginAirportRecordId)
            : null;
        var destinationId = IsValidId(request.DestinationAirportRecordId)
            ? NormalizeId(request.DestinationAirportRecordId)
            : null;
        if (originId is null || destinationId is null)
        {
            var missing = new List<string>();
            if (originId is null) missing.Add("起飞机场");
            if (destinationId is null) missing.Add("降落机场");
            AtcIssue(
                "AIRPORT_ID_MISSING",
                $"缺少机场项目编号（{string.Join("、", missing)}）；不能当作已匹配机场，不做 ATC 链猜测。",
                FlightPlanIssueSeverity.Warning);
            return new FlightPlanAtcBinding(
                FlightPlanAtcSource.Degraded,
                BasicFrequencyFallbackService.DegradedSource,
                false,
                false,
                originId,
                destinationId,
                Array.Empty<FlightPlanAtcPosition>(),
                Array.Empty<FlightPlanAtcHandoff>(),
                issues,
                "机场项目编号缺失，未进行 ATC 链绑定；不得当作已匹配机场。",
                BasicFrequencyFallbackService.FallbackFrequencyNote,
                null,
                null,
                null);
        }

        if (request.FrequencyPlan is null)
        {
            AtcIssue(
                "ATC_PLAN_MISSING",
                "缺少正式频率计划；ATC 链只能使用 1A 基础兜底或明确降级结果。",
                FlightPlanIssueSeverity.Warning);
        }
        if (routePlan is null)
        {
            AtcIssue(
                "ATC_ROUTE_UNAVAILABLE",
                "缺少可用且已选定的导航航线/航路点，无法进行正式 ATC 路由解析；将回退基础兜底有序链。",
                FlightPlanIssueSeverity.Warning);
        }
        var claims = request.AtcRouteClaims;
        if (claims is null || claims.Count == 0)
        {
            AtcIssue(
                "ATC_ROUTE_CLAIMS_MISSING",
                "未提供逐航段区调责任席位声明；不猜测 ACC 责任席，正式解析不可用。",
                FlightPlanIssueSeverity.Warning);
        }

        if (request.FrequencyPlan is not null
            && routePlan is not null
            && claims is not null
            && claims.Count > 0)
        {
            try
            {
                var resolution = FormalFrequencyRouteResolver.Resolve(
                    request.FrequencyPlan,
                    routePlan,
                    claims);
                if (resolution.IsReady)
                {
                    var formalPositions = resolution.Segments
                        .Select(segment => new FlightPlanAtcPosition(
                            segment.Station,
                            segment.PositionId,
                            segment.PositionId,
                            segment.DisplayName,
                            segment.FrequencyMHz,
                            segment.SpacingKHz,
                            segment.RadioUnit,
                            BasicFrequencyFallbackService.FormalPlanSource,
                            false,
                            segment.IsCombinedPosition,
                            segment.RequiresRetuneFromPrevious,
                            null,
                            null))
                        .ToArray();
                    var formalHandoffs = resolution.Handoffs
                        .Select(handoff => new FlightPlanAtcHandoff(
                            handoff.FromPositionId,
                            handoff.ToPositionId,
                            BasicFrequencyFallbackService.FormalPlanSource,
                            false,
                            handoff.RequiresRetune,
                            handoff.HandoffRouteId,
                            null,
                            null))
                        .ToArray();
                    var formalIssues = resolution.Issues
                        .Select(issue => new FlightPlanIssue(
                            "ATC_FORMAL_" + issue.Code,
                            issue.Reason,
                            FlightPlanIssueSeverity.Warning))
                        .ToArray();
                    return new FlightPlanAtcBinding(
                        FlightPlanAtcSource.FormalPlan,
                        BasicFrequencyFallbackService.FormalPlanSource,
                        false,
                        true,
                        originId,
                        destinationId,
                        formalPositions,
                        formalHandoffs,
                        formalIssues,
                        "正式 ATC 链路可用，未使用基础兜底。",
                        "正式计划频率，未使用基础兜底频率池。",
                        resolution,
                        null,
                        null);
                }

                var codes = resolution.Issues
                    .Select(issue => issue.Code)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                AtcIssue(
                    "ATC_FORMAL_ROUTE_UNAVAILABLE",
                    $"正式 ATC 路线解析未就绪（{string.Join(", ", codes)}），已回退到 1A 基础兜底。",
                    FlightPlanIssueSeverity.Warning);
                foreach (var issue in resolution.Issues)
                {
                    AtcIssue(
                        "ATC_FORMAL_" + issue.Code,
                        $"正式路线解析：{issue.Reason}",
                        FlightPlanIssueSeverity.Warning);
                }
            }
            catch (Exception exception)
            {
                AtcIssue(
                    "ATC_FORMAL_ROUTE_FAILED",
                    $"正式 ATC 路线解析失败（{exception.GetType().Name}），已回退到 1A 基础兜底。",
                    FlightPlanIssueSeverity.Warning);
            }
        }

        BasicFallbackChainResult departureChain;
        BasicFallbackChainResult arrivalChain;
        try
        {
            departureChain = BasicFrequencyFallbackService.ResolveOrderedChain(
                request.FrequencyPlan,
                originId,
                arrival: false);
            arrivalChain = BasicFrequencyFallbackService.ResolveOrderedChain(
                request.FrequencyPlan,
                destinationId,
                arrival: true);
        }
        catch (Exception exception)
        {
            AtcIssue(
                "ATC_FALLBACK_FAILED",
                $"基础兜底 ATC 链解析失败（{exception.GetType().Name}），返回明确降级结果。",
                FlightPlanIssueSeverity.Warning);
            return new FlightPlanAtcBinding(
                FlightPlanAtcSource.Degraded,
                BasicFrequencyFallbackService.DegradedSource,
                true,
                false,
                originId,
                destinationId,
                Array.Empty<FlightPlanAtcPosition>(),
                Array.Empty<FlightPlanAtcHandoff>(),
                issues,
                "ATC 链降级：基础兜底无法解析计划输入；不依赖扫描、网络或外部映射。",
                BasicFrequencyFallbackService.FallbackFrequencyNote,
                null,
                null,
                null);
        }

        var positions = new List<FlightPlanAtcPosition>();
        var handoffs = new List<FlightPlanAtcHandoff>();
        var departurePositions = MapBasicPositions(departureChain, previous: null);
        positions.AddRange(departurePositions);
        var arrivalPositions = MapBasicPositions(
            arrivalChain,
            previous: departurePositions.Count > 0 ? departurePositions[^1] : null);
        positions.AddRange(arrivalPositions);

        foreach (var handoff in departureChain.Handoffs)
            handoffs.Add(MapBasicHandoff(handoff, positions));
        foreach (var handoff in arrivalChain.Handoffs)
            handoffs.Add(MapBasicHandoff(handoff, positions));

        if (departurePositions.Count > 0 && arrivalPositions.Count > 0)
        {
            var from = departurePositions[^1];
            var to = arrivalPositions[0];
            if (!string.Equals(from.PositionId, to.PositionId, StringComparison.Ordinal))
            {
                handoffs.Add(new FlightPlanAtcHandoff(
                    from.PositionId,
                    to.PositionId,
                    BasicFrequencyFallbackService.BasicFallbackSource,
                    true,
                    RequiresRetune(from, to),
                    null,
                    "HANDOFF_ROUTE_FALLBACK",
                    "离场链与进近链之间缺少正式区调交接路线，已按基础兜底有序衔接。"));
                AtcIssue(
                    "HANDOFF_ROUTE_FALLBACK",
                    "离场链与进近链之间缺少正式区调交接路线，已按基础兜底有序衔接。",
                    FlightPlanIssueSeverity.Warning);
            }
        }

        foreach (var chain in new[] { departureChain, arrivalChain })
        {
            foreach (var chainIssue in chain.Issues)
            {
                var parsed = ParseChainIssue(chainIssue);
                AtcIssue(parsed.Code, parsed.Message, FlightPlanIssueSeverity.Warning);
            }
        }

        var degraded = departureChain.Status == BasicFallbackResolutionStatus.Degraded
            || arrivalChain.Status == BasicFallbackResolutionStatus.Degraded;
        var status = degraded ? FlightPlanAtcSource.Degraded : FlightPlanAtcSource.BasicFallback;
        var source = degraded
            ? BasicFrequencyFallbackService.DegradedSource
            : BasicFrequencyFallbackService.BasicFallbackSource;
        var note = degraded
            ? $"ATC 链处于降级基础兜底（缺少正式计划或机场/城市信息）：离场链={departureChain.Source}，进近链={arrivalChain.Source}；不依赖扫描、网络或 MSFS 映射。"
            : $"ATC 链使用 1A 基础兜底（非完整正式计划）：离场链={departureChain.Source}，进近链={arrivalChain.Source}；缺失席位/频率/区调/交接边由项目原创基础兜底池补齐。";
        AtcIssue("ATC_BASIC_FALLBACK", note, FlightPlanIssueSeverity.Warning);

        return new FlightPlanAtcBinding(
            status,
            source,
            true,
            false,
            originId,
            destinationId,
            positions.ToArray(),
            handoffs.ToArray(),
            issues,
            note,
            BasicFrequencyFallbackService.FallbackFrequencyNote,
            null,
            departureChain,
            arrivalChain);
    }

    private static IReadOnlyList<FlightPlanAtcPosition> MapBasicPositions(
        BasicFallbackChainResult chain,
        FlightPlanAtcPosition? previous)
    {
        var mapped = new List<FlightPlanAtcPosition>();
        var prior = previous;
        foreach (var position in chain.Positions)
        {
            var current = new FlightPlanAtcPosition(
                position.Station,
                position.PositionId,
                position.RequestedPositionId,
                position.DisplayName,
                position.Frequency.FrequencyMHz,
                position.Frequency.SpacingKHz,
                position.Frequency.RadioUnit,
                position.Source,
                position.UsedFallback,
                false,
                prior is not null && RequiresRetune(prior, position),
                position.IssueCode,
                position.Reason);
            mapped.Add(current);
            prior = current;
        }

        return mapped;
    }

    private static FlightPlanAtcHandoff MapBasicHandoff(
        BasicFallbackHandoffResult handoff,
        IReadOnlyList<FlightPlanAtcPosition> positions)
    {
        var from = positions.FirstOrDefault(position =>
            string.Equals(position.PositionId, handoff.FromPositionId, StringComparison.Ordinal));
        var to = positions.FirstOrDefault(position =>
            string.Equals(position.PositionId, handoff.ToPositionId, StringComparison.Ordinal));
        var requiresRetune = from is null || to is null || RequiresRetune(from, to);
        return new FlightPlanAtcHandoff(
            handoff.FromPositionId,
            handoff.ToPositionId,
            handoff.Source,
            handoff.UsedFallback,
            requiresRetune,
            null,
            handoff.IssueCode,
            handoff.Reason);
    }

    private static bool RequiresRetune(FlightPlanAtcPosition previous, BasicFallbackPositionResult current) =>
        previous.FrequencyMHz != current.Frequency.FrequencyMHz
        || previous.SpacingKHz != current.Frequency.SpacingKHz
        || previous.RadioUnit != current.Frequency.RadioUnit;

    private static bool RequiresRetune(FlightPlanAtcPosition previous, FlightPlanAtcPosition current) =>
        previous.FrequencyMHz != current.FrequencyMHz
        || previous.SpacingKHz != current.SpacingKHz
        || previous.RadioUnit != current.RadioUnit;

    private static (string Code, string Message) ParseChainIssue(string text)
    {
        var separator = text.IndexOf(':');
        if (separator <= 0 || separator == text.Length - 1)
            return ("ATC_FALLBACK", text);
        return (text[..separator].Trim(), text[(separator + 1)..].Trim());
    }

    private static FlightPlanConfirmedSnapshot BuildConfirmedSnapshot(FlightPlanSourceSnapshot source) =>
        new(
            source.Source,
            source.SourceId,
            source.SourceLabel,
            source.SourceDisclosure,
            source.NavigationVersion,
            source.OriginIcao,
            source.DestinationIcao,
            source.OrderedWaypoints,
            source.CruiseAltitudeFeet,
            source.DepartureRunway,
            source.ArrivalRunway,
            source.AiracCycle,
            false);

    private static string BuildDegradationReason(
        IReadOnlyList<FlightPlanSourceSnapshot> provided,
        IReadOnlyList<FlightPlanSourceSnapshot> sources)
    {
        if (provided.Count == 0)
        {
            return "没有提供任何导航源（SimBrief、机模 FMS、MSFS 世界导航）；已降级为人工/雷达引导，不阻断飞行。";
        }

        var details = provided
            .Select(source =>
            {
                var missing = source.MissingFields.Count == 0
                    ? "输入无效"
                    : string.Join(", ", source.MissingFields);
                return $"{source.SourceLabel}（{missing}）";
            });
        var notProvided = sources
            .Where(source => !source.IsProvided)
            .Select(source => source.SourceLabel)
            .ToArray();
        var notProvidedText = notProvided.Length == 0
            ? string.Empty
            : $"；未提供：{string.Join("、", notProvided)}";
        return $"没有可用导航源：{string.Join("；", details)}{notProvidedText}；已降级为人工/雷达引导，不阻断飞行。";
    }

    private static string BuildSummary(
        FlightPlanConfirmationStatus status,
        IReadOnlyList<EvaluatedSource> usable,
        FlightPlanSourceSnapshot? selected,
        IReadOnlyList<FlightPlanDifference> differences,
        IReadOnlyList<FlightPlanNavigationSourceKind> notProvided,
        string? degradationReason)
    {
        var notProvidedText = notProvided.Count == 0
            ? "无未提供源"
            : $"未提供：{string.Join("、", notProvided.Select(SourceLabel))}";
        return status switch
        {
            FlightPlanConfirmationStatus.Degraded =>
                $"飞行计划确认降级：{degradationReason ?? "无可用导航源"}；已提供人工/雷达引导降级说明；导航身份未验证。",
            FlightPlanConfirmationStatus.Consistent =>
                $"多源飞行计划一致；{notProvidedText}；尚未经飞行员/操作员显式确认，不自动视为已确认计划；导航身份未验证。",
            FlightPlanConfirmationStatus.NeedsConfirmation =>
                $"飞行计划需要显式确认：可用源 {usable.Count} 个，实质差异 {differences.Count(difference => difference.IsSubstantive)} 项；{notProvidedText}；尚未确认，导航身份未验证。",
            FlightPlanConfirmationStatus.Confirmed =>
                $"飞行计划已确认：来源 {selected?.SourceId ?? "未知"}（{selected?.SourceLabel ?? "未知"}），{selected?.OrderedWaypoints.Count ?? 0} 个航路点；{notProvidedText}；导航身份未验证。",
            _ => "飞行计划确认状态未知。"
        };
    }

    private static string SourceLabel(FlightPlanNavigationSourceKind source) => source switch
    {
        FlightPlanNavigationSourceKind.SimBrief => "SimBrief",
        FlightPlanNavigationSourceKind.AircraftFms => "机模 FMS 快照",
        FlightPlanNavigationSourceKind.MsfsWorldNavigation => "MSFS 世界导航快照",
        _ => source.ToString()
    };

    private static void AddIssue(List<FlightPlanIssue> issues, FlightPlanIssue issue)
    {
        if (issues.Any(existing =>
                string.Equals(existing.Code, issue.Code, StringComparison.Ordinal)
                && string.Equals(existing.Message, issue.Message, StringComparison.Ordinal)
                && existing.Source == issue.Source
                && existing.Severity == issue.Severity))
            return;
        issues.Add(issue);
    }

    private static void AddIssue(
        List<FlightPlanIssue> issues,
        string code,
        string message,
        FlightPlanIssueSeverity severity = FlightPlanIssueSeverity.Warning,
        FlightPlanNavigationSourceKind? source = null) =>
        AddIssue(issues, new FlightPlanIssue(code, message, severity, source));

    private static string NormalizeSimBriefIdentifier(string identifier) =>
        identifier.StartsWith("FIX:", StringComparison.Ordinal)
            ? identifier[4..]
            : identifier;

    private static string? NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return value.Trim();
    }

    private static string? NormalizeUpper(string? value)
    {
        var text = NormalizeText(value);
        return text?.ToUpperInvariant();
    }

    private static string? NormalizeIcao(string? value)
    {
        var text = NormalizeText(value);
        if (text is null || !IsValidIcao(text))
            return null;
        return text.ToUpperInvariant();
    }

    private static string? NormalizeId(string? value)
    {
        var text = NormalizeText(value);
        if (text is null || !IsValidId(text))
            return null;
        return text;
    }

    private static bool IsValidIdentifier(string? value)
    {
        var text = NormalizeText(value);
        return text is not null && text.Length <= 128 && !text.Any(char.IsControl);
    }

    private static bool IsValidIcao(string? value) =>
        value is not null && value.Length == 4 && value.All(character =>
            character is >= 'A' and <= 'Z' or >= 'a' and <= 'z');

    private static bool IsValidId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        var trimmed = value.Trim();
        return trimmed.Length <= 128
            && !trimmed.Any(char.IsWhiteSpace)
            && !trimmed.Any(char.IsControl);
    }

    private static bool IsValidLatitude(double value) =>
        double.IsFinite(value) && value >= -90 && value <= 90;

    private static bool IsValidLongitude(double value) =>
        double.IsFinite(value) && value >= -180 && value <= 180;
}
