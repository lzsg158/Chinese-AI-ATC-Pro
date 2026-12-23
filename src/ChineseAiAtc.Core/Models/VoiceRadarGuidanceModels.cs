namespace ChineseAiAtc.Core.Models;

/// <summary>
/// One voice radar-guidance broadcast request (MOD-07 / R04.08, offline).
/// The vector itself is validated by the R04.05
/// <see cref="Services.RadarVectorInstructionValidator"/>; this request adds
/// the evidence binding around it: a whitelisted source
/// (<see cref="RunwayEvidenceSources"/>, the same whitelist as
/// R04.06/R04.07/V06), a UTC observation time and a UTC evaluation time.
/// Unknown source, stale/future evidence or an illegal vector rejects the
/// broadcast instead of speaking a guess.
/// </summary>
public sealed record VoiceRadarGuidanceRequest
{
    /// <summary>Caller-chosen unique ID; duplicates in the queue are rejected.</summary>
    public string? RequestId { get; init; }

    /// <summary>The R04.05 vector request; null is rejected, never defaulted.</summary>
    public RadarVectorRequest? Vector { get; init; }

    /// <summary>Claimed evidence source; only the RunwayEvidenceSources whitelist is trusted.</summary>
    public string? Source { get; init; }

    /// <summary>UTC time the underlying aircraft state was observed. Null = unknown.</summary>
    public DateTimeOffset? ObservedAtUtc { get; init; }

    /// <summary>UTC evaluation time. Null = unknown; freshness cannot be proven.</summary>
    public DateTimeOffset? EvaluationTimeUtc { get; init; }

    /// <summary>
    /// Queue priority. Null uses the documented guidance default
    /// (<see cref="AudioPriority.High"/>: above routine/ATIS, below
    /// safety-critical). An undefined enum value is rejected.
    /// </summary>
    public AudioPriority? Priority { get; init; }

    /// <summary>Optional logical output channel; null/blank is the default channel.</summary>
    public string? OutputChannel { get; init; }

    /// <summary>
    /// Optional absolute UTC playback expiry. Null uses evaluation time plus
    /// the options playback window. An expiry at/before evaluation time, or
    /// beyond the maximum window, is rejected: stale guidance must expire,
    /// never linger in the queue.
    /// </summary>
    public DateTimeOffset? ExpiresAtUtc { get; init; }
}

/// <summary>Voice-guidance outcome. Rejected is the safe default (0).</summary>
public enum VoiceRadarGuidanceStatus
{
    Rejected = 0,
    Queued
}

/// <summary>One rejection reason: stable code plus a Chinese explanation.</summary>
public sealed record VoiceRadarGuidanceIssue(string Code, string Message);

/// <summary>
/// Result of one voice-guidance enqueue attempt. The default instance is a
/// rejection with no instruction and no audio request. Queued means the
/// Chinese text entered the shared <see cref="Services.GlobalAudioManager"/>
/// queue only: <see cref="ActuallyPlayed"/> is always false in this offline
/// layer because no TTS/player is connected here.
/// </summary>
public sealed record VoiceRadarGuidanceResult
{
    public VoiceRadarGuidanceStatus Status { get; init; } = VoiceRadarGuidanceStatus.Rejected;
    public bool IsQueued => Status == VoiceRadarGuidanceStatus.Queued;

    /// <summary>Validated R04.05 instruction; null unless queued.</summary>
    public RadarVectorInstruction? Instruction { get; init; }

    /// <summary>Audio request placed in the shared queue; null unless queued.</summary>
    public AudioRequest? AudioRequest { get; init; }

    public IReadOnlyList<VoiceRadarGuidanceIssue> Issues { get; init; } = [];

    /// <summary>Chinese explanation; on success it states queued-not-played.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Always false offline: queued is never reported as played.</summary>
    public bool ActuallyPlayed => false;
}

/// <summary>Thresholds for <see cref="Services.VoiceRadarGuidanceService"/>.</summary>
public sealed record VoiceRadarGuidanceOptions
{
    /// <summary>Maximum evidence age; same 30 s rule as R04.06/R04.07/V06.</summary>
    public TimeSpan EvidenceMaxAge { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Default playback window when the caller sets no expiry.</summary>
    public TimeSpan PlaybackWindow { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Longest caller-supplied playback window accepted.</summary>
    public TimeSpan MaxPlaybackWindow { get; init; } = TimeSpan.FromSeconds(120);

    public void Validate()
    {
        if (EvidenceMaxAge <= TimeSpan.Zero || EvidenceMaxAge > TimeSpan.FromMinutes(10))
            throw new ArgumentException("Evidence max age must be within (0, 10 min].", nameof(EvidenceMaxAge));
        if (PlaybackWindow <= TimeSpan.Zero || PlaybackWindow > MaxPlaybackWindow)
            throw new ArgumentException("Playback window must be positive and within the maximum.", nameof(PlaybackWindow));
        if (MaxPlaybackWindow <= TimeSpan.Zero || MaxPlaybackWindow > TimeSpan.FromMinutes(10))
            throw new ArgumentException("Maximum playback window must be within (0, 10 min].", nameof(MaxPlaybackWindow));
    }
}
