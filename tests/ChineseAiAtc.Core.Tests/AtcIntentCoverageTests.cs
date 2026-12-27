using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcIntentParserCoverageTests
{
    private readonly AtcIntentParser _parser = new();

    [DataTestMethod]
    [DataRow("放行席，CCA1234", AtcStation.ClearanceDelivery)]
    [DataRow("DEL，CCA1234", AtcStation.ClearanceDelivery)]
    [DataRow("地面席，CCA1234", AtcStation.Ground)]
    [DataRow("GND，CCA1234", AtcStation.Ground)]
    [DataRow("机坪席，CCA1234", AtcStation.Apron)]
    [DataRow("APRON，CCA1234", AtcStation.Apron)]
    [DataRow("塔台，CCA1234", AtcStation.Tower)]
    [DataRow("TWR，CCA1234", AtcStation.Tower)]
    [DataRow("离场，CCA1234", AtcStation.Departure)]
    [DataRow("DEP，CCA1234", AtcStation.Departure)]
    [DataRow("进近，CCA1234", AtcStation.Approach)]
    [DataRow("APP，CCA1234", AtcStation.Approach)]
    [DataRow("区调，CCA1234", AtcStation.Center)]
    [DataRow("ACC，CCA1234", AtcStation.Center)]
    [DataRow("Beijing Clearance Delivery, CCA1234", AtcStation.ClearanceDelivery)]
    [DataRow("Beijing Ground, CCA1234", AtcStation.Ground)]
    [DataRow("Beijing Apron, CCA1234", AtcStation.Apron)]
    [DataRow("Beijing Tower, CCA1234", AtcStation.Tower)]
    [DataRow("Beijing Departure, CCA1234", AtcStation.Departure)]
    [DataRow("Beijing Approach, CCA1234", AtcStation.Approach)]
    [DataRow("Beijing Center, CCA1234", AtcStation.Center)]
    public void Parse_RecognizesEveryControllerPosition(string message, AtcStation expected)
    {
        var request = _parser.Parse(message);

        Assert.AreEqual(expected, request.Station);
    }

    [DataTestMethod]
    [DataRow("CCA1234，首次联系", AtcIntent.CheckIn)]
    [DataRow("CCA1234，申请推出开车", AtcIntent.RequestPushback)]
    [DataRow("CCA1234，请求滑行", AtcIntent.RequestTaxi)]
    [DataRow("CCA1234，准备好起飞", AtcIntent.ReadyForDeparture)]
    [DataRow("CCA1234，申请起飞", AtcIntent.RequestTakeoff)]
    [DataRow("CCA1234，报告高度三千英尺", AtcIntent.ReportAltitude)]
    [DataRow("CCA1234，报告速度一百八十节", AtcIntent.ReportSpeed)]
    [DataRow("CCA1234，报告航向270度", AtcIntent.ReportHeading)]
    [DataRow("CCA1234，航向090", AtcIntent.ReportHeading)]
    [DataRow("CCA1234，请求着陆", AtcIntent.RequestLanding)]
    [DataRow("CCA1234，复飞", AtcIntent.GoAround)]
    [DataRow("CCA1234, checking in", AtcIntent.CheckIn)]
    [DataRow("CCA1234, request engine start", AtcIntent.RequestPushback)]
    [DataRow("CCA1234, request taxi", AtcIntent.RequestTaxi)]
    [DataRow("CCA1234, ready for departure", AtcIntent.ReadyForDeparture)]
    [DataRow("CCA1234, request to take off", AtcIntent.RequestTakeoff)]
    [DataRow("CCA1234, report altitude FL350", AtcIntent.ReportAltitude)]
    [DataRow("CCA1234, report speed 180 knots", AtcIntent.ReportSpeed)]
    [DataRow("CCA1234, report heading 270 degrees", AtcIntent.ReportHeading)]
    [DataRow("CCA1234, heading 090", AtcIntent.ReportHeading)]
    [DataRow("CCA1234, request to land", AtcIntent.RequestLanding)]
    [DataRow("CCA1234, go around", AtcIntent.GoAround)]
    public void Parse_RecognizesEveryCoreIntentInChineseAndEnglish(string message, AtcIntent expected)
    {
        var request = _parser.Parse(message);

        Assert.AreEqual(expected, request.Intent);
        Assert.IsTrue(request.Confidence >= 0.8);
    }

    [TestMethod]
    public void Parse_ChineseSpokenNumbersAndRoute_AreNormalized()
    {
        var request = _parser.Parse(
            "APP，国航1234，报告高度三千英尺，报告速度一百八十节，航向二七零度，跑道三十六左，经由A1 B2。");

        Assert.AreEqual("国航1234", request.Callsign);
        Assert.AreEqual(AtcStation.Approach, request.Station);
        Assert.AreEqual(AtcIntent.ReportAltitude, request.Intent);
        Assert.AreEqual(3000, request.ReportedAltitudeFeet);
        Assert.AreEqual(180, request.ReportedSpeedKnots);
        Assert.AreEqual(270, request.ReportedHeadingDegrees);
        Assert.AreEqual("36L", request.ReportedRunway);
        Assert.AreEqual("A1 B2", request.ReportedRoute);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [DataTestMethod]
    [DataRow("CCA1234，报告高度FL350", 35000)]
    [DataRow("CCA1234，报告高度flight level 350", 35000)]
    [DataRow("CCA1234，报告飞行高度层三百五十", 35000)]
    [DataRow("CCA1234，报告高度3,000英尺", 3000)]
    [DataRow("CCA1234，报告高度914米", 2999)]
    public void Parse_RecognizesFlightLevelsAndGroupedOrMetricAltitude(string message, int expectedFeet)
    {
        var request = _parser.Parse(message);

        Assert.AreEqual(expectedFeet, request.ReportedAltitudeFeet);
        Assert.IsFalse(request.UntrustedFields.Contains(AtcParsedField.Altitude));
    }

    [TestMethod]
    public void Parse_MessageCallsignTakesPrecedenceOverAircraftSnapshot()
    {
        var request = _parser.Parse(
            "塔台，BAW5678，报告高度3000英尺",
            new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.AreEqual("BAW5678", request.Callsign);
    }

    [TestMethod]
    public void Parse_UsesAircraftCallsignOnlyWhenMessageOmitsIt()
    {
        var request = _parser.Parse(
            "塔台，报告高度3000英尺",
            new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.AreEqual("CCA1234", request.Callsign);
    }

    [TestMethod]
    public void Parse_ConflictingCallsignsAreUntrustedAndDoNotFallBackToAircraft()
    {
        var request = _parser.Parse(
            "CCA1234，BAW5678，报告高度3000英尺",
            new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.AreEqual("未知呼号", request.Callsign);
        Assert.IsTrue(request.UntrustedFields.Contains(AtcParsedField.Callsign));
    }

    [TestMethod]
    public void Parse_ConflictingProtectedValuesAreNotSilentlySelected()
    {
        var request = _parser.Parse(
            "CCA1234，跑道36号，跑道18号，保持高度3000英尺，高度4000英尺，航向270度，速度180节");

        Assert.IsNull(request.ReportedRunway);
        Assert.IsNull(request.ReportedAltitudeFeet);
        Assert.IsTrue(request.UntrustedFields.Contains(AtcParsedField.Runway));
        Assert.IsTrue(request.UntrustedFields.Contains(AtcParsedField.Altitude));
    }

    [TestMethod]
    public void Parse_RepeatedIdenticalValuesRemainUsable()
    {
        var request = _parser.Parse(
            "CCA1234，跑道36号，跑道36号，高度3000英尺，报告高度3000英尺");

        Assert.AreEqual("36", request.ReportedRunway);
        Assert.AreEqual(3000, request.ReportedAltitudeFeet);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [TestMethod]
    public void Parse_OutOfRangeHeadingAndRunwayAreRejected()
    {
        var request = _parser.Parse("CCA1234，跑道37号，航向360度");

        Assert.IsNull(request.ReportedRunway);
        Assert.IsNull(request.ReportedHeadingDegrees);
        Assert.IsTrue(request.UntrustedFields.Contains(AtcParsedField.Runway));
        Assert.IsTrue(request.UntrustedFields.Contains(AtcParsedField.Heading));
    }

    [DataTestMethod]
    [DataRow("CCA1234，报告航向270度", 270)]
    [DataRow("CCA1234，报告磁航向090度", 90)]
    [DataRow("CCA1234，航向两七零", 270)]
    [DataRow("CCA1234，航向二百七十度", 270)]
    [DataRow("CCA1234，航向洞九零", 90)]
    [DataRow("CCA1234，航向幺八零", 180)]
    [DataRow("CCA1234, report heading 270 degrees", 270)]
    [DataRow("CCA1234, reporting heading 090", 90)]
    [DataRow("CCA1234, magnetic heading 180", 180)]
    public void Parse_ReportHeadingChineseAndEnglish(string message, int expected)
    {
        var request = _parser.Parse(message);

        Assert.AreEqual(AtcIntent.ReportHeading, request.Intent);
        Assert.AreEqual(expected, request.ReportedHeadingDegrees);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [DataTestMethod]
    [DataRow("CCA1234，报告航向0度", 0)]
    [DataRow("CCA1234，报告航向359度", 359)]
    [DataRow("CCA1234, report heading 0", 0)]
    [DataRow("CCA1234, report heading 359 degrees", 359)]
    public void Parse_ReportHeadingBoundariesAreAccepted(string message, int expected)
    {
        var request = _parser.Parse(message);

        Assert.AreEqual(AtcIntent.ReportHeading, request.Intent);
        Assert.AreEqual(expected, request.ReportedHeadingDegrees);
        Assert.IsFalse(request.UntrustedFields.Contains(AtcParsedField.Heading));
    }

    [DataTestMethod]
    [DataRow("CCA1234，报告航向360度")]
    [DataRow("CCA1234，报告航向720度")]
    [DataRow("CCA1234, report heading 360 degrees")]
    [DataRow("CCA1234，航向270度，报告航向090度")]
    [DataRow("CCA1234, heading 270, report heading 090")]
    public void Parse_OutOfRangeOrConflictingHeadingIsUntrustedNotSelected(string message)
    {
        var request = _parser.Parse(message);

        Assert.AreEqual(AtcIntent.ReportHeading, request.Intent);
        Assert.IsNull(request.ReportedHeadingDegrees);
        Assert.IsTrue(request.UntrustedFields.Contains(AtcParsedField.Heading));
    }

    [TestMethod]
    public void Parse_RepeatedIdenticalHeadingRemainsUsable()
    {
        var request = _parser.Parse("CCA1234，航向270度，报告航向两七零");

        Assert.AreEqual(AtcIntent.ReportHeading, request.Intent);
        Assert.AreEqual(270, request.ReportedHeadingDegrees);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [TestMethod]
    public void Parse_CompositeAltitudeSpeedHeadingKeepsEveryField()
    {
        var chinese = _parser.Parse(
            "CCA1234，报告高度三千英尺，速度一百八十节，报告航向两七零");
        Assert.AreEqual(3000, chinese.ReportedAltitudeFeet);
        Assert.AreEqual(180, chinese.ReportedSpeedKnots);
        Assert.AreEqual(270, chinese.ReportedHeadingDegrees);
        Assert.AreEqual(0, chinese.UntrustedFields.Count);
        // Existing report precedence is unchanged: altitude wins the single
        // intent slot, the other fields are still retained above.
        Assert.AreEqual(AtcIntent.ReportAltitude, chinese.Intent);

        var english = _parser.Parse(
            "CCA1234, report altitude 3000 feet, speed 180 knots, report heading 270 degrees");
        Assert.AreEqual(3000, english.ReportedAltitudeFeet);
        Assert.AreEqual(180, english.ReportedSpeedKnots);
        Assert.AreEqual(270, english.ReportedHeadingDegrees);
        Assert.AreEqual(0, english.UntrustedFields.Count);
    }

    [TestMethod]
    public void Parse_CompositeWithConflictingHeadingKeepsOtherFieldsAndMarksHeadingUntrusted()
    {
        var request = _parser.Parse(
            "CCA1234，报告高度三千英尺，速度180节，航向270度，航向090度");

        Assert.AreEqual(3000, request.ReportedAltitudeFeet);
        Assert.AreEqual(180, request.ReportedSpeedKnots);
        Assert.IsNull(request.ReportedHeadingDegrees);
        Assert.IsTrue(request.UntrustedFields.Contains(AtcParsedField.Heading));
        Assert.IsFalse(request.UntrustedFields.Contains(AtcParsedField.Altitude));
        Assert.IsFalse(request.UntrustedFields.Contains(AtcParsedField.Speed));
    }

    [TestMethod]
    public void Parse_HeadingDoesNotStealEarlierIntents()
    {
        Assert.AreEqual(AtcIntent.GoAround,
            _parser.Parse("CCA1234，复飞，航向270度").Intent);
        Assert.AreEqual(AtcIntent.RequestTakeoff,
            _parser.Parse("CCA1234，申请起飞，航向270度").Intent);
        Assert.AreEqual(AtcIntent.ReportSpeed,
            _parser.Parse("CCA1234，报告速度180节，航向270度").Intent);
        Assert.AreEqual(270,
            _parser.Parse("CCA1234，报告速度180节，航向270度").ReportedHeadingDegrees);
    }

    [TestMethod]
    public void Parse_UnknownMessageDoesNotInventIntentOrStation()
    {
        var request = _parser.Parse("今天天气不错。");

        Assert.AreEqual(AtcStation.Unknown, request.Station);
        Assert.AreEqual(AtcIntent.Unknown, request.Intent);
        Assert.IsTrue(request.Confidence < 0.5);
    }


    [TestMethod]
    public void Parse_ControllerHandoffPhraseDoesNotBecomePilotCheckIn()
    {
        var request = _parser.Parse("请联系进近，保持当前频率。");

        Assert.AreEqual(AtcStation.Approach, request.Station);
        Assert.AreEqual(AtcIntent.Unknown, request.Intent);
    }

    [TestMethod]
    public void Parse_TaxiwayReportDoesNotBecomeTaxiRequest()
    {
        var request = _parser.Parse("CCA1234，报告滑行道A1。");

        Assert.AreEqual(AtcIntent.Unknown, request.Intent);
    }

    [TestMethod]
    public void Parse_RegionalWeatherPhraseDoesNotInventCenterStation()
    {
        var request = _parser.Parse("CCA1234，报告区域内气象情况。");

        Assert.AreEqual(AtcStation.Unknown, request.Station);
    }

    [TestMethod]
    public void Parse_RouteStopsBeforeFollowingAltitudeField()
    {
        var request = _parser.Parse("CCA1234，航路A1 B2 C3，高度FL350");

        Assert.AreEqual("A1 B2 C3", request.ReportedRoute);
        Assert.AreEqual(35000, request.ReportedAltitudeFeet);
    }
}

[TestClass]
public sealed class AtcResponsePhraseologyCoverageTests
{
    private readonly AtcResponseEngine _engine = new();

    [DataTestMethod]
    [DataRow(AtcStation.ClearanceDelivery, "放行")]
    [DataRow(AtcStation.Ground, "地面")]
    [DataRow(AtcStation.Apron, "机坪")]
    [DataRow(AtcStation.Tower, "塔台")]
    [DataRow(AtcStation.Departure, "离场")]
    [DataRow(AtcStation.Approach, "进近")]
    [DataRow(AtcStation.Center, "区域管制")]
    public void Generate_CheckInUsesChineseNameForEveryControllerPosition(AtcStation station, string expectedName)
    {
        var response = _engine.Generate(new AtcRequest
        {
            Callsign = "CCA1234",
            Station = station,
            Intent = AtcIntent.CheckIn,
            Confidence = 0.9
        });

        StringAssert.Contains(response.Text, expectedName);
        Assert.AreEqual(station, response.Station);
    }

    [DataTestMethod]
    [DataRow(AtcIntent.CheckIn, false, "请报告当前高度")]
    [DataRow(AtcIntent.RequestPushback, true, "尚未授权推出或开车")]
    [DataRow(AtcIntent.RequestTaxi, true, "保持当前位置")]
    [DataRow(AtcIntent.ReadyForDeparture, true, "等待明确的起飞许可")]
    [DataRow(AtcIntent.RequestTakeoff, true, "不是起飞许可")]
    [DataRow(AtcIntent.ReportAltitude, false, "3,000英尺")]
    [DataRow(AtcIntent.ReportSpeed, false, "180节")]
    [DataRow(AtcIntent.ReportHeading, false, "270度")]
    [DataRow(AtcIntent.RequestLanding, true, "不是着陆许可")]
    [DataRow(AtcIntent.GoAround, true, "复飞报告收到")]
    public void Generate_ProvidesSafePhraseologyForEveryCoreIntent(
        AtcIntent intent,
        bool requiresValidation,
        string expectedPhrase)
    {
        var response = _engine.Generate(new AtcRequest
        {
            Callsign = "CCA1234",
            Station = AtcStation.Tower,
            Intent = intent,
            ReportedAltitudeFeet = intent == AtcIntent.ReportAltitude ? 3000 : null,
            ReportedSpeedKnots = intent == AtcIntent.ReportSpeed ? 180 : null,
            ReportedHeadingDegrees = intent == AtcIntent.ReportHeading ? 270 : null,
            Confidence = 0.9
        });

        Assert.AreEqual(intent, response.RecognizedIntent);
        Assert.AreEqual(requiresValidation, response.RequiresOperationalValidation);
        StringAssert.Contains(response.Text, expectedPhrase);
    }

    [TestMethod]
    public void Generate_UnknownIndicatedAirspeed_AsksToReportNeverZero()
    {
        // Missing IAS (null) must not be reported as 0 knots in either
        // language; the pilot is asked to report speed instead.
        var aircraft = new AircraftSnapshot
        {
            Callsign = "CCA1234",
            IndicatedAirspeedKnots = null,
            GroundSpeedKnots = 180
        };
        var chinese = _engine.Generate(new AtcRequest
        {
            Callsign = "CCA1234",
            Station = AtcStation.Tower,
            Intent = AtcIntent.ReportSpeed,
            Confidence = 0.9
        }, aircraft);
        StringAssert.Contains(chinese.Text, "请重复报告速度");
        Assert.IsFalse(chinese.Text.Contains("0节", StringComparison.Ordinal));
        Assert.IsFalse(chinese.Text.Contains("180节", StringComparison.Ordinal));

        var english = _engine.Generate(new AtcRequest
        {
            Callsign = "CCA1234",
            Station = AtcStation.Tower,
            Intent = AtcIntent.ReportSpeed,
            Confidence = 0.9
        }, aircraft, AtcPhraseologyLanguage.English);
        StringAssert.Contains(english.Text, "report speed again");
        Assert.IsFalse(english.Text.Contains("0 knots", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Generate_UntrustedFieldRequestsClarificationInsteadOfUsingAircraftFallback()
    {
        var request = new AtcIntentParser().Parse(
            "CCA1234，报告高度3000英尺，高度4000英尺",
            new AircraftSnapshot { Callsign = "CCA1234", AltitudeFeet = 3000 });

        var response = _engine.Generate(
            request,
            new AircraftSnapshot { Callsign = "CCA1234", AltitudeFeet = 3000 });

        Assert.IsTrue(response.RequiresOperationalValidation);
        StringAssert.Contains(response.Text, "冲突或超出可识别范围");
        Assert.IsFalse(response.Text.Contains("报告高度已记录", StringComparison.Ordinal));
    }
}

[TestClass]
public sealed class AtcReadbackAmbiguitySafetyTests
{
    [TestMethod]
    public void VerifyReadback_ConflictingRunwayValuesCannotPassAsCorrect()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "ambiguous-runway-001",
            Callsign = "CCA1234",
            Runway = "36",
            AltitudeFeet = 3000
        });

        var result = session.VerifyReadback(
            "CCA1234，跑道36号，跑道18号，保持高度3000英尺");

        Assert.AreEqual(ReadbackStatus.Incomplete, result.Status);
        Assert.IsNotNull(session.PendingReadbackInstruction);
        Assert.IsTrue(result.Mismatches.Any(item =>
            item.Field == ReadbackField.Runway && item.IsMissing));
    }

    [TestMethod]
    public void VerifyReadback_DispatchedCommaGroupedAltitudeCanBeVerified()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "comma-altitude-001",
            Callsign = "CCA1234",
            AltitudeFeet = 3000
        });

        var result = session.VerifyReadback("CCA1234，保持高度3,000英尺");

        Assert.AreEqual(ReadbackStatus.Correct, result.Status);
        Assert.IsNull(session.PendingReadbackInstruction);
    }
}
