using System.Diagnostics;
using System.Text.Json;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostLiveRunwayMonitorTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Process = Guid.Parse("62645a51-52b3-44bc-9552-e89c96b0d58c");

    private static HostAirportFacilityGeometryResult Geometry(string ident = "TST1")
    {
        // Strictly synthetic SDK rows; production loads the simulator's own rows.
        string[] rows =
        [
            """{"type":"connection","status":"connected"}""",
            """{"type":"facility","kind":"airport","icao":"TST1","reportedIcao":"TST1","region":"XX","name64":"Test","lat":30,"lon":110,"runways":1,"taxiPoints":0,"taxiPaths":0,"parkingSpots":0,"taxiNames":0}""",
            """{"type":"facility","kind":"runway","icao":"TST1","index":0,"lat":30,"lon":110,"elevationM":10,"headingDeg":90,"lengthM":1000,"widthM":30,"primaryNumber":9,"primaryDesignator":0,"secondaryNumber":27,"secondaryDesignator":0,"primaryClosed":0,"secondaryClosed":0,"primaryTakeoff":1,"primaryLanding":1,"secondaryTakeoff":1,"secondaryLanding":1}""",
            """{"type":"facilityResult","icao":"TST1","status":"complete","reason":"sdk_end"}"""
        ];
        return HostAirportFacilityGeometryService.ParseFacilityLines(
            rows.Select(r => r.Replace("TST1", ident)).ToArray(), ident, Now);
    }

    private static HostCurrentAirportObservation Airport(string ident = "TST1", string region = "XX") =>
        new(HostCurrentAirportState.Identified, "TEST-" + ident, "Test", ident, region, "Test",
            0, Now, "synthetic", [], [], []);

    private static BridgeDiagnosticSnapshot Snapshot(bool occupied = true, bool complete = true,
        ulong flight = 1, bool paused = false, double radius = 100000, Guid? process = null)
    {
        var instance = process ?? Process;
        var json = JsonSerializer.Serialize(new
        {
            type = "telemetry", source = "MSFS2024_SIMCONNECT", seq = 1, generation = 1,
            flightSequence = flight, elapsedSeconds = 10, lat = 30, lon = 110,
            altitudeFt = 1000, groundSpeedKt = 120, verticalFpm = 0, onGround = false,
            aglFt = 500, paused
        });
        var telemetry = new BridgeTelemetryObservation(instance, 1, 1, json);
        BridgeTrafficTarget[] targets = occupied
            ? [new(42, 42, 1, "TEST42", null, null, null, 30, 110, 10, 0, 0, true, 0, 0, 0, 10, 0)]
            : [];
        var count = targets.Length + 1;
        var traffic = new BridgeTrafficObservation(instance, 1, 1, 1, radius,
            9.9, 10, count, count, targets.Length, 1, 0, 0, complete, complete, false, false,
            complete ? "complete" : "partial", targets, Stopwatch.GetTimestamp());
        return new(instance, true, telemetry, null, traffic, null);
    }

    [TestMethod]
    public void DefaultMonitorUsesCompleteSdkRowsAndShowsActualContactsWithoutClaimingPermission()
    {
        var geometry = Geometry();
        Assert.IsTrue(geometry.Succeeded, geometry.Message);
        Assert.IsNotNull(geometry.ObservedRunways);
        var calls = 0;
        var monitor = new HostLiveRunwayMonitor((_, _) =>
        {
            calls++;
            return Task.FromResult(geometry);
        });
        Assert.AreEqual(0, monitor.Observe(Snapshot(), Airport(), Now).Assessments.Count);
        var occupied = monitor.Observe(Snapshot(), Airport(), Now);
        Assert.AreEqual(RunwayObservationStatus.AircraftOnRunway, occupied.Assessments.Single().Status);
        Assert.AreEqual("09/27", occupied.Assessments.Single().PhysicalRunway);
        Assert.IsTrue(occupied.Message.Contains("其他 1"));
        Assert.IsTrue(occupied.Message.Contains("不是空闲或许可证明"));
        var empty = monitor.Observe(Snapshot(occupied: false), Airport(), Now);
        Assert.AreEqual(RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet,
            empty.Assessments.Single().Status);
        Assert.AreEqual(1, calls);
        var partial = monitor.Observe(Snapshot(complete: false), Airport(), Now);
        Assert.AreEqual(RunwayObservationStatus.Unknown, partial.Assessments.Single().Status);
        Assert.IsFalse(partial.Message.Contains("当前枚举未见占用"));
        Assert.AreEqual(RunwayOccupancyEvaluationReason.TrafficCoverageInsufficient,
            monitor.Observe(Snapshot(radius: 1), Airport(), Now).Assessments.Single().Reason);
        Assert.AreEqual(RunwayObservationStatus.Unknown,
            monitor.Observe(Snapshot(paused: true), Airport(), Now).Assessments.Single().Status);
        Assert.AreEqual(0, monitor.Observe(null, Airport(), Now).Assessments.Count);
        monitor.Clear();
    }

    [TestMethod]
    public void FlightChangeDiscardsInFlightOldFacilityEvenIfOldQueryCompletes()
    {
        var pending = new TaskCompletionSource<HostAirportFacilityGeometryResult>();
        var calls = 0;
        CancellationToken oldToken = default;
        var monitor = new HostLiveRunwayMonitor((ident, ct) =>
        {
            calls++;
            if (calls == 1) { oldToken = ct; return pending.Task; }
            return Task.FromResult(Geometry(ident));
        });
        monitor.Observe(Snapshot(flight: 1), Airport(), Now);
        monitor.Observe(Snapshot(flight: 2), Airport("TST2"), Now);
        Assert.IsTrue(oldToken.IsCancellationRequested);
        pending.SetResult(Geometry());
        var current = monitor.Observe(Snapshot(flight: 2), Airport("TST2"), Now);
        Assert.AreEqual("TST2", current.Assessments.Single().AirportIcao);
        Assert.AreEqual(2, calls);
        monitor.Clear();
    }

    [TestMethod]
    public void WrongRegionAndMissingGeometryNeverYieldAnAssessment()
    {
        var monitor = new HostLiveRunwayMonitor((_, _) => Task.FromResult(Geometry()));
        monitor.Observe(Snapshot(), Airport(region: "YY"), Now);
        Assert.AreEqual(0, monitor.Observe(Snapshot(), Airport(region: "YY"), Now).Assessments.Count);
        monitor.Clear();
        var missing = new HostLiveRunwayMonitor((_, _) => Task.FromResult(
            HostAirportFacilityGeometryResult.Failed("missing", "missing")));
        missing.Observe(Snapshot(), Airport(), Now);
        Assert.AreEqual(0, missing.Observe(Snapshot(), Airport(), Now).Assessments.Count);
        missing.Clear();
    }
}
