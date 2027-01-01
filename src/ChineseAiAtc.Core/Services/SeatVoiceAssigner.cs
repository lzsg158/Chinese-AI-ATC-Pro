using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 同一席位（席位键 + 语言）固定映射到同一音色，保证跨会话听感一致
/// （参考 StormATC 的席位音色分配与本地 TTS 多音色思路）。
/// </summary>
public sealed class SeatVoiceAssigner
{
    private readonly string[] _voicePool;

    public SeatVoiceAssigner(IEnumerable<string> voicePool, string defaultLanguage = "en")
    {
        _voicePool = (voicePool ?? Array.Empty<string>())
            .Where(voice => !string.IsNullOrWhiteSpace(voice))
            .Select(voice => voice.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        DefaultLanguage = string.IsNullOrWhiteSpace(defaultLanguage) ? "en" : defaultLanguage.Trim();
    }

    public string DefaultLanguage { get; }

    public int VoiceCount => _voicePool.Length;

    public IReadOnlyList<string> Voices => _voicePool;

    public SeatVoiceAssignment Assign(string seatKey, string? language = null, string? preferredVoice = null)
    {
        var key = string.IsNullOrWhiteSpace(seatKey) ? "unassigned" : seatKey.Trim();
        var lang = string.IsNullOrWhiteSpace(language) ? DefaultLanguage : language.Trim();

        if (!string.IsNullOrWhiteSpace(preferredVoice))
        {
            var preferred = preferredVoice.Trim();
            return new SeatVoiceAssignment(key, lang, preferred, IndexOfVoice(preferred));
        }

        if (_voicePool.Length == 0) return new SeatVoiceAssignment(key, lang, string.Empty, -1);

        var bucket = (int)(StableHash($"{key.ToLowerInvariant()}|{lang.ToLowerInvariant()}") % (uint)_voicePool.Length);
        return new SeatVoiceAssignment(key, lang, _voicePool[bucket], bucket);
    }

    private int IndexOfVoice(string voice)
    {
        for (var i = 0; i < _voicePool.Length; i++)
        {
            if (string.Equals(_voicePool[i], voice, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    /// <summary>FNV-1a 32 位哈希，跨进程稳定。</summary>
    public static uint StableHash(string text)
    {
        var hash = 2166136261u;
        foreach (var c in text)
        {
            hash ^= c;
            hash *= 16777619u;
        }
        return hash;
    }
}
