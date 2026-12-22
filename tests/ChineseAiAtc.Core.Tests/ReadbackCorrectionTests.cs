using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class ReadbackCorrectionBuilderTests
{
    private readonly ReadbackVerifier _verifier = new();
    private readonly ReadbackCorrectionBuilder _builder = new();

    private static ReadbackInstruction CreateInstruction() => new()
    {
        Id = "correction-001",
        Callsign = "CCA1234",
        Runway = "36",
        AltitudeFeet = 3000,
        HeadingDegrees = 270,
        SpeedKnots = 180
    };

    [TestMethod]
    public void Build_WrongAltitude_IdentifiesExpectedAndReportedValues()
    {
        var instruction = CreateInstruction();
        var verification = _verifier.Verify(
            instruction,
            "CCA1234，跑道36号，保持高度4000英尺，航向270度，速度180节。");

        var correction = _builder.Build(instruction, verification);

        Assert.AreEqual(ReadbackCorrectionStatus.CorrectionRequired, correction.Status);
        StringAssert.Contains(correction.Text, "高度复诵不正确");
        StringAssert.Contains(correction.Text, "应为3000英尺");
        StringAssert.Contains(correction.Text, "你复诵的是4000英尺");
        StringAssert.Contains(correction.Text, "请重新完整复诵");
    }

    [TestMethod]
    public void Build_MissingSpeed_AsksPilotToAddSpeed()
    {
        var instruction = CreateInstruction();
        var verification = _verifier.Verify(
            instruction,
            "CCA1234，跑道36号，保持高度3000英尺，航向270度。");

        var correction = _builder.Build(instruction, verification);

        Assert.AreEqual(ReadbackCorrectionStatus.CorrectionRequired, correction.Status);
        StringAssert.Contains(correction.Text, "未复诵速度");
        StringAssert.Contains(correction.Text, "应为180节");
    }

    [TestMethod]
    public void Build_WrongCallsign_UsesExpectedCallsignWithoutPrefixingWrongCallsign()
    {
        var instruction = CreateInstruction();
        var verification = _verifier.Verify(
            instruction,
            "CES1234，跑道36号，保持高度3000英尺，航向270度，速度180节。");

        var correction = _builder.Build(instruction, verification);

        Assert.AreEqual(ReadbackCorrectionStatus.CorrectionRequired, correction.Status);
        StringAssert.Contains(correction.Text, "呼号复诵不正确");
        StringAssert.Contains(correction.Text, "正确呼号为CCA1234");
    }

    [TestMethod]
    public void Build_MultipleMismatches_ReportsEachProtectedField()
    {
        var instruction = CreateInstruction();
        var verification = _verifier.Verify(
            instruction,
            "CCA1234，跑道18号，保持高度4000英尺，航向090度，速度150节。");

        var correction = _builder.Build(instruction, verification);

        Assert.AreEqual(ReadbackCorrectionStatus.CorrectionRequired, correction.Status);
        StringAssert.Contains(correction.Text, "跑道复诵不正确");
        StringAssert.Contains(correction.Text, "高度复诵不正确");
        StringAssert.Contains(correction.Text, "航向复诵不正确");
        StringAssert.Contains(correction.Text, "速度复诵不正确");
    }

    [TestMethod]
    public void Build_CorrectReadback_ReturnsNoCorrectionRequired()
    {
        var instruction = CreateInstruction();
        var verification = _verifier.Verify(
            instruction,
            "CCA1234，跑道36号，保持高度3000英尺，航向270度，速度180节。");

        var correction = _builder.Build(instruction, verification);

        Assert.AreEqual(ReadbackCorrectionStatus.NoCorrectionRequired, correction.Status);
        Assert.IsFalse(correction.RequiresCorrection);
    }

    [TestMethod]
    public void Build_NoPendingInstruction_ReturnsNoPendingInstruction()
    {
        var correction = _builder.Build(
            null,
            new ReadbackVerificationResult { Status = ReadbackStatus.NoPendingInstruction });

        Assert.AreEqual(ReadbackCorrectionStatus.NoPendingInstruction, correction.Status);
    }

    [TestMethod]
    public void Build_MismatchedInstructionId_RejectsCorrection()
    {
        var instruction = CreateInstruction();
        var verification = _verifier.Verify(
            instruction,
            "CCA1234，跑道36号，保持高度4000英尺，航向270度，速度180节。");

        var otherInstruction = instruction with { Id = "different-instruction" };
        var correction = _builder.Build(otherInstruction, verification);

        Assert.AreEqual(ReadbackCorrectionStatus.InvalidVerification, correction.Status);
    }

    [TestMethod]
    public void Build_ExpectedFieldDoesNotMatchInstruction_RejectsCorrection()
    {
        var instruction = CreateInstruction();
        var verification = _verifier.Verify(
            instruction,
            "CCA1234，跑道36号，保持高度4000英尺，航向270度，速度180节。");
        var tampered = verification with
        {
            Mismatches = new[]
            {
                new ReadbackMismatch(ReadbackField.Altitude, "5000", "4000", false)
            }
        };

        var correction = _builder.Build(instruction, tampered);

        Assert.AreEqual(ReadbackCorrectionStatus.InvalidVerification, correction.Status);
    }
}
