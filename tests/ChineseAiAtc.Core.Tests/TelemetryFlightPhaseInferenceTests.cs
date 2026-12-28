using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class TelemetryFlightPhaseInferenceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    private static TelemetryFlightPhaseInferenceService CreateService(
        TelemetryFlightPhaseOptions? options = null) =>
        new(options, () => Now);

    private static AircraftSnapshot Snapshot(
        bool onGround = true,
        double groundSpeed = 0,
        double verticalSpeed = 0,
        double altitude = 100,
        DateTimeOffset? timestamp = null) => new()
    {
        Callsign = "CCA1234",
        AltitudeFeet = altitude,
        IndicatedAirspeedKnots = groundSpeed,
        GroundSpeedKnots = groundSpeed,
        VerticalSpeedFpm = verticalSpeed,
        IsOnGround = onGround,
        Timestamp = timestamp ?? Now
    };

    /// <summary>Feeds the same sample until debounce confirms (default 3 samples).</summary>
    private static TelemetryFlightPhaseInference Feed(
        TelemetryFlightPhaseInferenceService service,
        FlightPhase current,
        AircraftSnapshot snapshot,
        TelemetryFlightPhaseContext? context = null,
        int samples = 3)
    {
        TelemetryFlightPhaseInference result = null!;
        for (var i = 0; i < samples; i++)
        {
            var sample = snapshot with { Timestamp = snapshot.Timestamp.AddMilliseconds(i) };
            result = service.Infer(current, sample, context);
        }

        return result;
    }

    [TestMethod]
    public void Infer_StoppedOnGroundFromUnknown_SuggestsParked()
    {
        var result = Feed(CreateService(), FlightPhase.Unknown, Snapshot());

        Assert.AreEqual(TelemetryPhaseInferenceStatus.Inferred, result.Status);
        Assert.AreEqual(FlightPhase.Parked, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_SlowRollFromParked_SuggestsPushback()
    {
        var result = Feed(
            CreateService(), FlightPhase.Parked, Snapshot(groundSpeed: 3));

        Assert.AreEqual(FlightPhase.Pushback, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_TaxiSpeedOnGround_SuggestsTaxi()
    {
        var result = Feed(
            CreateService(), FlightPhase.Pushback, Snapshot(groundSpeed: 15));

        Assert.AreEqual(FlightPhase.Taxi, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_FastGroundRollFromTaxi_SuggestsTakeoff()
    {
        var result = Feed(
            CreateService(), FlightPhase.Taxi, Snapshot(groundSpeed: 120));

        Assert.AreEqual(FlightPhase.Takeoff, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_AirborneClimbingFromTakeoff_SuggestsClimb()
    {
        var result = Feed(
            CreateService(),
            FlightPhase.Takeoff,
            Snapshot(onGround: false, groundSpeed: 160, verticalSpeed: 2500, altitude: 1500),
            new TelemetryFlightPhaseContext { HeightAboveGroundFeet = 1400 });

        Assert.AreEqual(FlightPhase.Climb, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_LevelOffFromClimb_SuggestsCruise()
    {
        var result = Feed(
            CreateService(),
            FlightPhase.Climb,
            Snapshot(onGround: false, groundSpeed: 450, verticalSpeed: 50, altitude: 35000));

        Assert.AreEqual(FlightPhase.Cruise, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_DescendingFromCruise_SuggestsDescent()
    {
        var result = Feed(
            CreateService(),
            FlightPhase.Cruise,
            Snapshot(onGround: false, groundSpeed: 450, verticalSpeed: -1800, altitude: 30000));

        Assert.AreEqual(FlightPhase.Descent, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_LowDescendingFromDescentWithHeight_SuggestsApproach()
    {
        var result = Feed(
            CreateService(),
            FlightPhase.Descent,
            Snapshot(onGround: false, groundSpeed: 180, verticalSpeed: -800, altitude: 2100),
            new TelemetryFlightPhaseContext { AirportElevationFeet = 100 });

        Assert.AreEqual(FlightPhase.Approach, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
        Assert.AreEqual(TelemetryPhaseConfidence.High, result.Confidence);
    }

    [TestMethod]
    public void Infer_TouchdownFromApproach_SuggestsLanding()
    {
        var result = Feed(
            CreateService(),
            FlightPhase.Approach,
            Snapshot(groundSpeed: 140));

        Assert.AreEqual(FlightPhase.Landing, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_StrongClimbFromApproach_SuggestsGoAround()
    {
        var result = Feed(
            CreateService(),
            FlightPhase.Approach,
            Snapshot(onGround: false, groundSpeed: 160, verticalSpeed: 2000, altitude: 900),
            new TelemetryFlightPhaseContext { HeightAboveGroundFeet = 800 });

        Assert.AreEqual(FlightPhase.GoAround, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_LandingRolloutSlowing_SuggestsTaxi()
    {
        var result = Feed(
            CreateService(), FlightPhase.Landing, Snapshot(groundSpeed: 20));

        Assert.AreEqual(FlightPhase.Taxi, result.InferredPhase);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_TelemetryAgreesWithPhase_NoChange()
    {
        var result = CreateService().Infer(
            FlightPhase.Cruise,
            Snapshot(onGround: false, groundSpeed: 450, verticalSpeed: 0, altitude: 35000));

        Assert.AreEqual(TelemetryPhaseInferenceStatus.NoChange, result.Status);
        Assert.IsFalse(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_DescendingWithoutHeight_InsufficientDataNotGuessed()
    {
        var result = CreateService().Infer(
            FlightPhase.Descent,
            Snapshot(onGround: false, groundSpeed: 300, verticalSpeed: -1500, altitude: 8000));

        Assert.AreEqual(TelemetryPhaseInferenceStatus.InsufficientData, result.Status);
        Assert.AreEqual(FlightPhase.Descent, result.InferredPhase);
        Assert.IsFalse(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_StaleTimestamp_Rejected()
    {
        var result = CreateService().Infer(
            FlightPhase.Parked,
            Snapshot(groundSpeed: 15, timestamp: Now.AddSeconds(-30)));

        Assert.AreEqual(TelemetryPhaseInferenceStatus.StaleTelemetry, result.Status);
        Assert.IsFalse(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_FutureTimestampBeyondSkew_Rejected()
    {
        var result = CreateService().Infer(
            FlightPhase.Parked,
            Snapshot(groundSpeed: 15, timestamp: Now.AddSeconds(30)));

        Assert.AreEqual(TelemetryPhaseInferenceStatus.StaleTelemetry, result.Status);
    }

    [TestMethod]
    public void Infer_NaNTelemetry_Rejected()
    {
        var result = CreateService().Infer(
            FlightPhase.Parked,
            Snapshot(groundSpeed: double.NaN));

        Assert.AreEqual(TelemetryPhaseInferenceStatus.InvalidTelemetry, result.Status);
        Assert.IsFalse(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_UnknownIndicatedAirspeed_NeverTreatedAsZero()
    {
        // Bridge supplies no IAS: unknown must not be read as 0 kt, and no
        // airspeed-dependent conclusion may be released. Phase rules use
        // ground speed only, so a stopped aircraft still infers Parked and
        // the basis states the IAS was unknown and unused.
        var snapshot = Snapshot() with { IndicatedAirspeedKnots = null };
        var result = Feed(CreateService(), FlightPhase.Unknown, snapshot);

        Assert.AreEqual(TelemetryPhaseInferenceStatus.Inferred, result.Status);
        Assert.AreEqual(FlightPhase.Parked, result.InferredPhase);
        Assert.IsTrue(result.Basis.Any(line => line.Contains("指示空速未知")));
    }

    [TestMethod]
    public void Infer_InvalidIndicatedAirspeed_Rejected()
    {
        foreach (var ias in new[] { double.NaN, double.PositiveInfinity, -1d })
        {
            var result = CreateService().Infer(
                FlightPhase.Parked,
                Snapshot() with { IndicatedAirspeedKnots = ias });
            Assert.AreEqual(
                TelemetryPhaseInferenceStatus.InvalidTelemetry, result.Status);
            Assert.IsFalse(result.ShouldTransition);
        }
    }

    [TestMethod]
    public void Infer_NegativeGroundSpeed_Rejected()
    {
        var result = CreateService().Infer(
            FlightPhase.Parked,
            Snapshot(groundSpeed: -5));

        Assert.AreEqual(TelemetryPhaseInferenceStatus.InvalidTelemetry, result.Status);
    }

    [TestMethod]
    public void Infer_IllegalJumpFromParkedToAirborneClimb_RejectedWithReason()
    {
        var result = Feed(
            CreateService(),
            FlightPhase.Parked,
            Snapshot(onGround: false, groundSpeed: 200, verticalSpeed: 2500, altitude: 5000));

        Assert.AreEqual(TelemetryPhaseInferenceStatus.IllegalTransition, result.Status);
        Assert.AreEqual(FlightPhase.Climb, result.InferredPhase);
        Assert.IsFalse(result.ShouldTransition);
        Assert.IsTrue(result.Message.Contains("不合法"));
    }

    [TestMethod]
    public void Infer_AbortedTakeoffStoppedOnGround_IllegalTransitionRejected()
    {
        var result = Feed(CreateService(), FlightPhase.Takeoff, Snapshot());

        Assert.AreEqual(TelemetryPhaseInferenceStatus.IllegalTransition, result.Status);
        Assert.AreEqual(FlightPhase.Parked, result.InferredPhase);
        Assert.IsFalse(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_SingleNoisySample_DebouncedNotSuggested()
    {
        var service = CreateService();
        var noisy = Snapshot(
            onGround: false, groundSpeed: 450, verticalSpeed: -1800, altitude: 30000);
        var level = Snapshot(
            onGround: false, groundSpeed: 450, verticalSpeed: 0, altitude: 35000);

        var first = service.Infer(FlightPhase.Cruise, noisy);
        noisy = noisy with { Timestamp = noisy.Timestamp.AddMilliseconds(1) };
        Assert.AreEqual(TelemetryPhaseInferenceStatus.Debouncing, first.Status);
        Assert.IsFalse(first.ShouldTransition);
        Assert.AreEqual(1, first.ConsecutiveSamples);

        // Noise passes; the candidate must reset instead of accumulating.
        var second = service.Infer(FlightPhase.Cruise, level with { Timestamp = level.Timestamp.AddMilliseconds(2) });
        Assert.AreEqual(TelemetryPhaseInferenceStatus.NoChange, second.Status);

        var third = service.Infer(FlightPhase.Cruise, noisy with { Timestamp = noisy.Timestamp.AddMilliseconds(2) });
        Assert.AreEqual(TelemetryPhaseInferenceStatus.Debouncing, third.Status);
        Assert.AreEqual(1, third.ConsecutiveSamples);
    }

    [TestMethod]
    public void Infer_AlternatingCandidates_NeverConfirms()
    {
        var service = CreateService();
        var descent = Snapshot(
            onGround: false, groundSpeed: 300, verticalSpeed: -1500, altitude: 20000);
        var climb = Snapshot(
            onGround: false, groundSpeed: 300, verticalSpeed: 1500, altitude: 20000);

        TelemetryFlightPhaseInference result = null!;
        for (var i = 0; i < 6; i++)
        {
            var candidate = (i % 2 == 0 ? descent : climb) with
            {
                Timestamp = Now.AddMilliseconds(i)
            };
            result = service.Infer(FlightPhase.Cruise, candidate);
            Assert.IsFalse(result.ShouldTransition);
        }
    }

    [TestMethod]
    public void Infer_CustomOptionsSingleSample_ConfirmsImmediately()
    {
        var service = CreateService(
            new TelemetryFlightPhaseOptions { RequiredConsecutiveSamples = 1 });

        var result = service.Infer(FlightPhase.Taxi, Snapshot(groundSpeed: 120));

        Assert.AreEqual(TelemetryPhaseInferenceStatus.Inferred, result.Status);
        Assert.IsTrue(result.ShouldTransition);
    }

    [TestMethod]
    public void Infer_InvalidOptions_Throws()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            new TelemetryFlightPhaseInferenceService(
                new TelemetryFlightPhaseOptions { RequiredConsecutiveSamples = 0 }));
        Assert.ThrowsException<ArgumentException>(() =>
            new TelemetryFlightPhaseInferenceService(
                new TelemetryFlightPhaseOptions
                {
                    ParkedMaxGroundSpeedKnots = 10,
                    PushbackMaxGroundSpeedKnots = 5
                }));
    }

    [TestMethod]
    public void Infer_EnglishLanguage_MessageAndBasisInEnglish()
    {
        var service = CreateService(
            new TelemetryFlightPhaseOptions { RequiredConsecutiveSamples = 1 });

        var result = service.Infer(
            FlightPhase.Taxi,
            Snapshot(groundSpeed: 120),
            language: AtcPhraseologyLanguage.English);

        Assert.IsTrue(result.Message.Contains("Telemetry infers"));
        Assert.IsTrue(result.Basis.Any(line => line.Contains("On ground")));
    }

    [TestMethod]
    public void Infer_ReplayedTimestamp_DoesNotAdvanceDebounceOrSuggest()
    {
        var service = CreateService();
        var sample = Snapshot(groundSpeed: 15, timestamp: Now);
        var second = sample with { Timestamp = Now.AddMilliseconds(1) };

        var first = service.Infer(FlightPhase.Parked, sample);
        var secondResult = service.Infer(FlightPhase.Parked, second);
        var replay = service.Infer(FlightPhase.Parked, second);

        Assert.AreEqual(TelemetryPhaseInferenceStatus.Debouncing, first.Status);
        Assert.AreEqual(TelemetryPhaseInferenceStatus.Debouncing, secondResult.Status);
        Assert.AreEqual(2, secondResult.ConsecutiveSamples);
        Assert.AreEqual(TelemetryPhaseInferenceStatus.DuplicateTelemetry, replay.Status);
        Assert.AreEqual(2, replay.ConsecutiveSamples);
        Assert.IsFalse(replay.ShouldTransition);
        Assert.IsTrue(replay.Basis.Any(line => line.Contains("重复")));
    }

    [TestMethod]
    public void Infer_OlderTimestampReplay_RejectedAsDuplicate()
    {
        var service = CreateService();
        var newer = Snapshot(groundSpeed: 15, timestamp: Now);
        var older = Snapshot(groundSpeed: 15, timestamp: Now.AddMilliseconds(-1));

        service.Infer(FlightPhase.Parked, newer);
        var result = service.Infer(FlightPhase.Parked, older);

        Assert.AreEqual(TelemetryPhaseInferenceStatus.DuplicateTelemetry, result.Status);
        Assert.IsFalse(result.ShouldTransition);
    }

    [TestMethod]
    public void Reset_ClearsDebounceCandidate()
    {
        var service = CreateService();
        var descent = Snapshot(
            onGround: false, groundSpeed: 450, verticalSpeed: -1800, altitude: 30000);

        service.Infer(FlightPhase.Cruise, descent);
        service.Infer(FlightPhase.Cruise, descent);
        service.Reset();
        var result = service.Infer(FlightPhase.Cruise, descent);

        Assert.AreEqual(TelemetryPhaseInferenceStatus.Debouncing, result.Status);
        Assert.AreEqual(1, result.ConsecutiveSamples);
    }
}
