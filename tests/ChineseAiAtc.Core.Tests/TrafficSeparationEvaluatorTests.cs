using System.Diagnostics;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class TrafficSeparationEvaluatorTests
{
    private static readonly TrafficSeparationPolicy Policy = new(
        RequiredCoverageRadiusMeters: 100_000,
        AirborneMinimumHorizontalMeters: 5_000,
        AirborneMinimumVerticalFeet: 1_000,
        GroundMinimumHorizontalMeters: 30,
        PredictionHorizonSeconds: 55,
        MaximumSnapshotAgeSeconds: 5,
        MaximumSampleAgeSeconds: 5,
        MaximumAlignmentSeconds: 3,
        MovingTrackMinimumGroundSpeedKnots: 1);

    private static readonly TrafficSeparationEvaluator Evaluator = new();

    private static BridgeTelemetryObservation User(
        Guid process,
        double latitude = 0,
        double longitude = 0,
        double altitude = 10_000,
        double speed = 200,
        double? track = 90,
        double verticalSpeed = 0,
        bool onGround = false,
        double elapsed = 10.0,
        ulong generation = 1,
        ulong sequence = 2)
    {
        var trackJson = track.HasValue
            ? JsonSerializer.Serialize(track.Value)
            : "null";
        var json = $$"""{"type":"telemetry","source":"MSFS2024_SIMCONNECT","seq":{{sequence}},"generation":{{generation}},"elapsedSeconds":{{elapsed}},"lat":{{latitude}},"lon":{{longitude}},"altitudeFt":{{altitude}},"groundSpeedKt":{{speed}},"verticalFpm":{{verticalSpeed}},"onGround":{{onGround.ToString().ToLowerInvariant()}},"trackDeg":{{trackJson}},"paused":false,"simRate":1}""";
        return new BridgeTelemetryObservation(process, generation, sequence, json);
    }

    private static BridgeTrafficTarget Target(
        uint objectId = 42,
        double latitude = 0,
        double longitude = 0.05,
        double altitude = 10_000,
        double speed = 200,
        double track = 270,
        double verticalSpeed = 0,
        bool onGround = false,
        double elapsed = 10.0,
        uint entry = 2,
        string? callsign = "CCA1234") =>
        new(objectId, objectId, entry, callsign, "Air China", "1234", "Airbus A320",
            latitude, longitude, altitude, speed, verticalSpeed, onGround,
            track, track, 0, elapsed, 0.1);

    private static BridgeTrafficObservation Snapshot(
        Guid process,
        IReadOnlyList<BridgeTrafficTarget>? targets = null,
        bool complete = true,
        long? receivedAt = null,
        double radius = 100_000,
        ulong generation = 1,
        ulong baseSequence = 1,
        double requestElapsed = 9.9,
        double observedElapsed = 10.1,
        int userAircraftCount = 1,
        int? expectedCount = null,
        int? receivedCount = null,
        int? targetCount = null,
        int invalidCount = 0,
        int duplicateCount = 0)
    {
        targets ??= Array.Empty<BridgeTrafficTarget>();
        var actualTargets = targetCount ?? targets.Count;
        var actualReceived = receivedCount ?? actualTargets + userAircraftCount + invalidCount;
        var actualExpected = expectedCount ?? actualReceived;
        return new BridgeTrafficObservation(
            process, generation, 125, baseSequence, radius, requestElapsed, observedElapsed,
            actualExpected, actualReceived, actualTargets, userAircraftCount,
            invalidCount, duplicateCount, complete, complete, false, false,
            complete ? "complete" : "incomplete",
            targets, receivedAt ?? Stopwatch.GetTimestamp());
    }

    [TestMethod]
    public void DescentChecksTrafficAtIntermediateAltitudesNotJustCurrentOrTarget()
    {
        var process = Guid.NewGuid();
        var own = User(process, altitude: 33000);
        var traffic = Snapshot(process, [Target(altitude: 29000)]);
        Assert.AreEqual(TrafficProjectionStatus.NoConflictWithinProjection,
            Evaluator.Evaluate(own, traffic, Policy).Status);
        var evaluated = Evaluator.EvaluateDescentEnvelope(own, traffic, Policy, 26000);
        Assert.AreEqual(TrafficProjectionStatus.ConflictPredicted, evaluated.Status);
        Assert.AreEqual(1, evaluated.ComparedPairCount);
        Assert.AreEqual(1, evaluated.Conflicts.Count);
    }

    [TestMethod]
    public void DescentChecksMovingTargetEnteringVerticalBand()
    {
        var process = Guid.NewGuid();
        var own = User(process, altitude: 33000);
        var intoBand = Snapshot(process, [Target(altitude: 24000, verticalSpeed: 3000)]);
        Assert.AreEqual(TrafficProjectionStatus.ConflictPredicted,
            Evaluator.EvaluateDescentEnvelope(own, intoBand, Policy, 26000).Status);
        var below = Snapshot(process, [Target(altitude: 24000)]);
        Assert.AreEqual(TrafficProjectionStatus.NoConflictWithinProjection,
            Evaluator.EvaluateDescentEnvelope(own, below, Policy, 26000).Status);
    }

    [TestMethod]
    public void DescentDoesNotTreatMissingStaleOrUnboundTrafficAsClear()
    {
        var process = Guid.NewGuid();
        var own = User(process, altitude: 33000);
        Assert.AreEqual(TrafficProjectionStatus.Unknown,
            Evaluator.EvaluateDescentEnvelope(own, Snapshot(process, complete: false), Policy, 26000).Status);
        Assert.AreEqual(TrafficProjectionStatus.Unknown,
            Evaluator.EvaluateDescentEnvelope(own, Snapshot(process, radius: 5000), Policy, 26000).Status);
        Assert.AreEqual(TrafficProjectionStatus.Unknown,
            Evaluator.EvaluateDescentEnvelope(own, Snapshot(Guid.NewGuid()), Policy, 26000).Status);
        Assert.AreEqual(TrafficProjectionStatus.Unknown,
            Evaluator.EvaluateDescentEnvelope(own, Snapshot(process, receivedAt: Stopwatch.GetTimestamp()
                - 10 * Stopwatch.Frequency), Policy, 26000).Status);
        Assert.AreEqual(TrafficProjectionStatus.Unknown,
            Evaluator.EvaluateDescentEnvelope(own, Snapshot(process, radius: double.NaN), Policy, 26000).Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.DescentTargetInvalid,
            Evaluator.EvaluateDescentEnvelope(own, Snapshot(process), Policy, 34000).Reason);
        Assert.AreEqual(TrafficProjectionStatus.NoConflictWithinProjection,
            Evaluator.EvaluateDescentEnvelope(own, Snapshot(process), Policy, 26000).Status);
    }

    [TestMethod]
    public void DescentRequiresKnownUnpausedNormalSimulationRate()
    {
        var process = Guid.NewGuid();
        var own = User(process, altitude: 33000);
        foreach (var json in new[] { own.Json.Replace("\"paused\":false", "\"paused\":true"),
            own.Json.Replace("\"paused\":false", "\"paused\":null"),
            own.Json.Replace("\"simRate\":1", "\"simRate\":4"),
            own.Json.Replace("\"simRate\":1", "\"simRate\":null") })
        {
            Assert.AreEqual(TrafficProjectionStatus.Unknown,
                Evaluator.EvaluateDescentEnvelope(own with { Json = json }, Snapshot(process), Policy, 26000).Status);
        }
    }

    [TestMethod]
    public void PredictsHeadOnConflictWithinConfiguredHorizontalAndVerticalLimits()
    {
        var process = Guid.NewGuid();
        var user = User(process);
        var traffic = Snapshot(process, [Target()]);

        var result = Evaluator.Evaluate(user, traffic, Policy);

        Assert.AreEqual(TrafficProjectionStatus.ConflictPredicted, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.ConflictDetected, result.Reason);
        Assert.AreEqual(1, result.ComparedPairCount);
        Assert.AreEqual(1, result.Conflicts.Count);
        Assert.IsTrue(result.Conflicts[0].TimeToConflictSeconds >= 0);
        Assert.IsTrue(result.Conflicts[0].TimeToConflictSeconds <= 60);
    }

    [TestMethod]
    public void VerticalConflictIntervalIsCheckedAcrossTheWholeHorizontalConflictWindow()
    {
        var process = Guid.NewGuid();
        var user = User(process);
        var descending = Target(altitude: 13_000, verticalSpeed: -3_000);
        var result = Evaluator.Evaluate(user, Snapshot(process, [descending]), Policy);

        Assert.AreEqual(TrafficProjectionStatus.ConflictPredicted, result.Status);
        Assert.IsTrue(result.Conflicts[0].TimeToConflictSeconds
            > result.Conflicts[0].TimeToHorizontalClosestApproachSeconds);
    }

    [TestMethod]
    public void VerticalSeparationOutsideTheConfiguredLimitPreventsAirborneConflict()
    {
        var process = Guid.NewGuid();
        var result = Evaluator.Evaluate(
            User(process),
            Snapshot(process, [Target(altitude: 13_000)]),
            Policy);

        Assert.AreEqual(TrafficProjectionStatus.NoConflictWithinProjection, result.Status);
        Assert.AreEqual(0, result.Conflicts.Count);
    }

    [TestMethod]
    public void GroundAircraftUseTheExplicitGroundSeparationThreshold()
    {
        var process = Guid.NewGuid();
        var user = User(process, speed: 0, track: null, onGround: true);
        var nearby = Target(
            longitude: 10.0 / 111_195.0,
            speed: 0,
            track: 0,
            onGround: true);

        var result = Evaluator.Evaluate(user, Snapshot(process, [nearby]), Policy);

        Assert.AreEqual(TrafficProjectionStatus.ConflictPredicted, result.Status);
        Assert.IsTrue(result.Conflicts[0].BothOnGround);
    }

    [TestMethod]
    public void CompleteEnumerationContainingOnlyTheUserAircraftHasNoComparedPairs()
    {
        var process = Guid.NewGuid();
        var result = Evaluator.Evaluate(User(process), Snapshot(process), Policy);

        Assert.AreEqual(TrafficProjectionStatus.NoConflictWithinProjection, result.Status);
        Assert.AreEqual(0, result.ComparedPairCount);
    }

    [TestMethod]
    public void IncompleteEnumerationCannotProduceSatisfiedStatus()
    {
        var process = Guid.NewGuid();
        var result = Evaluator.Evaluate(
            User(process),
            Snapshot(process, [Target()], complete: false),
            Policy);

        Assert.AreEqual(TrafficProjectionStatus.Unknown, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.TrafficSnapshotIncomplete, result.Reason);
    }

    [TestMethod]
    public void StaleSnapshotCannotProduceSatisfiedStatus()
    {
        var process = Guid.NewGuid();
        var staleTimestamp = Stopwatch.GetTimestamp() - 6 * Stopwatch.Frequency;
        var result = Evaluator.Evaluate(
            User(process),
            Snapshot(process, receivedAt: staleTimestamp),
            Policy);

        Assert.AreEqual(TrafficProjectionStatus.Unknown, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.TrafficSnapshotStale, result.Reason);
    }

    [TestMethod]
    public void ProcessOrGenerationMismatchCannotBeCombinedIntoOneAssessment()
    {
        var process = Guid.NewGuid();
        var result = Evaluator.Evaluate(
            User(Guid.NewGuid()),
            Snapshot(process),
            Policy);

        Assert.AreEqual(TrafficProjectionStatus.Unknown, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.TelemetryBindingMismatch, result.Reason);
    }

    [TestMethod]
    public void MissingUserGroundTrackWhileMovingProducesUnknown()
    {
        var process = Guid.NewGuid();
        var result = Evaluator.Evaluate(
            User(process, track: null),
            Snapshot(process),
            Policy);

        Assert.AreEqual(TrafficProjectionStatus.Unknown, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.TelemetryInvalid, result.Reason);
    }

    [TestMethod]
    public void TargetSampleOutsideTheRequestWindowCannotProduceSatisfiedStatus()
    {
        var process = Guid.NewGuid();
        var oldTarget = Target(elapsed: 8.0);
        var result = Evaluator.Evaluate(
            User(process),
            Snapshot(process, [oldTarget]),
            Policy);

        Assert.AreEqual(TrafficProjectionStatus.Unknown, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.SampleTimeMisaligned, result.Reason);
    }

    [TestMethod]
    public void CoverageRadiusMustMeetTheExplicitPolicyRequirement()
    {
        var process = Guid.NewGuid();
        var result = Evaluator.Evaluate(
            User(process),
            Snapshot(process, radius: 50_000),
            Policy);

        Assert.AreEqual(TrafficProjectionStatus.Unknown, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.TrafficSnapshotIncomplete, result.Reason);
    }

    [TestMethod]
    public void InvalidPolicyIsRejectedInsteadOfUsingAnImplicitDefault()
    {
        var process = Guid.NewGuid();
        var invalidPolicy = Policy with { AirborneMinimumHorizontalMeters = double.NaN };
        var result = Evaluator.Evaluate(User(process), Snapshot(process), invalidPolicy);

        Assert.AreEqual(TrafficProjectionStatus.Unknown, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.PolicyInvalid, result.Reason);
    }

    [TestMethod]
    public void DetectsConflictsBetweenTwoOtherAircraftInsideTheObservationRadius()
    {
        var process = Guid.NewGuid();
        var user = User(process, speed: 0, track: null, onGround: true);
        var first = Target(
            objectId: 42, latitude: 0.5, longitude: 0.5, speed: 200, track: 90,
            altitude: 10_000, onGround: false, entry: 1, callsign: "CCA1234");
        var second = Target(
            objectId: 43, latitude: 0.5, longitude: 0.55, speed: 200, track: 270,
            altitude: 10_000, onGround: false, entry: 3, callsign: "CSN5678");

        var result = Evaluator.Evaluate(user, Snapshot(process, [first, second]), Policy);

        Assert.AreEqual(TrafficProjectionStatus.ConflictPredicted, result.Status);
        Assert.AreEqual(3, result.ComparedPairCount);
        Assert.AreEqual(1, result.Conflicts.Count);
        Assert.AreEqual("CCA1234", result.Conflicts[0].FirstAircraft);
        Assert.AreEqual("CSN5678", result.Conflicts[0].SecondAircraft);
    }



    [TestMethod]
    public void PredictionHorizonCannotExceedTheObservedRadiusCoverageEnvelope()
    {
        var process = Guid.NewGuid();
        var longHorizon = Policy with { PredictionHorizonSeconds = 120 };
        var result = Evaluator.Evaluate(User(process), Snapshot(process), longHorizon);

        Assert.AreEqual(TrafficProjectionStatus.Unknown, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.TrafficSnapshotIncomplete, result.Reason);
    }

    [TestMethod]
    public void OldUserTelemetryCannotBeCombinedWithAFreshTrafficSnapshot()
    {
        var process = Guid.NewGuid();
        var oldTelemetry = User(process) with
        {
            ReceivedAtTimestamp = Stopwatch.GetTimestamp() - 6 * Stopwatch.Frequency
        };
        var result = Evaluator.Evaluate(oldTelemetry, Snapshot(process), Policy);

        Assert.AreEqual(TrafficProjectionStatus.Unknown, result.Status);
        Assert.AreEqual(TrafficSeparationEvaluationReason.TelemetryInvalid, result.Reason);
    }



    [TestMethod]
    public void PredictionStartsAtTheCurrentAssessmentInstantNotTheOlderSnapshotTime()
    {
        var process = Guid.NewGuid();
        var traffic = Snapshot(
            process,
            [Target()],
            receivedAt: Stopwatch.GetTimestamp() - 2 * Stopwatch.Frequency);
        var result = Evaluator.Evaluate(User(process), traffic, Policy);

        Assert.IsTrue(result.EvaluatedAtElapsedSeconds > traffic.ObservedElapsedSeconds + 1.8);
        Assert.AreEqual(TrafficProjectionStatus.ConflictPredicted, result.Status);
    }


}
