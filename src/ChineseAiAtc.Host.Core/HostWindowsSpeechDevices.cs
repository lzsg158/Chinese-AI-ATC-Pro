namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Optional local speech sidecar composition. Only when
/// <see cref="SidecarUrlVariable"/> names a loopback HTTP endpoint are the supplied
/// capture/output devices combined with the sidecar recognizer/synthesizer; otherwise
/// null is returned and the existing Host voice path (Doubao composition or text mode)
/// stays unchanged. No device is opened here, and nothing is recorded at construction.
/// </summary>
public static class HostSpeechAdapterBootstrap
{
    public const string SidecarUrlVariable = "CHINESEAICATCPRO_SIDECAR_URL";

    /// <summary>
    /// Builds the sidecar-backed adapter set when the sidecar URL variable is a valid
    /// loopback address and both physical devices are available; otherwise returns null.
    /// </summary>
    public static HostSpeechAdapters? FromEnvironment(IHostSpeechCapture? capture, IHostAudioOutput? output)
    {
        var url = Environment.GetEnvironmentVariable(SidecarUrlVariable);
        if (string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || !HostLocalSpeechSidecarClient.IsLoopbackUri(uri)
            || capture is null
            || output is null)
            return null;

        var options = new LocalSpeechSidecarOptions
        {
            BaseUri = uri,
            SttModel = NullIfEmpty(Environment.GetEnvironmentVariable("CHINESEAICATCPRO_SIDECAR_STT_MODEL")),
            TtsVoice = NullIfEmpty(Environment.GetEnvironmentVariable("CHINESEAICATCPRO_SIDECAR_TTS_VOICE")),
            TtsEngine = NullIfEmpty(Environment.GetEnvironmentVariable("CHINESEAICATCPRO_SIDECAR_TTS_ENGINE")),
            Language = NullIfEmpty(Environment.GetEnvironmentVariable("CHINESEAICATCPRO_SIDECAR_LANGUAGE")) ?? "zh"
        };
        Current?.Dispose();
        Current = new HostLocalSpeechSidecarAdapters(options, capture, output);
        return Current.Adapters;
    }

    /// <summary>sidecar combination created by the last FromEnvironment call.</summary>
    public static HostLocalSpeechSidecarAdapters? Current { get; private set; }

    /// <summary>Releases the sidecar HTTP client owned by <see cref="Current"/>.</summary>
    public static void Shutdown()
    {
        Current?.Dispose();
        Current = null;
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
