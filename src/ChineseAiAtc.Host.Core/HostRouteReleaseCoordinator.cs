using System.Text;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Result of one desktop release-state operation. A rejected operation keeps the
/// incumbent snapshot unchanged; an empty Active means no plan has been published.
/// </summary>
public sealed record HostRouteReleaseResult(
    bool Accepted,
    string Code,
    string Message,
    ActiveRouteSnapshot? Active,
    IReadOnlyList<string> Diagnostics);

/// <summary>
/// Offline desktop owner for route release state. One immutable gate is kept per
/// flight key. The operator supplies the route document and the independently
/// pinned reviewed catalogue; the gate itself never drives COM, ATC clearances,
/// readbacks, telemetry or MSFS. Closing a window does not discard the gate while
/// this coordinator is alive.
/// </summary>
public sealed class HostRouteReleaseCoordinator
{
    private readonly object _sync = new();
    private readonly Dictionary<string, RouteReleaseGate> _gates = new(StringComparer.Ordinal);
    private readonly HostAutomaticRouteMaterialWorkspace? _automaticMaterial;
    private readonly HostLivePlanAirportIdentity? _liveAirportIdentity;

    public HostRouteReleaseCoordinator(
        HostAutomaticRouteMaterialWorkspace? automaticMaterial = null,
        HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        _automaticMaterial = automaticMaterial;
        _liveAirportIdentity = liveAirportIdentity;
    }

    /// <summary>
    /// One-click path for ordinary users: confirmed plan → automatic material
    /// (including the PC-07 OFP AIRAC assessment) → sector chain → release
    /// gate. Airport record IDs, terminal seats, ACC claims,
    /// navigation-version label and catalogue material are all derived
    /// internally from the accepted plan plus local verified data. No debug
    /// JSON is requested. Any stage failing keeps the incumbent snapshot and
    /// reports its reason; this publishes offline release state only and
    /// never bypasses the clearance/readback or reviewed-catalogue gates.
    /// Navigation diagnostics (missing FMS/MSFS evidence, cycle difference)
    /// are carried into the result even on success.
    /// </summary>
    public HostRouteReleaseResult ActivateAutomatic(
        string flightKey, SimBriefPlanResult? plan,
        IEnumerable<AiracCycleEvidence?>? referenceCycles = null)
    {
        var key = ValidateKey(flightKey);
        var workspace = _automaticMaterial ?? HostAutomaticRouteMaterialWorkspace.Load();
        var pair = plan is null ? null : _liveAirportIdentity?.Get(key, plan);
        // Explicit project-only manual input remains an OFFLINE route material
        // workflow, not proof of a simulator airport or operational clearance.
        var projectOnlyManual = plan is { Source: SimBriefPlanSource.ManualInput,
            OriginIcao: null, DestinationIcao: null, OriginAirportRecordId: not null, DestinationAirportRecordId: not null };
        var material = workspace.Prepare(plan, referenceCycles, pair,
            _liveAirportIdentity is not null && (!projectOnlyManual || pair is not null));
        if (!material.IsReady)
        {
            var diagnostics = material.Issues.Select(i => i.Code).Distinct(StringComparer.Ordinal).ToArray();
            var message = material.Issues.Count == 0
                ? "自动材料未就绪。"
                : string.Join(" ", material.Issues.Select(i => i.Reason));
            // The headline code is the blocking reason, not a non-blocking
            // navigation diagnostic that happens to be listed first.
            var blockingCode = diagnostics.FirstOrDefault(code => code is not
                ("AUTO_NAV_EVIDENCE_MISSING" or "AUTO_NAV_CYCLE_MISSING"
                    or "AUTO_NAV_CYCLE_DIFFERS"));
            return new HostRouteReleaseResult(false,
                blockingCode ?? diagnostics.FirstOrDefault() ?? "AUTO_MATERIAL_NOT_READY",
                message, Gate(key).Active, diagnostics);
        }
        // PC-07 sector chain: the automatic catalogue is built for the
        // subdivided route (mid-leg ACC handoffs inserted), so publish that
        // exact route instead of rebuilding the unexpanded flight-plan
        // route, whose route key would not match the catalogue.
        if (material.Route is null || material.CatalogJson is null)
        {
            return new HostRouteReleaseResult(false, "AUTO_MATERIAL_NOT_READY",
                "自动材料缺少展开航线或目录，未发布。", Gate(key).Active,
                new[] { "AUTO_MATERIAL_NOT_READY" });
        }
        if (!TryLoadCatalog(
                Encoding.UTF8.GetBytes(material.CatalogJson),
                material.CatalogSha256, out var catalog, out var catalogError))
        {
            return Rejected(CodeOf(catalogError ?? string.Empty),
                catalogError ?? "审核航线包无效。", key);
        }
        var result = FromDecision(
            Gate(key).Activate(material.Route, catalog), key, "ACTIVE",
            "已从已确认飞行计划发布离线放行状态；导航身份未验证，不代表 ATC 许可，不驱动 COM 或 MSFS。");
        var navigationCodes = material.Issues.Select(i => i.Code);
        var mergedDiagnostics = navigationCodes
            .Concat(result.Diagnostics)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var navigationSummary = material.Navigation?.Summary;
        return result with
        {
            Diagnostics = mergedDiagnostics,
            Message = string.IsNullOrWhiteSpace(navigationSummary)
                ? result.Message
                : $"{result.Message} {navigationSummary}"
        };
    }

    public ActiveRouteSnapshot? ActiveRoute(string flightKey) => Gate(flightKey).Active;

    public HostRouteReleaseResult ActivateFiles(
        string flightKey, string? routePath, string? catalogPath, string? expectedSha256)
    {
        var key = ValidateKey(flightKey);
        if (string.IsNullOrWhiteSpace(routePath))
            return Rejected("ROUTE_FILE_REQUIRED", "请选择路线 JSON 文件。", key);
        if (string.IsNullOrWhiteSpace(catalogPath))
            return Rejected("CATALOG_FILE_REQUIRED", "请选择审核航线包 JSON 文件。", key);

        try
        {
            var routeJson = HostRoutePreviewWorkspace.ReadBoundedText(routePath, "路线");
            var catalogBytes = HostRoutePreviewWorkspace.ReadBoundedBytes(catalogPath, "审核航线包");
            return Activate(key, routeJson, catalogBytes, expectedSha256);
        }
        catch (Exception error) when (IsInputError(error))
        {
            return Rejected("INPUT_FILE_READ", $"读取放行输入文件失败：{error.Message}", key);
        }
    }

    public HostRouteReleaseResult Activate(
        string flightKey, string? routeJson, string? catalogJson, string? expectedSha256) =>
        Activate(ValidateKey(flightKey), routeJson,
            catalogJson is null ? null : Encoding.UTF8.GetBytes(catalogJson), expectedSha256);

    /// <summary>
    /// Forms a route from the current accepted SimBrief/OFP plan and publishes it
    /// only when normalization is complete and the reviewed catalogue accepts it.
    /// Navigation identity is not validated; COM, ATC clearance and MSFS are not
    /// driven. The catalogue file and its externally pinned SHA-256 are required.
    /// </summary>
    public HostRouteReleaseResult ActivatePlanFiles(
        string flightKey, SimBriefPlanResult? plan,
        string? originAirportId, string? destinationAirportId, string? navigationVersion,
        string? departurePositionId, string? approachPositionId,
        string? catalogPath, string? expectedSha256)
    {
        var key = ValidateKey(flightKey);
        if (string.IsNullOrWhiteSpace(catalogPath))
            return Rejected("CATALOG_FILE_REQUIRED", "请选择审核航线包 JSON 文件。", key);

        try
        {
            var catalogBytes = HostRoutePreviewWorkspace.ReadBoundedBytes(catalogPath, "审核航线包");
            return ActivatePlan(key, plan, originAirportId, destinationAirportId, navigationVersion,
                departurePositionId, approachPositionId, catalogBytes, expectedSha256);
        }
        catch (Exception error) when (IsInputError(error))
        {
            return Rejected("INPUT_FILE_READ", $"读取审核航线包失败：{error.Message}", key);
        }
    }

    public HostRouteReleaseResult ActivatePlan(
        string flightKey, SimBriefPlanResult? plan,
        string? originAirportId, string? destinationAirportId, string? navigationVersion,
        string? departurePositionId, string? approachPositionId,
        string? catalogJson, string? expectedSha256) =>
        ActivatePlan(ValidateKey(flightKey), plan, originAirportId, destinationAirportId,
            navigationVersion, departurePositionId, approachPositionId,
            catalogJson is null ? null : Encoding.UTF8.GetBytes(catalogJson), expectedSha256);

    private HostRouteReleaseResult ActivatePlan(
        string key, SimBriefPlanResult? plan,
        string? originAirportId, string? destinationAirportId, string? navigationVersion,
        string? departurePositionId, string? approachPositionId,
        byte[]? catalogBytes, string? expectedSha256)
    {
        // PC-07: the advanced plan path must not bypass the OFP cycle check.
        // A missing cycle stays an UNVERIFIED diagnostic; a present-but-illegal
        // cycle fail-closes before any route is built or published.
        var navigation = HostNavigationCompatibility.Assess(plan);
        if (plan is not null && navigation.IsBlocking)
        {
            return new HostRouteReleaseResult(false,
                navigation.Issues.FirstOrDefault()?.Code ?? "AUTO_NAV_CYCLE_INVALID",
                navigation.Summary, Gate(key).Active,
                navigation.Issues.Select(i => i.Code).ToArray());
        }

        var built = SimBriefRoutePlanBuilder.Build(plan, originAirportId, destinationAirportId,
            navigationVersion, departurePositionId, approachPositionId);
        if (!built.IsUsable || !built.IsComplete)
        {
            var diagnostics = built.Issues
                .Select(issue => issue.Code)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            var message = built.Issues.Count == 0
                ? "无法从当前飞行计划形成完整航线。"
                : string.Join(" ", built.Issues.Select(issue => issue.Message));
            var code = diagnostics.Length == 0 ? "ROUTE_PLAN_INVALID" : diagnostics[0];
            return new HostRouteReleaseResult(false, code, message, Gate(key).Active, diagnostics);
        }

        if (!TryLoadCatalog(catalogBytes, expectedSha256, out var catalog, out var catalogError))
            return Rejected(CodeOf(catalogError ?? string.Empty), catalogError ?? "审核航线包无效。", key);

        return FromDecision(Gate(key).Activate(built.Plan, catalog), key, "ACTIVE",
            "已从已确认飞行计划发布离线放行状态；导航身份未验证，不代表 ATC 许可，不驱动 COM 或 MSFS。");
    }

    private HostRouteReleaseResult Activate(
        string key, string? routeJson, byte[]? catalogBytes, string? expectedSha256)
    {
        var gate = Gate(key);
        var route = HostRoutePreviewWorkspace.ParseStrict<RoutePlan>(routeJson, "路线", out var routeError);
        if (route is null)
            return Rejected("ROUTE_JSON_INVALID", routeError ?? "路线 JSON 无效。", key);

        if (!TryLoadCatalog(catalogBytes, expectedSha256, out var catalog, out var catalogError))
            return Rejected(CodeOf(catalogError ?? string.Empty), catalogError ?? "审核航线包无效。", key);

        return FromDecision(gate.Activate(route, catalog), key, "ACTIVE",
            "已发布离线放行状态；不代表 ATC 许可，不驱动 COM 或 MSFS。");
    }

    public HostRouteReleaseResult RerouteFiles(
        string flightKey, Guid expectedStamp, int activeLegIndex,
        string? confirmedFixId, string? confirmedPositionId,
        string? revisedRoutePath, string? catalogPath, string? expectedSha256)
    {
        var key = ValidateKey(flightKey);
        if (string.IsNullOrWhiteSpace(revisedRoutePath))
            return Rejected("ROUTE_FILE_REQUIRED", "请选择修订后的路线 JSON 文件。", key);
        if (string.IsNullOrWhiteSpace(catalogPath))
            return Rejected("CATALOG_FILE_REQUIRED", "请选择审核航线包 JSON 文件。", key);

        try
        {
            var revisedJson = HostRoutePreviewWorkspace.ReadBoundedText(revisedRoutePath, "修订路线");
            var catalogBytes = HostRoutePreviewWorkspace.ReadBoundedBytes(catalogPath, "审核航线包");
            return Reroute(key, expectedStamp, activeLegIndex, confirmedFixId, confirmedPositionId,
                revisedJson, catalogBytes, expectedSha256);
        }
        catch (Exception error) when (IsInputError(error))
        {
            return Rejected("INPUT_FILE_READ", $"读取改航输入文件失败：{error.Message}", key);
        }
    }

    public HostRouteReleaseResult Reroute(
        string flightKey, Guid expectedStamp, int activeLegIndex,
        string? confirmedFixId, string? confirmedPositionId,
        string? revisedRouteJson, string? catalogJson, string? expectedSha256) =>
        Reroute(ValidateKey(flightKey), expectedStamp, activeLegIndex, confirmedFixId, confirmedPositionId,
            revisedRouteJson, catalogJson is null ? null : Encoding.UTF8.GetBytes(catalogJson), expectedSha256);

    private HostRouteReleaseResult Reroute(
        string key, Guid expectedStamp, int activeLegIndex,
        string? confirmedFixId, string? confirmedPositionId,
        string? revisedRouteJson, byte[]? catalogBytes, string? expectedSha256)
    {
        var gate = Gate(key);
        var route = HostRoutePreviewWorkspace.ParseStrict<RoutePlan>(revisedRouteJson, "修订路线", out var routeError);
        if (route is null)
            return Rejected("ROUTE_JSON_INVALID", routeError ?? "修订路线 JSON 无效。", key);

        if (!TryLoadCatalog(catalogBytes, expectedSha256, out var catalog, out var catalogError))
            return Rejected(CodeOf(catalogError ?? string.Empty), catalogError ?? "审核航线包无效。", key);

        return FromDecision(gate.Reroute(expectedStamp, activeLegIndex, confirmedFixId, confirmedPositionId,
                route, catalog), key, "REROUTED",
            "已发布离线改航状态；不代表允许沿旧航线继续，也不替代 ATC 许可与复诵。");
    }

    public HostRouteReleaseResult CancelReroute(string flightKey, Guid expectedStamp)
    {
        var key = ValidateKey(flightKey);
        var gate = Gate(key);
        if (!gate.CancelReroutes(expectedStamp))
            return Rejected("STALE_ACTIVATION", "当前没有匹配的生效版本，未取消任何待处理改航。", key);

        return new HostRouteReleaseResult(true, "CANCELLED",
            "已作废未完成的改航候选，当前计划与席位保持不变。", gate.Active, Array.Empty<string>());
    }

    private static bool TryLoadCatalog(
        byte[]? catalogBytes, string? expectedSha256,
        out ReviewedRouteCatalog? catalog, out string? diagnostic)
    {
        catalog = null;
        diagnostic = null;
        if (catalogBytes is null)
            return true;

        catalog = ReviewedRouteCatalog.Load(catalogBytes, expectedSha256, out var why);
        if (catalog is not null)
            return true;

        diagnostic = string.IsNullOrWhiteSpace(why) ? "审核航线包无效。" : why;
        return false;
    }

    private HostRouteReleaseResult FromDecision(
        RouteReleaseDecision decision, string key, string successCode, string successMessage)
    {
        if (decision.Accepted)
            return new HostRouteReleaseResult(true, successCode, successMessage,
                decision.Active, Array.Empty<string>());

        var diagnostics = decision.Diagnostics;
        var message = diagnostics.Count == 0 ? "放行状态未改变。" : string.Join(" ", diagnostics);
        var code = diagnostics.Count == 0 ? "REJECTED" : CodeOf(diagnostics[0]);
        return new HostRouteReleaseResult(false, code, message, decision.Active, diagnostics);
    }

    private HostRouteReleaseResult Rejected(string code, string message, string key) =>
        new(false, code, message, Gate(key).Active, Array.Empty<string>());

    private RouteReleaseGate Gate(string flightKey)
    {
        var key = ValidateKey(flightKey);
        lock (_sync)
        {
            if (!_gates.TryGetValue(key, out var gate))
            {
                gate = new RouteReleaseGate();
                _gates.Add(key, gate);
            }
            return gate;
        }
    }

    private static string ValidateKey(string flightKey)
    {
        if (string.IsNullOrWhiteSpace(flightKey))
            throw new ArgumentException("航空器会话键不能为空。", nameof(flightKey));
        return flightKey.Trim();
    }

    private static string CodeOf(string diagnostic)
    {
        var colon = diagnostic.IndexOf(':');
        var code = colon > 0 ? diagnostic[..colon].Trim() : diagnostic.Trim();
        return code.Length == 0 ? "REJECTED" : code;
    }

    private static bool IsInputError(Exception error) =>
        error is IOException or UnauthorizedAccessException or ArgumentException
            or InvalidDataException or NotSupportedException or System.Security.SecurityException
            or DecoderFallbackException;
}
