namespace ChineseAiAtc.Host.Core;

/// <summary>Session-local Doubao usage guard (PC-12). The provider quota is
/// unknown offline, so this never claims quota status; it only caps local
/// session consumption (STT audio seconds at 16kHz/16-bit/mono, TTS
/// characters) and fails closed once a cap is reached, so a stuck loop
/// cannot burn unbounded cloud usage. Caps are conservative defaults, not
/// provider limits. Thread-safe; counts only admitted work.</summary>
public sealed class HostSpeechUsageGuard
{
    public const long DefaultMaxSttPcmBytes = 32_000L * 60 * 60; // 1h of 16kHz PCM
    public const long DefaultMaxTtsCharacters = 200_000;

    private readonly object _gate = new();
    private long _sttPcmBytes;
    private long _ttsCharacters;

    public HostSpeechUsageGuard(
        long maxSttPcmBytes = DefaultMaxSttPcmBytes,
        long maxTtsCharacters = DefaultMaxTtsCharacters)
    {
        MaxSttPcmBytes = maxSttPcmBytes > 0 ? maxSttPcmBytes : 0;
        MaxTtsCharacters = maxTtsCharacters > 0 ? maxTtsCharacters : 0;
    }

    public long MaxSttPcmBytes { get; }
    public long MaxTtsCharacters { get; }
    public long SttPcmBytesUsed { get { lock (_gate) return _sttPcmBytes; } }
    public long TtsCharactersUsed { get { lock (_gate) return _ttsCharacters; } }

    public bool TryAdmitStt(long pcmBytes)
    {
        if (pcmBytes <= 0) return false;
        lock (_gate)
        {
            if (_sttPcmBytes > MaxSttPcmBytes - pcmBytes) return false;
            _sttPcmBytes += pcmBytes;
            return true;
        }
    }

    public bool TryAdmitTts(long characters)
    {
        if (characters <= 0) return false;
        lock (_gate)
        {
            if (_ttsCharacters > MaxTtsCharacters - characters) return false;
            _ttsCharacters += characters;
            return true;
        }
    }

    public string StatusText =>
        $"本会话豆包用量（本地计数，非云端额度）：识别音频 {SttPcmBytesUsed / 32_000.0:F0}/{MaxSttPcmBytes / 32_000} 秒，" +
        $"合成 {TtsCharactersUsed}/{MaxTtsCharacters} 字符；云端额度状态未知。";
}
