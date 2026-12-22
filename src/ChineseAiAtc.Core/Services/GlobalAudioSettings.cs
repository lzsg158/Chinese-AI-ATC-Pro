using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Thread-safe in-memory per-role audio settings. It validates local input bounds and
/// normalizes optional text, but it does not list, authorize or play provider voices.
/// Channel mapping, persistence and the TTS adapter remain later work.
/// </summary>
public sealed class GlobalAudioSettings
{
    public const int DefaultVolume = 80;
    public const double DefaultSpeed = 1.0;
    public const double MinSpeed = 0.5;
    public const double MaxSpeed = 2.0;
    public const int MaxVoiceIdLength = 128;
    public const int MaxStyleLength = 64;

    private readonly object _gate = new();
    private readonly Dictionary<AudioRole, AudioRoleProfile> _profiles = new();

    public GlobalAudioSettings()
    {
        foreach (var role in Enum.GetValues<AudioRole>())
            _profiles[role] = CreateDefault(role);
    }

    /// <summary>Returns profiles for every role ordered by AudioRole value.</summary>
    public IReadOnlyList<AudioRoleProfile> Snapshot()
    {
        lock (_gate)
            return _profiles.Values.OrderBy(profile => (int)profile.Role).ToArray();
    }

    /// <summary>Returns a role profile or null for an undefined role.</summary>
    public AudioRoleProfile? GetProfile(AudioRole role)
    {
        lock (_gate)
            return _profiles.TryGetValue(role, out var profile) ? profile : null;
    }

    /// <summary>
    /// Validates and replaces one role's settings. Invalid input never changes the stored profile.
    /// Empty or whitespace VoiceId/Style is normalized to null. Voice authorization and provider
    /// support are not checked here.
    /// </summary>
    public AudioSettingsUpdateResult UpdateProfile(AudioRoleProfile? profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (!Enum.IsDefined(profile.Role))
            return Reject(AudioSettingsUpdateStatus.InvalidRole, "音频角色无效。");

        if (profile.Volume is < 0 or > 100)
            return Reject(AudioSettingsUpdateStatus.InvalidVolume, "音量必须在 0 至 100 之间。");

        if (double.IsNaN(profile.Speed)
            || double.IsInfinity(profile.Speed)
            || profile.Speed < MinSpeed
            || profile.Speed > MaxSpeed)
            return Reject(
                AudioSettingsUpdateStatus.InvalidSpeed,
                $"语速必须在 {MinSpeed:0.0} 至 {MaxSpeed:0.0} 之间。");

        var voiceId = NormalizeOptional(profile.VoiceId);
        if (voiceId is { Length: > MaxVoiceIdLength })
            return Reject(
                AudioSettingsUpdateStatus.InvalidVoiceId,
                $"音色 ID 长度不能超过 {MaxVoiceIdLength} 个字符。");

        var style = NormalizeOptional(profile.Style);
        if (style is { Length: > MaxStyleLength })
            return Reject(
                AudioSettingsUpdateStatus.InvalidStyle,
                $"风格值长度不能超过 {MaxStyleLength} 个字符。");

        var normalized = profile with { VoiceId = voiceId, Style = style };
        lock (_gate)
        {
            _profiles[normalized.Role] = normalized;
            return new AudioSettingsUpdateResult
            {
                Status = AudioSettingsUpdateStatus.Updated,
                Profile = normalized,
                Message = "音频角色设置已更新。"
            };
        }
    }

    /// <summary>Restores defaults for every role and returns how many profiles were reset.</summary>
    public int Reset()
    {
        lock (_gate)
        {
            var count = _profiles.Count;
            foreach (var role in Enum.GetValues<AudioRole>())
                _profiles[role] = CreateDefault(role);
            return count;
        }
    }

    private static AudioRoleProfile CreateDefault(AudioRole role) =>
        new()
        {
            Role = role,
            VoiceId = null,
            Volume = DefaultVolume,
            Speed = DefaultSpeed,
            Style = null
        };

    private static string? NormalizeOptional(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static AudioSettingsUpdateResult Reject(
        AudioSettingsUpdateStatus status, string message) =>
        new()
        {
            Status = status,
            Message = message
        };
}
