using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedFlightRecorderTests
{
    private static DateTimeOffset FixedNow() => new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void RateLimit_SkipsSamplesInsideInterval()
    {
        var recorder = new FlightDataRecorder();

        Assert.IsTrue(recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0, AirspeedKnots = 50 }));
        Assert.IsFalse(recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0.2, AirspeedKnots = 55 }));
        Assert.IsTrue(recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0.5, AirspeedKnots = 60 }));
        Assert.AreEqual(2, recorder.Samples.Count);
    }

    [TestMethod]
    public void AirborneTouchdownAndStop_BuildsBasicReport()
    {
        var recorder = new FlightDataRecorder(clock: FixedNow);

        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0, AirspeedKnots = 50, AltitudeFeet = 100 });
        recorder.OnTelemetry(new FlightRecorderSample
        {
            TimestampSeconds = 30, IsOnGround = false, AltitudeFeet = 10000, AirspeedKnots = 250, VerticalSpeedFpm = 100
        });
        recorder.OnTelemetry(new FlightRecorderSample
        {
            TimestampSeconds = 61, IsOnGround = true, AltitudeFeet = 20, AirspeedKnots = 120, GForce = 1.2, VerticalSpeedFpm = -600
        });
        recorder.OnTelemetry(new FlightRecorderSample
        {
            TimestampSeconds = 63, IsOnGround = true, AltitudeFeet = 20, AirspeedKnots = 0, ParkingBrakeSet = true
        });

        Assert.IsTrue(recorder.IsFlightEnded);
        Assert.IsNotNull(recorder.Landing);
        Assert.IsNotNull(recorder.LastReport);
        FlightRecorderReport report = recorder.LastReport;
        Assert.AreEqual("flight_20270101_000000", report.ReportId);
        Assert.AreEqual(1.1, report.DurationMinutes, 0.001);
        Assert.AreEqual(10000d, report.MaxAltitudeFeet);
        Assert.AreEqual(250d, report.MaxAirspeedKnots);
        Assert.AreEqual(600d, report.MaxVerticalSpeedFpm);
        Assert.AreEqual(1.2, report.LandingGNumber);
        Assert.AreEqual(120d, report.LandingSpeedKnots);
        Assert.AreEqual(PassengerReaction.Applause, report.Reaction);
        Assert.AreEqual(4, report.DataPoints);
    }

    [TestMethod]
    public void FlightShorterThanOneMinute_HasNoReport()
    {
        var recorder = new FlightDataRecorder(clock: FixedNow);

        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0, AirspeedKnots = 50 });
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 10, IsOnGround = true, AirspeedKnots = 0, ParkingBrakeSet = true });

        Assert.IsTrue(recorder.IsFlightEnded);
        Assert.IsNull(recorder.LastReport);
    }

    [TestMethod]
    public void TouchdownBounce_IsDetectedAndApplauseForSoftLanding()
    {
        var recorder = new FlightDataRecorder();

        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0, AirspeedKnots = 50 });
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 1, IsOnGround = false, AirspeedKnots = 130 });
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 2, IsOnGround = true, AirspeedKnots = 120, GForce = 1.2 });
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 3, IsOnGround = false, AirspeedKnots = 120 });
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 4, IsOnGround = true, AirspeedKnots = 110, GForce = 1.2 });

        Assert.IsNotNull(recorder.Landing);
        Assert.AreEqual(1, recorder.Landing.Bounces);
        Assert.AreEqual(PassengerReaction.Applause, recorder.Landing.Reaction);
        Assert.AreEqual(4d, recorder.Landing.TimestampSeconds);
    }

    [TestMethod]
    public void FirmAndHardTouchdowns_MapToNormalAndScream()
    {
        var firm = new FlightDataRecorder();
        firm.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0, AirspeedKnots = 50 });
        firm.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 1, IsOnGround = false, AirspeedKnots = 130 });
        firm.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 2, IsOnGround = true, AirspeedKnots = 120, GForce = 1.5 });
        Assert.AreEqual(PassengerReaction.Normal, firm.Landing!.Reaction);

        var hard = new FlightDataRecorder();
        hard.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0, AirspeedKnots = 50 });
        hard.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 1, IsOnGround = false, AirspeedKnots = 130 });
        hard.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 2, IsOnGround = true, AirspeedKnots = 120, GForce = 2.0 });
        Assert.AreEqual(PassengerReaction.Scream, hard.Landing!.Reaction);
    }

    [TestMethod]
    public void Stats_ComputeExtremesAndFuelAverage()
    {
        var recorder = new FlightDataRecorder();
        recorder.OnTelemetry(new FlightRecorderSample
        {
            TimestampSeconds = 0, AirspeedKnots = 50, GForce = 1.0, BankDegrees = 10, PitchDegrees = 2, FuelFlowPph = 500
        });
        recorder.OnTelemetry(new FlightRecorderSample
        {
            TimestampSeconds = 1, IsOnGround = false, AltitudeFeet = 5000, AirspeedKnots = 200, GForce = 1.5,
            BankDegrees = -25, PitchDegrees = -5, VerticalSpeedFpm = 1500, FuelFlowPph = 1000
        });
        recorder.OnTelemetry(new FlightRecorderSample
        {
            TimestampSeconds = 2, IsOnGround = false, AltitudeFeet = 10000, AirspeedKnots = 300, GForce = 2.5,
            BankDegrees = 30, PitchDegrees = 4, VerticalSpeedFpm = -800, FuelFlowPph = 0
        });

        FlightStats stats = recorder.ComputeStats();
        Assert.AreEqual(10000d, stats.MaxAltitudeFeet);
        Assert.AreEqual(300d, stats.MaxAirspeedKnots);
        Assert.AreEqual(2.5, stats.MaxGForce);
        Assert.AreEqual(1.0, stats.MinGForce);
        Assert.AreEqual(30d, stats.MaxBankAngleDegrees);
        Assert.AreEqual(5d, stats.MaxPitchAngleDegrees);
        Assert.AreEqual(750d, stats.AvgFuelFlowPph);
        Assert.AreEqual(1.0, stats.AirborneTimeSeconds);
        Assert.AreEqual(1500d, stats.MaxClimbRateFpm);
        Assert.AreEqual(800d, stats.MaxDescentRateFpm);
        Assert.AreEqual(3, stats.TotalRecords);
    }

    [TestMethod]
    public void EngineShutdownOnGround_AlsoEndsFlight()
    {
        var recorder = new FlightDataRecorder(intervalSeconds: 1);
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0, AirspeedKnots = 50 });
        recorder.OnTelemetry(new FlightRecorderSample
        {
            TimestampSeconds = 70, IsOnGround = true, AirspeedKnots = 0, N1Percent = 0, EngineCombustion = false
        });

        Assert.IsTrue(recorder.IsFlightEnded);
        Assert.IsNotNull(recorder.LastReport);
    }

    [TestMethod]
    public void Capacity_TrimsOldestAndClearResetsState()
    {
        var recorder = new FlightDataRecorder(capacity: 3);
        for (int i = 0; i < 5; i++)
        {
            recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = i, AirspeedKnots = 50 });
        }

        Assert.AreEqual(3, recorder.Samples.Count);
        Assert.AreEqual(2, recorder.Samples[0].TimestampSeconds);
        Assert.IsTrue(recorder.IsFlightStarted);

        recorder.Clear();
        Assert.AreEqual(0, recorder.Samples.Count);
        Assert.IsFalse(recorder.IsFlightStarted);
        Assert.IsFalse(recorder.IsFlightEnded);
        Assert.IsNull(recorder.Landing);
        Assert.IsNull(recorder.LastReport);
        Assert.AreEqual(0, recorder.ComputeStats().TotalRecords);
    }
}
