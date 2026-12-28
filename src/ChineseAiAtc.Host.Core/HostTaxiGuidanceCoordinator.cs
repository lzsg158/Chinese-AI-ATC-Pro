using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// MOD-10 host entry: green arrow / HUD / deviation guidance bound to
/// a live session. Automatic guidance stops during pilot takeover;
/// manual guidance through this same coordinator remains available.
/// No in-game renderer is wired yet: ActuallyDisplayed stays false.
/// </summary>
public sealed class HostTaxiGuidanceCoordinator
{
    private const int MaxAuditEvents = 512;
    private readonly HostSessionWorkspace _workspace;
    private readonly TaxiGuidanceEvaluator _evaluator;
    private readonly Func<DateTimeOffset> _clock;
    private readonly HashSet<string> _takeover = new(StringComparer.Ordinal);
    private readonly List<HostTaxiGuidanceAuditEvent> _audit = [];

    public HostTaxiGuidanceCoordinator(HostSessionWorkspace workspace,
        TaxiGuidanceOptions? options = null, Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _evaluator = new TaxiGuidanceEvaluator(options);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public IReadOnlyList<HostTaxiGuidanceAuditEvent> AuditEvents => _audit.ToArray();

    public void SetPilotTakeover(string? aircraftKey, bool takeover)
    {
        var key = RequireKey(aircraftKey);
        if (takeover) _takeover.Add(key); else _takeover.Remove(key);
        Audit(key, takeover ? "PilotTakeover" : "PilotTakeoverReleased",
            takeover ? "飞行员已接管，自动滑行引导停止。" : "飞行员接管解除。");
    }

    public bool IsPilotTakeoverActive(string? aircraftKey) =>
        _takeover.Contains(RequireKey(aircraftKey));

    public HostTaxiGuidanceResult ObserveTaxiGuidance(string? aircraftKey,
        HostTaxiGuidanceUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator) =>
        Evaluate(aircraftKey, update, trust, manual: false);

    public HostTaxiGuidanceResult RequestManualTaxiGuidance(string? aircraftKey,
        HostTaxiGuidanceUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.OperatorConfirmed) =>
        Evaluate(aircraftKey, update, trust, manual: true);

    private HostTaxiGuidanceResult Evaluate(string? aircraftKey,
        HostTaxiGuidanceUpdate update, AircraftObservationTrust trust, bool manual)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，滑行引导未应用。");
        if (_workspace.GetSummary(key) is null)
            return Reject(key, "未找到航空器会话，滑行引导未应用。");
        if (trust is not (AircraftObservationTrust.TrustedSimulator
            or AircraftObservationTrust.OperatorConfirmed))
        {
            Audit(key, "TaxiGuidanceRejected", "观测来源不可信，滑行引导未应用。");
            return Reject(key, "观测来源不可信，滑行引导未应用。");
        }
        if (!manual && _takeover.Contains(key))
        {
            Audit(key, "TaxiGuidanceRejected", "飞行员接管中，自动滑行引导停止。");
            return Reject(key, "飞行员接管中，自动滑行引导停止，不覆盖人工决定。");
        }
        var guidance = _evaluator.Evaluate(new TaxiGuidanceRequest
        {
            AirportRecordId = update.AirportRecordId,
            EvaluationTimeUtc = _clock(),
            Position = update.Position,
            RouteNodes = update.RouteNodes,
            RouteSetComplete = update.RouteSetComplete,
            ConfirmedNodeIds = update.ConfirmedNodeIds
        });
        if (!guidance.IsAccepted)
        {
            var message = string.Join("；", guidance.Issues.Select(i => i.Message));
            Audit(key, "TaxiGuidanceRejected", message);
            return new()
            {
                Status = HostTaxiGuidanceStatus.Rejected,
                AircraftKey = key,
                Guidance = guidance,
                Message = message
            };
        }
        Audit(key, manual ? "ManualTaxiGuidance" : "TaxiGuidance", guidance.HudText);
        return new()
        {
            Status = manual ? HostTaxiGuidanceStatus.ManualGuided : HostTaxiGuidanceStatus.Guided,
            AircraftKey = key,
            Guidance = guidance,
            Message = guidance.HudText
        };
    }

    private static string? NormalizeKey(string? k) =>
        string.IsNullOrWhiteSpace(k?.Trim()) ? null : k.Trim();
    private static string RequireKey(string? k) => NormalizeKey(k)
        ?? throw new ArgumentException("Aircraft key is required.", nameof(k));

    private void Audit(string key, string kind, string message)
    {
        _audit.Add(new() { Timestamp = _clock(), AircraftKey = key, Kind = kind, Message = message });
        if (_audit.Count > MaxAuditEvents) _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
    }

    private static HostTaxiGuidanceResult Reject(string key, string message) =>
        new() { Status = HostTaxiGuidanceStatus.Rejected, AircraftKey = key, Message = message };
}
