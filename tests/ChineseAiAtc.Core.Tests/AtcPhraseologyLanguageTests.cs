using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcPhraseologyLanguageTests
{
    private readonly AtcResponseEngine _engine = new();

    [TestMethod]
    public void Generate_DefaultsToChineseWhenLanguageIsOmitted()
    {
        var response = _engine.Generate(new AtcRequest
        {
            Callsign = "CCA1234",
            Station = AtcStation.Tower,
            Intent = AtcIntent.CheckIn,
            Confidence = 0.9
        });

        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, response.Language);
        StringAssert.Contains(response.Text, "请报告当前高度");
    }

    [DataTestMethod]
    [DataRow(AtcStation.ClearanceDelivery, "Clearance Delivery")]
    [DataRow(AtcStation.Ground, "Ground")]
    [DataRow(AtcStation.Apron, "Apron")]
    [DataRow(AtcStation.Tower, "Tower")]
    [DataRow(AtcStation.Departure, "Departure")]
    [DataRow(AtcStation.Approach, "Approach")]
    [DataRow(AtcStation.Center, "Center")]
    public void Generate_EnglishCheckInUsesEnglishPosition(
        AtcStation station, string expectedPosition)
    {
        var response = _engine.Generate(
            new AtcRequest
            {
                Callsign = "CCA1234",
                Station = station,
                Intent = AtcIntent.CheckIn,
                Confidence = 0.9
            },
            language: AtcPhraseologyLanguage.English);

        Assert.AreEqual(AtcPhraseologyLanguage.English, response.Language);
        StringAssert.Contains(response.Text, expectedPosition);
        StringAssert.Contains(response.Text, "Report current altitude");
    }

    [DataTestMethod]
    [DataRow(AtcIntent.CheckIn, false, "Report current altitude")]
    [DataRow(AtcIntent.RequestPushback, true, "does not authorize pushback")]
    [DataRow(AtcIntent.RequestTaxi, true, "Hold position until the taxi route is verified")]
    [DataRow(AtcIntent.ReadyForDeparture, true, "await an explicit takeoff clearance")]
    [DataRow(AtcIntent.RequestTakeoff, true, "this is not a takeoff clearance")]
    [DataRow(AtcIntent.ReportAltitude, false, "3,000 feet")]
    [DataRow(AtcIntent.ReportSpeed, false, "180 knots")]
    [DataRow(AtcIntent.RequestLanding, true, "this is not a landing clearance")]
    [DataRow(AtcIntent.GoAround, true, "go-around report received")]
    public void Generate_EnglishSafePhraseologyForEveryCoreIntent(
        AtcIntent intent, bool requiresValidation, string expectedPhrase)
    {
        var response = _engine.Generate(
            new AtcRequest
            {
                Callsign = "CCA1234",
                Station = AtcStation.Tower,
                Intent = intent,
                ReportedAltitudeFeet = intent == AtcIntent.ReportAltitude ? 3000 : null,
                ReportedSpeedKnots = intent == AtcIntent.ReportSpeed ? 180 : null,
                Confidence = 0.9
            },
            language: AtcPhraseologyLanguage.English);

        Assert.AreEqual(AtcPhraseologyLanguage.English, response.Language);
        Assert.AreEqual(intent, response.RecognizedIntent);
        Assert.AreEqual(requiresValidation, response.RequiresOperationalValidation);
        StringAssert.Contains(response.Text, expectedPhrase);
        Assert.IsFalse(response.Text.Contains("请报告", StringComparison.Ordinal));
        Assert.IsFalse(response.Text.Contains("可以起飞", StringComparison.Ordinal));
        Assert.IsFalse(response.Text.Contains("可以着陆", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Generate_EnglishUntrustedFieldRequestsClarification()
    {
        var aircraft = new AircraftSnapshot { Callsign = "CCA1234", AltitudeFeet = 3000 };
        var request = new AtcIntentParser().Parse(
            "CCA1234, report altitude 3000 feet, altitude 4000 feet",
            aircraft);

        var response = _engine.Generate(request, aircraft, AtcPhraseologyLanguage.English);

        Assert.IsTrue(response.RequiresOperationalValidation);
        Assert.AreEqual(AtcPhraseologyLanguage.English, response.Language);
        StringAssert.Contains(response.Text, "conflicting or out-of-range values");
        Assert.IsFalse(response.Text.Contains("altitude report recorded", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Parse_EnglishReadbackFieldsAreRecognized()
    {
        var request = new AtcIntentParser().Parse(
            "CCA1234, runway 36 left, maintain 3,000 feet, heading 270, speed 180 knots.");

        Assert.AreEqual("CCA1234", request.Callsign);
        Assert.AreEqual("36L", request.ReportedRunway);
        Assert.AreEqual(3000, request.ReportedAltitudeFeet);
        Assert.AreEqual(270, request.ReportedHeadingDegrees);
        Assert.AreEqual(180, request.ReportedSpeedKnots);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [TestMethod]
    public void Session_SwitchesLanguageAndEnglishReadbackVerifies()
    {
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = "CCA1234" },
            phraseologyLanguage: AtcPhraseologyLanguage.English);
        session.SetActiveStation(AtcStation.Tower);

        var english = session.ProcessPilotMessage("报告高度3000英尺。");
        Assert.AreEqual(AtcPhraseologyLanguage.English, english.Language);
        StringAssert.Contains(english.Text, "altitude report recorded");

        session.SetPhraseologyLanguage(AtcPhraseologyLanguage.Chinese);
        var chinese = session.ProcessPilotMessage("报告高度3000英尺。");
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, chinese.Language);
        StringAssert.Contains(chinese.Text, "报告高度已记录");

        session.SetPhraseologyLanguage(AtcPhraseologyLanguage.English);
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "english-readback-001",
            Callsign = "CCA1234",
            Runway = "36L",
            AltitudeFeet = 3000,
            HeadingDegrees = 270,
            SpeedKnots = 180
        });

        var dispatch = session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, dispatch.Status);
        Assert.AreEqual(AtcPhraseologyLanguage.English, dispatch.Language);
        StringAssert.Contains(dispatch.Text, "runway 36 left");
        StringAssert.Contains(dispatch.Text, "maintain 3,000 feet");
        StringAssert.Contains(dispatch.Text, "heading 270");
        StringAssert.Contains(dispatch.Text, "speed 180 knots");

        var verification = session.VerifyReadback(dispatch.Text);
        Assert.AreEqual(ReadbackStatus.Correct, verification.Status);
        Assert.IsNotNull(session.LastReadbackCorrection);
        Assert.AreEqual(ReadbackCorrectionStatus.NoCorrectionRequired, session.LastReadbackCorrection!.Status);
        Assert.AreEqual(AtcPhraseologyLanguage.English, session.LastReadbackCorrection.Language);
        Assert.AreEqual("Readback correct.", session.LastReadbackCorrection.Text);
    }

    [TestMethod]
    public void EnglishCorrectionUsesExpectedValuesAndActualReadback()
    {
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = "CCA1234" },
            phraseologyLanguage: AtcPhraseologyLanguage.English);
        session.SetActiveStation(AtcStation.Tower);
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "english-correction-001",
            Callsign = "CCA1234",
            Runway = "36L",
            AltitudeFeet = 3000
        });

        var verification = session.VerifyReadback(
            "CCA1234, runway 36 right, maintain 4,000 feet.");
        var correction = session.LastReadbackCorrection!;

        Assert.AreEqual(ReadbackStatus.Incorrect, verification.Status);
        Assert.AreEqual(ReadbackCorrectionStatus.CorrectionRequired, correction.Status);
        Assert.AreEqual(AtcPhraseologyLanguage.English, correction.Language);
        StringAssert.Contains(correction.Text,
            "runway readback incorrect, expect runway 36 left, you read back runway 36 right");
        StringAssert.Contains(correction.Text,
            "altitude readback incorrect, expect 3,000 feet, you read back 4,000 feet");
        StringAssert.Contains(correction.Text, "Read back the full instruction again.");
    }

    [TestMethod]
    public void Manager_CanSwitchEveryRegisteredSessionLanguage()
    {
        var manager = new AtcSessionManager();
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = "CCA1234" },
            phraseologyLanguage: AtcPhraseologyLanguage.Chinese);
        session.SetActiveStation(AtcStation.Tower);
        manager.RegisterSession("aircraft-a", session);

        manager.SetPhraseologyLanguage(AtcPhraseologyLanguage.English);
        var response = manager.ProcessPilotMessage("aircraft-a", "报告高度3000英尺。");
        var summary = manager.GetSessionSummaries().Single();

        Assert.AreEqual(AtcPhraseologyLanguage.English, response.Response!.Language);
        Assert.AreEqual(AtcPhraseologyLanguage.English, summary.PhraseologyLanguage);
        StringAssert.Contains(response.Response.Text, "altitude report recorded");
    }

    [TestMethod]
    public void InvalidPhraseologyLanguageIsRejected()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            _engine.Generate(new AtcRequest(), language: (AtcPhraseologyLanguage)99));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            new AtcSession(phraseologyLanguage: (AtcPhraseologyLanguage)99));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            new AtcSessionManager().SetPhraseologyLanguage((AtcPhraseologyLanguage)99));
    }
}
