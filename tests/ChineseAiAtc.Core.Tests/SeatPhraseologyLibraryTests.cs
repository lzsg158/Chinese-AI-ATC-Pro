using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class SeatPhraseologyLibraryTests
{
    private static readonly AtcStation[] SevenSeats =
    [
        AtcStation.ClearanceDelivery,
        AtcStation.Apron,
        AtcStation.Ground,
        AtcStation.Tower,
        AtcStation.Departure,
        AtcStation.Approach,
        AtcStation.Center
    ];

    [TestMethod]
    public void Library_CoversAllSevenControllerSeatsWithExamples()
    {
        Assert.AreEqual(7, SeatPhraseologyLibrary.Profiles.Count);
        foreach (var station in SevenSeats)
        {
            var profile = SeatPhraseologyLibrary.Find(station);
            Assert.IsNotNull(profile, station.ToString());
            Assert.AreEqual(station, profile.Station);
            Assert.IsFalse(string.IsNullOrWhiteSpace(profile.ChineseName));
            Assert.IsFalse(string.IsNullOrWhiteSpace(profile.EnglishName));
            Assert.IsFalse(string.IsNullOrWhiteSpace(profile.InitialContactInstruction));
            Assert.IsTrue(profile.Examples.Count >= 2, station.ToString());
            foreach (var example in profile.Examples)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(example.Context));
                Assert.IsFalse(string.IsNullOrWhiteSpace(example.PilotPhrase));
                Assert.IsFalse(string.IsNullOrWhiteSpace(example.ControllerPhrase));
                Assert.IsFalse(example.ControllerPhrase.Contains("可以起飞", StringComparison.Ordinal));
                Assert.IsFalse(example.ControllerPhrase.Contains("可以着陆", StringComparison.Ordinal));
            }
        }

        Assert.IsTrue(SeatPhraseologyLibrary.Profiles.Any(profile => profile.Examples.Any(example => example.RequiresOperationalValidation)));
        Assert.IsTrue(SeatPhraseologyLibrary.Profiles.Any(profile => profile.Examples.Any(example => !example.RequiresOperationalValidation)));
    }

    [DataTestMethod]
    [DataRow(AtcStation.ClearanceDelivery, "放行")]
    [DataRow(AtcStation.Apron, "机坪")]
    [DataRow(AtcStation.Ground, "地面")]
    [DataRow(AtcStation.Tower, "塔台")]
    [DataRow(AtcStation.Departure, "离场")]
    [DataRow(AtcStation.Approach, "进近")]
    [DataRow(AtcStation.Center, "区域管制")]
    public void EngineCheckIn_UsesSeatProfileGuidance(AtcStation station, string expectedName)
    {
        var profile = SeatPhraseologyLibrary.Find(station);
        Assert.IsNotNull(profile);

        var response = new AtcResponseEngine().Generate(new AtcRequest
        {
            Callsign = "国航1234",
            Station = station,
            Intent = AtcIntent.CheckIn,
            Confidence = 0.9
        });

        StringAssert.Contains(response.Text, expectedName);
        StringAssert.Contains(response.Text, "请报告当前高度");
        StringAssert.Contains(response.Text, profile.InitialContactInstruction);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, response.Language);
    }
}
