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

    [DataTestMethod]
    [DataRow("CCA1234", "中国国际航空")]
    [DataRow("CES2345", "中国东方航空")]
    [DataRow("CSN3456", "中国南方航空")]
    [DataRow("CHH4567", "海南航空")]
    [DataRow("CSC5678", "四川航空")]
    [DataRow("CXA6789", "厦门航空")]
    [DataRow("CSZ7890", "深圳航空")]
    [DataRow("CDG8901", "山东航空")]
    [DataRow("CQH9012", "春秋航空")]
    [DataRow("DKH0123", "吉祥航空")]
    public void Parse_KnownIcaoAirlineCallsignExposesCanonicalAirline(
        string callsign, string expectedAirline)
    {
        var request = _parser.Parse($"Beijing Tower, {callsign}, request takeoff.");

        Assert.AreEqual(callsign, request.Callsign);
        Assert.AreEqual(expectedAirline, request.ReportedAirline);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [DataTestMethod]
    [DataRow("Air China 1234", "AIRCHINA1234", "中国国际航空")]
    [DataRow("China Eastern 2345", "CHINAEASTERN2345", "中国东方航空")]
    [DataRow("China Southern 3456", "CHINASOUTHERN3456", "中国南方航空")]
    [DataRow("Hainan 4567", "HAINAN4567", "海南航空")]
    [DataRow("Si Chuan 5678", "SICHUAN5678", "四川航空")]
    [DataRow("Xiamen Air 6789", "XIAMENAIR6789", "厦门航空")]
    [DataRow("Shenzhen Air 7890", "SHENZHENAIR7890", "深圳航空")]
    [DataRow("Shandong 8901", "SHANDONG8901", "山东航空")]
    [DataRow("Air Spring 9012", "AIRSPRING9012", "春秋航空")]
    [DataRow("Air Juneyao 0123", "AIRJUNEYAO0123", "吉祥航空")]
    public void Parse_EnglishRadioAirlineCallsignExposesCanonicalAirline(
        string callsign, string expectedCallsign, string expectedAirline)
    {
        var request = _parser.Parse($"Beijing Tower, {callsign}, request takeoff.");

        Assert.AreEqual(expectedCallsign, request.Callsign);
        Assert.AreEqual(expectedAirline, request.ReportedAirline);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [TestMethod]
    public void Parse_UnknownIcaoAndIataCallsignsDoNotInventAirlineName()
    {
        var unknownIcao = _parser.Parse("Beijing Tower, XYZ1234, request takeoff.");
        var iata = _parser.Parse("Beijing Tower, CA1234, request takeoff.");

        Assert.AreEqual("XYZ1234", unknownIcao.Callsign);
        Assert.IsNull(unknownIcao.ReportedAirline);
        Assert.AreEqual("CA1234", iata.Callsign);
        Assert.IsNull(iata.ReportedAirline);
    }

    [TestMethod]
    public void AirlineCatalog_SeparatesIcaoAndIataDesignators()
    {
        var entries = AirlineCallsignCatalog.Entries;

        Assert.AreEqual(10, entries.Count);
        Assert.AreEqual(entries.Count, entries.Select(entry => entry.IcaoCode)
            .Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(entries.Count, entries.Select(entry => entry.IataCode)
            .Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual("CCA", AirlineCallsignCatalog.FindByIataCode("ca")!.IcaoCode);
        Assert.IsNull(AirlineCallsignCatalog.FindByIcaoCode("CA"));
        Assert.AreEqual("SI CHUAN",
            AirlineCallsignCatalog.FindByIcaoCode("csc")!.RadioCallsign);
        Assert.AreEqual("中国国际航空",
            AirlineCallsignCatalog.FindByRadioCallsign("air china")!.ChineseName);
        Assert.IsNull(AirlineCallsignCatalog.FindByIcaoCode("XYZ"));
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
