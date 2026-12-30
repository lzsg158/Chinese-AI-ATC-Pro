using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FullFlightDialogueTests
{
    private static FullFlightDialogueRequest Full(string type = "A320") => new()
    {
        Callsign = "南方3172",
        AircraftType = type,
        DepartureAirportName = "长沙",
        DestinationAirportName = "北京首都",
        DestinationIcao = "ZBAA",
        DepartureStand = "206",
        ArrivalStand = "312",
        DepartureRunway = "36R",
        ArrivalRunway = "36L",
        TaxiRouteOut = "A、B3",
        TaxiRouteIn = "C、D2",
        PushbackDirection = "南",
        DepartureProcedure = "长沙01D",
        Squawk = "2156",
        InitialAltitudeMeters = 2400,
        CruiseAltitudeMeters = 10100,
        QnhHpa = 1018,
        DepartureWind = "020度3米",
        ArrivalWind = "010度4米",
        AtisCode = "B",
        ApronFrequencyMHz = 121.85m,
        GroundFrequencyMHz = 121.70m,
        TowerFrequencyMHz = 118.45m,
        DepartureFrequencyMHz = 124.35m,
        ApproachFrequencyMHz = 124.40m,
        ArrivalTowerFrequencyMHz = 118.10m,
        ArrivalGroundFrequencyMHz = 121.90m,
        Centers = [new CenterHandoff("武汉", 125.70m), new CenterHandoff("北京", 126.75m)],
        V1Knots = 140,
        VrKnots = 145,
        V2Knots = 150
    };

    [TestMethod]
    public void FullFlowCoversAllStagesSpeakersAndCallouts()
    {
        var result = new FullFlightDialogueService().Generate(Full());
        var text = result.ToCallLogText();

        Assert.AreEqual(AircraftFamily.Airbus, result.Family);
        Assert.AreEqual(0, result.MissingFields.Count, string.Join(",", result.MissingFields));
        foreach (DialogueStage stage in Enum.GetValues<DialogueStage>())
            Assert.IsTrue(result.Lines.Any(l => l.Stage == stage), stage.ToString());
        foreach (var keyword in new[]
                 {
                     "南方3172", "停机位206", "跑道36R", "跑道36L", "121.85", "124.35",
                     "武汉区调", "故宫", "襟翼1+F", "襟翼全", "减速板", "反推", "自动刹车",
                     "乘务长：", "机长广播：", "副驾驶：", "放行：", "机坪：", "地面：",
                     "塔台：", "离场：", "区调：", "进近："
                 })
            StringAssert.Contains(text, keyword);
    }

    [TestMethod]
    public void FamilyCalloutsDifferAndGenericSkipsReverser()
    {
        var svc = new FullFlightDialogueService();
        StringAssert.Contains(svc.Generate(Full("B738")).ToCallLogText(), "襟翼30");
        StringAssert.Contains(svc.Generate(Full("C919")).ToCallLogText(), "襟翼全");
        var generic = svc.Generate(Full("C172")).ToCallLogText();
        Assert.IsFalse(generic.Contains("反推展开"));
        Assert.AreEqual(AircraftFamily.Boeing, FullFlightDialogueService.DetectFamily("737-800"));
        Assert.AreEqual(AircraftFamily.Comac, FullFlightDialogueService.DetectFamily("ARJ21"));
    }

    [TestMethod]
    public void MissingDataDegradesWithoutInventingValues()
    {
        var result = new FullFlightDialogueService().Generate(new FullFlightDialogueRequest());
        var text = result.ToCallLogText();

        Assert.IsTrue(result.MissingFields.Contains("离场频率"));
        Assert.IsTrue(result.MissingFields.Contains("目的地介绍文案"));
        StringAssert.Contains(text, "指定频率");
        Assert.IsFalse(text.Contains("124.35"));
        Assert.IsFalse(text.Contains("故宫"));
        Assert.IsTrue(result.Lines.Count > 20);
    }
}
