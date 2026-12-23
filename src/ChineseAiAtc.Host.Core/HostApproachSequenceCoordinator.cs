using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// V06 host entry point: approach sequencing bound to a live session.
///
/// Call chain: host approach-traffic update ->
/// <see cref="ObserveApproachSequence"/> (session, trust and
/// pilot-takeover gates; time from the host clock) -> Core
/// <see cref="ApproachSequenceEvaluator"/> (ordering, 90-second
/// separation, cumulative delay advice). Sequencing changes no
/// session state and issues no clearance: a sequence is never a
/// landing clearance.
///
/// Pilot has the highest control authority: while takeover is active
/// for the requesting aircraft, automatic sequencing stops, but a
/// manual evaluation through this same coordinator
/// (<see cref="RequestManualApproachSequence"/>) remains available.
/// No real ETA producer exists yet and the WPF UI does not call this
/// coordinator yet. Use on the host UI thread, like
/// <see cref="HostSessionWorkspace"/>.
/// </summary>
public sealed class HostApproachSequenceCoordinator
{
    private const int MaxAuditEvents = 512;

    private readonly HostSessionWorkspace _workspace;
    private readonly ApproachSequenceEvaluator _evaluator;
    private readonly Func<DateTimeOffset> _clock;
    private readonly HashSet<string> _pilotTakeover = new(StringComparer.Ordinal);
    private readonly List<HostApproachSequenceAuditEvent> _audit = [];

    public HostApproachSequenceCoordinator(
        HostSessionWorkspace workspace,
        ApproachSequenceOptions? options = null,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _evaluator = new ApproachSequenceEvaluator(options);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public IReadOnlyList<HostApproachSequenceAuditEvent> AuditEvents => _audit.ToArray();

    public void SetPilotTakeover(string? aircraftKey, bool takeover)
    {
        var key = RequireKey(aircraftKey);
        if (takeover)
            _pilotTakeover.Add(key);
        else
            _pilotTakeover.Remove(key);
        Audit(key, takeover ? "PilotTakeover" : "PilotTakeoverReleased",
            takeover ? "飞行员已接管，自动进近排序停止。" : "飞行员接管解除，自动进近排序恢复。");
    }

    public bool IsPilotTakeoverActive(string? aircraftKey) =>
        _pilotTakeover.Contains(RequireKey(aircraftKey));

    /// <summary>Automatic sequencing through the gates and Core evaluator.</summary>
    public HostApproachSequenceResult ObserveApproachSequence(
        string? aircraftKey,
        HostApproachSequenceUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，进近排序未应用。");
        if (_workspace.GetSummary(key) is null)
            return Reject(key, "未找到航空器会话，进近排序未应用。");
        if (!IsTrusted(trust))
        {
            Audit(key, "ApproachSequenceRejected", "观测来源不可信，进近排序未应用。");
            return Reject(key, "观测来源不可信，进近排序未应用。");
        }
        if (_pilotTakeover.Contains(key))
        {
            Audit(key, "ApproachSequenceRejected", "飞行员接管中，自动进近排序停止。");
            return Reject(key, "飞行员接管中，自动进近排序停止，不覆盖人工决定。");
        }
        return Evaluate(key, update, manual: false);
    }

    /// <summary>
    /// Manual sequencing through this same coordinator (never bypassing
    /// it). Available during pilot takeover; still fail-closed on data.
    /// </summary>
    public HostApproachSequenceResult RequestManualApproachSequence(
        string? aircraftKey,
        HostApproachSequenceUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.OperatorConfirmed)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，手动进近排序未应用。");
        if (_workspace.GetSummary(key) is null)
            return Reject(key, "未找到航空器会话，手动进近排序未应用。");
        if (!IsTrusted(trust))
        {
            Audit(key, "ManualApproachSequenceRejected", "观测来源不可信，手动进近排序未应用。");
            return Reject(key, "观测来源不可信，手动进近排序未应用。");
        }
        return Evaluate(key, update, manual: true);
    }

    private HostApproachSequenceResult Evaluate(
        string key, HostApproachSequenceUpdate update, bool manual)
    {
        var evaluation = _evaluator.Evaluate(new ApproachSequenceRequest
        {
            AirportRecordId = update.AirportRecordId,
            RunwayDesignator = update.RunwayDesignator,
            EvaluationTimeUtc = _clock(),
            Approaches = update.Approaches,
            ApproachSetComplete = update.ApproachSetComplete
        });

        if (evaluation.Status == ApproachSequenceStatus.Rejected)
        {
            var message = string.Join("；", evaluation.Issues.Select(issue => issue.Message));
            Audit(key, manual ? "ManualApproachSequenceRejected" : "ApproachSequenceRejected", message);
            return Reject(key, message, evaluation);
        }

        var conflicts = evaluation.Status == ApproachSequenceStatus.SequencedWithConflicts;
        Audit(key, manual ? "ManualApproachSequence" : "ApproachSequence", evaluation.ChineseText);
        return new HostApproachSequenceResult
        {
            Status = (manual, conflicts) switch
            {
                (false, false) => HostApproachSequenceStatus.Sequenced,
                (false, true) => HostApproachSequenceStatus.SequencedWithConflicts,
                (true, false) => HostApproachSequenceStatus.ManualSequenced,
                (true, true) => HostApproachSequenceStatus.ManualSequencedWithConflicts
            },
            AircraftKey = key,
            Evaluation = evaluation,
            Message = evaluation.ChineseText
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
        _audit.Add(new HostApproachSequenceAuditEvent
        {
            Timestamp = _clock(),
            AircraftKey = key,
            Kind = kind,
            Message = message
        });
        if (_audit.Count > MaxAuditEvents)
            _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
    }

    private static HostApproachSequenceResult Reject(
        string key, string message, ApproachSequenceResult? evaluation = null) => new()
        {
            Status = HostApproachSequenceStatus.Rejected,
            AircraftKey = key,
            Evaluation = evaluation,
            Message = message
        };
}
