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
    [DataRow("东方2345", "中国东方航空")]
    [DataRow("南方3456", "中国南方航空")]
    [DataRow("海南4567", "海南航空")]
    [DataRow("四川5678", "四川航空")]
    [DataRow("白鹭6789", "厦门航空")]
    [DataRow("深圳7890", "深圳航空")]
    [DataRow("山东8901", "山东航空")]
    [DataRow("吉航0123", "吉祥航空")]
    [DataRow("上航1234", "上海航空")]
    [DataRow("联航1234", "中国联合航空")]
    [DataRow("凤凰1234", "中国国际货运航空")]
    [DataRow("顺丰1234", "顺丰航空")]
    [DataRow("货航1234", "中国货运航空")]
    [DataRow("响箭1234", "大连航空")]
    [DataRow("京华1234", "北京航空")]
    [DataRow("北京航空1234", "北京航空")]
    [DataRow("远望1234", "中航货运航空")]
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
    [DataRow("Shanghai Air 1234", "SHANGHAIAIR1234", "上海航空")]
    [DataRow("Lianhang 2345", "LIANHANG2345", "中国联合航空")]
    [DataRow("China United 2345", "CHINAUNITED2345", "中国联合航空")]
    [DataRow("Bo Hai 3456", "BOHAI3456", "天津航空")]
    [DataRow("Airchina Freight 4567", "AIRCHINAFREIGHT4567", "中国国际货运航空")]
    [DataRow("Southern Cargo 5678", "SOUTHERNCARGO5678", "中国南方航空货运")]
    [DataRow("Air Jinghua 1234", "AIRJINGHUA1234", "北京航空")]
    [DataRow("Avic Cargo 2345", "AVICCARGO2345", "中航货运航空")]
    public void Parse_EnglishRadioAirlineCallsignExposesCanonicalAirline(
        string callsign, string expectedCallsign, string expectedAirline)
    {
        var request = _parser.Parse($"Beijing Tower, {callsign}, request takeoff.");

        Assert.AreEqual(expectedCallsign, request.Callsign);
        Assert.AreEqual(expectedAirline, request.ReportedAirline);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [DataTestMethod]
    [DataRow("国航1234", "CCA1234")]
    [DataRow("中国国际航空1234", "CCA1234")]
    [DataRow("CCA1234", "CCA1234")]
    [DataRow("CCA 1234", "CCA1234")]
    [DataRow("Air China 1234", "CCA1234")]
    [DataRow("AIR CHINA 0123", "CCA0123")]
    [DataRow("东航2345", "CES2345")]
    [DataRow("China Eastern 2345", "CES2345")]
    [DataRow("东方2345", "CES2345")]
    [DataRow("白鹭6789", "CXA6789")]
    [DataRow("吉航0123", "DKH0123")]
    [DataRow("Xiamen Air 6789", "CXA6789")]
    [DataRow("SI CHUAN 5678", "CSC5678")]
    [DataRow("CCA1234A", "CCA1234A")]
    public void Catalog_NormalizesKnownCallsignForms(string callsign, string expected)
    {
        Assert.IsTrue(AirlineCallsignCatalog.TryNormalizeCallsign(callsign, out var canonical));
        Assert.AreEqual(expected, canonical);
    }

    [TestMethod]
    public void Catalog_RejectsIataUnknownAndMissingNumbers()
    {
        Assert.IsFalse(AirlineCallsignCatalog.TryNormalizeCallsign("CA1234", out _));
        Assert.IsFalse(AirlineCallsignCatalog.TryNormalizeCallsign("XYZ1234", out _));
        Assert.IsFalse(AirlineCallsignCatalog.TryNormalizeCallsign("国航", out _));
        Assert.IsFalse(AirlineCallsignCatalog.TryNormalizeCallsign("国航12345", out _));
        Assert.IsFalse(AirlineCallsignCatalog.TryNormalizeCallsign(" ", out _));
    }

    [DataTestMethod]
    [DataRow("CCA1234", AtcPhraseologyLanguage.Chinese, "国航幺两三四")]
    [DataRow("国航1234", AtcPhraseologyLanguage.Chinese, "国航幺两三四")]
    [DataRow("Air China 1234", AtcPhraseologyLanguage.Chinese, "国航幺两三四")]
    [DataRow("国航0123", AtcPhraseologyLanguage.Chinese, "国航洞幺两三")]
    [DataRow("春秋9012", AtcPhraseologyLanguage.Chinese, "春秋九洞幺两")]
    [DataRow("CES2345", AtcPhraseologyLanguage.Chinese, "东方两三四五")]
    [DataRow("东航2345", AtcPhraseologyLanguage.Chinese, "东方两三四五")]
    [DataRow("南方3456", AtcPhraseologyLanguage.Chinese, "南方三四五六")]
    [DataRow("海航4567", AtcPhraseologyLanguage.Chinese, "海南四五六七")]
    [DataRow("川航5678", AtcPhraseologyLanguage.Chinese, "四川五六七八")]
    [DataRow("厦航6789", AtcPhraseologyLanguage.Chinese, "白鹭六七八九")]
    [DataRow("深航7890", AtcPhraseologyLanguage.Chinese, "深圳七八九洞")]
    [DataRow("山航8901", AtcPhraseologyLanguage.Chinese, "山东八九洞幺")]
    [DataRow("吉祥0123", AtcPhraseologyLanguage.Chinese, "吉航洞幺两三")]
    [DataRow("CCA1234", AtcPhraseologyLanguage.English, "AIR CHINA one two three four")]
    [DataRow("东航2345", AtcPhraseologyLanguage.English, "CHINA EASTERN two three four five")]
    [DataRow("CQH9012", AtcPhraseologyLanguage.English, "AIR SPRING nine zero one two")]
    [DataRow("China Southern 3456", AtcPhraseologyLanguage.English, "CHINA SOUTHERN three four five six")]
    [DataRow("CCA1234A", AtcPhraseologyLanguage.Chinese, "国航幺两三四 ALFA")]
    [DataRow("CCA1234A", AtcPhraseologyLanguage.English, "AIR CHINA one two three four ALFA")]
    [DataRow("国航0123Z", AtcPhraseologyLanguage.Chinese, "国航洞幺两三 ZULU")]
    [DataRow("Air China 0123Z", AtcPhraseologyLanguage.English,
        "AIR CHINA zero one two three ZULU")]
    [DataRow("CSH1234", AtcPhraseologyLanguage.Chinese, "上航幺两三四")]
    [DataRow("CSH1234", AtcPhraseologyLanguage.English, "SHANGHAI AIR one two three four")]
    [DataRow("顺丰9012", AtcPhraseologyLanguage.Chinese, "顺丰九洞幺两")]
    [DataRow("China Post 6789", AtcPhraseologyLanguage.English,
        "CHINA POST six seven eight nine")]
    [DataRow("BJN1234", AtcPhraseologyLanguage.Chinese, "京华幺两三四")]
    [DataRow("CCO5678", AtcPhraseologyLanguage.English, "AVIC CARGO five six seven eight")]
    public void Readout_ProducesChineseAndEnglishDigitPronunciation(
        string callsign, AtcPhraseologyLanguage language, string expected)
    {
        Assert.IsTrue(AirlineCallsignReadout.TryRead(callsign, language, out var readout));
        Assert.AreEqual(expected, readout);
    }

    [TestMethod]
    public void Readout_RejectsIataUnknownSuffixAndInvalidLanguage()
    {
        Assert.IsFalse(AirlineCallsignReadout.TryRead(
            "CA1234", AtcPhraseologyLanguage.Chinese, out var iata));
        Assert.AreEqual(string.Empty, iata);
        Assert.IsFalse(AirlineCallsignReadout.TryRead(
            "XYZ1234", AtcPhraseologyLanguage.English, out _));
        Assert.IsFalse(AirlineCallsignReadout.TryRead(
            "CCA1234", (AtcPhraseologyLanguage)999, out _));
        Assert.IsTrue(AirlineCallsignReadout.TryRead(
            "国航1234A", AtcPhraseologyLanguage.Chinese, out var suffixReadout));
        Assert.AreEqual("国航幺两三四 ALFA", suffixReadout);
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

        Assert.AreEqual(54, entries.Count);
        Assert.AreEqual(entries.Count, entries.Select(entry => entry.IcaoCode)
            .Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(entries.Count, entries.Select(entry => entry.ChineseName)
            .Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(entries.Count, entries.Select(entry => entry.ChineseRadioCallsign)
            .Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(entries.Count, entries.Select(entry => entry.RadioCallsign)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsTrue(entries.All(entry =>
            !string.IsNullOrWhiteSpace(entry.IcaoCode)
            && entry.IcaoCode.Length == 3
            && !string.IsNullOrWhiteSpace(entry.IataCode)
            && entry.IataCode.Length == 2
            && !string.IsNullOrWhiteSpace(entry.ChineseName)
            && !string.IsNullOrWhiteSpace(entry.ChineseRadioCallsign)
            && !string.IsNullOrWhiteSpace(entry.RadioCallsign)
            && !string.IsNullOrWhiteSpace(entry.Source)));
        Assert.AreEqual("CCA", AirlineCallsignCatalog.FindByIataCode("ca")!.IcaoCode);
        Assert.IsNull(AirlineCallsignCatalog.FindByIcaoCode("CA"));
        Assert.AreEqual("SI CHUAN",
            AirlineCallsignCatalog.FindByIcaoCode("csc")!.RadioCallsign);
        Assert.AreEqual("中国国际航空",
            AirlineCallsignCatalog.FindByRadioCallsign("air china")!.ChineseName);
        Assert.AreEqual("中国东方航空",
            AirlineCallsignCatalog.FindByChineseAlias("东方")!.ChineseName);
        Assert.AreEqual("吉祥航空",
            AirlineCallsignCatalog.FindByChineseAlias("吉航")!.ChineseName);
        Assert.AreEqual("厦门航空",
            AirlineCallsignCatalog.FindByChineseAlias("白鹭")!.ChineseName);
        Assert.IsNull(AirlineCallsignCatalog.FindByIcaoCode("XYZ"));
        Assert.AreEqual("CSH", AirlineCallsignCatalog.FindByRadioCallsign("Shanghai Air")!.IcaoCode);
        Assert.AreEqual("CUA", AirlineCallsignCatalog.FindByRadioCallsign("CHINA UNITED")!.IcaoCode);
        Assert.AreEqual("GCR", AirlineCallsignCatalog.FindByRadioCallsign("BO HAI")!.IcaoCode);
        Assert.AreEqual("CSS", AirlineCallsignCatalog.FindByRadioCallsign("SHUNFENG")!.IcaoCode);
        Assert.AreEqual("CBG", AirlineCallsignCatalog.FindByChineseAlias("浪花")!.IcaoCode);
        Assert.AreEqual("BJN", AirlineCallsignCatalog.FindByIcaoCode("bjn")!.IcaoCode);
        Assert.AreEqual("CCO", AirlineCallsignCatalog.FindByIcaoCode("CCO")!.IcaoCode);
        Assert.IsNull(AirlineCallsignCatalog.FindByIcaoCode("CNM"));
        Assert.AreEqual("CF", AirlineCallsignCatalog.FindByIcaoCode("CYZ")!.IataCode);
        var caEntries = AirlineCallsignCatalog.FindAllByIataCode("ca");
        Assert.AreEqual(4, caEntries.Count);
        CollectionAssert.AreEqual(
            new[] { "CCA", "CCD", "BJN", "CAO" },
            caEntries.Select(entry => entry.IcaoCode).ToArray());
        var czEntries = AirlineCallsignCatalog.FindAllByIataCode("CZ");
        Assert.AreEqual(2, czEntries.Count);
        Assert.IsTrue(czEntries.Any(entry => entry.IcaoCode == "CSN"));
        Assert.IsTrue(czEntries.Any(entry => entry.IcaoCode == "CSG"));
        Assert.AreEqual(0, AirlineCallsignCatalog.FindAllByIataCode("ZZ").Count);
        Assert.AreEqual(0, AirlineCallsignCatalog.FindAllByIataCode("C").Count);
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
