using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcAirlineAndRouteRecognitionTests
{
    private readonly AtcIntentParser _parser = new();

    [DataTestMethod]
    [DataRow("国航1234", "中国国际航空")]
    [DataRow("中国国际航空1234", "中国国际航空")]
    [DataRow("东航2345", "中国东方航空")]
    [DataRow("中国东方航空2345", "中国东方航空")]
    [DataRow("南航3456", "中国南方航空")]
    [DataRow("中国南方航空3456", "中国南方航空")]
    [DataRow("海航4567", "海南航空")]
    [DataRow("海南航空4567", "海南航空")]
    [DataRow("川航5678", "四川航空")]
    [DataRow("四川航空5678", "四川航空")]
    [DataRow("厦航6789", "厦门航空")]
    [DataRow("厦门航空6789", "厦门航空")]
    [DataRow("深航7890", "深圳航空")]
    [DataRow("深圳航空7890", "深圳航空")]
    [DataRow("山航8901", "山东航空")]
    [DataRow("山东航空8901", "山东航空")]
    [DataRow("春秋9012", "春秋航空")]
    [DataRow("春秋航空9012", "春秋航空")]
    [DataRow("吉祥0123", "吉祥航空")]
    [DataRow("吉祥航空0123", "吉祥航空")]
    public void Parse_ChineseAirlineCallsignExposesCanonicalAirline(
        string callsign, string expectedAirline)
    {
        var request = _parser.Parse($"{callsign}，塔台，请求起飞。");

        Assert.AreEqual(expectedAirline, request.ReportedAirline);
        Assert.AreEqual(callsign, request.Callsign);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [TestMethod]
    public void Parse_LatinCallsignDoesNotInventAirlineName()
    {
        var request = _parser.Parse("Beijing Tower, CCA1234, request takeoff.");

        Assert.AreEqual("CCA1234", request.Callsign);
        Assert.IsNull(request.ReportedAirline);
    }

    [TestMethod]
    public void Parse_ConflictingCallsignsDoNotReportAirline()
    {
        var request = _parser.Parse("国航1234，南航5678，报告高度3000英尺。");

        Assert.AreEqual("未知呼号", request.Callsign);
        Assert.IsNull(request.ReportedAirline);
        CollectionAssert.Contains(request.UntrustedFields.ToArray(), AtcParsedField.Callsign);
    }

    [TestMethod]
    public void Parse_AircraftFallbackDoesNotInventAirline()
    {
        var request = _parser.Parse(
            "报告高度3000英尺。",
            new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.AreEqual("CCA1234", request.Callsign);
        Assert.IsNull(request.ReportedAirline);
    }

    [TestMethod]
    public void Parse_EnglishRouteStopsBeforeMaintainField()
    {
        var request = _parser.Parse("CCA1234, route A1 B2 C3 maintain 3000 feet.");

        Assert.AreEqual("A1 B2 C3", request.ReportedRoute);
        Assert.AreEqual(3000, request.ReportedAltitudeFeet);
    }

    [TestMethod]
    public void Parse_EnglishRouteStopsBeforeRunwayField()
    {
        var request = _parser.Parse("CCA1234, route A1 B2 C3 runway 36.");

        Assert.AreEqual("A1 B2 C3", request.ReportedRoute);
        Assert.AreEqual("36", request.ReportedRunway);
    }

    [TestMethod]
    public void Parse_EnglishRouteStopsBeforeReadyForDeparture()
    {
        var request = _parser.Parse("CCA1234, route A1 B2 C3 ready for departure.");

        Assert.AreEqual("A1 B2 C3", request.ReportedRoute);
        Assert.AreEqual(AtcIntent.ReadyForDeparture, request.Intent);
    }
}
