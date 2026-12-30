using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostSpeechCompositionTests
{
    private const string FakeSecret = "fake-secret-value-must-not-appear";

    private sealed class FakeCapture : IHostSpeechCapture
    {
        public IHostSpeechCaptureTurn Begin() => throw new NotSupportedException();
    }

    private sealed class FakeOutput : IHostAudioOutput
    {
        public Task<HostAudioTerminal> PlayAsync(
            HostSynthesizedSpeech speech, Action outputStarted, CancellationToken stop) =>
            Task.FromResult(HostAudioTerminal.Completed);
    }

    private static DoubaoSttSettings Stt() => new()
    {
        ResourceId = "volc.test.stt",
        AuthMode = DoubaoSttAuthMode.ApiKey,
        ApiKeyEnvironmentVariable = "DOUBAO_STT_API_KEY"
    };

    private static DoubaoTtsSettings Tts() => new()
    {
        ResourceId = "volc.test.tts",
        AuthMode = DoubaoTtsAuthMode.ApiKey,
        ApiKeyEnvironmentVariable = "DOUBAO_TTS_API_KEY",
        AuthorizedVoiceTypes = ["voice_a", "voice_b"],
        VoiceAssignments =
        [
            new TtsVoiceAssignment { Role = AudioRole.Captain, VoiceType = "voice_b" }
        ]
    };

    private static Func<string, string?> Env(params (string Name, string? Value)[] entries)
    {
        var map = entries.ToDictionary(e => e.Name, e => e.Value, StringComparer.Ordinal);
        return name => map.TryGetValue(name, out var value) ? value : null;
    }

    private static Func<string, string?> FullEnv() => Env(
        ("DOUBAO_STT_API_KEY", FakeSecret),
        ("DOUBAO_TTS_API_KEY", FakeSecret));

    [TestMethod]
    public void MissingCaptureAndOutputFailsListingBoth()
    {
        var ok = HostSpeechComposition.TryCreate(
            null, null, Stt(), Tts(), FullEnv(), out var adapters, out var message);

        Assert.IsFalse(ok);
        Assert.IsNull(adapters);
        StringAssert.Contains(message, "麦克风采集设备");
        StringAssert.Contains(message, "音频输出设备");
        Assert.IsFalse(message.Contains(FakeSecret, StringComparison.Ordinal));
    }

    [TestMethod]
    public void InvalidOrMissingSettingsFail()
    {
        var ok = HostSpeechComposition.TryCreate(
            new FakeCapture(), new FakeOutput(),
            Stt() with { ResourceId = string.Empty },
            Tts() with { Endpoint = "wss://example.invalid/tts" },
            FullEnv(), out var adapters, out var message);

        Assert.IsFalse(ok);
        Assert.IsNull(adapters);
        StringAssert.Contains(message, "豆包 STT 设置无效");
        StringAssert.Contains(message, "豆包 TTS 设置无效");

        ok = HostSpeechComposition.TryCreate(
            new FakeCapture(), new FakeOutput(), null, null,
            FullEnv(), out adapters, out message);
        Assert.IsFalse(ok);
        Assert.IsNull(adapters);
        StringAssert.Contains(message, "缺少豆包 STT 配置");
        StringAssert.Contains(message, "缺少豆包 TTS 配置");
    }

    [TestMethod]
    public void MissingEnvironmentVariablesFailWithoutEchoingSecretValues()
    {
        // STT key missing, TTS key present: only the missing name is reported
        // and the present fake secret never appears in the message.
        var ok = HostSpeechComposition.TryCreate(
            new FakeCapture(), new FakeOutput(), Stt(), Tts(),
            Env(("DOUBAO_TTS_API_KEY", FakeSecret)),
            out var adapters, out var message);

        Assert.IsFalse(ok);
        Assert.IsNull(adapters);
        StringAssert.Contains(message, "DOUBAO_STT_API_KEY");
        StringAssert.Contains(message, "未设置");
        Assert.IsFalse(message.Contains(FakeSecret, StringComparison.Ordinal));

        // Legacy AppKey+AccessKey mode requires both variables.
        var legacyStt = Stt() with
        {
            AuthMode = DoubaoSttAuthMode.AppKeyAndAccessKey,
            AppKeyEnvironmentVariable = "DOUBAO_STT_APP_KEY",
            AccessKeyEnvironmentVariable = "DOUBAO_STT_ACCESS_KEY"
        };
        ok = HostSpeechComposition.TryCreate(
            new FakeCapture(), new FakeOutput(), legacyStt, Tts(),
            Env(("DOUBAO_STT_APP_KEY", FakeSecret), ("DOUBAO_TTS_API_KEY", FakeSecret)),
            out adapters, out message);

        Assert.IsFalse(ok);
        Assert.IsNull(adapters);
        StringAssert.Contains(message, "DOUBAO_STT_ACCESS_KEY");
        Assert.IsFalse(message.Contains(FakeSecret, StringComparison.Ordinal));
    }

    [TestMethod]
    public void EmptyAuthorizedVoiceAllowlistFails()
    {
        var ok = HostSpeechComposition.TryCreate(
            new FakeCapture(), new FakeOutput(), Stt(),
            Tts() with { AuthorizedVoiceTypes = [], VoiceAssignments = [] },
            FullEnv(), out var adapters, out var message);

        Assert.IsFalse(ok);
        Assert.IsNull(adapters);
        StringAssert.Contains(message, "AuthorizedVoiceTypes 为空");
    }

    [TestMethod]
    public void AllPreconditionsSatisfiedComposesDoubaoAdapters()
    {
        var capture = new FakeCapture();
        var output = new FakeOutput();

        var ok = HostSpeechComposition.TryCreate(
            capture, output, Stt(), Tts(), FullEnv(), out var adapters, out var message);

        Assert.IsTrue(ok, message);
        Assert.IsNotNull(adapters);
        Assert.AreSame(capture, adapters.Capture);
        Assert.AreSame(output, adapters.Output);
        Assert.IsInstanceOfType<HostDoubaoSpeechRecognizer>(adapters.Recognizer);
        Assert.IsInstanceOfType<HostDoubaoSpeechSynthesizer>(adapters.Synthesizer);
        Assert.IsFalse(adapters.IsOfflineSimulation);
        Assert.IsFalse(message.Contains(FakeSecret, StringComparison.Ordinal));
    }

    [TestMethod]
    public void DefaultSettingsEntryFailsClosedWithoutDevices()
    {
        // Whether or not settings files exist on this machine, missing devices
        // must fail closed and be named; composition never touches the network.
        var ok = HostSpeechComposition.TryCreateFromDefaultSettings(
            null, null, out var adapters, out var message);

        Assert.IsFalse(ok);
        Assert.IsNull(adapters);
        StringAssert.Contains(message, "麦克风采集设备");
        StringAssert.Contains(message, "音频输出设备");
    }

    private static AudioRequest Request(AudioRole role, string? voiceId) => new()
    {
        RequestId = "test-request",
        Role = role,
        Text = "测试播报。",
        Synthesis = voiceId is null ? null : new AudioSynthesisSettings { VoiceId = voiceId }
    };

    [TestMethod]
    public async Task SynthesizerRejectsNonAllowlistedVoiceBeforeNetwork()
    {
        var synthesizer = new HostDoubaoSpeechSynthesizer(Tts());

        // Not in the allowlist (and a case-variant of an allowlisted voice):
        // both must return null at the gate, without any network call.
        Assert.IsNull(await synthesizer.SynthesizeAsync(
            Request(AudioRole.Captain, "voice_not_authorized"), CancellationToken.None));
        Assert.IsNull(await synthesizer.SynthesizeAsync(
            Request(AudioRole.Captain, "VOICE_A"), CancellationToken.None));

        // No VoiceId and no assignment for the role: also null, no guessing.
        Assert.IsNull(await synthesizer.SynthesizeAsync(
            Request(AudioRole.Purser, null), CancellationToken.None));
    }

    [TestMethod]
    public async Task SynthesizerRoleAssignmentFallbackRequiresAllowlist()
    {
        // Fallback resolution is verified through ResolveAuthorizedVoice, the
        // exact pre-network gate SynthesizeAsync uses: letting a resolved
        // voice proceed would issue a real request to the official endpoint,
        // which cannot be isolated in a unit test.
        Assert.AreEqual("voice_b", HostDoubaoSpeechSynthesizer.ResolveAuthorizedVoice(
            Tts(), Request(AudioRole.Captain, null)));
        Assert.AreEqual("voice_b", HostDoubaoSpeechSynthesizer.ResolveAuthorizedVoice(
            Tts(), Request(AudioRole.Captain, string.Empty)));
        Assert.AreEqual("voice_a", HostDoubaoSpeechSynthesizer.ResolveAuthorizedVoice(
            Tts(), Request(AudioRole.Captain, "voice_a")));

        // Assignment pointing outside the allowlist is rejected at the gate.
        var outsideAllowlist = Tts() with
        {
            VoiceAssignments =
            [
                new TtsVoiceAssignment { Role = AudioRole.Captain, VoiceType = "voice_outside" }
            ]
        };
        Assert.IsNull(HostDoubaoSpeechSynthesizer.ResolveAuthorizedVoice(
            outsideAllowlist, Request(AudioRole.Captain, null)));
        Assert.IsNull(await new HostDoubaoSpeechSynthesizer(outsideAllowlist).SynthesizeAsync(
            Request(AudioRole.Captain, null), CancellationToken.None));

        // Role entries that disagree (different controller stations, which the
        // request cannot distinguish) are ambiguous and resolve to null.
        var ambiguous = Tts() with
        {
            VoiceAssignments =
            [
                new TtsVoiceAssignment
                {
                    Role = AudioRole.AtcController,
                    Station = AtcStation.Tower,
                    VoiceType = "voice_a"
                },
                new TtsVoiceAssignment
                {
                    Role = AudioRole.AtcController,
                    Station = AtcStation.Ground,
                    VoiceType = "voice_b"
                }
            ]
        };
        Assert.IsNull(HostDoubaoSpeechSynthesizer.ResolveAuthorizedVoice(
            ambiguous, Request(AudioRole.AtcController, null)));
    }
}
