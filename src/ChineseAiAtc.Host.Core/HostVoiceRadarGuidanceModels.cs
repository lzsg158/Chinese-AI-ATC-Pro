using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// One voice-guidance update fed to the host entry point (R04.08).
/// Evaluation time comes from the host clock and the evidence source from
/// the host trust gate; the caller supplies the R04.05 vector and the UTC
/// observation time of the state it was built from. The PC-10
/// auto-linkage re-runs host-registered contexts on complete snapshots
/// through this entry; callers must not invent vectors.
/// </summary>
public sealed record HostVoiceRadarGuidanceUpdate
{
    /// <summary>Optional queue request ID; generated when omitted.</summary>
    public string? RequestId { get; init; }
    public RadarVectorRequest? Vector { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }
    public AudioPriority? Priority { get; init; }
    public string? OutputChannel { get; init; }
    public DateTimeOffset? ExpiresAtUtc { get; init; }
}

/// <summary>Offline playback-adapter outcome; never claims real audio played.</summary>
public enum HostVoiceGuidanceOutcome
{
    /// <summary>Rejected by a gate or validation; nothing queued. Safe default.</summary>
    Rejected = 0,

    /// <summary>Queued offline; the default adapter played nothing.</summary>
    QueuedNotPlayed,

    /// <summary>Manual request queued offline during pilot takeover.</summary>
    ManualQueuedNotPlayed
}

/// <summary>
/// Injectable offline playback adapter, same pattern as the R14.04 ATIS
/// adapter. The default plays nothing and reports so honestly; a real
/// TTS/player adapter is a later, separately verified step.
/// </summary>
public interface IHostVoiceGuidancePlaybackAdapter
{
    HostVoiceGuidanceOutcome Dispatch(AudioRequest request);
}

public sealed class NullHostVoiceGuidancePlaybackAdapter
    : IHostVoiceGuidancePlaybackAdapter
{
    public HostVoiceGuidanceOutcome Dispatch(AudioRequest request) =>
        HostVoiceGuidanceOutcome.QueuedNotPlayed;
}

public sealed record HostVoiceRadarGuidanceResult
{
    public HostVoiceGuidanceOutcome Outcome { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public VoiceRadarGuidanceResult? CoreResult { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool IsQueued => Outcome is HostVoiceGuidanceOutcome.QueuedNotPlayed
        or HostVoiceGuidanceOutcome.ManualQueuedNotPlayed;

    /// <summary>Always false offline: queued is never reported as played.</summary>
    public bool ActuallyPlayed => false;
}

/// <summary>One bounded audit entry for voice-guidance decisions (R04.08).</summary>
public sealed record HostVoiceGuidanceAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
