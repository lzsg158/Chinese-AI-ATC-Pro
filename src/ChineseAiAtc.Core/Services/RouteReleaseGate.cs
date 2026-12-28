using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Verified logical chain activation; no geographic fix or boundary is inferred.</summary>
public sealed record ActiveAirspaceRouteSnapshot(Guid Stamp, long FlightPlanVersion,
    RealAtcRouteResolution Resolution, string CoverageVersion, string FrequencyVersion,
    IReadOnlyList<string> FrequencyIds);

/// <summary>
/// Offline plan, not a clearance, radio acknowledgement or evidence of simulator position.
/// Stamp belongs to this activation, not to its contents: A → B → A must not reuse it.
/// </summary>
public sealed record ActiveRouteSnapshot(
    Guid Stamp, string RouteKey, string CatalogSha256, RoutePlan Plan,
    IReadOnlyList<RouteAssignment> Assignments);

/// <summary>On rejection Active is the unchanged incumbent, never the rejected candidate.</summary>
public sealed record RouteReleaseDecision(
    bool Accepted, ActiveRouteSnapshot? Active, IReadOnlyList<string> Diagnostics);

/// <summary>
/// One instance per flight. Only the trusted host supplies the independently pinned catalogue,
/// actual current boundary and confirmed position. This gate never drives COM or AtcSession.
/// </summary>
public sealed class RouteReleaseGate
{
    private readonly object _sync;
    private readonly Action? _onActivationChanged;
    private readonly Func<int, bool>? _canPublishAt;
    internal int FirstUnflownLeg { get; private set; }
    internal ReviewedRouteCatalog? CurrentCatalog { get; private set; }

    public RouteReleaseGate() => _sync = new();

    // The offline session serializes plan publication, revocation and radio
    // dispatch on one gate. Never hold the lock during catalogue validation.
    internal RouteReleaseGate(object sync, Action onActivationChanged, Func<int, bool> canPublishAt)
    {
        _sync = sync;
        _onActivationChanged = onActivationChanged;
        _canPublishAt = canPublishAt;
    }

    private ActiveRouteSnapshot? _active;
    private ActiveAirspaceRouteSnapshot? _airspaceActive;
    public ActiveAirspaceRouteSnapshot? AirspaceActive
    {
        get { lock (_sync) return _airspaceActive; }
    }

    // Called only by the V2 owner, which checks the exact registered session,
    // current logical segment and already-flown prefix before publishing.
    internal ActiveAirspaceRouteSnapshot? PublishAirspace(
        RealAtcRouteResolution resolution, long flightPlanVersion)
    {
        if (flightPlanVersion <= 0 || !resolution.IsAvailable
            || !RealAtcRouteResolver.TryGetVerifiedMetadata(resolution,
                out var f, out var c, out var ids)) return null;
        lock (_sync)
        {
            if (_active is not null) return null;
            _airspaceActive = new(Guid.NewGuid(), flightPlanVersion, resolution, c, f, ids);
            _onActivationChanged?.Invoke();
            return _airspaceActive;
        }
    }

    public ActiveRouteSnapshot? Active
    {
        get { lock (_sync) return _active; }
    }

    public RouteReleaseDecision Activate(RoutePlan? plan, ReviewedRouteCatalog? catalog)
    {
        if (Active is not null)
            return Reject("ALREADY_ACTIVE: 已有生效计划，请按当前版本提交改航。");

        return ValidateAndPublish(null, plan, catalog, 0);
    }

    /// <summary>
    /// Supply the complete revised plan, including the already flown prefix.
    /// The anchor is the start of activeLegIndex, not a search by waypoint name.
    /// A direct or diversion can replace only the unflown portion from that boundary.
    /// </summary>
    public RouteReleaseDecision Reroute(
        Guid expectedStamp, int activeLegIndex, string? confirmedFixId, string? confirmedPositionId,
        RoutePlan? revisedPlan, ReviewedRouteCatalog? catalog)
    {
        var incumbent = Active;
        if (incumbent is null || expectedStamp != incumbent.Stamp)
            return Reject("STALE_ACTIVATION: 原航线尚未生效或已切换。");
        if (activeLegIndex < 0 || activeLegIndex >= incumbent.Plan.Legs.Count ||
            incumbent.Plan.Legs[activeLegIndex].FromFixId != confirmedFixId ||
            incumbent.Assignments[activeLegIndex].PositionId != confirmedPositionId)
            return Reject("ANCHOR_MISMATCH: 核实的航段、航点或责任席与当前版本不符。");

        return ValidateAndPublish(incumbent, revisedPlan, catalog, activeLegIndex);
    }

    /// <summary>Invalidate outstanding work but keep the current plan and assignments intact.</summary>
    public bool CancelReroutes(Guid expectedStamp)
    {
        lock (_sync)
        {
            if (_airspaceActive is { } logical && logical.Stamp == expectedStamp)
            {
                _airspaceActive = logical with { Stamp = Guid.NewGuid() };
                _onActivationChanged?.Invoke();
                return true;
            }
            if (_active is null || _active.Stamp != expectedStamp)
                return false;
            _active = _active with { Stamp = Guid.NewGuid() };
            _onActivationChanged?.Invoke();
            return true;
        }
    }

    private RouteReleaseDecision ValidateAndPublish(
        ActiveRouteSnapshot? incumbent, RoutePlan? plan, ReviewedRouteCatalog? catalog, int boundary)
    {
        if (catalog is null)
            return Reject("NO_REVIEWED_CATALOG: 缺少经独立摘要核验的目录。");
        if (plan?.Legs is null || plan.DeparturePositionId is null || plan.ApproachPositionId is null)
            return Reject("TERMINALS_REQUIRED: 须提供完整计划及离场与进近席位。");

        if (AirspaceActive is not null)
            return Reject("AIRSPACE_ACTIVE: 当前使用已验证逻辑航段，不得混用航点目录。");

        // Copy before hashing. Caller-owned lists must never change an active plan after publication.
        // Review and copying happen outside the lock; competing operations recheck the incumbent.
        var frozen = plan with { Legs = Array.AsReadOnly(plan.Legs.ToArray()) };
        var check = catalog.Check(frozen);
        if (!check.IsReady)
            return new RouteReleaseDecision(false, Active, check.Diagnostics);
        if (incumbent is not null && !PreservesBoundary(incumbent, frozen, check, boundary))
            return Reject("PREFIX_MISMATCH: 不得改写已飞航段、当前锚点或当前席位与频率。");

        lock (_sync)
        {
            if (_airspaceActive is not null || !ReferenceEquals(incumbent, _active))
                return new(false, _active, new[] { "STALE_ACTIVATION: 预检期间原版本已经改变。" });

            // A radio handoff may have advanced the leg while the plan was checked.
            // Recheck under the session lock, even if the activation stamp is unchanged.
            if (incumbent is not null && _canPublishAt?.Invoke(boundary) == false)
                return new(false, _active, new[] { "STALE_CENTER_LEG: 改航锚点回退或越过尚未交接的区调。" });

            _active = new ActiveRouteSnapshot(Guid.NewGuid(), check.RouteKey, catalog.Sha256,
                frozen, check.Assignments);
            FirstUnflownLeg = boundary;
            CurrentCatalog = catalog;
            _onActivationChanged?.Invoke();
            return new(true, _active, Array.Empty<string>());
        }
    }

    private static bool PreservesBoundary(ActiveRouteSnapshot current, RoutePlan next,
        RouteCoverageResult check, int boundary)
    {
        var prior = current.Plan;
        if (next.OriginAirportId != prior.OriginAirportId ||
            next.DeparturePositionId != prior.DeparturePositionId ||
            next.NavigationVersion != prior.NavigationVersion ||
            next.Legs.Count <= boundary ||
            next.Legs[boundary].FromFixId != prior.Legs[boundary].FromFixId ||
            next.Legs[boundary].AltitudeBandId != prior.Legs[boundary].AltitudeBandId ||
            check.Assignments[boundary] != current.Assignments[boundary])
            return false;

        for (var i = 0; i < boundary; i++)
            if (next.Legs[i] != prior.Legs[i] || check.Assignments[i] != current.Assignments[i])
                return false;
        return true;
    }

    private RouteReleaseDecision Reject(string diagnostic) => new(false, Active, new[] { diagnostic });
}
