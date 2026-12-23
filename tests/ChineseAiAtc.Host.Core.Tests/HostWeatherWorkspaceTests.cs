using System.Diagnostics;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostWeatherWorkspaceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 23, 1, 20, 0, TimeSpan.Zero);

    private static BridgeWeatherObservation Ambient(
        double ageSeconds = 5,
        double? barometerHpa = 1013,
        double? ambientPressureHpa = 1008,
        double? windKnots = 10,
        double? windDirection = 270,
        double? visibilityMeters = 8000,
        double? temperatureCelsius = 20) => new(
        Guid.NewGuid(), 1, 1, ageSeconds, 30.0, 120.0,
        PressureAltitudeFt: 100,
        BarometerHpa: barometerHpa,
        AmbientPressureHpa: ambientPressureHpa,
        BarometerStandard: false,
        AmbientWindVelocityKnots: windKnots,
        AmbientWindDirectionDegreesTrue: windDirection,
        AmbientVisibilityMeters: visibilityMeters,
        AmbientTemperatureCelsius: temperatureCelsius,
        AmbientPrecipitationRateMm: 0,
        AmbientPrecipitationStateMask: null,
        ReceivedAtTimestamp: Stopwatch.GetTimestamp());

    private static MetarObservation Metar(
        string station = "ZSSS",
        int day = 23,
        double? altimeterHpa = 1015,
        int? temperature = 20,
        int? dewPoint = 12,
        bool withWind = true,
        bool withVisibility = true,
        bool withCloud = true) => new(
        RawReport: "METAR ZSSS 230100Z 27010KT 8000 FEW030 20/12 Q1015",
        ReportType: "METAR", StationId: station,
        DayOfMonth: day, HourUtc: 1, MinuteUtc: 0,
        IsAutomated: false, IsCorrected: false, Cavok: false,
        Wind: withWind
            ? new MetarWindObservation(270, 10, 18, null, null, "27010G18KT")
            : null,
        Visibility: withVisibility
            ? new MetarVisibilityObservation(8000,
                MetarVisibilityComparison.Exact, "8000")
            : null,
        RunwayVisualRanges: [],
        PresentWeatherCodes: [],
        CloudLayers: withCloud
            ? [new MetarCloudLayer("FEW", 3000, null, false)] : [],
        SkyConditionMarkers: [],
        CeilingFeet: null, CeilingUnknown: false,
        TemperatureCelsius: temperature, DewPointCelsius: dewPoint,
        AltimeterHpa: altimeterHpa, Remarks: null, UnparsedTokens: []);

    private static BridgeMetarObservation BridgeMetar(
        MetarObservation? observation = null,
        string airportIdent = "ZSSS") => new(
        Guid.NewGuid(), Guid.NewGuid(), airportIdent,
        "METAR ZSSS 230100Z 27010KT 8000 FEW030 20/12 Q1015",
        observation ?? Metar(), Stopwatch.GetTimestamp());

    [TestMethod]
    public void LocalAmbientAloneNeverBecomesAirportQnh()
    {
        var snapshot = new HostWeatherWorkspace().Build(Ambient(barometerHpa: 1013), null, Now);

        Assert.AreEqual(WeatherObservationStatus.PartiallyMissing,
            snapshot.LocalAmbient.Status);
        Assert.AreEqual(WeatherObservationStatus.Unavailable,
            snapshot.AirportObservation.Status);
        Assert.IsNull(snapshot.LocalAmbient.QnhHectopascals);
        Assert.AreEqual(1013, snapshot.LocalAmbient.BarometerSettingHectopascals);
        Assert.AreEqual(1008, snapshot.LocalAmbient.AmbientPressureHectopascals);
        Assert.IsFalse(snapshot.HasUsableAirportQnh);
        Assert.IsNull(snapshot.AirportObservation.QnhHectopascals);
        Assert.AreEqual("MSFS 2024 Bridge", snapshot.Source);
        Assert.AreEqual(HostWeatherWorkspace.QnhNoticeText, snapshot.QnhNotice);
        Assert.AreEqual(HostWeatherWorkspace.RunwayNoticeText, snapshot.RunwayNotice);
    }

    [TestMethod]
    public void ValidAirportMetarShowsUsableQnh()
    {
        var snapshot = new HostWeatherWorkspace().Build(
            Ambient(), BridgeMetar(), Now);

        Assert.AreEqual(WeatherObservationStatus.Available,
            snapshot.AirportObservation.Status);
        Assert.AreEqual("ZSSS", snapshot.AirportObservation.AirportId);
        Assert.AreEqual(1015, snapshot.AirportObservation.QnhHectopascals);
        Assert.IsTrue(snapshot.HasUsableAirportQnh);
        Assert.AreEqual("可用", snapshot.AirportStatusText);
        Assert.IsNull(snapshot.LocalAmbient.QnhHectopascals);
    }

    [TestMethod]
    public void RemoteAirportStationIsMarkedAndQnhIsNotUsable()
    {
        var metar = BridgeMetar(Metar(station: "ZBAA"), airportIdent: "ZSSS");
        var snapshot = new HostWeatherWorkspace().Build(null, metar, Now);

        Assert.AreEqual(WeatherObservationStatus.RemoteLocation,
            snapshot.AirportObservation.Status);
        Assert.IsNull(snapshot.AirportObservation.QnhHectopascals);
        Assert.IsFalse(snapshot.HasUsableAirportQnh);
        Assert.AreEqual("异地数据", snapshot.AirportStatusText);
        Assert.IsTrue(snapshot.AirportObservation.Issues.Any(
            issue => issue.Code == "REMOTE_STATION"));
    }

    [TestMethod]
    public void ExpiredAirportMetarKeepsValuesButIsNotUsableForQnhOrAtis()
    {
        var snapshot = new HostWeatherWorkspace().Build(
            null, BridgeMetar(), Now.AddHours(2));

        Assert.AreEqual(WeatherObservationStatus.Expired,
            snapshot.AirportObservation.Status);
        Assert.IsFalse(snapshot.HasUsableAirportQnh);
        Assert.AreEqual("已过期", snapshot.AirportStatusText);
        Assert.IsFalse(SimulatorWeatherInputAdapter
            .ToAtisWeatherInput(snapshot.AirportObservation).Accepted);
    }

    [TestMethod]
    public void MissingFieldsRemainMissingAndPartialStatusIsVisible()
    {
        var snapshot = new HostWeatherWorkspace().Build(
            Ambient(windKnots: null, windDirection: null, visibilityMeters: null,
                temperatureCelsius: null),
            BridgeMetar(Metar(altimeterHpa: null, dewPoint: null, withCloud: false)),
            Now);

        Assert.AreEqual(WeatherObservationStatus.PartiallyMissing,
            snapshot.LocalAmbient.Status);
        Assert.IsNull(snapshot.LocalAmbient.WindSpeedKnots);
        Assert.IsNull(snapshot.LocalAmbient.VisibilityMeters);
        Assert.AreEqual(WeatherObservationStatus.PartiallyMissing,
            snapshot.AirportObservation.Status);
        Assert.IsNull(snapshot.AirportObservation.QnhHectopascals);
        Assert.IsNull(snapshot.AirportObservation.DewPointCelsius);
        Assert.AreEqual(0, snapshot.AirportObservation.CloudLayers.Count);
        Assert.IsFalse(snapshot.HasUsableAirportQnh);
        Assert.AreEqual("部分缺测", snapshot.AirportStatusText);
    }

    [TestMethod]
    public void UnresolvedMetarObservationTimeIsUnverifiedAndQnhIsCleared()
    {
        var metar = BridgeMetar(Metar(day: 0));
        var snapshot = new HostWeatherWorkspace().Build(null, metar, Now);

        Assert.AreEqual(WeatherObservationStatus.Unverified,
            snapshot.AirportObservation.Status);
        Assert.IsNull(snapshot.AirportObservation.QnhHectopascals);
        Assert.IsFalse(snapshot.HasUsableAirportQnh);
        Assert.AreEqual("未验证", snapshot.AirportStatusText);
        Assert.IsTrue(snapshot.AirportObservation.Issues.Any(
            issue => issue.Code == "OBSERVATION_TIME_UNRESOLVED"));
    }

    [TestMethod]
    public void NoSourceIsUnverifiedAndNoRunwayIsInvented()
    {
        var snapshot = new HostWeatherWorkspace().Build(
            Ambient(), BridgeMetar(), Now, source: " ");

        Assert.AreEqual(WeatherObservationStatus.Unverified,
            snapshot.LocalAmbient.Status);
        Assert.AreEqual(WeatherObservationStatus.Unverified,
            snapshot.AirportObservation.Status);
        Assert.IsFalse(snapshot.HasUsableAirportQnh);
        StringAssert.Contains(snapshot.RunwayNotice, "不根据");
        Assert.IsFalse(snapshot.LocalAmbient.Issues.Any(
            issue => issue.Code.Contains("RUNWAY", StringComparison.Ordinal)));
        Assert.IsFalse(snapshot.AirportObservation.Issues.Any(
            issue => issue.Code.Contains("RUNWAY", StringComparison.Ordinal)));
    }
}
