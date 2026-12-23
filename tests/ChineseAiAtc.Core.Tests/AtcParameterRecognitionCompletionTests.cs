using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcParameterRecognitionCompletionTests
{
    private readonly AtcIntentParser _parser = new();

    [TestMethod]
    public void Parse_EnglishSpokenNumbers_RecognizesCompositeParameters()
    {
        var request = _parser.Parse(
            "Air China one two three four, heading two seven zero, " +
            "altitude one zero thousand feet, speed two five zero knots, " +
            "runway two seven left");

        Assert.AreEqual("AIRCHINA1234", request.Callsign);
        Assert.AreEqual("中国国际航空", request.ReportedAirline);
        Assert.AreEqual(270, request.ReportedHeadingDegrees);
        Assert.AreEqual(10000, request.ReportedAltitudeFeet);
        Assert.AreEqual(250, request.ReportedSpeedKnots);
        Assert.AreEqual("27L", request.ReportedRunway);
        Assert.AreEqual(0, request.UntrustedFields.Count);
    }

    [TestMethod]
    public void Parse_ChineseSpokenCallsignAndCompositeParameters()
    {
        var request = _parser.Parse(
            "国航一二三四，航向二七零，高度九千米，速度四百五十节，跑道二七左");

        Assert.AreEqual("国航1234", request.Callsign);
        Assert.AreEqual("中国国际航空", request.ReportedAirline);
        Assert.AreEqual(270, request.ReportedHeadingDegrees);
        Assert.AreEqual(29528, request.ReportedAltitudeFeet);
        Assert.AreEqual(450, request.ReportedSpeedKnots);
        Assert.AreEqual("27L", request.ReportedRunway);
    }

    [TestMethod]
    public void Parse_SpeedKilometersPerHour_ConvertsToKnots()
    {
        var chinese = _parser.Parse("国航1234，速度八百公里每小时");
        var english = _parser.Parse("CCA1234 speed 463 km/h");
        Assert.AreEqual(432, chinese.ReportedSpeedKnots);
        Assert.AreEqual(250, english.ReportedSpeedKnots);
    }

    [TestMethod]
    public void Parse_ParameterBoundaries_OutOfRangeIsUntrustedNotGuessed()
    {
        var heading360 = _parser.Parse("国航1234，航向三六零");
        Assert.IsNull(heading360.ReportedHeadingDegrees);
        Assert.IsTrue(heading360.UntrustedFields.Contains(AtcParsedField.Heading));

        var heading0 = _parser.Parse("CCA1234 heading zero");
        Assert.AreEqual(0, heading0.ReportedHeadingDegrees);

        var runway37 = _parser.Parse("国航1234，跑道三七");
        Assert.IsNull(runway37.ReportedRunway);
        Assert.IsTrue(runway37.UntrustedFields.Contains(AtcParsedField.Runway));

        var speedTooHigh = _parser.Parse("国航1234，速度一千节");
        Assert.IsNull(speedTooHigh.ReportedSpeedKnots);
        Assert.IsTrue(speedTooHigh.UntrustedFields.Contains(AtcParsedField.Speed));
    }

    [TestMethod]
    public void Parse_ConflictingFieldsAndIntents_EnterUntrustedPath()
    {
        var conflict = _parser.Parse(
            "国航1234，航向090，航向180，高度5000英尺，高度6000英尺");
        Assert.IsNull(conflict.ReportedHeadingDegrees);
        Assert.IsNull(conflict.ReportedAltitudeFeet);
        Assert.IsTrue(conflict.UntrustedFields.Contains(AtcParsedField.Heading));
        Assert.IsTrue(conflict.UntrustedFields.Contains(AtcParsedField.Altitude));

        var intentConflict = _parser.Parse("国航1234，申请推出，申请起飞");
        Assert.AreEqual(AtcIntent.Unknown, intentConflict.Intent);
        Assert.IsTrue(intentConflict.UntrustedFields.Contains(AtcParsedField.Intent));

        var repeatedSame = _parser.Parse("国航1234，航向090，航向090");
        Assert.AreEqual(90, repeatedSame.ReportedHeadingDegrees);
        Assert.AreEqual(0, repeatedSame.UntrustedFields.Count);
    }

    [TestMethod]
    public void Parse_MissingValues_AreNotGuessed()
    {
        var request = _parser.Parse("塔台，首次联系");
        Assert.AreEqual("未知呼号", request.Callsign);
        Assert.IsNull(request.ReportedAirline);
        Assert.IsNull(request.ReportedRunway);
        Assert.IsNull(request.ReportedRoute);
        Assert.IsNull(request.ReportedAltitudeFeet);
        Assert.IsNull(request.ReportedHeadingDegrees);
        Assert.IsNull(request.ReportedSpeedKnots);
    }

    [TestMethod]
    public void Parse_RouteWithCompositeParameters_StopsAtNextField()
    {
        var request = _parser.Parse(
            "国航1234，航路 A1 B2，高度9000米，航向090，速度450节");
        Assert.AreEqual("A1 B2", request.ReportedRoute);
        Assert.AreEqual(29528, request.ReportedAltitudeFeet);
        Assert.AreEqual(90, request.ReportedHeadingDegrees);
        Assert.AreEqual(450, request.ReportedSpeedKnots);
    }
}
