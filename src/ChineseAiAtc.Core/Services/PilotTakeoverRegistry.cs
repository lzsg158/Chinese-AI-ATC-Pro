using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R04.09 pilot-priority takeover registry (offline, thread-safe): the one
/// authoritative per-aircraft takeover state the host propagates to the
/// individual coordinators, aligned with their existing
/// SetPilotTakeover semantics instead of a conflicting parallel state.
///
/// Engaging takeover is the safe direction: it needs only a valid aircraft
/// key and is never blocked by missing time/reason metadata. Releasing it
/// restores automation, so it requires an explicit pilot confirmation;
/// anything else leaves takeover active. Takeover stops the listed
/// automatic families only; manual functions always remain available.
/// </summary>
public sealed class PilotTakeoverRegistry
{
    private const int MaxAircraftKeyLength = 128;
    private const int MaxReasonLength = 256;

    private static readonly PilotAutomationKind[] AllAutomation =
    [
        PilotAutomationKind.VoiceRadarGuidance,
        PilotAutomationKind.AutopilotLinkage,
        PilotAutomationKind.ApproachSequencing,
        PilotAutomationKind.ApproachGuidance,
        PilotAutomationKind.RunwayConflictCheck
    ];

    private readonly object _gate = new();
    private readonly Dictionary<string, PilotTakeoverState> _states =
        new(StringComparer.Ordinal);

    /// <summary>Automatic families stopped while takeover is active.</summary>
    public static IReadOnlyList<PilotAutomationKind> StoppedAutomationKinds =>
        AllAutomation;

    public PilotTakeoverResult Apply(PilotTakeoverRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<PilotTakeoverIssue>();

        var key = NormalizeKey(request.AircraftKey);
        if (key is null)
            issues.Add(new("INVALID_AIRCRAFT_KEY",
                "航空器标识缺失、超长或含控制字符。"));
        if (!Enum.IsDefined(request.Action)
            || request.Action == PilotTakeoverAction.Unknown)
            issues.Add(new("UNDEFINED_TAKEOVER_ACTION",
                "接管动作未定义，未改变任何状态。"));
        if (request.TransitionTimeUtc is { } time && time.Offset != TimeSpan.Zero)
            issues.Add(new("TRANSITION_TIME_NOT_UTC", "接管时间必须为 UTC。"));
        if (issues.Count > 0 || key is null)
            return Reject(issues);

        var reason = NormalizeReason(request.Reason);
        lock (_gate)
        {
            var current = _states.TryGetValue(key, out var existing)
                ? existing
                : new PilotTakeoverState { AircraftKey = key };

            if (request.Action == PilotTakeoverAction.EngageTakeover)
            {
                if (current.IsTakeoverActive)
                    return new PilotTakeoverResult
                    {
                        Status = PilotTakeoverStatus.AlreadyEngaged,
                        State = current,
                        Message = "飞行员接管已处于生效状态，自动引导/联动/排序保持停止；手动功能保留。"
                    };
                var engaged = new PilotTakeoverState
                {
                    AircraftKey = key,
                    IsTakeoverActive = true,
                    EngagedAtUtc = request.TransitionTimeUtc,
                    Reason = reason,
                    StoppedAutomation = AllAutomation
                };
                _states[key] = engaged;
                return new PilotTakeoverResult
                {
                    Status = PilotTakeoverStatus.TakeoverEngaged,
                    State = engaged,
                    Message = "飞行员已接管：自动语音引导、自动驾驶联动、进近排序建议、"
                        + "自动进近引导与自动冲突判定立即停止；手动功能保留。"
                };
            }

            // Release restores automation: explicit pilot action or nothing.
            if (request.ExplicitPilotConfirmation != true)
            {
                issues.Add(new("RELEASE_NOT_EXPLICIT",
                    "恢复自动必须由飞行员显式操作确认，未确认时接管保持生效。"));
                return Reject(issues, current);
            }
            if (request.TransitionTimeUtc is { } releaseTime
                && current.EngagedAtUtc is { } engagedAt
                && releaseTime < engagedAt)
            {
                issues.Add(new("RELEASE_BEFORE_ENGAGE",
                    "解除接管时间早于接管时间，数据矛盾，已拒绝。"));
                return Reject(issues, current);
            }
            if (!current.IsTakeoverActive)
                return new PilotTakeoverResult
                {
                    Status = PilotTakeoverStatus.AlreadyReleased,
                    State = current,
                    Message = "飞行员接管未生效，无需解除；自动功能状态未改变。"
                };
            var released = new PilotTakeoverState { AircraftKey = key };
            _states[key] = released;
            return new PilotTakeoverResult
            {
                Status = PilotTakeoverStatus.TakeoverReleased,
                State = released,
                Message = "飞行员已显式解除接管，自动功能可恢复；"
                    + "自动驾驶联动仍默认关闭，须飞行员另行显式开启。"
            };
        }
    }

    /// <summary>
    /// True while takeover is active for the aircraft. An invalid key
    /// returns true (fail-closed: automation stays blocked for an aircraft
    /// that cannot be identified) instead of guessing it is free to run.
    /// </summary>
    public bool IsTakeoverActive(string? aircraftKey)
    {
        var key = NormalizeKey(aircraftKey);
        if (key is null)
            return true;
        lock (_gate)
            return _states.TryGetValue(key, out var state) && state.IsTakeoverActive;
    }

    /// <summary>Current state, or null for an invalid key.</summary>
    public PilotTakeoverState? GetState(string? aircraftKey)
    {
        var key = NormalizeKey(aircraftKey);
        if (key is null)
            return null;
        lock (_gate)
            return _states.TryGetValue(key, out var state)
                ? state
                : new PilotTakeoverState { AircraftKey = key };
    }

    /// <summary>Copies all known states, ordered by aircraft key.</summary>
    public IReadOnlyList<PilotTakeoverState> Snapshot()
    {
        lock (_gate)
            return _states.Values
                .OrderBy(state => state.AircraftKey, StringComparer.Ordinal)
                .ToArray();
    }

    private static string? NormalizeKey(string? aircraftKey)
    {
        var key = aircraftKey?.Trim();
        return string.IsNullOrEmpty(key)
            || key.Length > MaxAircraftKeyLength
            || key.Any(char.IsControl)
            ? null
            : key;
    }

    private static string? NormalizeReason(string? reason)
    {
        var value = reason?.Trim();
        if (string.IsNullOrEmpty(value))
            return null;
        value = new string(value.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (value.Length == 0)
            return null;
        return value.Length <= MaxReasonLength ? value : value[..MaxReasonLength];
    }

    private static PilotTakeoverResult Reject(
        List<PilotTakeoverIssue> issues, PilotTakeoverState? state = null) => new()
        {
            Status = PilotTakeoverStatus.Rejected,
            State = state,
            Issues = issues.ToArray(),
            Message = "接管状态未改变："
                + string.Join("；", issues.Select(issue => issue.Message))
        };
}
