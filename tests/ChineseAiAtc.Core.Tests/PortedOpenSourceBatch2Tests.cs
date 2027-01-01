using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedRadioEffectTests
{
    [TestMethod]
    public void Disabled_PassesThroughUnchanged()
    {
        var processor = new RadioEffectProcessor(RadioEffectOptions.Clean);
        var input = new[] { 0.1f, -0.2f, 0.5f };
        var output = processor.ProcessIsolated(input);
        CollectionAssert.AreEqual(input, output);
    }

    [TestMethod]
    public void Enabled_AttenuatesLowFrequencyAndLimitsPeak()
    {
        const int sampleRate = 16000;
        var input = new float[1600];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = 0.9f * MathF.Sin(2 * MathF.PI * 100f * i / sampleRate);
        }

        var processor = new RadioEffectProcessor(new RadioEffectOptions
        {
            SampleRateHz = sampleRate,
            Strength = 0.5,
            StaticLevel = 0.0,
            NoiseSeed = 7
        });

        var output = processor.ProcessIsolated(input);

        double inputRms = Rms(input.Skip(200));
        double outputRms = Rms(output.Skip(200));
        Assert.IsTrue(outputRms < inputRms * 0.5, $"outputRms={outputRms} inputRms={inputRms}");
        Assert.IsTrue(output.All(sample => MathF.Abs(sample) <= RadioEffectProcessor.LimiterCeiling + 1e-6f));
    }

    [TestMethod]
    public void TransmissionClick_IsDeterministicWithSeed()
    {
        var first = RadioEffectProcessor.GenerateTransmissionClick(8000, TimeSpan.FromMilliseconds(50), 0.12f, seed: 3);
        var second = RadioEffectProcessor.GenerateTransmissionClick(8000, TimeSpan.FromMilliseconds(50), 0.12f, seed: 3);

        CollectionAssert.AreEqual(first, second);
        Assert.AreEqual(400, first.Length);
        Assert.IsTrue(first.All(sample => MathF.Abs(sample) <= 0.12f + 1e-6f));
    }

    private static double Rms(IEnumerable<float> samples)
    {
        double sum = 0;
        int count = 0;
        foreach (float sample in samples)
        {
            sum += sample * sample;
            count++;
        }

        return count == 0 ? 0 : Math.Sqrt(sum / count);
    }
}

[TestClass]
public sealed class PortedTranscriptNormalizerTests
{
    [TestMethod]
    public void SplitsRunTogetherEnglishPhrase()
    {
        var result = TranscriptNormalizer.NormalizeDetailed("Runway20Climb7000Squawk2555");

        StringAssert.Contains(result.NormalizedText, "runway 20");
        StringAssert.Contains(result.NormalizedText, "climb 7000");
        StringAssert.Contains(result.NormalizedText, "squawk 2555");
    }

    [TestMethod]
    public void RemovesChineseFillerAndNormalizesPunctuation()
    {
        var result = TranscriptNormalizer.NormalizeDetailed("嗯，跑道36L，可以起飞");

        StringAssert.Contains(result.NormalizedText, "跑道36l");
        StringAssert.Contains(result.NormalizedText, "可以起飞");
        Assert.IsFalse(result.NormalizedText.Contains('嗯'));
        Assert.IsTrue(result.ChangedMeaningfully);
    }

    [TestMethod]
    public void FixesCommonSquawkMisrecognition()
    {
        string result = TranscriptNormalizer.Normalize("uh squak one two three four");

        StringAssert.Contains(result, "squawk");
        Assert.IsFalse(result.Split(' ').Contains("uh"));
    }
}

[TestClass]
public sealed class PortedPhraseologyValidatorTests
{
    private static Dictionary<string, string> ApprovedFacts() => new()
    {
        ["callsign"] = "CCA1234",
        ["runway"] = "36L",
        ["squawk"] = "4521",
        ["frequency"] = "118.100",
        ["takeoff"] = "approved"
    };

    [TestMethod]
    public void ValidClearanceWithApprovedFactsAndNumbersPasses()
    {
        var validator = new PhraseologyValidator();
        var result = validator.Validate(
            "国航1234，北京塔台，跑道36L，可以起飞，应答机4521，频率118.1。",
            ApprovedFacts());

        Assert.IsTrue(result.IsValid, string.Join(" | ", result.Problems));
    }

    [TestMethod]
    public void UnauthorizedPermissionPhraseFails()
    {
        var validator = new PhraseologyValidator();
        var facts = new Dictionary<string, string> { ["runway"] = "36L" };

        var result = validator.Validate("国航1234，跑道36L，可以起飞。", facts);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Problems.Any(problem => problem.Contains("可以起飞")));
    }

    [TestMethod]
    public void UnapprovedNumberFails()
    {
        var validator = new PhraseologyValidator();
        var result = validator.Validate(
            "国航1234，跑道36L，可以起飞，应答机4521，保持高度9000米。",
            ApprovedFacts());

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Problems.Any(problem => problem.Contains("9000")));
    }

    [TestMethod]
    public void MissingMandatoryFactFails()
    {
        var validator = new PhraseologyValidator();
        var result = validator.Validate("国航1234，可以起飞。", ApprovedFacts());

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Problems.Any(problem =>
            problem.Contains("runway") || problem.Contains("squawk") || problem.Contains("frequency") || problem.Contains("跑道")));
    }

    [TestMethod]
    public void ChineseSpokenNumbersAreAccepted()
    {
        var validator = new PhraseologyValidator();
        var result = validator.Validate(
            "国航1234，跑道三六左，可以起飞，应答机四五二一，频率幺幺八点一。",
            ApprovedFacts());

        Assert.IsTrue(result.IsValid, string.Join(" | ", result.Problems));
    }
}

[TestClass]
public sealed class PortedSttPostProcessorTests
{
    [TestMethod]
    public void ConvertsChinesePhoneticDigits()
    {
        string result = AviationSttPostProcessor.Correct("国航幺两三四，跑道三六");
        StringAssert.Contains(result, "国航1234");
        StringAssert.Contains(result, "跑道36");
    }

    [TestMethod]
    public void CorrectsSquawkAndCollapsesNatoDigits()
    {
        string result = AviationSttPostProcessor.Correct("squak one two three four");
        StringAssert.Contains(result, "squawk");
        StringAssert.Contains(result, "1234");
    }

    [TestMethod]
    public void HotwordsContainCallsignAndChineseTerms()
    {
        string hotwords = AviationSttPostProcessor.BuildWhisperHotwords("CCA1234", "ZBAA", "ZSSS");
        StringAssert.Contains(hotwords, "CCA1234");
        StringAssert.Contains(hotwords, "ZBAA");
        StringAssert.Contains(hotwords, "可以起飞");
    }
}
