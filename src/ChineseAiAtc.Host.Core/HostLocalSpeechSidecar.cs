using System.Buffers.Binary;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Configuration for the optional loopback speech sidecar (Whisper STT, Kokoro/Piper TTS).
/// The sidecar binds to loopback only and carries no credentials; a non-loopback URI is rejected
/// so a configuration mistake cannot silently ship recorded speech to a remote host.
/// </summary>
public sealed record LocalSpeechSidecarOptions
{
    public Uri BaseUri { get; init; } = new("http://127.0.0.1:8765/");
    public string? SttModel { get; init; }
    public string? Language { get; init; } = "zh";
    public string? TtsVoice { get; init; }
    public string? TtsEngine { get; init; }
    public double TimeoutSeconds { get; init; } = 60;
}

/// <summary>Availability reported by the sidecar's /health endpoint. Parsed defensively; a
/// malformed or partial response is reported as unavailable rather than guessed.</summary>
public sealed record LocalSpeechSidecarHealth(
    bool SttAvailable,
    string? SttEngine,
    IReadOnlyList<string> TtsEngines,
    string? DefaultTtsEngine);

/// <summary>
/// Client for tools/speech-sidecar/sidecar.py: raw PCM → Whisper transcript and text → WAV
/// (Kokoro or Piper). Engine errors are never surfaced to the Host UI or logs; a failed request
/// simply reports no recognition / no audio so the caller can fall back to text or another engine.
/// </summary>
public sealed class HostLocalSpeechSidecarClient : IDisposable
{
    public const int ExpectedSttSampleRate = 16000;

    private readonly HttpClient _http;
    private readonly Uri _baseUri;
    private readonly LocalSpeechSidecarOptions _options;

    public HostLocalSpeechSidecarClient(LocalSpeechSidecarOptions options, HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.BaseUri);
        if (!IsLoopbackUri(options.BaseUri))
            throw new ArgumentException("Speech sidecar base URI must be a loopback http URI.", nameof(options));
        if (options.TimeoutSeconds <= 0 || options.TimeoutSeconds > 600)
            throw new ArgumentOutOfRangeException(nameof(options), "TimeoutSeconds must be between 0 and 600.");

        _options = options;
        _baseUri = options.BaseUri.AbsoluteUri.EndsWith("/", StringComparison.Ordinal)
            ? options.BaseUri
            : new Uri(options.BaseUri.AbsoluteUri + "/");
        _http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        _http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
    }

    public Uri BaseUri => _baseUri;

    /// <summary>Only localhost / 127.0.0.0/8 / ::1 http URIs are accepted; the sidecar has no auth.</summary>
    public static bool IsLoopbackUri(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttp) return false;
        if (!string.IsNullOrEmpty(uri.UserInfo)) return false;
        if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return true;
        return System.Net.IPAddress.TryParse(uri.Host, out var address) && System.Net.IPAddress.IsLoopback(address);
    }

    public async Task<LocalSpeechSidecarHealth?> CheckHealthAsync(CancellationToken token = default)
    {
        try
        {
            using var response = await _http.GetAsync(new Uri(_baseUri, "health"), token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
            var root = document.RootElement;
            var sttAvailable = false;
            string? sttEngine = null;
            if (root.TryGetProperty("stt", out var stt) && stt.ValueKind == JsonValueKind.Object)
            {
                sttAvailable = stt.TryGetProperty("available", out var available) && available.ValueKind == JsonValueKind.True;
                if (stt.TryGetProperty("engine", out var engine) && engine.ValueKind == JsonValueKind.String)
                    sttEngine = engine.GetString();
            }
            var engines = new List<string>();
            string? defaultEngine = null;
            if (root.TryGetProperty("tts", out var tts) && tts.ValueKind == JsonValueKind.Object)
            {
                if (tts.TryGetProperty("engines", out var list) && list.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in list.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Object
                            && item.TryGetProperty("available", out var up) && up.ValueKind == JsonValueKind.True
                            && item.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                            && name.GetString() is { Length: > 0 } text)
                            engines.Add(text);
                    }
                }
                if (tts.TryGetProperty("default", out var def) && def.ValueKind == JsonValueKind.String)
                    defaultEngine = def.GetString();
            }
            return new LocalSpeechSidecarHealth(sttAvailable, sttEngine, engines, defaultEngine);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            return null;
        }
    }

    /// <summary>Posts raw 16 kHz 16-bit mono PCM to /stt. A missing engine or a non-JSON reply is
    /// reported as a non-final recognition with no text.</summary>
    public async Task<HostSpeechRecognition> RecognizeAsync(ReadOnlyMemory<byte> pcm, CancellationToken token = default)
    {
        if (pcm.IsEmpty) return new(false, null, null);
        try
        {
            var query = new StringBuilder("stt?sample_rate=").Append(ExpectedSttSampleRate);
            if (!string.IsNullOrWhiteSpace(_options.Language))
                query.Append("&language=").Append(Uri.EscapeDataString(_options.Language.Trim()));
            using var content = new ByteArrayContent(pcm.ToArray());
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            using var response = await _http.PostAsync(new Uri(_baseUri, query.ToString()), content, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return new(false, null, null);
            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
            if (!document.RootElement.TryGetProperty("text", out var textElement) || textElement.ValueKind != JsonValueKind.String)
                return new(false, null, null);
            var text = textElement.GetString()?.Trim();
            return new(!string.IsNullOrWhiteSpace(text), string.IsNullOrWhiteSpace(text) ? null : text, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            return new(false, null, null);
        }
    }

    /// <summary>Requests WAV synthesis and returns the decoded 16-bit mono PCM plus sample rate.
    /// Any unexpected format or failure returns null so the caller can try the next engine.</summary>
    public async Task<HostSynthesizedSpeech?> SynthesizeAsync(
        string text, string? voice, double speed, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var payload = new Dictionary<string, object?>
            {
                ["text"] = text,
                ["voice"] = voice ?? _options.TtsVoice ?? string.Empty,
                ["speed"] = speed <= 0 ? 1.0 : speed,
                ["language"] = _options.Language ?? string.Empty,
                ["engine"] = _options.TtsEngine ?? "auto",
            };
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync(new Uri(_baseUri, "tts"), content, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            var bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
            return TryReadMonoPcmWav(bytes, out var pcm, out var sampleRate) && pcm.Length > 0
                ? new HostSynthesizedSpeech(pcm, sampleRate)
                : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            return null;
        }
    }

    /// <summary>Accepts only RIFF/WAVE with 16-bit mono PCM; anything else is refused.</summary>
    public static bool TryReadMonoPcmWav(byte[] wav, out byte[] pcm, out int sampleRate)
    {
        pcm = Array.Empty<byte>();
        sampleRate = 0;
        if (wav is null || wav.Length < 12) return false;
        if (wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F'
            || wav[8] != 'W' || wav[9] != 'A' || wav[10] != 'V' || wav[11] != 'E') return false;

        int position = 12;
        int channels = 0, bits = 0, rate = 0, dataOffset = -1, dataLength = 0;
        var span = wav.AsSpan();
        while (position + 8 <= wav.Length)
        {
            var id = Encoding.ASCII.GetString(wav, position, 4);
            int size = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(position + 4, 4));
            if (size < 0) return false;
            int body = position + 8;
            if (id == "fmt " && size >= 16 && body + 16 <= wav.Length)
            {
                channels = BinaryPrimitives.ReadInt16LittleEndian(span.Slice(body + 2, 2));
                rate = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(body + 4, 4));
                bits = BinaryPrimitives.ReadInt16LittleEndian(span.Slice(body + 14, 2));
            }
            else if (id == "data")
            {
                dataOffset = body;
                dataLength = Math.Min(size, Math.Max(0, wav.Length - body));
            }
            long next = (long)body + size + (size & 1);
            if (next > int.MaxValue) return false;
            position = (int)next;
        }
        if (dataOffset < 0 || channels != 1 || bits != 16 || rate <= 0) return false;
        pcm = new byte[dataLength];
        Buffer.BlockCopy(wav, dataOffset, pcm, 0, dataLength);
        sampleRate = rate;
        return true;
    }

    public void Dispose() => _http.Dispose();
}

/// <summary>IHostSpeechRecognizer backed by the loopback sidecar. Does not implement capture:
/// callers still supply the explicit IHostSpeechCapture boundary.</summary>
public sealed class HostLocalSpeechSidecarRecognizer(HostLocalSpeechSidecarClient client) : IHostSpeechRecognizer
{
    public Task<HostSpeechRecognition> RecognizeAsync(ReadOnlyMemory<byte> pcm, CancellationToken token)
        => client.RecognizeAsync(pcm, token);
}

/// <summary>IHostSpeechSynthesizer backed by the loopback sidecar. Voice and speed come from the
/// queued AudioRequest's own Synthesis snapshot; defaults from LocalSpeechSidecarOptions apply when
/// the request does not carry them.</summary>
public sealed class HostLocalSpeechSidecarSynthesizer(HostLocalSpeechSidecarClient client) : IHostSpeechSynthesizer
{
    public Task<HostSynthesizedSpeech?> SynthesizeAsync(AudioRequest exactRequest, CancellationToken token)
    {
        if (exactRequest is null) throw new ArgumentNullException(nameof(exactRequest));
        var voice = exactRequest.Synthesis?.VoiceId;
        var speed = exactRequest.Synthesis?.Speed ?? 1.0;
        return client.SynthesizeAsync(exactRequest.Text, voice, speed, token);
    }
}

/// <summary>Composes HostSpeechAdapters around the loopback sidecar with the caller-supplied
/// capture and output devices. IsOfflineSimulation stays false: a sidecar that is not running
/// fails closed (no recognition, no audio) rather than pretending to be a device simulator.</summary>
public sealed class HostLocalSpeechSidecarAdapters : IDisposable
{
    public HostLocalSpeechSidecarAdapters(
        LocalSpeechSidecarOptions options,
        IHostSpeechCapture capture,
        IHostAudioOutput output,
        HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(capture);
        ArgumentNullException.ThrowIfNull(output);
        Client = new HostLocalSpeechSidecarClient(options, handler);
        Adapters = new HostSpeechAdapters(
            capture,
            new HostLocalSpeechSidecarRecognizer(Client),
            new HostLocalSpeechSidecarSynthesizer(Client),
            output,
            IsOfflineSimulation: false);
    }

    public HostLocalSpeechSidecarClient Client { get; }
    public HostSpeechAdapters Adapters { get; }
    public void Dispose() => Client.Dispose();
}

/// <summary>Ordered recognition fallback: the first provider returning a final non-empty
/// transcript wins; otherwise the first provider's non-final result is returned. An exception
/// from a provider is treated as "no result" so a stopped sidecar never blocks text entry.</summary>
public sealed class HostFallbackSpeechRecognizer : IHostSpeechRecognizer
{
    private readonly IReadOnlyList<IHostSpeechRecognizer> _providers;

    public HostFallbackSpeechRecognizer(params IHostSpeechRecognizer[] providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        _providers = providers.Where(provider => provider is not null).ToArray();
        if (_providers.Count == 0) throw new ArgumentException("At least one recognizer is required.", nameof(providers));
    }

    public async Task<HostSpeechRecognition> RecognizeAsync(ReadOnlyMemory<byte> pcm, CancellationToken token)
    {
        HostSpeechRecognition? first = null;
        foreach (var provider in _providers)
        {
            HostSpeechRecognition result;
            try { result = await provider.RecognizeAsync(pcm, token).ConfigureAwait(false); }
            catch (Exception ex) when (ex is not OperationCanceledException or TaskCanceledException)
            { continue; }
            first ??= result;
            if (result.IsFinal && !string.IsNullOrWhiteSpace(result.Text)) return result;
        }
        return first ?? new HostSpeechRecognition(false, null, null);
    }
}

/// <summary>Ordered synthesis fallback (for example: local Kokoro/Piper sidecar, then a cloud
/// provider). Returns the first usable PCM result, or null when every provider fails.</summary>
public sealed class HostFallbackSpeechSynthesizer : IHostSpeechSynthesizer
{
    private readonly IReadOnlyList<IHostSpeechSynthesizer> _providers;

    public HostFallbackSpeechSynthesizer(params IHostSpeechSynthesizer[] providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        _providers = providers.Where(provider => provider is not null).ToArray();
        if (_providers.Count == 0) throw new ArgumentException("At least one synthesizer is required.", nameof(providers));
    }

    public async Task<HostSynthesizedSpeech?> SynthesizeAsync(AudioRequest exactRequest, CancellationToken token)
    {
        foreach (var provider in _providers)
        {
            try
            {
                var speech = await provider.SynthesizeAsync(exactRequest, token).ConfigureAwait(false);
                if (speech is { Pcm.IsEmpty: false }) return speech;
            }
            catch (Exception ex) when (ex is not OperationCanceledException or TaskCanceledException)
            {
                continue;
            }
        }
        return null;
    }
}
