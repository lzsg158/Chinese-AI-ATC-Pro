using System.Diagnostics;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// R14.01 offline only: caller-held observations, no MSFS/COM/network,
// no invented weather or runway, ATIS edition behaviour unchanged.
[TestClass]
public sealed class SimulatorWeatherInputAdapterTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 23, 1, 0, 0, TimeSpan.Zero);

    private static BridgeWeatherObservation Bridge(
        double ageSeconds = 5,
        double latitude = 30.0,
        double longitude = 120.0,
        double? barometerHpa = 1013.0,
        double? ambientPressureHpa = 1008.0,
        double? windKnots = 10,
        double? windDirection = 270,
        double? visibilityMeters = 8000,
        double? temperatureCelsius = 20.4) => new(
        Guid.NewGuid(), 1, 1, ageSeconds, latitude, longitude,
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
        double? altimeterHpa = 1015,
        int? temperature = 20,
        int? dewPoint = 12,
        bool withWind = true,
        bool withVisibility = true,
        bool withCloud = true) => new(
        RawReport: "METAR ZSSS 230100Z 27010KT 8000 FEW030 20/12 Q1015",
        ReportType: "METAR", StationId: station,
        DayOfMonth: 23, HourUtc: 1, MinuteUtc: 0,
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

    [TestMethod]
    public void BridgeAmbient_MapsFieldsWithProvenanceAndUnits()
    {
        var result = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            Bridge(), Now, Now, "bridge-ambient",
            airportLatitude: 30.001, airportLongitude: 120.001,
            airportId: "ZSSS");

        Assert.AreEqual(WeatherObservationKind.LocalAmbient, result.Kind);
        Assert.AreEqual("bridge-ambient", result.Source);
        Assert.AreEqual(Now.AddSeconds(-5), result.ObservedAt);
        Assert.AreEqual(30.0, result.SampleLatitude);
        Assert.AreEqual(120.0, result.SampleLongitude);
        Assert.IsNotNull(result.SampleScope);
        Assert.IsNotNull(result.DistanceToAirportMeters);
        Assert.AreEqual(270, result.WindDirectionDegreesTrue);
        Assert.AreEqual(10, result.WindSpeedKnots);
        Assert.AreEqual(8000, result.VisibilityMeters);
        Assert.AreEqual(20, result.TemperatureCelsius);
        Assert.AreEqual(1008, result.AmbientPressureHectopascals);
        Assert.AreEqual(1013, result.BarometerSettingHectopascals);
        // Dew point and cloud are not sampled locally: stay missing.
        Assert.IsNull(result.DewPointCelsius);
        Assert.AreEqual(0, result.CloudLayers.Count);
        Assert.AreEqual(WeatherObservationStatus.PartiallyMissing, result.Status);
    }

    [TestMethod]
    public void BridgeAmbient_BarometerOnly_NeverFillsAirportQnh()
    {
        var result = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            Bridge(ambientPressureHpa: null), Now, Now, "bridge-ambient");

        Assert.IsNull(result.QnhHectopascals);
        Assert.AreEqual(1013, result.BarometerSettingHectopascals);
        Assert.IsTrue(result.Issues.Any(
            i => i.Code == "BAROMETER_SETTING_NOT_QNH"));

        var atis = SimulatorWeatherInputAdapter.ToAtisWeatherInput(result);
        Assert.IsTrue(atis.Accepted);
        Assert.IsNull(atis.Weather!.QnhHectopascals);
        Assert.IsNull(atis.Weather.DewPointCelsius);
        Assert.IsNull(atis.Weather.CloudDescriptionZh);
        Assert.AreEqual(10, atis.Weather.WindSpeedKnots);
    }

    [TestMethod]
    public void BridgeAmbient_PartialMissingStaysMissing()
    {
        var result = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            Bridge(windKnots: null, windDirection: null,
                visibilityMeters: null, temperatureCelsius: null),
            Now, Now, "bridge-ambient");

        Assert.IsNull(result.WindSpeedKnots);
        Assert.IsNull(result.WindDirectionDegreesTrue);
        Assert.IsNull(result.VisibilityMeters);
        Assert.IsNull(result.TemperatureCelsius);
        Assert.AreEqual(WeatherObservationStatus.PartiallyMissing, result.Status);
    }

    [TestMethod]
    public void BridgeAmbient_InvalidFieldBecomesMissingNotInvented()
    {
        var result = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            Bridge(windKnots: 9999, visibilityMeters: -1),
            Now, Now, "bridge-ambient");

        Assert.IsNull(result.WindSpeedKnots);
        Assert.IsNull(result.VisibilityMeters);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "WIND_SPEED_INVALID"));
        Assert.IsTrue(result.Issues.Any(i => i.Code == "VISIBILITY_INVALID"));
    }

    [TestMethod]
    public void BridgeAmbient_ExpiredIsDistinguishedAndRejectedForAtis()
    {
        var result = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            Bridge(ageSeconds: 3600), Now, Now, "bridge-ambient");

        Assert.AreEqual(WeatherObservationStatus.Expired, result.Status);
        Assert.IsFalse(result.IsUsableForAtis);
        Assert.IsFalse(
            SimulatorWeatherInputAdapter.ToAtisWeatherInput(result).Accepted);
    }

    [TestMethod]
    public void BridgeAmbient_RemoteSampleIsDistinguishedAndRejectedForAtis()
    {
        var result = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            Bridge(latitude: 31.0, longitude: 121.0), Now, Now,
            "bridge-ambient",
            airportLatitude: 30.0, airportLongitude: 120.0,
            airportId: "ZSSS");

        Assert.AreEqual(WeatherObservationStatus.RemoteLocation, result.Status);
        Assert.IsNull(result.AirportId);
        Assert.IsTrue(result.DistanceToAirportMeters > 10_000);
        Assert.IsFalse(
            SimulatorWeatherInputAdapter.ToAtisWeatherInput(result).Accepted);
    }

    [TestMethod]
    public void BridgeAmbient_UnavailableAndUnverifiedAreDistinguished()
    {
        var unavailable = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            null, Now, Now, "bridge-ambient");
        Assert.AreEqual(WeatherObservationStatus.Unavailable, unavailable.Status);

        var noSource = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            Bridge(), Now, Now, " ");
        Assert.AreEqual(WeatherObservationStatus.Unverified, noSource.Status);

        var future = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            Bridge(ageSeconds: 0), Now.AddMinutes(5), Now, "bridge-ambient");
        Assert.AreEqual(WeatherObservationStatus.Unverified, future.Status);
    }

    [TestMethod]
    public void AirportMetar_MapsQnhWindVisibilityTempDewPointCloud()
    {
        var result = SimulatorWeatherInputAdapter.FromAirportMetar(
            Metar(), Now, Now, "sim-metar", expectedAirportId: "ZSSS");

        Assert.AreEqual(WeatherObservationKind.AirportObservation, result.Kind);
        Assert.AreEqual(WeatherObservationStatus.Available, result.Status);
        Assert.AreEqual("ZSSS", result.AirportId);
        Assert.AreEqual(1015, result.QnhHectopascals);
        Assert.AreEqual(270, result.WindDirectionDegreesTrue);
        Assert.AreEqual(10, result.WindSpeedKnots);
        Assert.AreEqual(18, result.GustKnots);
        Assert.AreEqual(8000, result.VisibilityMeters);
        Assert.AreEqual(20, result.TemperatureCelsius);
        Assert.AreEqual(12, result.DewPointCelsius);
        Assert.AreEqual(1, result.CloudLayers.Count);
        Assert.AreEqual(3000, result.CloudLayers[0].BaseFeet);

        var atis = SimulatorWeatherInputAdapter.ToAtisWeatherInput(result);
        Assert.IsTrue(atis.Accepted);
        Assert.AreEqual(1015, atis.Weather!.QnhHectopascals);
        Assert.AreEqual(12, atis.Weather.DewPointCelsius);
        StringAssert.Contains(atis.Weather.CloudDescriptionZh, "3000");
        StringAssert.Contains(atis.Weather.CloudDescriptionEn, "3000");
    }

    [TestMethod]
    public void AirportMetar_RemoteStationQnhNotUsableForExpectedAirport()
    {
        var result = SimulatorWeatherInputAdapter.FromAirportMetar(
            Metar(station: "ZBAA"), Now, Now, "sim-metar",
            expectedAirportId: "ZSSS");

        Assert.AreEqual(WeatherObservationStatus.RemoteLocation, result.Status);
        Assert.IsNull(result.QnhHectopascals);
        Assert.IsFalse(
            SimulatorWeatherInputAdapter.ToAtisWeatherInput(result).Accepted);
    }

    [TestMethod]
    public void AirportMetar_PartialMissingAndExpired()
    {
        var partial = SimulatorWeatherInputAdapter.FromAirportMetar(
            Metar(altimeterHpa: null, dewPoint: null, withCloud: false),
            Now, Now, "sim-metar", expectedAirportId: "ZSSS");
        Assert.AreEqual(
            WeatherObservationStatus.PartiallyMissing, partial.Status);
        Assert.IsNull(partial.QnhHectopascals);
        Assert.IsNull(partial.DewPointCelsius);
        Assert.AreEqual(0, partial.CloudLayers.Count);

        var expired = SimulatorWeatherInputAdapter.FromAirportMetar(
            Metar(), Now.AddHours(-2), Now, "sim-metar",
            expectedAirportId: "ZSSS");
        Assert.AreEqual(WeatherObservationStatus.Expired, expired.Status);
        Assert.IsFalse(
            SimulatorWeatherInputAdapter.ToAtisWeatherInput(expired).Accepted);
    }

    [TestMethod]
    public void AirportMetar_DewPointAboveTemperatureBecomesMissing()
    {
        var result = SimulatorWeatherInputAdapter.FromAirportMetar(
            Metar(temperature: 10, dewPoint: 15), Now, Now, "sim-metar",
            expectedAirportId: "ZSSS");

        Assert.AreEqual(10, result.TemperatureCelsius);
        Assert.IsNull(result.DewPointCelsius);
    }

    [TestMethod]
    public void LocalAmbient_NeverContributesCloudToAtis_EvenIfLayersAdded()
    {
        var ambient = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            Bridge(), Now, Now, "bridge-ambient") with
        {
            CloudLayers = [new WeatherCloudLayer("FEW", 3000, null, false)]
        };
        var atis = SimulatorWeatherInputAdapter.ToAtisWeatherInput(ambient);

        Assert.IsTrue(atis.Accepted);
        Assert.IsNull(atis.Weather!.CloudDescriptionZh);
        Assert.IsNull(atis.Weather.CloudDescriptionEn);
        Assert.IsNull(atis.Weather.QnhHectopascals);
        Assert.IsNull(atis.Weather.DewPointCelsius);
    }

    [TestMethod]
    public void AtisBehaviour_UnchangedWhenFedAdaptedAirportWeather()
    {
        var adapted = SimulatorWeatherInputAdapter.FromAirportMetar(
            Metar(), Now, Now, "sim-metar", expectedAirportId: "ZSSS");
        var input = SimulatorWeatherInputAdapter.ToAtisWeatherInput(adapted);
        Assert.IsTrue(input.Accepted);

        var manager = new AtisInformationManager(() => Now);
        var snapshot = new AtisSnapshot
        {
            AirportId = "ZSSS",
            AirportNameZh = "模拟机场",
            AirportNameEn = "Simulated Airport",
            ObservedAt = Now,
            ValidFrom = Now,
            ValidUntil = Now.AddHours(1),
            Weather = input.Weather,
            Runways = new AtisRunwayInfo
            {
                ArrivalRunway = "36L",
                DepartureRunway = "36L",
                KnownRunways = ["36L"]
            }
        };

        var first = manager.Sample(snapshot);
        Assert.AreEqual(AtisSampleOutcome.IssuedNewEdition, first.Outcome);
        Assert.AreEqual('A', first.Edition!.Code);
        StringAssert.Contains(first.Edition.TextZh, "1015");

        // Same content again: R14.02 behaviour, no new code.
        var again = manager.Sample(snapshot);
        Assert.AreEqual(AtisSampleOutcome.Unchanged, again.Outcome);
        Assert.AreEqual('A', again.Edition!.Code);
    }
}
