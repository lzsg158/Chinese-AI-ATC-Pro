using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Read-only snapshot of one session's offline readback state. It never claims
/// that audio was played; playback fields only reflect the explicit state machine.
/// </summary>
public sealed record HostReadbackSnapshot
{
    public string AircraftKey { get; init; } = string.Empty;
    public ReadbackMode Mode { get; init; }
    public FrequencyTransferMode FrequencyTransferMode { get; init; }
    public bool IsHandoffTransferAuthorized { get; init; }
    public AtcStation? PendingHandoffStation { get; init; }
    public ReadbackInstruction? PendingInstruction { get; init; }
    public ReadbackDispatchResult? LastDispatch { get; init; }
    public ReadbackVerificationResult? LastVerification { get; init; }
    public ReadbackCorrectionResult? LastCorrection { get; init; }
    public ReadbackPlaybackResult? LastPlayback { get; init; }
    public ReadbackPlaybackStatus? PlaybackStatus { get; init; }
    public string? ActivePlaybackId { get; init; }
    public int HistoryCount { get; init; }
}

/// <summary>
/// MOD-18 Host entry for the existing deterministic readback state machine.
/// It exposes mode selection, click/PTT triggers, text verification and the
/// explicit playback lifecycle to the desktop UI. It performs no audio playback,
/// no radio tuning and no clearance issue; those adapters remain computer-verified work.
/// </summary>
public sealed class HostReadbackWorkspace
{
    private readonly HostSessionWorkspace _sessions;

    public HostReadbackWorkspace(HostSessionWorkspace sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        _sessions = sessions;
    }

    public HostReadbackSnapshot? GetSnapshot(string? aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey) || !TrySession(aircraftKey.Trim(), out var session))
            return null;

        return new HostReadbackSnapshot
        {
            AircraftKey = aircraftKey.Trim(),
            Mode = session!.ReadbackMode,
            FrequencyTransferMode = session.FrequencyTransferMode,
            IsHandoffTransferAuthorized = session.IsHandoffTransferAuthorized,
            PendingHandoffStation = session.PendingHandoffStation,
            PendingInstruction = session.PendingReadbackInstruction,
            LastDispatch = session.LastReadbackDispatch,
            LastVerification = session.ReadbackHistory.Count == 0 ? null : session.ReadbackHistory[^1],
            LastCorrection = session.LastReadbackCorrection,
            LastPlayback = session.LastReadbackPlayback,
            PlaybackStatus = session.LastReadbackPlaybackStatus,
            ActivePlaybackId = session.ActiveReadbackPlaybackId,
            HistoryCount = session.ReadbackHistory.Count
        };
    }

    /// <summary>
    /// Sets a readback instruction for previewing the readback flow. The caller
    /// must label preview instructions explicitly and must not present them as
    /// controller clearances. Existing pending readback is replaced.
    /// </summary>
    public ReadbackDispatchResult SetPreviewInstruction(string aircraftKey, ReadbackInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        var session = RequireLegacySession(aircraftKey);
        session.SetPendingReadbackInstruction(instruction);
        return session.LastReadbackDispatch!;
    }

    public ReadbackDispatchResult ConfigureMode(string aircraftKey, ReadbackMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        return RequireSession(aircraftKey).ConfigureReadbackMode(mode);
    }

    public void ConfigureTransferMode(string aircraftKey, FrequencyTransferMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        RequireSession(aircraftKey).ConfigureFrequencyTransferMode(mode);
    }

    public HandoffTransferAuthorizationResult AuthorizeManualTransfer(
        string aircraftKey, HandoffTransferTrigger trigger)
    {
        if (!Enum.IsDefined(trigger))
            throw new ArgumentOutOfRangeException(nameof(trigger));
        return RequireSession(aircraftKey).AuthorizeManualHandoffTransfer(trigger);
    }

    public ReadbackDispatchResult Dispatch(string aircraftKey, ReadbackTrigger trigger)
    {
        if (!Enum.IsDefined(trigger))
            throw new ArgumentOutOfRangeException(nameof(trigger));
        return RequireLegacySession(aircraftKey).TryDispatchPendingReadback(trigger);
    }

    /// <summary>Detailed four-level evaluation of a readback (Strict/Standard/Relaxed/Confirm)
    /// without advancing the existing readback state machine.</summary>
    public ReadbackEvaluation? EvaluateDetailed(string aircraftKey, string pilotReadback,
        ReadbackStrictness strictness = ReadbackStrictness.Standard) =>
        _sessions.EvaluateReadback(aircraftKey, pilotReadback, strictness);

    public ReadbackVerificationResult Verify(string aircraftKey, string pilotReadback) =>
        RequireLegacySession(aircraftKey).VerifyReadback(pilotReadback);

    public ReadbackPlaybackResult StartPlayback(string aircraftKey) =>
        RequireLegacySession(aircraftKey).StartReadbackPlayback();

    public ReadbackPlaybackResult CompletePlayback(string aircraftKey, string playbackId) =>
        RequireLegacySession(aircraftKey).CompleteReadbackPlayback(playbackId);

    public ReadbackPlaybackResult FailPlayback(string aircraftKey, string playbackId, string? reason = null) =>
        RequireLegacySession(aircraftKey).FailReadbackPlayback(playbackId, reason);

    public ReadbackPlaybackResult CancelPlayback(string aircraftKey, string playbackId, string? reason = null) =>
        RequireLegacySession(aircraftKey).CancelReadbackPlayback(playbackId, reason);

    private AtcSession RequireLegacySession(string aircraftKey)
    {
        if (_sessions.Speech is not null)
            throw new InvalidOperationException("语音运行时接管后，请使用统一通话入口及设备回执，禁止手工模拟复诵状态。");
        return RequireSession(aircraftKey);
    }

    private AtcSession RequireSession(string aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey) || !TrySession(aircraftKey.Trim(), out var session))
            throw new InvalidOperationException("未找到所选航空器会话。");
        return session!;
    }

    private bool TrySession(string aircraftKey, out AtcSession? session)
    {
        if (!_sessions.TryGetSession(aircraftKey, out session))
            return false;
        return session is not null;
    }
}
