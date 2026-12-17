using System.Diagnostics;
using System.Text.Json;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AirportAmbientWeatherEvaluatorTests
{
    private static readonly AirportAmbientWeatherPolicy Policy =
        new(2, 2, 250, 5000, 50);

    private static LiveAirportFacilityReceiverTests.Session OpenSession()
    {
        var session = new LiveAirportFacilityReceiverTests.Session().Open();
        session.All(session.Batch());
        return session;
    }

    private static BridgeTelemetryObservation User(
        LiveAirportFacilityReceiverTests.Session session,
        bool onGround = true,
        double latitude = 30,
        double longitude = 110,
        double aglFeet = 0,
        ulong generation = 1,
        ulong sequence = 1,
        double elapsedSeconds = 1.0,
        Guid? process = null,
        long? receivedAt = null)
    {
        var json = JsonSerializer.Serialize(new
        {
            type = "telemetry",
            source = "MSFS2024_SIMCONNECT",
            seq = sequence,
            generation,
            elapsedSeconds,
            lat = latitude,
            lon = longitude,
            onGround,
            aglFt = aglFeet
        });
        return new BridgeTelemetryObservation(
            process ?? session.Evidence.ProcessInstance, generation, sequence, json)
        {
            ReceivedAtTimestamp = receivedAt ?? Stopwatch.GetTimestamp()
        };
    }

    private static BridgeWeatherObservation Weather(
        LiveAirportFacilityReceiverTests.Session session,
        double sampleAge = 0.1,
        double sampleElapsed = 0.9,
        double sampleLatitude = 30,
        double sampleLongitude = 110,
        double? windVelocity = 18.5,
        double? windDirection = 275,
        double? visibility = 5000,
        double? temperature = 16,
        double? ambientPressure = 1000,
        double? precipitationRate = 0.2,
        int? precipitationState = 4,
        ulong generation = 1,
        ulong sequence = 1,
        Guid? process = null,
        long? receivedAt = null) =>
        new(
            process ?? session.Evidence.ProcessInstance,
            generation,
            sequence,
            sampleAge,
            sampleLatitude,
            sampleLongitude,
            8500,
            1013.25,
            ambientPressure,
            false,
            windVelocity,
            windDirection,
            visibility,
            temperature,
            precipitationRate,
            precipitationState,
            receivedAt ?? Stopwatch.GetTimestamp())
        {
            SampleElapsedSeconds = sampleElapsed
        };

    private static AirportAmbientWeatherAssessment Evaluate(
        LiveAirportFacilityReceiverTests.Session session,
        BridgeTelemetryObservation? user = null,
        BridgeWeatherObservation? weather = null,
        AirportAmbientWeatherPolicy? policy = null) =>
        new AirportAmbientWeatherEvaluator().Evaluate(
            session.Receiver,
            session.Evidence,
            user ?? User(session),
            weather ?? Weather(session),
            policy ?? Policy);

    [TestMethod]
    public void FreshGroundAmbientSampleNearAirportIsAvailableAsLocalObservation()
    {
        var session = OpenSession();
        var result = Evaluate(session);

        Assert.AreEqual(AirportAmbientWeatherStatus.LocalAmbientSampleAvailable, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.LocalAmbientSampleAvailable, result.Reason);
        Assert.AreEqual("ZBXX", result.AirportIcao);
        Assert.IsTrue(result.DistanceFromSampleToUserMeters < 1);
        Assert.IsTrue(result.DistanceFromSampleToAirportReferenceMeters < 1);
        Assert.IsNotNull(result.Observation);
        Assert.AreEqual(18.5, result.Observation!.AmbientWindVelocityKnots!.Value);
    }

    [TestMethod]
    public void AirborneWeatherSampleCannotBeRelabeledAsAirportSurfaceWeather()
    {
        var session = OpenSession();
        var result = Evaluate(session, User(session, onGround: false, aglFeet: 1000));

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.UserNotOnAirportSurface, result.Reason);
    }

    [TestMethod]
    public void GroundAircraftOutsideAirportLocalityCannotSupplyAirportWeather()
    {
        var session = OpenSession();
        var user = User(session, latitude: 30.1);
        var weather = Weather(session, sampleLatitude: 30.1);
        var result = Evaluate(session, user, weather);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.WeatherSampleNotLocalToAirport, result.Reason);
    }

    [TestMethod]
    public void WeatherSampleMustRemainCoLocatedWithTheCurrentUserAircraft()
    {
        var session = OpenSession();
        var weather = Weather(session, sampleLatitude: 30.01);
        var result = Evaluate(session, weather: weather);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.WeatherSampleNotCoLocatedWithUser, result.Reason);
    }

    [TestMethod]
    public void WeatherSampleMustBeFresh()
    {
        var session = OpenSession();
        var user = User(session, elapsedSeconds: 10);
        var weather = Weather(session, sampleAge: 3, sampleElapsed: 7);
        var result = Evaluate(session, user, weather);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.WeatherSampleStale, result.Reason);
    }

    [TestMethod]
    public void UserTelemetryMustBeFresh()
    {
        var session = OpenSession();
        var oldTimestamp = Stopwatch.GetTimestamp() - 3 * Stopwatch.Frequency;
        var result = Evaluate(session, User(session, receivedAt: oldTimestamp));

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.UserTelemetryStale, result.Reason);
    }

    [TestMethod]
    public void WeatherAndTelemetryMustShareTheSameSequence()
    {
        var session = OpenSession();
        var result = Evaluate(session, weather: Weather(session, sequence: 2));

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.WeatherTelemetrySequenceMismatch, result.Reason);
    }

    [TestMethod]
    public void WeatherAndFacilityMustShareProcessAndGeneration()
    {
        var session = OpenSession();
        var result = Evaluate(session, weather: Weather(session, generation: 2));

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.TelemetryBindingMismatch, result.Reason);
    }

    [TestMethod]
    public void WeatherSampleAgeMustMatchBridgeElapsedTime()
    {
        var session = OpenSession();
        var weather = Weather(session, sampleAge: 0.1, sampleElapsed: 0.5);
        var result = Evaluate(session, weather: weather);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.WeatherSampleTimeMisaligned, result.Reason);
    }

    [TestMethod]
    public void InvalidAmbientWeatherValueRejectsTheWholeObservation()
    {
        var session = OpenSession();
        var weather = Weather(session, windVelocity: 401);
        var result = Evaluate(session, weather: weather);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.WeatherSampleInvalid, result.Reason);
    }

    [TestMethod]
    public void BarometerAndPressureAltitudeAloneAreNotAnAmbientWeatherObservation()
    {
        var session = OpenSession();
        var weather = Weather(session) with
        {
            AmbientPressureHpa = null,
            AmbientWindVelocityKnots = null,
            AmbientWindDirectionDegreesTrue = null,
            AmbientVisibilityMeters = null,
            AmbientTemperatureCelsius = null,
            AmbientPrecipitationRateMm = null,
            AmbientPrecipitationStateMask = null
        };
        var result = Evaluate(session, weather: weather);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.WeatherSampleInvalid, result.Reason);
    }

    [TestMethod]
    public void UserMustBeWithinTheConfiguredSurfaceHeight()
    {
        var session = OpenSession();
        var result = Evaluate(session, User(session, onGround: true, aglFeet: 100));

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.UserNotOnAirportSurface, result.Reason);
    }

    [TestMethod]
    public void StaleAirportFacilityEvidenceCannotQualifyWeather()
    {
        var session = OpenSession();
        session.Clock.Ticks = 6000;
        var result = Evaluate(session);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.FacilityUnavailableOrStale, result.Reason);
    }

    [TestMethod]
    public void RevokedAirportEvidenceCannotQualifyWeather()
    {
        var session = OpenSession();
        var revoked = session.Evidence with { SceneEvidenceSha256 = new string('D', 64) };
        var result = new AirportAmbientWeatherEvaluator().Evaluate(
            session.Receiver, revoked, User(session), Weather(session), Policy);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.FacilityUnavailableOrStale, result.Reason);
    }

    [TestMethod]
    public void MissingWeatherSampleRemainsUnknown()
    {
        var session = OpenSession();
        var result = new AirportAmbientWeatherEvaluator().Evaluate(
            session.Receiver, session.Evidence, User(session), null, Policy);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.WeatherUnavailable, result.Reason);
    }

    [TestMethod]
    public void MissingUserTelemetryRemainsUnknown()
    {
        var session = OpenSession();
        var result = new AirportAmbientWeatherEvaluator().Evaluate(
            session.Receiver, session.Evidence, null, Weather(session), Policy);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.UserTelemetryUnavailable, result.Reason);
    }

    [TestMethod]
    public void InvalidPolicyDoesNotInventAirportWeatherLocality()
    {
        var session = OpenSession();
        var invalid = Policy with { MaximumAirportReferenceDistanceMeters = double.NaN };
        var result = Evaluate(session, policy: invalid);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.PolicyInvalid, result.Reason);
    }

    [TestMethod]
    public void InvalidWeatherSampleCoordinatesRemainUnknown()
    {
        var session = OpenSession();
        var weather = Weather(session, sampleLatitude: double.NaN);
        var result = Evaluate(session, weather: weather);

        Assert.AreEqual(AirportAmbientWeatherStatus.Unknown, result.Status);
        Assert.AreEqual(AirportAmbientWeatherReason.WeatherSampleInvalid, result.Reason);
    }
}
