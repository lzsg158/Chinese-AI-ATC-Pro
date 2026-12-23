using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// R04.09 unified pilot-takeover entry point: one action stops automatic
/// voice guidance (R04.08), autopilot linkage (V07), approach sequencing
/// (V06), approach guidance (R04.06) and runway-conflict checks (R04.07)
/// for an aircraft, by propagating to each wired coordinator's existing
/// SetPilotTakeover switch. The Core <see cref="PilotTakeoverRegistry"/>
/// is the authoritative state; no conflicting parallel state is invented:
/// <see cref="IsTakeoverActive"/> also honours a takeover engaged directly
/// on any wired coordinator, and a unified release clears every wired
/// coordinator.
///
/// Integration boundary, stated plainly: only coordinators passed to the
/// constructor are switched. Every result lists the integrated and the
/// not-integrated coordinators by name; an unwired coordinator's state is
/// not changed and must not be assumed stopped. Manual functions (manual
/// voice guidance, manual sequencing, manual go-around, manual conflict
/// check) remain available during takeover through their own coordinators.
///
/// Engaging is the safe direction and works even without a live session
/// (blocking automation for an unknown key can only stop automation).
/// Releasing restores automation, so it requires the pilot's explicit
/// confirmation and a live session; anything else leaves takeover active
/// everywhere. Releasing never re-enables linkage (V07 stays off until
/// explicitly enabled) and never re-queues removed voice guidance.
/// Use on the host UI thread, like <see cref="HostSessionWorkspace"/>.
/// </summary>
public sealed class HostPilotTakeoverCoordinator
{
    private const int MaxAuditEvents = 512;

    public const string VoiceGuidanceName = "HostVoiceRadarGuidanceCoordinator(R04.08)";
    public const string LinkageName = "HostAutopilotLinkageCoordinator(V07)";
    public const string SequencingName = "HostApproachSequenceCoordinator(V06)";
    public const string ApproachGuidanceName = "HostApproachGuidanceCoordinator(R04.06)";
    public const string RunwayConflictName = "HostRunwayConflictCoordinator(R04.07)";

    private readonly HostSessionWorkspace _workspace;
    private readonly PilotTakeoverRegistry _registry = new();
    private readonly Func<DateTimeOffset> _clock;
    private readonly HostVoiceRadarGuidanceCoordinator? _voice;
    private readonly HostAutopilotLinkageCoordinator? _linkage;
    private readonly HostApproachSequenceCoordinator? _sequencing;
    private readonly HostApproachGuidanceCoordinator? _approachGuidance;
    private readonly HostRunwayConflictCoordinator? _runwayConflict;
    private readonly List<HostPilotTakeoverAuditEvent> _audit = [];

    public HostPilotTakeoverCoordinator(
        HostSessionWorkspace workspace,
        HostVoiceRadarGuidanceCoordinator? voiceGuidance = null,
        HostAutopilotLinkageCoordinator? linkage = null,
        HostApproachSequenceCoordinator? sequencing = null,
        HostApproachGuidanceCoordinator? approachGuidance = null,
        HostRunwayConflictCoordinator? runwayConflict = null,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _voice = voiceGuidance;
        _linkage = linkage;
        _sequencing = sequencing;
        _approachGuidance = approachGuidance;
        _runwayConflict = runwayConflict;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public IReadOnlyList<HostPilotTakeoverAuditEvent> AuditEvents => _audit.ToArray();

    /// <summary>Coordinators wired into this unified entry point.</summary>
    public IReadOnlyList<string> IntegratedCoordinators => Names(wired: true);

    /// <summary>Known coordinators not wired in; not switched by this entry point.</summary>
    public IReadOnlyList<string> NotIntegratedCoordinators => Names(wired: false);

    /// <summary>
    /// True while takeover is active in the registry or on any wired
    /// coordinator (a direct SetPilotTakeover there is honoured, not
    /// overridden). An invalid key returns true: automation stays blocked
    /// for an aircraft that cannot be identified.
    /// </summary>
    public bool IsTakeoverActive(string? aircraftKey)
    {
        if (NormalizeKey(aircraftKey) is not { } key)
            return true;
        return _registry.IsTakeoverActive(key)
            || (_voice?.IsPilotTakeoverActive(key) ?? false)
            || (_linkage?.IsPilotTakeoverActive(key) ?? false)
            || (_sequencing?.IsPilotTakeoverActive(key) ?? false)
            || (_approachGuidance?.IsPilotTakeoverActive(key) ?? false)
            || (_runwayConflict?.IsPilotTakeoverActive(key) ?? false);
    }

    /// <summary>
    /// Pilot takes over now: registry first, then every wired coordinator.
    /// Pending voice guidance is dropped and linkage disengages as part of
    /// their own takeover switches.
    /// </summary>
    public HostPilotTakeoverResult EngageTakeover(
        string? aircraftKey, string? reason = null)
    {
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，接管状态未改变。");
        var core = _registry.Apply(new PilotTakeoverRequest
        {
            AircraftKey = key,
            Action = PilotTakeoverAction.EngageTakeover,
            TransitionTimeUtc = _clock(),
            Reason = reason
        });
        if (core.Status == PilotTakeoverStatus.Rejected)
            return Reject(key, core.Message, core);
        Propagate(key, takeover: true);
        var sessionNote = _workspace.GetSummary(key) is null
            ? "（未找到航空器会话，仍已阻断该标识的自动功能。）"
            : string.Empty;
        var message = core.Message + sessionNote + BoundaryNote();
        Audit(key, "PilotTakeoverEngaged", message);
        return Result(
            core.Status == PilotTakeoverStatus.AlreadyEngaged
                ? HostPilotTakeoverStatus.AlreadyEngaged
                : HostPilotTakeoverStatus.TakeoverEngaged,
            key, core, message);
    }

    /// <summary>
    /// Pilot explicitly releases takeover, restoring automation on every
    /// wired coordinator. Without explicit confirmation, or without a live
    /// session, nothing changes anywhere.
    /// </summary>
    public HostPilotTakeoverResult ReleaseTakeover(
        string? aircraftKey, bool explicitPilotConfirmation)
    {
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，接管状态未改变。");
        if (_workspace.GetSummary(key) is null)
        {
            Audit(key, "PilotTakeoverReleaseRejected", "未找到航空器会话，拒绝恢复自动。");
            return Reject(key, "未找到航空器会话，拒绝恢复自动；接管保持生效。");
        }
        var core = _registry.Apply(new PilotTakeoverRequest
        {
            AircraftKey = key,
            Action = PilotTakeoverAction.ReleaseTakeover,
            ExplicitPilotConfirmation = explicitPilotConfirmation,
            TransitionTimeUtc = _clock()
        });
        if (core.Status == PilotTakeoverStatus.Rejected)
        {
            Audit(key, "PilotTakeoverReleaseRejected", core.Message);
            return Reject(key, core.Message, core);
        }
        // Clear every wired coordinator too, including a takeover that was
        // engaged directly on one of them.
        Propagate(key, takeover: false);
        var message = core.Message + BoundaryNote();
        Audit(key, "PilotTakeoverReleased", message);
        return Result(
            core.Status == PilotTakeoverStatus.AlreadyReleased
                ? HostPilotTakeoverStatus.AlreadyReleased
                : HostPilotTakeoverStatus.TakeoverReleased,
            key, core, message);
    }

    private void Propagate(string key, bool takeover)
    {
        _voice?.SetPilotTakeover(key, takeover);
        _linkage?.SetPilotTakeover(key, takeover);
        _sequencing?.SetPilotTakeover(key, takeover);
        _approachGuidance?.SetPilotTakeover(key, takeover);
        _runwayConflict?.SetPilotTakeover(key, takeover);
    }

    private IReadOnlyList<string> Names(bool wired)
    {
        var all = new (string Name, bool Wired)[]
        {
            (VoiceGuidanceName, _voice is not null),
            (LinkageName, _linkage is not null),
            (SequencingName, _sequencing is not null),
            (ApproachGuidanceName, _approachGuidance is not null),
            (RunwayConflictName, _runwayConflict is not null)
        };
        return all.Where(entry => entry.Wired == wired)
            .Select(entry => entry.Name).ToArray();
    }

    private string BoundaryNote()
    {
        var notIntegrated = NotIntegratedCoordinators;
        return notIntegrated.Count == 0
            ? "已切换全部已接入协调器；手动功能保留。"
            : $"已切换已接入协调器；未接入、未切换：{string.Join("、", notIntegrated)}。手动功能保留。";
    }

    private static string? NormalizeKey(string? aircraftKey)
    {
        var key = aircraftKey?.Trim();
        return string.IsNullOrWhiteSpace(key) ? null : key;
    }

    private void Audit(string key, string kind, string message)
    {
        _audit.Add(new HostPilotTakeoverAuditEvent
        {
            Timestamp = _clock(),
            AircraftKey = key,
            Kind = kind,
            Message = message
        });
        if (_audit.Count > MaxAuditEvents)
            _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
    }

    private HostPilotTakeoverResult Result(
        HostPilotTakeoverStatus status, string key,
        PilotTakeoverResult core, string message) => new()
        {
            Status = status,
            AircraftKey = key,
            IsTakeoverActive = IsTakeoverActive(key),
            CoreResult = core,
            IntegratedCoordinators = IntegratedCoordinators,
            NotIntegratedCoordinators = NotIntegratedCoordinators,
            Message = message
        };

    private HostPilotTakeoverResult Reject(
        string key, string message, PilotTakeoverResult? core = null) => new()
        {
            Status = HostPilotTakeoverStatus.Rejected,
            AircraftKey = key,
            IsTakeoverActive = key.Length == 0 || IsTakeoverActive(key),
            CoreResult = core,
            IntegratedCoordinators = IntegratedCoordinators,
            NotIntegratedCoordinators = NotIntegratedCoordinators,
            Message = message
        };
}
