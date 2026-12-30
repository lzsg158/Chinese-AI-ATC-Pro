using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// R04.08 host entry point: voice radar guidance bound to a live session.
///
/// Call chain: host guidance update ->
/// <see cref="ObserveVoiceGuidance"/> (session, trust, callsign-binding and
/// pilot-takeover gates; evaluation time from the host clock, evidence
/// source from the trust gate) -> Core
/// <see cref="VoiceRadarGuidanceService"/> (whitelist/freshness, R04.05
/// vector validation, Chinese text) -> shared
/// <see cref="GlobalAudioManager"/> queue (priority, expiry, same-channel
/// anti-overlap) -> playback adapter. The default adapter plays nothing
/// and the result says so; queued is never reported as played.
///
/// Pilot has the highest control authority: takeover immediately removes
/// this aircraft's pending guidance from the queue and cancels its active
/// guidance slot in the manager (physical stop remains the real adapter's
/// job, none is connected), automatic guidance stops, and released
/// takeover never re-queues stale guidance. A manual request through this
/// same coordinator remains available during takeover. The PC-10
/// auto-linkage in <see cref="HostFlightAutomationCoordinator"/> re-runs
/// host-registered guidance contexts on complete snapshots through this
/// coordinator; no real TTS adapter or guidance producer is connected
/// yet. Use on the host UI thread,
/// like <see cref="HostSessionWorkspace"/>.
/// </summary>
public sealed class HostVoiceRadarGuidanceCoordinator
{
    private const int MaxAuditEvents = 512;

    private readonly HostSessionWorkspace _workspace;
    private readonly GlobalAudioManager _audio;
    private readonly VoiceRadarGuidanceService _service;
    private readonly IHostVoiceGuidancePlaybackAdapter _adapter;
    private readonly Func<DateTimeOffset> _clock;
    private readonly HashSet<string> _pilotTakeover = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _pendingByAircraft =
        new(StringComparer.Ordinal);
    private readonly List<HostVoiceGuidanceAuditEvent> _audit = [];

    public HostVoiceRadarGuidanceCoordinator(
        HostSessionWorkspace workspace,
        GlobalAudioManager audio,
        IHostVoiceGuidancePlaybackAdapter? adapter = null,
        VoiceRadarGuidanceOptions? options = null,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(audio);
        _workspace = workspace;
        _audio = audio;
        _service = new VoiceRadarGuidanceService(audio, options: options);
        _adapter = adapter ?? new NullHostVoiceGuidancePlaybackAdapter();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public IReadOnlyList<HostVoiceGuidanceAuditEvent> AuditEvents => _audit.ToArray();

    /// <summary>
    /// Pilot takeover switch for one aircraft. Engaging it immediately
    /// drops the aircraft's pending guidance and cancels its active
    /// guidance slot; releasing it re-queues nothing.
    /// </summary>
    public void SetPilotTakeover(string? aircraftKey, bool takeover)
    {
        var key = RequireKey(aircraftKey);
        if (takeover)
        {
            _pilotTakeover.Add(key);
            var removed = CancelGuidanceForAircraft(key);
            Audit(key, "PilotTakeover",
                $"飞行员已接管，自动语音雷达引导停止，已移除待播引导 {removed} 条。");
        }
        else
        {
            _pilotTakeover.Remove(key);
            Audit(key, "PilotTakeoverReleased",
                "飞行员接管解除，自动语音雷达引导可恢复；已移除的旧引导不重播。");
        }
    }

    public bool IsPilotTakeoverActive(string? aircraftKey) =>
        _pilotTakeover.Contains(RequireKey(aircraftKey));

    /// <summary>Automatic voice guidance through the gates and Core service.</summary>
    public HostVoiceRadarGuidanceResult ObserveVoiceGuidance(
        string? aircraftKey,
        HostVoiceRadarGuidanceUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，语音引导未播报。");
        if (_pilotTakeover.Contains(key))
        {
            Audit(key, "VoiceGuidanceRejected", "飞行员接管中，自动语音引导停止。");
            return Reject(key, "飞行员接管中，自动语音引导停止，不覆盖人工决定。");
        }
        return Enqueue(key, update, trust, manual: false);
    }

    /// <summary>
    /// Manual voice guidance through this same coordinator (never bypassing
    /// it). Available during pilot takeover; still fail-closed on session,
    /// trust, callsign binding, source, freshness and vector legality.
    /// </summary>
    public HostVoiceRadarGuidanceResult RequestManualVoiceGuidance(
        string? aircraftKey,
        HostVoiceRadarGuidanceUpdate update,
        AircraftObservationTrust trust = AircraftObservationTrust.OperatorConfirmed)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (NormalizeKey(aircraftKey) is not { } key)
            return Reject(string.Empty, "航空器标识缺失，手动语音引导未播报。");
        return Enqueue(key, update, trust, manual: true);
    }

    private HostVoiceRadarGuidanceResult Enqueue(
        string key, HostVoiceRadarGuidanceUpdate update,
        AircraftObservationTrust trust, bool manual)
    {
        var summary = _workspace.GetSummary(key);
        if (summary is null)
            return Reject(key, "未找到航空器会话，语音引导未播报。");
        if (!IsTrusted(trust))
        {
            Audit(key, "VoiceGuidanceRejected", "观测来源不可信，语音引导未播报。");
            return Reject(key, "观测来源不可信，语音引导未播报。");
        }
        // The broadcast must address this session's aircraft, never another.
        var vectorCallsign = update.Vector?.Callsign?.Trim();
        if (!string.Equals(vectorCallsign, summary.Callsign, StringComparison.Ordinal))
        {
            Audit(key, "VoiceGuidanceRejected", "引导呼号与会话呼号不一致。");
            return Reject(key, "引导呼号与会话呼号不一致，语音引导未播报。");
        }

        var requestId = string.IsNullOrWhiteSpace(update.RequestId)
            ? $"voice-vector:{Guid.NewGuid():N}"
            : update.RequestId.Trim();
        var core = _service.EnqueueGuidance(new VoiceRadarGuidanceRequest
        {
            RequestId = requestId,
            Vector = update.Vector,
            Source = trust == AircraftObservationTrust.TrustedSimulator
                ? RunwayEvidenceSources.TrustedSimulator
                : RunwayEvidenceSources.OperatorConfirmed,
            ObservedAtUtc = update.ObservedAtUtc,
            EvaluationTimeUtc = _clock(),
            Priority = update.Priority,
            OutputChannel = update.OutputChannel,
            ExpiresAtUtc = update.ExpiresAtUtc
        });
        if (!core.IsQueued || core.AudioRequest is null)
        {
            Audit(key, manual ? "ManualVoiceGuidanceRejected" : "VoiceGuidanceRejected",
                core.Message);
            return Reject(key, core.Message, core);
        }

        TrackPending(key, core.AudioRequest.RequestId);
        _adapter.Dispatch(core.AudioRequest);
        // Offline outcome is owned here, not by the adapter: queued and
        // not played, manual or automatic. A real adapter is a later,
        // separately verified step and must not relabel this result.
        var outcome = manual
            ? HostVoiceGuidanceOutcome.ManualQueuedNotPlayed
            : HostVoiceGuidanceOutcome.QueuedNotPlayed;
        var message = core.Message;
        Audit(key, manual ? "ManualVoiceGuidanceQueued" : "VoiceGuidanceQueued", message);
        return new HostVoiceRadarGuidanceResult
        {
            Outcome = outcome,
            AircraftKey = key,
            CoreResult = core,
            Message = message
        };
    }

    /// <summary>
    /// Drops this aircraft's pending guidance and cancels its active
    /// guidance slot in the audio manager. Returns how many pending
    /// requests were removed. Physical audio stop is a real adapter's job;
    /// none is connected offline.
    /// </summary>
    public int CancelGuidanceForAircraft(string? aircraftKey)
    {
        var key = RequireKey(aircraftKey);
        if (!_pendingByAircraft.TryGetValue(key, out var ids))
            return 0;
        var removed = 0;
        foreach (var id in ids.ToArray())
        {
            if (_audio.RemovePending(id))
                removed++;
            foreach (var active in _audio.ActivePlaybacks)
            {
                if (string.Equals(active.Request.RequestId, id, StringComparison.Ordinal))
                    _audio.CancelPlayback(active.PlaybackId, "飞行员接管，语音引导取消。", _clock());
            }
        }
        _pendingByAircraft.Remove(key);
        return removed;
    }

    private void TrackPending(string key, string requestId)
    {
        if (!_pendingByAircraft.TryGetValue(key, out var ids))
        {
            ids = new HashSet<string>(StringComparer.Ordinal);
            _pendingByAircraft[key] = ids;
        }
        ids.Add(requestId);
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
        _audit.Add(new HostVoiceGuidanceAuditEvent
        {
            Timestamp = _clock(),
            AircraftKey = key,
            Kind = kind,
            Message = message
        });
        if (_audit.Count > MaxAuditEvents)
            _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
    }

    private static HostVoiceRadarGuidanceResult Reject(
        string key, string message, VoiceRadarGuidanceResult? core = null) => new()
        {
            Outcome = HostVoiceGuidanceOutcome.Rejected,
            AircraftKey = key,
            CoreResult = core,
            Message = message
        };
}
