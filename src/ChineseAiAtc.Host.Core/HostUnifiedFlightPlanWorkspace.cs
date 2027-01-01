using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum HostUnifiedPlanKind { SimBrief, Manual }
public enum HostUnifiedPlanConfirmationStatus { Rejected, SavedUnbound, Activated }

public sealed record HostUnifiedPlanDraft(long Revision, HostUnifiedPlanKind Kind,
    SimBriefPlanResult Plan, string? SimBriefUsername, DateTimeOffset PreviewedAtUtc);

public sealed record HostUnifiedPlanConfirmation(HostUnifiedPlanConfirmationStatus Status, string Message);

/// <summary>One main-window-lifetime workspace. Until the final explicit
/// confirmation, both input lanes are unbound drafts, not ATC session state.
/// The target snapshot must be supplied by the user-facing selector, never
/// inferred from callsign or the most recent session. UI calls are serialized.</summary>
public sealed class HostUnifiedFlightPlanWorkspace
{
    private readonly HostSessionWorkspace _sessions;
    private readonly HostFlightPlanCoordinator _coordinator;
    private readonly HostManualRouteWorkspace _airports;
    private readonly SimBriefLatestPlanProvider _provider;
    private readonly Func<DateTimeOffset> _clock;
    private readonly HostLivePlanAirportIdentity? _liveAirportIdentity;
    private long _revision;
    private long _fetchGeneration;

    public HostUnifiedFlightPlanWorkspace(HostSessionWorkspace sessions, string dataDirectory,
        SimBriefLatestPlanProvider? provider = null, Func<DateTimeOffset>? clock = null,
        HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        _sessions = sessions;
        _liveAirportIdentity = liveAirportIdentity;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _coordinator = new HostFlightPlanCoordinator(sessions, _clock, liveAirportIdentity);
        _airports = new HostManualRouteWorkspace(dataDirectory);
        _airports.Load();
        _provider = provider ?? new SimBriefLatestPlanProvider();
    }

    public IReadOnlyList<HostManualAirportChoice> Airports => _airports.Airports;
    public string AirportStatus => _airports.LoadStatus;
    public HostUnifiedPlanDraft? SimBriefDraft { get; private set; }
    public HostUnifiedPlanDraft? ManualDraft { get; private set; }
    public IReadOnlyList<AtcSessionSummary> SessionChoices => _sessions.Sessions.ToArray();

    // Editing invalidates only the edited draft, never the active plan.
    public void Invalidate(HostUnifiedPlanKind kind)
    {
        if (kind == HostUnifiedPlanKind.SimBrief)
        {
            _fetchGeneration++;
            SimBriefDraft = null;
        }
        else if (kind == HostUnifiedPlanKind.Manual) ManualDraft = null;
    }

    public SimBriefPlanResult PreviewManual(ManualFlightPlanInput input)
    {
        Invalidate(HostUnifiedPlanKind.Manual);
        var plan = UnifiedFlightPlanValidation.PreviewManual(input, _airports.Catalog);
        if (plan.IsAccepted && _liveAirportIdentity is not null)
        {
            // Reuse only a unique observed code for the exact selected record
            // in the ongoing ownship flight. It is still only a lookup hint;
            // the active plan's full pair will be independently queried.
            var origin = plan.OriginIcao ?? _liveAirportIdentity.GetObservedIdent(plan.OriginAirportRecordId);
            var destination = plan.DestinationIcao ?? _liveAirportIdentity.GetObservedIdent(plan.DestinationAirportRecordId);
            if (origin != plan.OriginIcao || destination != plan.DestinationIcao)
            {
                plan = UnifiedFlightPlanValidation.PreviewManual(input with
                {
                    OriginIcao = origin, DestinationIcao = destination
                }, _airports.Catalog);
                if (plan.IsAccepted)
                    plan = plan with { Issues = plan.Issues.Append(new SimBriefPlanIssue(
                        "MANUAL_RUNTIME_LOOKUP_HINT", "已从本次飞行的实际机场设施补充 ICAO 查询线索；激活后仍须核实完整起降对。")).ToArray() };
            }
        }
        if (plan.IsAccepted)
            ManualDraft = new(++_revision, HostUnifiedPlanKind.Manual, plan, null, _clock().ToUniversalTime());
        return plan;
    }

    public async Task<SimBriefPlanResult> ReadSimBriefAsync(string? username, bool consent,
        CancellationToken cancellationToken = default)
    {
        Invalidate(HostUnifiedPlanKind.SimBrief);
        var generation = _fetchGeneration;
        var result = await _provider.FetchLatestAsync(username, consent, cancellationToken);
        if (generation != _fetchGeneration || cancellationToken.IsCancellationRequested)
            return new() { Message = "读取请求已取消或输入已变化；原当前计划不变。",
                Issues = [new("UNIFIED_READ_STALE", "读取结果已失效。")] };
        if (result.IsAccepted)
            SimBriefDraft = new(++_revision, HostUnifiedPlanKind.SimBrief, result,
                username!.Trim(), _clock().ToUniversalTime());
        return result;
    }

    public HostUnifiedPlanConfirmation Confirm(HostUnifiedPlanKind kind, long draftRevision,
        AtcSessionSummary? selectedSession, bool pilotConfirmed)
    {
        static HostUnifiedPlanConfirmation Reject(string message) =>
            new(HostUnifiedPlanConfirmationStatus.Rejected, message + " 原当前计划不变。");
        var draft = kind switch
        {
            HostUnifiedPlanKind.SimBrief => SimBriefDraft,
            HostUnifiedPlanKind.Manual => ManualDraft,
            _ => null
        };
        if (!pilotConfirmed)
            return Reject("尚未明确确认计划。");
        if (draft is null || draft.Revision != draftRevision)
            return Reject("当前预览已失效，请重新预览。");
        if (selectedSession is null)
            return new(HostUnifiedPlanConfirmationStatus.SavedUnbound,
                "已保留待用草稿，尚未绑定会话；建立或选择会话后须再次确认。未激活。");
        var live = _sessions.GetSummary(selectedSession.AircraftKey);
        if (live is null || live.SessionId != selectedSession.SessionId
            || live.Callsign != selectedSession.Callsign)
            return Reject("所选航空器会话或呼号已改变，请重新选择真实会话。");
        // Only review a draft after explicit target selection. The old
        // coordinator and AtcSession recheck callsign and preview authority.
        var reviewed = _coordinator.ReviewUnifiedPreview(live.AircraftKey, live.SessionId,
            draft.Plan, _airports.DataDirectory);
        if (!reviewed.IsAccepted)
            return Reject(reviewed.Message);
        var activated = _coordinator.ActivatePreview(live.AircraftKey, reviewed.PreviewVersion, true);
        if (!activated.IsAccepted)
            return Reject(activated.Message);
        // Consume successful draft, but keep the actual active context in the session.
        Invalidate(kind);
        return new(HostUnifiedPlanConfirmationStatus.Activated, activated.Message);
    }

    public string FormatAirport(string? recordId, string? icao, bool showQueryHint = true) => recordId is not null
        ? (Airports.FirstOrDefault(a => a.Id == recordId)?.DisplayName ?? recordId)
            + (!showQueryHint ? "" : icao is null ? "（ICAO 查询线索待补充）" : $"（ICAO 查询线索：{icao}）")
        : icao ?? "未提供";
}
