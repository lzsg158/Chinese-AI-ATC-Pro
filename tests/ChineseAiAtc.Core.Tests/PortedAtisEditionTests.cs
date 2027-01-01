using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedAtisEditionTests
{
    private static AtisWeatherInput Weather() => new()
    {
        AirportName = "北京首都",
        Icao = "ZBAA",
        ObservationTimeUtc = "0000",
        WindDirectionDegrees = 320,
        WindSpeedMetersPerSecond = 3,
        VisibilityMeters = 9999,
        CloudSummary = "少云",
        CloudSummaryEnglish = "few",
        TemperatureCelsius = 12,
        DewPointCelsius = 4,
        QnhHectopascals = 1018,
        ActiveRunway = "36L"
    };

    [TestMethod]
    public void NormalizeVisibility_RoundsToReportableSteps()
    {
        Assert.AreEqual(10000, AtisEditionService.NormalizeVisibility(12345));
        Assert.AreEqual(6000, AtisEditionService.NormalizeVisibility(5678));
        Assert.AreEqual(800, AtisEditionService.NormalizeVisibility(823));
        Assert.AreEqual(0, AtisEditionService.NormalizeVisibility(12));
        Assert.AreEqual(50, AtisEditionService.NormalizeVisibility(30));
    }

    [TestMethod]
    public void NormalizeWeather_RoundsWindDirectionOnlyWhenThereIsWind()
    {
        var windy = Weather() with { WindDirectionDegrees = 187, WindSpeedMetersPerSecond = 5 };
        Assert.AreEqual(190, AtisEditionService.NormalizeWeather(windy).WindDirectionDegrees);

        var calm = Weather() with { WindDirectionDegrees = 187, WindSpeedMetersPerSecond = 0 };
        Assert.AreEqual(187, AtisEditionService.NormalizeWeather(calm).WindDirectionDegrees);
    }

    [TestMethod]
    public void SameSignature_KeepsInformationCode()
    {
        var service = new AtisEditionService();
        var now = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);

        var first = service.Update(Weather(), "ZBAA", "北京首都", 128.625, now);
        Assert.IsTrue(first.Changed);
        Assert.AreEqual('A', first.Edition.InformationLetter);
        Assert.AreEqual("Alfa", first.Edition.InformationCode);
        Assert.IsTrue(first.Edition.Text.EnglishText.Contains("information Alfa"));

        // 只换观测时间、风向左偏到仍取整为 320 的值：运行要素未变，不换码。
        var second = service.Update(
            Weather() with { ObservationTimeUtc = "0030", WindDirectionDegrees = 321 },
            "ZBAA", "北京首都", 128.625, now.AddMinutes(31));

        Assert.IsFalse(second.Changed);
        Assert.AreEqual('A', second.Edition.InformationLetter);
        Assert.AreEqual("Alfa", second.Edition.InformationCode);
        Assert.AreEqual(first.Edition.OperationalSignature, second.Edition.OperationalSignature);
    }

    [TestMethod]
    public void WeatherChange_AdvancesLetterToBravo()
    {
        var service = new AtisEditionService();
        var now = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);

        var first = service.Update(Weather(), "ZBAA", "北京首都", 128.625, now);
        var second = service.Update(Weather() with { QnhHectopascals = 1020 }, "ZBAA", "北京首都", 128.625, now.AddMinutes(5));

        Assert.IsTrue(second.Changed);
        Assert.AreEqual('B', second.Edition.InformationLetter);
        Assert.AreEqual("Bravo", second.Edition.InformationCode);
        Assert.AreEqual("Alfa", second.PreviousInformationCode);
        Assert.IsTrue(second.Edition.Text.EnglishText.Contains("information Bravo"));
        Assert.IsTrue(second.Edition.Text.ChineseText.Contains("情报通播布拉沃"));
    }

    [TestMethod]
    public void AirportChange_ResetsLetterToAlfa()
    {
        var service = new AtisEditionService();
        var now = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);

        service.Update(Weather(), "ZBAA", "北京首都", 128.625, now);
        service.Update(Weather() with { QnhHectopascals = 1020 }, "ZBAA", "北京首都", 128.625, now);

        var third = service.Update(Weather() with { Icao = "ZSSS", AirportName = "上海虹桥" }, "ZSSS", "上海虹桥", 126.125, now);

        Assert.IsTrue(third.Changed);
        Assert.AreEqual('A', third.Edition.InformationLetter);
        Assert.IsNull(third.PreviousInformationCode);
    }

    [TestMethod]
    public void Reset_ClearsState()
    {
        var service = new AtisEditionService();
        var now = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);

        service.Update(Weather(), "ZBAA", "北京首都", 128.625, now);
        service.Reset();

        Assert.IsNull(service.Current);
        var again = service.Update(Weather(), "ZBAA", "北京首都", 128.625, now);
        Assert.IsTrue(again.Changed);
        Assert.AreEqual('A', again.Edition.InformationLetter);
        Assert.IsNull(again.PreviousInformationCode);
    }

    [TestMethod]
    public void EditionNumber_ChangesEveryHalfHour()
    {
        var t = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);
        long edition = AtisEditionService.GetEditionNumber(t);

        Assert.AreEqual(edition, AtisEditionService.GetEditionNumber(t.AddMinutes(29)));
        Assert.AreEqual(edition + 1, AtisEditionService.GetEditionNumber(t.AddMinutes(30)));
    }

    [TestMethod]
    public void Signature_IgnoresObservationTimeAndInformationLetter()
    {
        var a = AtisEditionService.BuildOperationalSignature("ZBAA", "北京首都", 128.625, Weather());
        var b = AtisEditionService.BuildOperationalSignature(
            "ZBAA", "北京首都", 128.625,
            Weather() with { ObservationTimeUtc = "2330", InformationLetter = 'Z' });

        Assert.AreEqual(a, b);
    }
}
