using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class RunwayOccupancyEvaluatorTests
{
    private static readonly RunwayOccupancyPolicy Policy =
        new(2, 2, 2, 1, 10, 100);

    private static LiveAirportFacilityReceiverTests.Session NewSession(int runways = 1) =>
        new LiveAirportFacilityReceiverTests.Session(runways: runways).Open();

    private static LiveAirportFacilityReceiverTests.Session OpenSession(int runways = 1)
    {
        var session = NewSession(runways);
        session.All(session.Batch());
        return session;
    }

    private static BridgeTelemetryObservation User(
        LiveAirportFacilityReceiverTests.Session session,
        bool onGround = false,
        double latitude = 30,
        double longitude = 110,
        double aglFeet = 500,
        ulong generation = 1,
        ulong sequence = 1,
        double elapsedSeconds = 1.1,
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
            altitudeFt = 262,
            groundSpeedKt = 0,
            verticalFpm = 0,
            onGround,
            aglFt = aglFeet
        });
        return new BridgeTelemetryObservation(
            process ?? session.Evidence.ProcessInstance, generation, sequence, json)
        {
            ReceivedAtTimestamp = receivedAt ?? Stopwatch.GetTimestamp()
        };
    }

    private static BridgeTrafficTarget Target(
        uint objectId = 42,
        uint entry = 1,
        double latitude = 30,
        double longitude = 110,
        bool onGround = true,
        double aglFeet = 0,
        double sampleElapsedSeconds = 1.1,
        double sampleAgeSecondsAtReceipt = 0) =>
        new(
            objectId, objectId, entry, "CCA1234", "Air China", "1234", "Airbus A320",
            latitude, longitude, 262, 0, 0, onGround, 90, 90,
            aglFeet, sampleElapsedSeconds, sampleAgeSecondsAtReceipt);

    private static BridgeTrafficObservation Traffic(
        LiveAirportFacilityReceiverTests.Session session,
        IReadOnlyList<BridgeTrafficTarget>? targets = null,
        double radiusMeters = 100_000,
        bool complete = true,
        ulong generation = 1,
        Guid? process = null,
        double requestElapsedSeconds = 1.0,
        double observedElapsedSeconds = 1.1,
        ulong baseTelemetrySequence = 1,
        long? receivedAt = null)
    {
        var rows = targets?.ToArray() ?? [];
        var received = rows.Length + 1;
        return new BridgeTrafficObservation(
            process ?? session.Evidence.ProcessInstance,
            generation,
            125,
            baseTelemetrySequence,
            radiusMeters,
            requestElapsedSeconds,
            observedElapsedSeconds,
            received,
            received,
            rows.Length,
            1,
            0,
            0,
            complete,
            complete,
            false,
            false,
            complete ? "complete" : "incomplete",
            rows,
            receivedAt ?? Stopwatch.GetTimestamp());
    }

    private static RunwayOccupancyAssessment Evaluate(
        LiveAirportFacilityReceiverTests.Session session,
        string runway,
        BridgeTrafficObservation? traffic = null,
        BridgeTelemetryObservation? user = null,
        RunwayOccupancyPolicy? policy = null) =>
        new RunwayOccupancyEvaluator().Evaluate(
            session.Receiver,
            session.Evidence,
            user ?? User(session),
            traffic ?? Traffic(session),
            runway,
            policy ?? Policy);

    [TestMethod]
    public void SecondaryRunwayEndResolvesToOnePhysicalRunwayAndDetectsGroundAircraft()
    {
        var session = OpenSession();
        var result = Evaluate(session, "RWY 27", Traffic(session, [Target()]));

        Assert.AreEqual(RunwayObservationStatus.AircraftOnRunway, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.AircraftDetectedOnRunway, result.Reason);
        Assert.AreEqual("27", result.RequestedRunway);
        Assert.AreEqual("09/27", result.PhysicalRunway);
        Assert.AreEqual(0, result.RunwayFacilityIndex);
        Assert.AreEqual(1, result.AircraftInRunwayArea.Count);
        Assert.IsFalse(result.AircraftInRunwayArea[0].IsUserAircraft);
    }

    [TestMethod]
    public void UserAircraftOnRunwayIsIncludedInOccupancyObservation()
    {
        var session = OpenSession();
        var result = Evaluate(
            session,
            "09",
            Traffic(session),
            User(session, onGround: true, aglFeet: 0));

        Assert.AreEqual(RunwayObservationStatus.AircraftOnRunway, result.Status);
        Assert.AreEqual(1, result.AircraftInRunwayArea.Count);
        Assert.IsTrue(result.AircraftInRunwayArea[0].IsUserAircraft);
    }

    [TestMethod]
    public void AircraftOutsideRunwayRectangleIsNotReportedAsOnRunway()
    {
        var session = OpenSession();
        var outside = Target(latitude: 30.001, longitude: 110);
        var result = Evaluate(session, "09", Traffic(session, [outside]));

        Assert.AreEqual(RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.NoSurfaceOrLowAircraftDetectedWithinObservedSet, result.Reason);
        Assert.AreEqual(0, result.AircraftInRunwayArea.Count);
        Assert.AreEqual(2, result.ExaminedAircraftCount);
    }

    [TestMethod]
    public void LowAircraftOverRunwayIsNotReportedAsRunwaySurfaceClear()
    {
        var session = OpenSession();
        var lowAircraft = Target(onGround: false, aglFeet: 50);
        var result = Evaluate(session, "09", Traffic(session, [lowAircraft]));

        Assert.AreEqual(RunwayObservationStatus.LowAircraftWithinRunwayFootprint, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.LowAircraftDetectedWithinRunwayFootprint, result.Reason);
        Assert.IsFalse(result.AircraftInRunwayArea[0].OnGround);
    }

    [TestMethod]
    public void LowAircraftProtectionHeightIsExplicitPolicy()
    {
        var session = OpenSession();
        var lowAircraft = Target(onGround: false, aglFeet: 50);
        var policy = Policy with { LowAircraftProtectionHeightFeet = 25 };
        var result = Evaluate(session, "09", Traffic(session, [lowAircraft]), policy: policy);

        Assert.AreEqual(RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet, result.Status);
    }

    [TestMethod]
    public void IncompleteTrafficSnapshotCannotProduceNegativeRunwayObservation()
    {
        var session = OpenSession();
        var result = Evaluate(session, "09", Traffic(session, complete: false));

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.TrafficSnapshotIncomplete, result.Reason);
    }

    [TestMethod]
    public void StaleTrafficSnapshotCannotProduceNegativeRunwayObservation()
    {
        var session = OpenSession();
        var stale = Stopwatch.GetTimestamp() - 3 * Stopwatch.Frequency;
        var result = Evaluate(session, "09", Traffic(session, receivedAt: stale));

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.TrafficSnapshotStale, result.Reason);
    }

    [TestMethod]
    public void StaleFacilityTelemetryInvalidatesPreviouslyPublishedRunwayRows()
    {
        var session = OpenSession();
        session.Clock.Ticks = 6000;
        var result = Evaluate(session, "09");

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.FacilityUnavailableOrStale, result.Reason);
    }

    [TestMethod]
    public void RunwayMustFitEntirelyInsideTrafficObservationRadius()
    {
        var session = OpenSession();
        var user = User(session, latitude: 30, longitude: 111);
        var traffic = Traffic(session, radiusMeters: 50_000);
        var result = Evaluate(session, "09", traffic, user);

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.TrafficCoverageInsufficient, result.Reason);
    }

    [TestMethod]
    public void DuplicateRunwayEndAcrossTwoFacilityRowsIsAmbiguous()
    {
        var session = OpenSession(runways: 2);
        var result = Evaluate(session, "09");

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.RunwayAmbiguous, result.Reason);
    }

    [TestMethod]
    public void MissingRunwayDesignationDoesNotFallBackToAnotherRunway()
    {
        var session = OpenSession();
        var result = Evaluate(session, "09L");

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.RunwayNotFound, result.Reason);
    }

    [TestMethod]
    public void ExactLeftAndRightDesignatorsAreMatched()
    {
        var session = NewSession();
        var lines = session.Batch().Select(line =>
        {
            var node = JsonNode.Parse(line)!.AsObject();
            if (node["kind"]?.GetValue<string>() == "runway")
            {
                node["primaryDesignator"] = 1;
                node["secondaryDesignator"] = 2;
            }
            return node.ToJsonString();
        });
        session.All(lines);

        var result = Evaluate(session, "09L", Traffic(session, [Target()]));

        Assert.AreEqual(RunwayObservationStatus.AircraftOnRunway, result.Status);
        Assert.AreEqual("09L/27R", result.PhysicalRunway);
    }

    [TestMethod]
    public void InvalidRunwayGeometryCannotBePublishedOrUsed()
    {
        var session = NewSession();
        var lines = session.Batch().Select(line =>
        {
            var node = JsonNode.Parse(line)!.AsObject();
            if (node["kind"]?.GetValue<string>() == "runway")
                node["widthM"] = 0;
            return node.ToJsonString();
        });
        session.All(lines);

        var result = Evaluate(session, "09");

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.FacilityUnavailableOrStale, result.Reason);
    }

    [TestMethod]
    public void MissingRunwayFacilityRowsCannotBeTreatedAsClear()
    {
        var session = OpenSession(runways: 0);
        var result = Evaluate(session, "09");

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.RunwayNotFound, result.Reason);
    }

    [TestMethod]
    public void FacilityTrafficAndUserTelemetryMustShareProcessAndGeneration()
    {
        var session = OpenSession();
        var mismatched = Traffic(session, generation: 2);
        var result = Evaluate(session, "09", mismatched);

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.TelemetryBindingMismatch, result.Reason);
    }

    [TestMethod]
    public void InvalidOrStaleTargetSampleCannotProduceNegativeRunwayObservation()
    {
        var session = OpenSession();
        var staleTarget = Target(sampleElapsedSeconds: 0.8, sampleAgeSecondsAtReceipt: 0.3);
        var result = Evaluate(session, "09", Traffic(session, [staleTarget]));

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.SampleTimeMisaligned, result.Reason);
    }

    [TestMethod]
    public void InvalidPolicyDoesNotUseImplicitRunwayMarginsOrAglThresholds()
    {
        var session = OpenSession();
        var invalid = Policy with { AircraftReferencePointMarginMeters = double.NaN };
        var result = Evaluate(session, "09", policy: invalid);

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.PolicyInvalid, result.Reason);
    }

    [TestMethod]
    public void RevokedEvidenceCannotContinueUsingPublishedRunwayRows()
    {
        var session = OpenSession();
        var revoked = session.Evidence with { SceneEvidenceSha256 = new string('C', 64) };
        var result = new RunwayOccupancyEvaluator().Evaluate(
            session.Receiver, revoked, User(session), Traffic(session), "09", Policy);

        Assert.AreEqual(RunwayObservationStatus.Unknown, result.Status);
        Assert.AreEqual(RunwayOccupancyEvaluationReason.FacilityUnavailableOrStale, result.Reason);
    }

    [TestMethod]
    public void AircraftWellAboveTheLowProtectionHeightIsNotCalledSurfaceOccupancy()
    {
        var session = OpenSession();
        var overhead = Target(onGround: false, aglFeet: 500);
        var result = Evaluate(session, "09", Traffic(session, [overhead]));

        Assert.AreEqual(RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet, result.Status);
        Assert.AreEqual(0, result.AircraftInRunwayArea.Count);
        Assert.AreEqual(2, result.ExaminedAircraftCount);
    }


}
