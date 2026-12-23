using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// R04.06 host entry point: approach guidance, go-around and tower-handoff
/// suggestion applied to live sessions.
///
/// Call chain: host telemetry/evidence update ->
/// <see cref="ApplyApproachUpdate"/> (session, trust, pilot-takeover and
/// Approach-phase gates; callsign from the live session, time from the host
/// clock) -> Core <see cref="ApproachGuidanceEvaluator"/> (deterministic
/// stabilized-gate / low-altitude / evidence rules) ->
/// <see cref="HostSessionWorkspace.TransitionFlightPhase"/> for go-around.
///
/// Pilot has the highest control authority: while takeover is active,
/// automatic application stops entirely, but a manual go-around through
/// this same coordinator always remains available. Tower handoff is only
/// suggested, never applied as a station change, because a handoff is not
/// complete until the actual COM frequency is verified (R03.04). A tower
/// handoff suggestion is not a landing clearance.
/// Use on the host UI thread, like <see cref="HostSessionWorkspace"/>.
/// </summary>
public sealed class HostApproachGuidanceCoordinator
{
    private const int MaxAuditEvents = 512;

    private readonly HostSessionWorkspace _workspace;
    private readonly ApproachGuidanceEvaluator _evaluator;
    private readonly Func<DateTimeOffset> _clock;
    private readonly HashSet<string> _pilotTakeover = new(StringComparer.Ordinal);
    private readonly List<HostApproachAuditEvent> _audit = [];

    public HostApproachGuidanceCoordinator(
        HostSessionWorkspace workspace,
        ApproachGuidanceOptions? options = null,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _evaluator = new ApproachGuidanceEvaluator(options);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>Bounded audit trail of approach decisions, oldest first.</summary>
    public IReadOnlyList<HostApproachAuditEvent> AuditEvents => _audit.ToArray();

    /// <summary>
    /// Pilot takeover switch for one aircraft. While active, automatic
    /// approach application is fully stopped for that aircraft.
    /// </summary>
    public void SetPilotTakeover(string? aircraftKey, bool takeover)
    {
        var key = RequireKey(aircraftKey);
        if (takeover)
            _pilotTakeover.Add(key);
        else
            _pilotTakeover.Remove(key);
        Audit(key, takeover ? "PilotTakeover" : "PilotTakeoverReleased",
            takeover ? "飞行员已接管，自动进近引导停止。" : "飞行员接管解除，自动进近引导恢复。");
    }

    public bool IsPilotTakeoverActive(string? aircraftKey) =>
        _pilotTakeover.Contains(RequireKey(aircraftKey));

    /// <summary>
    /// Applies one approach update through the gates and the Core
    /// evaluator. Any gate or validation rejection changes no state.
    /// </summary>
    public HostApproachApplicationResult ApplyApproachUpdate(
        string? aircraftKey,
        HostApproachUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (NormalizeKey(aircraftKey) is not { } key)
        {
            Audit(string.Empty, "ApproachRejected", "航空器标识缺失，进近引导未应用。");
            return Reject(string.Empty, FlightPhase.Unknown,
                "航空器标识缺失，进近引导未应用。");
        }
        var summary = _workspace.GetSummary(key);
        if (summary is null)
            return Reject(key, FlightPhase.Unknown, "未找到航空器会话，进近引导未应用。");

        var phase = summary.CurrentFlightPhase;
        if (!IsTrusted(trust))
        {
            Audit(key, "ApproachRejected", "观测来源不可信，进近引导未应用。");
            return Reject(key, phase, "观测来源不可信，进近引导未应用。");
        }
        if (_pilotTakeover.Contains(key))
        {
            Audit(key, "ApproachRejected", "飞行员接管中，自动进近引导停止。");
            return Reject(key, phase, "飞行员接管中，自动进近引导停止，不覆盖人工决定。");
        }
        if (phase != FlightPhase.Approach)
        {
            Audit(key, "ApproachRejected", $"当前阶段 {phase} 不是进近，进近引导未应用。");
            return Reject(key, phase, "当前阶段不是进近，进近引导未应用。");
        }

        var evaluation = _evaluator.Evaluate(new ApproachGuidanceRequest
        {
            Callsign = summary.Callsign,
            AirportRecordId = update.AirportRecordId,
            RunwayDesignator = update.RunwayDesignator,
            EvaluationTimeUtc = _clock(),
            LocalizerState = update.LocalizerState,
            GlideslopeState = update.GlideslopeState,
            GearState = update.GearState,
            RadioAltitudeFeet = update.RadioAltitudeFeet,
            AirspeedKnots = update.AirspeedKnots,
            TargetSpeedKnots = update.TargetSpeedKnots,
            VerticalSpeedFpm = update.VerticalSpeedFpm,
            GoAroundAltitudeMeters = update.GoAroundAltitudeMeters,
            RunwayObservation = update.RunwayObservation,
            LandingClearance = update.LandingClearance
        });

        if (!evaluation.IsAccepted)
        {
            var message = string.Join("；", evaluation.Issues.Select(issue => issue.Message));
            Audit(key, "ApproachRejected", message);
            return Reject(key, phase, message, evaluation);
        }

        switch (evaluation.Action)
        {
            case ApproachGuidanceAction.GoAround:
            {
                var transition = _workspace.TransitionFlightPhase(
                    key, FlightPhase.Approach, FlightPhase.GoAround);
                if (!transition.IsAccepted)
                {
                    Audit(key, "ApproachRejected", transition.Message);
                    return Reject(key, phase, transition.Message, evaluation);
                }
                Audit(key, "GoAroundApplied", evaluation.ChineseText);
                return Result(HostApproachApplicationStatus.GoAroundApplied, key,
                    phase, FlightPhase.GoAround, evaluation, evaluation.ChineseText);
            }
            case ApproachGuidanceAction.HandoffToTower:
                // Suggestion only: station change requires COM verification.
                Audit(key, "HandoffSuggested", evaluation.ChineseText);
                return Result(HostApproachApplicationStatus.HandoffSuggested, key,
                    phase, phase, evaluation, evaluation.ChineseText);
            default:
                Audit(key, "ContinueApproach", evaluation.ChineseText);
                return Result(HostApproachApplicationStatus.ContinueApproach, key,
                    phase, phase, evaluation, evaluation.ChineseText);
        }
    }

    /// <summary>
    /// Manual go-around through this same coordinator (never bypassing it).
    /// Available during pilot takeover; requires an Approach or Landing
    /// session and goes through the normal phase transition path.
    /// </summary>
    public HostApproachApplicationResult RequestManualGoAround(string? aircraftKey)
    {
        if (NormalizeKey(aircraftKey) is not { } key)
        {
            Audit(string.Empty, "ManualGoAroundRejected", "航空器标识缺失，手动复飞未应用。");
            return Reject(string.Empty, FlightPhase.Unknown,
                "航空器标识缺失，手动复飞未应用。");
        }
        var summary = _workspace.GetSummary(key);
        if (summary is null)
            return Reject(key, FlightPhase.Unknown, "未找到航空器会话，手动复飞未应用。");

        var phase = summary.CurrentFlightPhase;
        if (phase is not (FlightPhase.Approach or FlightPhase.Landing))
        {
            Audit(key, "ManualGoAroundRejected", $"当前阶段 {phase} 不能复飞。");
            return Reject(key, phase, "当前阶段不是进近或着陆，不能复飞。");
        }

        var transition = _workspace.TransitionFlightPhase(key, phase, FlightPhase.GoAround);
        if (!transition.IsAccepted)
        {
            Audit(key, "ManualGoAroundRejected", transition.Message);
            return Reject(key, phase, transition.Message);
        }

        // No invented altitude: default to the published procedure.
        var message = $"{summary.Callsign}，复飞，按公布复飞程序上升，等待进一步指令。";
        Audit(key, "ManualGoAroundApplied", message);
        return Result(HostApproachApplicationStatus.ManualGoAroundApplied, key,
            phase, FlightPhase.GoAround, null, message);
    }

    private static string? NormalizeKey(string? aircraftKey) =>
        string.IsNullOrWhiteSpace(aircraftKey) ? null : aircraftKey.Trim();

    private static string RequireKey(string? aircraftKey) =>
        NormalizeKey(aircraftKey)
        ?? throw new ArgumentException("航空器标识不能为空。", nameof(aircraftKey));

    private static bool IsTrusted(AircraftObservationTrust trust) =>
        trust is AircraftObservationTrust.TrustedSimulator
            or AircraftObservationTrust.OperatorConfirmed;

    private void Audit(string key, string kind, string message)
    {
        _audit.Add(new HostApproachAuditEvent
        {
            Timestamp = _clock(),
            AircraftKey = key,
            Kind = kind,
            Message = message
        });
        if (_audit.Count > MaxAuditEvents)
            _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
    }

    private HostApproachApplicationResult Reject(
        string key, FlightPhase phase, string message,
        ApproachGuidanceResult? evaluation = null) =>
        Result(HostApproachApplicationStatus.Rejected, key, phase, phase, evaluation, message);

    private static HostApproachApplicationResult Result(
        HostApproachApplicationStatus status, string key,
        FlightPhase previous, FlightPhase current,
        ApproachGuidanceResult? evaluation, string message) => new()
        {
            Status = status,
            AircraftKey = key,
            PreviousPhase = previous,
            CurrentPhase = current,
            Evaluation = evaluation,
            Message = message
        };
}
