using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostSpeechUsageGuardTests
{
    [TestMethod]
    public void GuardAdmitsWithinCapAndFailsClosedBeyond()
    {
        var guard = new HostSpeechUsageGuard(maxSttPcmBytes: 100, maxTtsCharacters: 10);
        Assert.IsTrue(guard.TryAdmitStt(60));
        Assert.IsFalse(guard.TryAdmitStt(41));
        Assert.AreEqual(60, guard.SttPcmBytesUsed);
        Assert.IsTrue(guard.TryAdmitTts(10));
        Assert.IsFalse(guard.TryAdmitTts(1));
        Assert.IsFalse(guard.TryAdmitStt(0));
        Assert.IsFalse(guard.TryAdmitTts(-1));
        StringAssert.Contains(guard.StatusText, "云端额度状态未知");
    }

    [TestMethod]
    public async Task RecognizerRefusesWhenGuardExhaustedWithoutNetwork()
    {
        var guard = new HostSpeechUsageGuard(maxSttPcmBytes: 10, maxTtsCharacters: 10);
        var recognizer = new HostDoubaoSpeechRecognizer(new DoubaoSttSettings(), guard);
        var result = await recognizer.RecognizeAsync(new byte[11], CancellationToken.None);
        Assert.IsFalse(result.IsFinal);
        Assert.IsNull(result.Text);
    }

    [TestMethod]
    public async Task SynthesizerRefusesWhenGuardExhaustedWithoutNetwork()
    {
        var guard = new HostSpeechUsageGuard(maxSttPcmBytes: 10, maxTtsCharacters: 2);
        var settings = new DoubaoTtsSettings { AuthorizedVoiceTypes = new[] { "voice-a" } };
        var synthesizer = new HostDoubaoSpeechSynthesizer(settings, guard);
        var request = new AudioRequest
        {
            Text = "你好世界",
            Synthesis = new AudioSynthesisSettings { VoiceId = "voice-a" }
        };
        Assert.IsNull(await synthesizer.SynthesizeAsync(request, CancellationToken.None));
    }
}
