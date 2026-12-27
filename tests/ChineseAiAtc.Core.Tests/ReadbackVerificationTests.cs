using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class ReadbackVerifierTests
{
    private readonly ReadbackVerifier _verifier = new();

    private static ReadbackInstruction CreateInstruction() => new()
    {
        Callsign = "CCA1234",
        Runway = "36",
        AltitudeFeet = 3000,
        HeadingDegrees = 270,
        SpeedKnots = 180
    };

    [TestMethod]
    public void Verify_AllProtectedFieldsMatch_ReturnsCorrect()
    {
        var result = _verifier.Verify(
            CreateInstruction(),
            "CCA1234，跑道36号，保持高度3000英尺，航向270度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Correct, result.Status);
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(0, result.Mismatches.Count);
    }

    [TestMethod]
    public void Verify_ChineseRunwayDigits_AreNormalized()
    {
        var request = new AtcIntentParser().Parse(
            "CCA1234，跑道三六号，保持高度3000英尺，航向270度，速度180节。");

        Assert.AreEqual("36", request.ReportedRunway);

        var result = _verifier.Verify(
            CreateInstruction(),
            "CCA1234，跑道三六号，保持高度3000英尺，航向270度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Correct, result.Status);
    }

    [TestMethod]
    public void Verify_WrongCallsign_ReturnsIncorrect()
    {
        var result = _verifier.Verify(
            CreateInstruction(),
            "CES1234，跑道36号，保持高度3000英尺，航向270度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Incorrect, result.Status);
        Assert.AreEqual(ReadbackField.Callsign, result.Mismatches.Single().Field);
        Assert.IsFalse(result.Mismatches.Single().IsMissing);
    }

    [TestMethod]
    public void Verify_AirlineAliasCallsign_MatchesTheSameFlight()
    {
        var instruction = CreateInstruction();
        var chinese = _verifier.Verify(
            instruction,
            "国航1234，跑道36号，保持高度3000英尺，航向270度，速度180节。");
        var english = _verifier.Verify(
            instruction,
            "Air China 1234，跑道36号，保持高度3000英尺，航向270度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Correct, chinese.Status);
        Assert.AreEqual(ReadbackStatus.Correct, english.Status);
        Assert.AreEqual(0, chinese.Mismatches.Count);
        Assert.AreEqual(0, english.Mismatches.Count);
    }

    [TestMethod]
    public void Verify_WrongAltitude_ReturnsIncorrect()
    {
        var result = _verifier.Verify(
            CreateInstruction(),
            "CCA1234，跑道36号，保持高度4000英尺，航向270度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Incorrect, result.Status);
        Assert.IsTrue(result.Mismatches.Any(item => item.Field == ReadbackField.Altitude));
    }

    [TestMethod]
    public void Verify_WrongHeading_ReturnsIncorrect()
    {
        var result = _verifier.Verify(
            CreateInstruction(),
            "CCA1234，跑道36号，保持高度3000英尺，航向090度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Incorrect, result.Status);
        Assert.IsTrue(result.Mismatches.Any(item => item.Field == ReadbackField.Heading));
    }

    [TestMethod]
    public void Verify_MissingProtectedField_ReturnsIncomplete()
    {
        var result = _verifier.Verify(
            CreateInstruction(),
            "CCA1234，跑道36号，保持高度3000英尺，航向270度。");

        Assert.AreEqual(ReadbackStatus.Incomplete, result.Status);
        Assert.IsTrue(result.Mismatches.Any(item => item.Field == ReadbackField.Speed && item.IsMissing));
    }

    [TestMethod]
    public void Verify_WithoutPendingInstruction_ReturnsNoPendingInstruction()
    {
        var result = _verifier.Verify(null, "CCA1234，保持高度3000英尺。");

        Assert.AreEqual(ReadbackStatus.NoPendingInstruction, result.Status);
        Assert.IsFalse(result.IsAccepted);
    }
}

[TestClass]
public sealed class AtcSessionReadbackTests
{
    private static ReadbackInstruction CreateInstruction() => new()
    {
        Callsign = "CCA1234",
        Runway = "36",
        AltitudeFeet = 3000,
        HeadingDegrees = 270,
        SpeedKnots = 180
    };

    [TestMethod]
    public void VerifyReadback_CorrectReadback_ClearsPendingInstruction()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(CreateInstruction());

        var result = session.VerifyReadback(
            "CCA1234，跑道36号，保持高度3000英尺，航向270度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Correct, result.Status);
        Assert.IsNull(session.PendingReadbackInstruction);
        Assert.AreEqual(1, session.ReadbackHistory.Count);
    }

    [TestMethod]
    public void VerifyReadback_IncorrectReadback_KeepsPendingInstruction()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(CreateInstruction());

        var result = session.VerifyReadback(
            "CCA1234，跑道36号，保持高度4000英尺，航向270度，速度180节。");

        Assert.AreEqual(ReadbackStatus.Incorrect, result.Status);
        Assert.IsNotNull(session.PendingReadbackInstruction);
    }

    [TestMethod]
    public void SetPendingReadbackInstruction_RequiresProtectedField()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.ThrowsException<ArgumentException>(() =>
            session.SetPendingReadbackInstruction(new ReadbackInstruction
            {
                Callsign = "CCA1234"
            }));
    }
}
