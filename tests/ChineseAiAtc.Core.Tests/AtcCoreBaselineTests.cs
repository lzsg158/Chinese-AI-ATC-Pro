using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcIntentParserTests
{
    private readonly AtcIntentParser _parser = new();

    [TestMethod]
    public void Parse_ChineseApproachCallsignAndMeasurements()
    {
        var request = _parser.Parse("北京进近，国航1234，报告高度3000米，速度180节，航向270度。");

        Assert.AreEqual(AtcStation.Approach, request.Station);
        Assert.AreEqual(AtcIntent.ReportAltitude, request.Intent);
        Assert.AreEqual("国航1234", request.Callsign);
        Assert.AreEqual(9843, request.ReportedAltitudeFeet);
        Assert.AreEqual(180, request.ReportedSpeedKnots);
        Assert.AreEqual(270, request.ReportedHeadingDegrees);
        Assert.IsTrue(request.Confidence >= 0.8);
    }

    [TestMethod]
    public void Parse_EnglishTowerTakeoffRequest()
    {
        var request = _parser.Parse("Beijing Tower, CCA1234, request takeoff.");

        Assert.AreEqual(AtcStation.Tower, request.Station);
        Assert.AreEqual(AtcIntent.RequestTakeoff, request.Intent);
        Assert.AreEqual("CCA1234", request.Callsign);
    }

    [TestMethod]
    public void Parse_UnknownMessageDoesNotInventIntent()
    {
        var request = _parser.Parse("今天天气不错。");

        Assert.AreEqual(AtcIntent.Unknown, request.Intent);
        Assert.IsTrue(request.Confidence < 0.5);
    }

    [TestMethod]
    public void Parse_ClearanceDeliveryStation()
    {
        var request = _parser.Parse("放行，国航1234，申请离场许可。");

        Assert.AreEqual(AtcStation.ClearanceDelivery, request.Station);
    }

    [TestMethod]
    public void Parse_ApronStation()
    {
        var request = _parser.Parse("机坪，国航1234，请求机位协调。");

        Assert.AreEqual(AtcStation.Apron, request.Station);
    }
}

[TestClass]
public sealed class AtcResponseEngineSafetyTests
{
    private readonly AtcResponseEngine _engine = new();

    [TestMethod]
    public void Generate_TakeoffRequestDoesNotGrantUnvalidatedClearance()
    {
        var request = new AtcRequest
        {
            Callsign = "CCA1234",
            Station = AtcStation.Tower,
            Intent = AtcIntent.RequestTakeoff,
            Confidence = 0.95
        };

        var response = _engine.Generate(request);

        Assert.IsTrue(response.RequiresOperationalValidation);
        Assert.IsNotNull(response.SafetyNote);
        StringAssert.Contains(response.Text, "不是起飞许可");
        Assert.IsFalse(response.Text.Contains("可以起飞", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Generate_LandingRequestDoesNotGrantUnvalidatedClearance()
    {
        var request = new AtcRequest
        {
            Callsign = "CCA1234",
            Station = AtcStation.Approach,
            Intent = AtcIntent.RequestLanding,
            Confidence = 0.94
        };

        var response = _engine.Generate(request);

        Assert.IsTrue(response.RequiresOperationalValidation);
        Assert.IsNotNull(response.SafetyNote);
        StringAssert.Contains(response.Text, "不是着陆许可");
    }
}

[TestClass]
public sealed class AtcSessionTests
{
    [TestMethod]
    public void ProcessPilotMessage_UsesActiveStationAndRecordsHistory()
    {
        var aircraft = new AircraftSnapshot { Callsign = "CCA1234", AltitudeFeet = 3000 };
        var session = new AtcSession(aircraft);
        session.SetActiveStation(AtcStation.Approach);

        var response = session.ProcessPilotMessage("报告高度3000英尺。");

        Assert.AreEqual(AtcStation.Approach, response.Station);
        Assert.AreEqual(AtcIntent.ReportAltitude, response.RecognizedIntent);
        Assert.AreEqual(1, session.History.Count);
        Assert.AreSame(response, session.History[0]);
    }

    [TestMethod]
    public void ProcessPilotMessage_ExplicitStationOverridesActiveStation()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Approach);

        var response = session.ProcessPilotMessage("北京塔台，报告高度3000英尺。");

        Assert.AreEqual(AtcStation.Tower, response.Station);
    }
}
