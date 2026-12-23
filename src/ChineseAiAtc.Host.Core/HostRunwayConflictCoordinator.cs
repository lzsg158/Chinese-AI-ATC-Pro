using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// R04.07 host entry point: runway-occupancy / ground-air conflict check
/// bound to live sessions.
///
/// Call chain: host occupancy/approach evidence update ->
/// <see cref="ObserveRunwayConflict"/> (session, trust and
/// pilot-takeover gates; subject identity and callsign from the live
/// session, time from the host clock) -> Core
/// <see cref="RunwayConflictEvaluator"/> (deterministic evidence,
/// completeness and conflict rules). The check itself changes no
/// session state and issues no clearance.
///
/// Pilot has the highest control authority: while takeover is active,
/// automatic checks stop entirely, but a manual check through this same
/// coordinator (<see cref="RequestManualRunwayConflictCheck"/>) always
/// remains available. <see cref="BuildApproachRunwayObservation"/>
/// exposes the trusted conclusion in the R04.06 evidence shape so the
/// approach go-around path can consume it without new semantics.
/// No real occupancy producer exists yet: Bridge supplies no runway
/// occupancy data and the WPF UI does not call this coordinator yet.
/// Use on the host UI thread, like <see cref="HostSessionWorkspace"/>.
/// </summary>
public sealed class HostRunwayConflictCoordinator
{
    private const int MaxAuditEvents = 512;

    private readonly HostSessionWorkspace _workspace;
    private readonly RunwayConflictEvaluator _evaluator;
    private readonly Func<DateTimeOffset> _clock;
    private readonly HashSet<string> _pilotTakeover = new(StringComparer.Ordinal);
    private readonly List<HostRunwayConflictAuditEvent> _audit = [];

    public HostRunwayConflictCoordinator(
        HostSessionWorkspace workspace,
        RunwayConflictOptions? options = null,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _evaluator = new RunwayConflictEvaluator(options);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>Bounded audit trail of conflict decisions, oldest first.</summary>
    public IReadOnlyList<HostRunwayConflictAuditEvent> AuditEvents => _audit.ToArray();

    /// <summary>
    /// Pilot takeover switch for one aircraft. While active, automatic
    /// runway-conflict checks are fully stopped for that aircraft.
    /// </summary>
    public void SetPilotTakeover(string aircraftKey, bool takeover)
    {
        var key = aircraftKey.Trim();
        if (takeover)
            _pilotTakeover.Add(key);
        else
            _pilotTakeover.Remove(key);
        Audit(key, takeover ? "PilotTakeover" : "PilotTakeoverReleased",
            takeover ? "飞行员已接管，自动地空冲突判定停止。" : "飞行员接管解除，自动地空冲突判定恢复。");
    }

    public bool IsPilotTakeoverActive(string aircraftKey) =>
        _pilotTakeover.Contains(aircraftKey.Trim());

    /// <summary>
    /// Automatic check through the gates and the Core evaluator.
    /// Any gate or validation rejection changes no state.
    /// </summary>
    public HostRunwayConflictResult ObserveRunwayConflict(
        string aircraftKey,
        HostRunwayConflictUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator)
    {
        ArgumentNullException.ThrowIfNull(update);
        var key = aircraftKey.Trim();
        if (_workspace.GetSummary(key) is null)
            return Reject(key, "未找到航空器会话，地空冲突判定未应用。");
        if (!IsTrusted(trust))
        {
            Audit(key, "RunwayConflictRejected", "观测来源不可信，地空冲突判定未应用。");
            return Reject(key, "观测来源不可信，地空冲突判定未应用。");
        }
        if (_pilotTakeover.Contains(key))
        {
            Audit(key, "RunwayConflictRejected", "飞行员接管中，自动地空冲突判定停止。");
            return Reject(key, "飞行员接管中，自动地空冲突判定停止，不覆盖人工决定。");
        }
        return Evaluate(key, update, manual: false);
    }

    /// <summary>
    /// Manual check through this same coordinator (never bypassing it).
    /// Available during pilot takeover; still fail-closed on data.
    /// </summary>
    public HostRunwayConflictResult RequestManualRunwayConflictCheck(
        string aircraftKey,
        HostRunwayConflictUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.OperatorConfirmed)
    {
        ArgumentNullException.ThrowIfNull(update);
        var key = aircraftKey.Trim();
        if (_workspace.GetSummary(key) is null)
            return Reject(key, "未找到航空器会话，手动地空冲突判定未应用。");
        if (!IsTrusted(trust))
        {
            Audit(key, "ManualRunwayConflictRejected", "观测来源不可信，手动地空冲突判定未应用。");
            return Reject(key, "观测来源不可信，手动地空冲突判定未应用。");
        }
        return Evaluate(key, update, manual: true);
    }

    /// <summary>
    /// Minimal R04.06 wiring: run the same gated check and express only
    /// the trusted runway conclusion as R04.06 evidence. Accepted with
    /// no other occupant becomes Clear, a trusted other-occupant
    /// conflict becomes Occupied, anything else stays Unknown so the
    /// approach evaluator keeps its existing fail-closed semantics.
    /// </summary>
    public RunwayOccupancyObservation BuildApproachRunwayObservation(
        string aircraftKey,
        HostRunwayConflictUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator)
    {
        var result = ObserveRunwayConflict(aircraftKey, update, trust);
        var state = RunwayOccupancyState.Unknown;
        if (update.Operation != RunwayOperation.Landing)
            state = RunwayOccupancyState.Unknown;
        else
        if (result.Evaluation is { } evaluation)
        {
            if (evaluation.IsAccepted)
                state = RunwayOccupancyState.Clear;
            else if (evaluation.TrustedRunwayState == RunwayOccupancyState.Occupied
                && evaluation.ConflictingAircraftIds.Count > 0)
                state = RunwayOccupancyState.Occupied;
        }

        return new RunwayOccupancyObservation
        {
            State = state,
            // Whitelist source mapped from the trust gate above, so the
            // R04.06 evaluator accepts this trusted conclusion; an
            // untrusted caller stays untrusted there too.
            Source = trust switch
            {
                AircraftObservationTrust.TrustedSimulator =>
                    RunwayEvidenceSources.TrustedSimulator,
                AircraftObservationTrust.OperatorConfirmed =>
                    RunwayEvidenceSources.OperatorConfirmed,
                _ => "Untrusted"
            },
            ObservedAtUtc = _clock(),
            AirportRecordId = update.AirportRecordId,
            RunwayDesignator = update.RunwayDesignator,
            CoversFullRunway = state == RunwayOccupancyState.Unknown ? null : true
        };
    }

    private HostRunwayConflictResult Evaluate(
        string key, HostRunwayConflictUpdate update, bool manual)
    {
        var summary = _workspace.GetSummary(key)!;
        var evaluation = _evaluator.Evaluate(new RunwayConflictRequest
        {
            SubjectAircraftId = key,
            SubjectCallsign = summary.Callsign,
            Operation = update.Operation,
            AirportRecordId = update.AirportRecordId,
            RunwayDesignator = update.RunwayDesignator,
            EvaluationTimeUtc = _clock(),
            SubjectEstimatedSecondsToTouchdown = update.SubjectEstimatedSecondsToTouchdown,
            RunwayObservation = update.RunwayObservation,
            Occupants = update.Occupants,
            OccupantSetComplete = update.OccupantSetComplete,
            Approaches = update.Approaches,
            ApproachSetComplete = update.ApproachSetComplete
        });

        if (!evaluation.IsAccepted)
        {
            var message = string.Join("；", evaluation.Issues.Select(issue => issue.Message));
            Audit(key, manual ? "ManualRunwayConflictRejected" : "RunwayConflictRejected", message);
            return Reject(key, message, evaluation);
        }

        Audit(key, manual ? "ManualRunwayConflictClear" : "RunwayConflictClear",
            evaluation.ChineseText);
        return new HostRunwayConflictResult
        {
            Status = manual
                ? HostRunwayConflictStatus.ManualNoConflictFound
                : HostRunwayConflictStatus.NoConflictFound,
            AircraftKey = key,
            Evaluation = evaluation,
            Message = evaluation.ChineseText
        };
    }

    private static bool IsTrusted(AircraftObservationTrust trust) =>
        trust is AircraftObservationTrust.TrustedSimulator
            or AircraftObservationTrust.OperatorConfirmed;

    private void Audit(string key, string kind, string message)
    {
        _audit.Add(new HostRunwayConflictAuditEvent
        {
            Timestamp = _clock(),
            AircraftKey = key,
            Kind = kind,
            Message = message
        });
        if (_audit.Count > MaxAuditEvents)
            _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
    }

    private static HostRunwayConflictResult Reject(
        string key, string message, RunwayConflictResult? evaluation = null) => new()
        {
            Status = HostRunwayConflictStatus.Rejected,
            AircraftKey = key,
            Evaluation = evaluation,
            Message = message
        };
}
