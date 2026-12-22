namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Per-role synthesis settings. VoiceId is the default voice and ChineseVoiceId/EnglishVoiceId
/// are optional language overrides, all supplied by the future authorized TTS adapter; the Core
/// does not claim that a voice exists, is authorized or is supported by a provider.
/// Volume is 0-100, Speed is a local input range only and Style is an opaque provider value.
/// </summary>
public sealed record AudioRoleProfile
{
    public AudioRole Role { get; init; }
    public string? VoiceId { get; init; }
    public string? ChineseVoiceId { get; init; }
    public string? EnglishVoiceId { get; init; }
    public int Volume { get; init; } = 80;
    public double Speed { get; init; } = 1.0;
    public string? Style { get; init; }

    /// <summary>
    /// Optional logical output channel for this role. Null/blank uses the manager default.
    /// Distinct channels may play concurrently only when mapped to distinct physical outputs.
    /// </summary>
    public string? OutputChannel { get; init; }
}

public enum AudioSettingsUpdateStatus
{
    Updated,
    InvalidRole,
    InvalidVolume,
    InvalidSpeed,
    InvalidVoiceId,
    InvalidStyle,
    InvalidOutputChannel
}

public sealed record AudioSettingsUpdateResult
{
    public AudioSettingsUpdateStatus Status { get; init; }
    public AudioRoleProfile? Profile { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsUpdated => Status == AudioSettingsUpdateStatus.Updated;
}
