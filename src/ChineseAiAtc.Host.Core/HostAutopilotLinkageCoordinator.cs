using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// V07 host entry point: optional autopilot linkage bound to a live
/// session. Linkage is off by default for every aircraft and turns on
/// only through the pilot's explicit <see cref="EnableLinkage"/> action;
/// manual control (<see cref="NotifyManualControl"/>) or pilot takeover
/// disengages it immediately and it stays off until explicitly enabled
/// again (releasing takeover never re-enables linkage).
///
/// Call chain: pilot enable action -> <see cref="EvaluateLinkage"/>
/// (session, trust, callsign-binding gates; enable/manual/takeover state
/// from this coordinator, time from the host clock, source from the trust
/// gate) -> Core <see cref="AutopilotLinkageEvaluator"/> (fail-closed
/// decision, command model). No real autopilot is connected: a prepared
/// command is never sent and never reported as executed. Use on the host
/// UI thread, like <see cref="HostSessionWorkspace"/>.
/// </summary>
public sealed class HostAutopilotLinkageCoordinator
{
    private const int MaxAuditEvents = 512;

    private readonly HostSessionWorkspace _workspace;
    private readonly AutopilotLinkageEvaluator _evaluator;
    private readonly Func<DateTimeOffset> _clock;
    private readonly HashSet<string> _enabled = new(StringComparer.Ordinal);
    private readonly HashSet<string> _disengagedByPilot = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pilotTakeover = new(StringComparer.Ordinal);
    private readonly List<HostAutopilotLinkageAuditEvent> _audit = [];

    public HostAutopilotLinkageCoordinator(
        HostSessionWorkspace workspace,
        AutopilotLinkageOptions? options = null,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _evaluator = new AutopilotLinkageEvaluator(options: options);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public IReadOnlyList<HostAutopilotLinkageAuditEvent> AuditEvents => _audit.ToArray();

    /// <summary>Current linkage state; Disabled unless explicitly enabled.</summary>
    public AutopilotLinkageState GetLinkageState(string? aircraftKey)
    {
        var key = RequireKey(aircraftKey);
        if (_enabled.Contains(key))
            return AutopilotLinkageState.Enabled;
        return _disengagedByPilot.Contains(key)
            ? AutopilotLinkageState.DisengagedByPilot
            : AutopilotLinkageState.Disabled;
    }

    /// <summary>
    /// Pilot's explicit enable action. Rejected while takeover is active
    /// (release takeover first) or without a live session; enabling alone
    /// prepares and executes nothing.
    /// </summary>
    public HostAutopilotLinkageResult EnableLinkage(string? aircraftKey)
    {
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，联动未开启。");
        if (_workspace.GetSummary(key) is null)
            return Reject(key, "未找到航空器会话，联动未开启。");
        if (_pilotTakeover.Contains(key))
        {
            Audit(key, "LinkageEnableRejected", "飞行员接管中，联动不能开启。");
            return Reject(key, "飞行员接管中，自动驾驶联动不能开启；先显式解除接管。");
        }
        _enabled.Add(key);
        _disengagedByPilot.Remove(key);
        Audit(key, "LinkageEnabled", "飞行员已显式开启自动驾驶联动（离线，未连接真实自动驾驶）。");
        return new HostAutopilotLinkageResult
        {
            Status = HostAutopilotLinkageStatus.LinkageEnabled,
            AircraftKey = key,
            State = AutopilotLinkageState.Enabled,
            Message = "自动驾驶联动已由飞行员显式开启；离线未连接真实自动驾驶，未执行任何指令。"
        };
    }

    /// <summary>Pilot switches linkage off; always allowed.</summary>
    public HostAutopilotLinkageResult DisableLinkage(string? aircraftKey)
    {
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，联动状态未改变。");
        _enabled.Remove(key);
        Audit(key, "LinkageDisabled", "飞行员已关闭自动驾驶联动。");
        return new HostAutopilotLinkageResult
        {
            Status = HostAutopilotLinkageStatus.LinkageDisabled,
            AircraftKey = key,
            State = GetLinkageState(key),
            Message = "自动驾驶联动已关闭；未执行任何联动指令。"
        };
    }

    /// <summary>
    /// Manual control input: linkage disengages immediately and stays off
    /// until the pilot explicitly enables it again.
    /// </summary>
    public HostAutopilotLinkageResult NotifyManualControl(string? aircraftKey)
    {
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，联动状态未改变。");
        _enabled.Remove(key);
        _disengagedByPilot.Add(key);
        Audit(key, "LinkageDisengagedManual", "检测到手动操作，联动立即解除。");
        return new HostAutopilotLinkageResult
        {
            Status = HostAutopilotLinkageStatus.DisengagedByPilot,
            AircraftKey = key,
            State = AutopilotLinkageState.DisengagedByPilot,
            Message = "检测到飞行员手动操作，自动驾驶联动已立即解除；未执行任何联动指令。"
        };
    }

    /// <summary>
    /// Pilot takeover switch, aligned with the other coordinators.
    /// Engaging disengages linkage immediately; releasing never
    /// re-enables it (explicit enable is still required).
    /// </summary>
    public void SetPilotTakeover(string? aircraftKey, bool takeover)
    {
        var key = RequireKey(aircraftKey);
        if (takeover)
        {
            _pilotTakeover.Add(key);
            _enabled.Remove(key);
            _disengagedByPilot.Add(key);
            Audit(key, "PilotTakeover", "飞行员已接管，自动驾驶联动解除。");
        }
        else
        {
            _pilotTakeover.Remove(key);
            Audit(key, "PilotTakeoverReleased",
                "飞行员接管解除；联动仍关闭，须飞行员显式开启。");
        }
    }

    public bool IsPilotTakeoverActive(string? aircraftKey) =>
        _pilotTakeover.Contains(RequireKey(aircraftKey));

    /// <summary>One linkage evaluation through the gates and Core evaluator.</summary>
    public HostAutopilotLinkageResult EvaluateLinkage(
        string? aircraftKey,
        HostAutopilotLinkageUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，未联动。");
        var summary = _workspace.GetSummary(key);
        if (summary is null)
            return Reject(key, "未找到航空器会话，未联动。");
        if (!IsTrusted(trust))
        {
            Audit(key, "LinkageRejected", "观测来源不可信，未联动。");
            return Reject(key, "观测来源不可信，未联动、未执行。");
        }
        var vectorCallsign = update.Vector?.Callsign?.Trim();
        if (update.Vector is not null
            && !string.Equals(vectorCallsign, summary.Callsign, StringComparison.Ordinal))
        {
            Audit(key, "LinkageRejected", "联动呼号与会话呼号不一致。");
            return Reject(key, "联动呼号与会话呼号不一致，未联动、未执行。");
        }

        var core = _evaluator.Evaluate(new AutopilotLinkageRequest
        {
            PilotExplicitlyEnabled = _enabled.Contains(key),
            ManualControlDetected = false,
            PilotTakeoverActive = _pilotTakeover.Contains(key),
            Vector = update.Vector,
            Source = trust == AircraftObservationTrust.TrustedSimulator
                ? RunwayEvidenceSources.TrustedSimulator
                : RunwayEvidenceSources.OperatorConfirmed,
            ObservedAtUtc = update.ObservedAtUtc,
            EvaluationTimeUtc = _clock()
        });

        var status = core.Status switch
        {
            AutopilotLinkageStatus.DisabledNotLinked =>
                HostAutopilotLinkageStatus.DisabledNotLinked,
            AutopilotLinkageStatus.DisengagedByPilot =>
                HostAutopilotLinkageStatus.DisengagedByPilot,
            AutopilotLinkageStatus.CommandPreparedNotExecuted =>
                HostAutopilotLinkageStatus.CommandPreparedNotExecuted,
            _ => HostAutopilotLinkageStatus.Rejected
        };
        Audit(key, $"Linkage{core.Status}", core.Message);
        return new HostAutopilotLinkageResult
        {
            Status = status,
            AircraftKey = key,
            State = core.State,
            CoreResult = core,
            Message = core.Message
        };
    }

    private static bool IsTrusted(AircraftObservationTrust trust) =>
        trust is AircraftObservationTrust.TrustedSimulator
            or AircraftObservationTrust.OperatorConfirmed;

    private static string? NormalizeKey(string? aircraftKey)
    {
        var key = aircraftKey?.Trim();
        return string.IsNullOrWhiteSpace(key) ? null : key;
    }

    private static string RequireKey(string? aircraftKey) =>
        NormalizeKey(aircraftKey)
        ?? throw new ArgumentException("Aircraft key is required.", nameof(aircraftKey));

    private void Audit(string key, string kind, string message)
    {
        _audit.Add(new HostAutopilotLinkageAuditEvent
        {
            Timestamp = _clock(),
            AircraftKey = key,
            Kind = kind,
            Message = message
        });
        if (_audit.Count > MaxAuditEvents)
            _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
    }

    private HostAutopilotLinkageResult Reject(string key, string message) => new()
    {
        Status = HostAutopilotLinkageStatus.Rejected,
        AircraftKey = key,
        State = key.Length == 0
            ? AutopilotLinkageState.Disabled
            : GetLinkageState(key),
        Message = message
    };
}
