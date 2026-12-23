using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-06 / R04.04 offline flight parameters and track recording.
[TestClass]
public sealed class FlightTrackRecorderTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);

    private static FlightParameterSample Sample(
        double seconds, double? lat = 28.19, double? lon = 112.98,
        double? altitude = 10000, double? groundSpeed = 250, string key = "sim:1") => new()
    {
        AircraftKey = key,
        Callsign = "CCA1234",
        TimestampUtc = T0.AddSeconds(seconds),
        Latitude = lat,
        Longitude = lon,
        AltitudeFeet = altitude,
        IndicatedAirspeedKnots = 240,
        GroundSpeedKnots = groundSpeed,
        HeadingDegrees = 90,
        VerticalSpeedFpm = 0,
        IsOnGround = false,
        Source = "offline-test"
    };

    [TestMethod]
    public void Append_ValidSamples_BuildsTrackAndFreshSnapshot()
    {
        var recorder = new FlightTrackRecorder();
        Assert.IsTrue(recorder.Append(Sample(0), T0).Accepted);
        Assert.IsTrue(recorder.Append(Sample(5, lat: 28.20), T0.AddSeconds(5)).Accepted);

        var snapshot = recorder.GetSnapshot("sim:1", T0.AddSeconds(6));
        Assert.AreEqual(FlightTrackFreshness.Fresh, snapshot.Freshness);
        Assert.AreEqual(2, snapshot.SampleCount);
        Assert.AreEqual(2, snapshot.Points.Count);
        Assert.AreEqual(1, snapshot.Segments.Count);
        Assert.AreEqual(10000, snapshot.CurrentSample!.AltitudeFeet);
    }

    [TestMethod]
    public void Append_ParameterOnlySample_DoesNotFabricateTrackPoint()
    {
        var recorder = new FlightTrackRecorder();
        var result = recorder.Append(Sample(0, lat: null, lon: null), T0);
        Assert.IsTrue(result.Accepted);
        var snapshot = recorder.GetSnapshot("sim:1", T0);
        Assert.AreEqual(1, snapshot.SampleCount);
        Assert.AreEqual(0, snapshot.Points.Count);
        Assert.IsNull(snapshot.CurrentSample!.Latitude);
    }

    [TestMethod]
    public void Append_InvalidSamples_AreRejectedWithIssueCodes()
    {
        var recorder = new FlightTrackRecorder();
        var partial = recorder.Append(Sample(0, lon: null), T0);
        Assert.AreEqual(FlightSampleAppendStatus.Invalid, partial.Status);
        CollectionAssert.Contains(partial.Issues.ToList(), "POSITION_INCOMPLETE");

        var badLat = recorder.Append(Sample(0, lat: 91), T0);
        CollectionAssert.Contains(badLat.Issues.ToList(), "LATITUDE_OUT_OF_RANGE");

        var nan = recorder.Append(Sample(0, altitude: double.NaN), T0);
        CollectionAssert.Contains(nan.Issues.ToList(), "ALTITUDE_OUT_OF_RANGE");

        var noSource = recorder.Append(Sample(0) with { Source = "" }, T0);
        CollectionAssert.Contains(noSource.Issues.ToList(), "SAMPLE_SOURCE_REQUIRED");

        var nonUtc = recorder.Append(
            Sample(0) with { TimestampUtc = new DateTimeOffset(2026, 12, 23, 22, 0, 0, TimeSpan.FromHours(8)) },
            T0);
        CollectionAssert.Contains(nonUtc.Issues.ToList(), "TIMESTAMP_NOT_UTC");
        Assert.AreEqual(FlightTrackFreshness.Missing,
            recorder.GetSnapshot("sim:1", T0).Freshness);
    }

    [TestMethod]
    public void Append_StaleAndFutureSamples_AreRejected()
    {
        var recorder = new FlightTrackRecorder();
        Assert.AreEqual(FlightSampleAppendStatus.Stale,
            recorder.Append(Sample(0), T0.AddSeconds(31)).Status);
        Assert.AreEqual(FlightSampleAppendStatus.FutureSkew,
            recorder.Append(Sample(60), T0).Status);
    }

    [TestMethod]
    public void Append_DuplicateConflictAndOutOfOrder_AreRejectedKeepingOriginal()
    {
        var recorder = new FlightTrackRecorder();
        Assert.IsTrue(recorder.Append(Sample(10), T0.AddSeconds(10)).Accepted);
        Assert.AreEqual(FlightSampleAppendStatus.Duplicate,
            recorder.Append(Sample(10), T0.AddSeconds(10)).Status);
        Assert.AreEqual(FlightSampleAppendStatus.ConflictingTimestamp,
            recorder.Append(Sample(10, altitude: 11000), T0.AddSeconds(10)).Status);
        Assert.AreEqual(FlightSampleAppendStatus.OutOfOrder,
            recorder.Append(Sample(5), T0.AddSeconds(10)).Status);

        var snapshot = recorder.GetSnapshot("sim:1", T0.AddSeconds(10));
        Assert.AreEqual(1, snapshot.SampleCount);
        Assert.AreEqual(10000, snapshot.CurrentSample!.AltitudeFeet);
    }

    [TestMethod]
    public void Snapshot_WhenStale_HidesCurrentSampleButKeepsHistory()
    {
        var recorder = new FlightTrackRecorder();
        recorder.Append(Sample(0), T0);
        var snapshot = recorder.GetSnapshot("sim:1", T0.AddSeconds(120));
        Assert.AreEqual(FlightTrackFreshness.Stale, snapshot.Freshness);
        Assert.IsNull(snapshot.CurrentSample);
        Assert.IsNotNull(snapshot.LatestSample);
        Assert.AreEqual(TimeSpan.FromSeconds(120), snapshot.LatestAge);
        Assert.AreEqual(1, snapshot.Points.Count);
    }

    [TestMethod]
    public void Snapshot_GapSplitsSegmentsWithoutInterpolation()
    {
        var recorder = new FlightTrackRecorder(new FlightTrackRecorderOptions
        {
            MaxSampleAge = TimeSpan.FromMinutes(10)
        });
        recorder.Append(Sample(0), T0);
        recorder.Append(Sample(10, lat: 28.21), T0.AddSeconds(10));
        recorder.Append(Sample(200, lat: 28.40), T0.AddSeconds(200));
        var snapshot = recorder.GetSnapshot("sim:1", T0.AddSeconds(200));
        Assert.AreEqual(3, snapshot.Points.Count);
        Assert.AreEqual(2, snapshot.Segments.Count);
        Assert.AreEqual(2, snapshot.Segments[0].Count);
        Assert.AreEqual(1, snapshot.Segments[1].Count);
    }

    [TestMethod]
    public void Decimate_KeepsEndpointsAndDropsDensePoints()
    {
        var points = Enumerable.Range(0, 11).Select(i => new FlightTrackPoint
        {
            TimestampUtc = T0.AddSeconds(i),
            Latitude = 28.19 + i * 0.0001,
            Longitude = 112.98
        }).ToList();
        var kept = FlightTrackRecorder.Decimate(points, TimeSpan.FromSeconds(5), 100000);
        CollectionAssert.AreEqual(
            new[] { 0, 5, 10 },
            kept.Select(p => (int)(p.TimestampUtc - T0).TotalSeconds).ToArray());

        var byDistance = FlightTrackRecorder.Decimate(points, TimeSpan.FromHours(1), 50);
        Assert.AreEqual(points[0], byDistance[0]);
        Assert.AreEqual(points[^1], byDistance[^1]);
        Assert.IsTrue(byDistance.Count < points.Count);
    }

    [TestMethod]
    public void Recorder_PrunesOldestPointsBeyondCapacity()
    {
        var recorder = new FlightTrackRecorder(new FlightTrackRecorderOptions
        {
            MaxSampleAge = TimeSpan.FromMinutes(10),
            MaxPointsPerAircraft = 3
        });
        for (var i = 0; i < 5; i++)
            recorder.Append(Sample(i * 10, lat: 28.19 + i * 0.01), T0.AddSeconds(i * 10));
        var snapshot = recorder.GetSnapshot("sim:1", T0.AddSeconds(40));
        Assert.AreEqual(3, snapshot.Points.Count);
        Assert.AreEqual(2, snapshot.PrunedPointCount);
        Assert.AreEqual(T0.AddSeconds(20), snapshot.Points[0].TimestampUtc);
    }

    [TestMethod]
    public void Recorder_TracksAircraftIndependently()
    {
        var recorder = new FlightTrackRecorder();
        recorder.Append(Sample(0, key: "sim:1"), T0);
        recorder.Append(Sample(0, key: "sim:2", altitude: 5000), T0);
        Assert.AreEqual(10000, recorder.GetSnapshot("sim:1", T0).CurrentSample!.AltitudeFeet);
        Assert.AreEqual(5000, recorder.GetSnapshot("sim:2", T0).CurrentSample!.AltitudeFeet);
        Assert.AreEqual(FlightTrackFreshness.Missing,
            recorder.GetSnapshot("sim:unknown", T0).Freshness);
    }

    [TestMethod]
    public void DistanceMeters_MatchesKnownLatitudeStep()
    {
        var a = new FlightTrackPoint { TimestampUtc = T0, Latitude = 28, Longitude = 113 };
        var b = new FlightTrackPoint { TimestampUtc = T0, Latitude = 29, Longitude = 113 };
        var distance = FlightTrackRecorder.DistanceMeters(a, b);
        Assert.IsTrue(distance is > 110000 and < 112000, distance.ToString());
    }
}
