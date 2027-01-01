using System.Net;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class LocalSpeechSidecarTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public byte[]? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            return respond(request);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static byte[] BuildWav(int sampleRate, short[] samples, short channels = 1, short bits = 16)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        int dataLength = samples.Length * 2;
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataLength);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * bits / 8);
        writer.Write((short)(channels * bits / 8));
        writer.Write(bits);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataLength);
        foreach (var sample in samples) writer.Write(sample);
        return stream.ToArray();
    }

    private static HostLocalSpeechSidecarClient NewClient(HttpMessageHandler handler, string? language = "zh") =>
        new(new LocalSpeechSidecarOptions { BaseUri = new Uri("http://127.0.0.1:8765/"), Language = language }, handler);

    [TestMethod]
    public async Task RecognizePostsPcmAndParsesText()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, "{\"text\":\" 国航幺两三四 请求滑行 \",\"engine\":\"faster-whisper\"}"));
        using var client = NewClient(handler);
        var result = await client.RecognizeAsync(new byte[] { 1, 2, 3, 4 });
        var request = handler.LastRequest!;
        var body = handler.LastBody!;

        Assert.IsTrue(result.IsFinal);
        Assert.AreEqual("国航幺两三四 请求滑行", result.Text);
        Assert.AreEqual("http", request.RequestUri!.Scheme);
        Assert.AreEqual("/stt", request.RequestUri.AbsolutePath);
        StringAssert.Contains(request.RequestUri.Query, "sample_rate=16000");
        StringAssert.Contains(request.RequestUri.Query, "language=zh");
        Assert.AreEqual("application/octet-stream", request.Content!.Headers.ContentType!.MediaType);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, body);
    }

    [TestMethod]
    public async Task RecognizeFailureReturnsNoText()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.ServiceUnavailable, "{\"error\":\"stt_unavailable\"}"));
        using var client = NewClient(handler);
        var result = await client.RecognizeAsync(new byte[] { 1, 2, 3, 4 });
        Assert.IsFalse(result.IsFinal);
        Assert.IsNull(result.Text);
        Assert.IsNull(result.Confidence);
    }

    [TestMethod]
    public async Task SynthesizeUsesRequestVoiceAndParsesWav()
    {
        var wav = BuildWav(24000, new short[] { 100, -100 });
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(wav)
            {
                Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("audio/wav") },
            },
        });
        using var client = NewClient(handler);
        var synthesizer = new HostLocalSpeechSidecarSynthesizer(client);
        var speech = await synthesizer.SynthesizeAsync(new AudioRequest
        {
            Text = "国航幺两三四，可以起飞。",
            Synthesis = new AudioSynthesisSettings { VoiceId = "zf_xiaobei", Speed = 1.2 },
        }, CancellationToken.None);

        Assert.IsNotNull(speech);
        Assert.AreEqual(24000, speech.SampleRate);
        Assert.AreEqual(4, speech.Pcm.Length);
        var json = JsonDocument.Parse(Encoding.UTF8.GetString(handler.LastBody!)).RootElement;
        Assert.AreEqual("国航幺两三四，可以起飞。", json.GetProperty("text").GetString());
        Assert.AreEqual("zf_xiaobei", json.GetProperty("voice").GetString());
        Assert.AreEqual(1.2, json.GetProperty("speed").GetDouble(), 1e-9);
        Assert.AreEqual("zh", json.GetProperty("language").GetString());
        Assert.AreEqual("auto", json.GetProperty("engine").GetString());
        Assert.AreEqual("/tts", handler.LastRequest!.RequestUri!.AbsolutePath);
    }

    [TestMethod]
    public async Task SynthesizeRejectsNonWavBody()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("not a wav", Encoding.UTF8, "text/plain"),
        });
        using var client = NewClient(handler);
        var speech = await client.SynthesizeAsync("测试", "zf_xiaobei", 1.0);
        Assert.IsNull(speech);
    }

    [TestMethod]
    public async Task HealthParsesAvailability()
    {
        const string health = "{\"status\":\"ok\",\"stt\":{\"engine\":\"faster-whisper\",\"available\":true}," +
            "\"tts\":{\"engines\":[{\"name\":\"kokoro\",\"available\":true},{\"name\":\"piper\",\"available\":false}],\"default\":\"kokoro\"}}";
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, health));
        using var client = NewClient(handler);
        var result = await client.CheckHealthAsync();
        Assert.IsNotNull(result);
        Assert.IsTrue(result.SttAvailable);
        Assert.AreEqual("faster-whisper", result.SttEngine);
        CollectionAssert.AreEqual(new[] { "kokoro" }, result.TtsEngines.ToArray());
        Assert.AreEqual("kokoro", result.DefaultTtsEngine);
    }

    [TestMethod]
    public void NonLoopbackUriIsRejected()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            new HostLocalSpeechSidecarClient(new LocalSpeechSidecarOptions
            {
                BaseUri = new Uri("http://example.com:8765/"),
            }));
        Assert.ThrowsException<ArgumentException>(() =>
            new HostLocalSpeechSidecarClient(new LocalSpeechSidecarOptions
            {
                BaseUri = new Uri("http://user:pass@127.0.0.1:8765/"),
            }));
    }

    [TestMethod]
    public void WavParserRejectsNonMonoOrNon16Bit()
    {
        Assert.IsFalse(HostLocalSpeechSidecarClient.TryReadMonoPcmWav(BuildWav(24000, new short[] { 1, 2 }, channels: 2), out _, out _));
        Assert.IsFalse(HostLocalSpeechSidecarClient.TryReadMonoPcmWav(BuildWav(24000, new short[] { 1, 2 }, bits: 8), out _, out _));
        Assert.IsFalse(HostLocalSpeechSidecarClient.TryReadMonoPcmWav(Encoding.ASCII.GetBytes("RIFF....WAVE"), out _, out _));
    }

    private sealed class StubCapture : IHostSpeechCapture
    {
        public IHostSpeechCaptureTurn Begin() => throw new NotSupportedException();
    }

    private sealed class StubOutput : IHostAudioOutput
    {
        public Task<HostAudioTerminal> PlayAsync(HostSynthesizedSpeech speech, Action outputStarted, CancellationToken stop)
            => Task.FromResult(HostAudioTerminal.Completed);
    }

    private sealed class ThrowingRecognizer : IHostSpeechRecognizer
    {
        public Task<HostSpeechRecognition> RecognizeAsync(ReadOnlyMemory<byte> pcm, CancellationToken token)
            => throw new InvalidOperationException("offline");
    }

    private sealed class FixedRecognizer(HostSpeechRecognition result) : IHostSpeechRecognizer
    {
        public Task<HostSpeechRecognition> RecognizeAsync(ReadOnlyMemory<byte> pcm, CancellationToken token)
            => Task.FromResult(result);
    }

    private sealed class NullSynthesizer : IHostSpeechSynthesizer
    {
        public Task<HostSynthesizedSpeech?> SynthesizeAsync(AudioRequest exactRequest, CancellationToken token)
            => Task.FromResult<HostSynthesizedSpeech?>(null);
    }

    private sealed class FixedSynthesizer(HostSynthesizedSpeech speech) : IHostSpeechSynthesizer
    {
        public Task<HostSynthesizedSpeech?> SynthesizeAsync(AudioRequest exactRequest, CancellationToken token)
            => Task.FromResult<HostSynthesizedSpeech?>(speech);
    }

    [TestMethod]
    public void SidecarCompositionWiresAdapters()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, "{\"text\":\"\"}"));
        using var compose = new HostLocalSpeechSidecarAdapters(
            new LocalSpeechSidecarOptions { BaseUri = new Uri("http://127.0.0.1:8765/") },
            new StubCapture(), new StubOutput(), handler);

        Assert.IsInstanceOfType(compose.Adapters.Capture, typeof(StubCapture));
        Assert.IsInstanceOfType(compose.Adapters.Recognizer, typeof(HostLocalSpeechSidecarRecognizer));
        Assert.IsInstanceOfType(compose.Adapters.Synthesizer, typeof(HostLocalSpeechSidecarSynthesizer));
        Assert.IsInstanceOfType(compose.Adapters.Output, typeof(StubOutput));
        Assert.IsFalse(compose.Adapters.IsOfflineSimulation);
    }

    [TestMethod]
    public async Task FallbackRecognizerUsesNextProviderWhenFirstFails()
    {
        var fallback = new HostFallbackSpeechRecognizer(
            new ThrowingRecognizer(),
            new FixedRecognizer(new HostSpeechRecognition(true, "CCA1234 request pushback", 0.9)));
        var result = await fallback.RecognizeAsync(new byte[] { 1, 2 }, CancellationToken.None);
        Assert.IsTrue(result.IsFinal);
        Assert.AreEqual("CCA1234 request pushback", result.Text);
    }

    [TestMethod]
    public async Task FallbackSynthesizerUsesNextProviderWhenFirstReturnsNull()
    {
        var speech = new HostSynthesizedSpeech(new byte[] { 1, 2, 3, 4 }, 24000);
        var fallback = new HostFallbackSpeechSynthesizer(new NullSynthesizer(), new FixedSynthesizer(speech));
        var result = await fallback.SynthesizeAsync(new AudioRequest { Text = "测试" }, CancellationToken.None);
        Assert.IsNotNull(result);
        Assert.AreEqual(24000, result.SampleRate);
    }

    [TestMethod]
    public void BootstrapReturnsNullWithoutLoopbackSidecarUrl()
    {
        var previous = Environment.GetEnvironmentVariable(HostSpeechAdapterBootstrap.SidecarUrlVariable);
        try
        {
            Environment.SetEnvironmentVariable(HostSpeechAdapterBootstrap.SidecarUrlVariable, null);
            Assert.IsNull(HostSpeechAdapterBootstrap.FromEnvironment(null, null));
            Environment.SetEnvironmentVariable(HostSpeechAdapterBootstrap.SidecarUrlVariable, "http://10.0.0.5:8765/");
            Assert.IsNull(HostSpeechAdapterBootstrap.FromEnvironment(null, null));
            Environment.SetEnvironmentVariable(HostSpeechAdapterBootstrap.SidecarUrlVariable, "not a url");
            Assert.IsNull(HostSpeechAdapterBootstrap.FromEnvironment(null, null));
        }
        finally
        {
            Environment.SetEnvironmentVariable(HostSpeechAdapterBootstrap.SidecarUrlVariable, previous);
        }
    }
}

