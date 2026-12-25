using Microsoft.VisualStudio.TestTools.UnitTesting;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class RouteMapServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void BuildsSeparateLayersAndDoesNotBridgeMissingWaypointCoordinates()
    {
        var plan = Plan(1,
            ("A", 30.0, 120.0),
            ("B", null, null),
            ("C", 31.0, 121.0),
            ("D", 32.0, 122.0));
        var current = Sample(32.5, 123.0);
        var track = new FlightTrackSnapshot
        {
            AircraftKey = "CCA123",
            Freshness = FlightTrackFreshness.Fresh,
            CurrentSample = current,
            LatestSample = current,
            Points = new[] { Point(30.5, 120.5), Point(31.5, 121.5) },
            Segments = new IReadOnlyList<FlightTrackPoint>[]
            {
                new[] { Point(30.5, 120.5), Point(31.5, 121.5) },
                new[] { Point(31.0, 121.0), Point(32.0, 122.0) }
            }
        };

        var view = new RouteMapService().Update(new RouteMapRequest
        {
            AircraftKey = "CCA123",
            Plan = plan,
            Track = track,
            ArrivalRadiusMeters = 1000
        });

        Assert.AreEqual(4, view.Waypoints.Count);
        Assert.IsFalse(view.Waypoints[1].HasCoordinates);
        Assert.IsNull(view.Waypoints[1].LatitudeDegrees);
        Assert.AreEqual(1, view.PlannedRoute.Count);
        Assert.AreEqual(2, view.PlannedRoute[0].Points.Count);
        Assert.AreEqual(31.0, view.PlannedRoute[0].Points[0].LatitudeDegrees, 0.0001);
        Assert.AreEqual(32.0, view.PlannedRoute[0].Points[1].LatitudeDegrees, 0.0001);
        Assert.AreEqual(2, view.ActualTrack.Count);
        Assert.IsNotNull(view.Ownship);
        Assert.IsFalse(view.OwnshipStale);
        Assert.AreEqual(FlightTrackFreshness.Fresh, view.TrackFreshness);
        Assert.AreEqual(RouteMapProgressState.NotStarted, view.Progress.State);
        Assert.IsNull(view.Progress.FromOrdinal);
        Assert.AreEqual(1, view.Progress.ToOrdinal);
        Assert.IsFalse(view.Progress.Verified);
        Assert.IsTrue(view.Issues.Any(i =>
            i.Code == "PLAN_WAYPOINT_COORDINATES_MISSING"));
        Assert.AreEqual(0, view.VerifiedProgress.Count);
    }

    [TestMethod]
    public void AdvancesByOrdinalAndNeverJumpsToALaterDuplicateIdentifier()
    {
        var service = new RouteMapService();
        var plan = Plan(1,
            ("A", 0.0, 0.0),
            ("A", 0.2, 0.0),
            ("B", 0.4, 0.0));

        // Position is already at the second "A"; it must not be treated as
        // reaching the first "A" or skipping ordinal 1.
        var nearDuplicate = Update(service, plan, 0.2, 0.0);
        Assert.AreEqual(RouteMapProgressState.NotStarted, nearDuplicate.Progress.State);
        Assert.IsNull(nearDuplicate.Progress.FromOrdinal);
        Assert.AreEqual(1, nearDuplicate.Progress.ToOrdinal);
        Assert.IsFalse(nearDuplicate.Progress.Verified);
        Assert.IsTrue(nearDuplicate.Issues.Any(i =>
            i.Code == "DUPLICATE_WAYPOINT_NOT_SKIPPED"));

        // Position at the destination still waits for the first waypoint.
        var atEnd = Update(service, plan, 0.4, 0.0);
        Assert.AreEqual(RouteMapProgressState.NotStarted, atEnd.Progress.State);

        var first = Update(service, plan, 0.0, 0.0);
        Assert.AreEqual(RouteMapProgressState.InProgress, first.Progress.State);
        Assert.AreEqual(1, first.Progress.FromOrdinal);
        Assert.AreEqual(2, first.Progress.ToOrdinal);
        Assert.IsTrue(first.Progress.Verified);

        var second = Update(service, plan, 0.2, 0.0);
        Assert.AreEqual(RouteMapProgressState.InProgress, second.Progress.State);
        Assert.AreEqual(2, second.Progress.FromOrdinal);
        Assert.AreEqual(3, second.Progress.ToOrdinal);

        var completed = Update(service, plan, 0.4, 0.0);
        Assert.AreEqual(RouteMapProgressState.Completed, completed.Progress.State);
        Assert.AreEqual(3, completed.Progress.FromOrdinal);
        Assert.IsNull(completed.Progress.ToOrdinal);
        Assert.IsTrue(completed.Progress.Verified);
        Assert.AreEqual(1, completed.VerifiedProgress.Count);
        Assert.AreEqual(3, completed.VerifiedProgress[0].Points.Count);
    }

    [TestMethod]
    public void StalePositionFreezesProgressAndKeepsLastKnownOwnshipMarkedStale()
    {
        var service = new RouteMapService();
        var plan = Plan(1, ("A", 0.0, 0.0), ("B", 0.2, 0.0), ("C", 0.4, 0.0));
        var reached = Update(service, plan, 0.0, 0.0);
        Assert.AreEqual(1, reached.Progress.FromOrdinal);

        var latest = Sample(0.05, 0.0);
        var stale = service.Update(new RouteMapRequest
        {
            AircraftKey = "CCA123",
            Plan = plan,
            ArrivalRadiusMeters = 1000,
            Track = new FlightTrackSnapshot
            {
                AircraftKey = "CCA123",
                Freshness = FlightTrackFreshness.Stale,
                CurrentSample = null,
                LatestSample = latest,
                LatestAge = TimeSpan.FromMinutes(2),
                Points = new[] { Point(0.0, 0.0), Point(0.05, 0.0) },
                Segments = new IReadOnlyList<FlightTrackPoint>[]
                {
                    new[] { Point(0.0, 0.0), Point(0.05, 0.0) }
                }
            }
        });

        Assert.IsNotNull(stale.Ownship);
        Assert.AreEqual(0.05, stale.Ownship!.LatitudeDegrees, 0.0001);
        Assert.IsTrue(stale.OwnshipStale);
        Assert.AreEqual(FlightTrackFreshness.Stale, stale.TrackFreshness);
        Assert.AreEqual(RouteMapProgressState.InProgress, stale.Progress.State);
        Assert.AreEqual(1, stale.Progress.FromOrdinal);
        Assert.AreEqual(2, stale.Progress.ToOrdinal);
        Assert.IsFalse(stale.Progress.Verified);
        StringAssert.Contains(stale.Progress.Message, "停更");
        Assert.IsTrue(stale.Issues.Any(i => i.Code == "POSITION_STALE"));
        Assert.AreEqual(1, stale.ActualTrack.Count);

        var recovered = Update(service, plan, 0.2, 0.0);
        Assert.AreEqual(2, recovered.Progress.FromOrdinal);
        Assert.IsTrue(recovered.Progress.Verified);
        Assert.IsFalse(recovered.OwnshipStale);
    }

    [TestMethod]
    public void PlanVersionChangeResetsProgressButKeepsRecordedTrack()
    {
        var service = new RouteMapService();
        var planV1 = Plan(1, ("A", 0.0, 0.0), ("B", 0.2, 0.0));
        var progress = Update(service, planV1, 0.0, 0.0);
        Assert.AreEqual(1, progress.Progress.FromOrdinal);

        var points = new[] { Point(0.0, 0.0), Point(0.1, 0.0), Point(0.2, 0.0) };
        var track = new FlightTrackSnapshot
        {
            AircraftKey = "CCA123",
            Freshness = FlightTrackFreshness.Fresh,
            CurrentSample = Sample(0.2, 0.0),
            LatestSample = Sample(0.2, 0.0),
            Points = points,
            Segments = new IReadOnlyList<FlightTrackPoint>[] { points }
        };
        var planV2 = Plan(2, ("X", 1.0, 1.0), ("Y", 1.2, 1.0));
        var rerouted = service.Update(new RouteMapRequest
        {
            AircraftKey = "CCA123",
            Plan = planV2,
            Track = track,
            ArrivalRadiusMeters = 1000
        });

        Assert.AreEqual(2, rerouted.PlanVersion);
        Assert.AreEqual(RouteMapProgressState.NotStarted, rerouted.Progress.State);
        Assert.IsNull(rerouted.Progress.FromOrdinal);
        Assert.AreEqual(1, rerouted.Progress.ToOrdinal);
        Assert.IsFalse(rerouted.Progress.Verified);
        Assert.AreEqual(1, rerouted.ActualTrack.Count);
        Assert.AreEqual(3, rerouted.ActualTrack[0].Points.Count);
        Assert.AreEqual(0.0, rerouted.ActualTrack[0].Points[0].LatitudeDegrees, 0.0001);
        Assert.IsTrue(rerouted.Issues.Any(i => i.Code == "PLAN_VERSION_CHANGED"));
        Assert.AreEqual("X", rerouted.Waypoints[0].Identifier);
    }

    [TestMethod]
    public void PlanContentChangeWithoutVersionResetIsReported()
    {
        var service = new RouteMapService();
        var planV1 = Plan(1, ("A", 0.0, 0.0), ("B", 0.2, 0.0));
        Update(service, planV1, 0.0, 0.0);

        var sameVersionDifferentContent = Plan(1, ("A", 0.0, 0.0), ("B", 0.3, 0.0));
        var view = Update(service, sameVersionDifferentContent, 0.0, 0.0);

        Assert.AreEqual(RouteMapProgressState.InProgress, view.Progress.State);
        Assert.AreEqual(1, view.Progress.FromOrdinal);
        Assert.IsTrue(view.Issues.Any(i =>
            i.Code == "PLAN_CONTENT_CHANGED_WITHOUT_VERSION"));
    }

    [TestMethod]
    public void MissingNextWaypointCoordinatesMakesProgressUnknown()
    {
        var service = new RouteMapService();
        var plan = Plan(1, ("A", 0.0, 0.0), ("B", null, null), ("C", 0.4, 0.0));
        var first = Update(service, plan, 0.0, 0.0);
        Assert.AreEqual(RouteMapProgressState.InProgress, first.Progress.State);

        var blocked = Update(service, plan, 0.1, 0.0);
        Assert.AreEqual(RouteMapProgressState.Unknown, blocked.Progress.State);
        Assert.AreEqual(1, blocked.Progress.FromOrdinal);
        Assert.AreEqual(2, blocked.Progress.ToOrdinal);
        Assert.IsFalse(blocked.Progress.Verified);
        StringAssert.Contains(blocked.Progress.Message, "缺少坐标");
        Assert.IsTrue(blocked.Issues.Any(i =>
            i.Code == "WAYPOINT_COORDINATES_MISSING"));
        Assert.AreEqual(0, blocked.PlannedRoute.Count);

        var noNavlog = service.Update(new RouteMapRequest
        {
            AircraftKey = "CCA123",
            Plan = Plan(1),
            ArrivalRadiusMeters = 1000
        });
        Assert.AreEqual(RouteMapProgressState.Unknown, noNavlog.Progress.State);
        Assert.IsTrue(noNavlog.Issues.Any(i => i.Code == "PLAN_NAVLOG_EMPTY"));

        var noPlan = service.Update(new RouteMapRequest
        {
            AircraftKey = "CCA123",
            ArrivalRadiusMeters = 1000
        });
        Assert.IsFalse(noPlan.PlanAvailable);
        Assert.AreEqual(RouteMapProgressState.Unknown, noPlan.Progress.State);
        Assert.IsTrue(noPlan.Issues.Any(i => i.Code == "PLAN_UNAVAILABLE"));
    }

    [TestMethod]
    public void MissingTrackStillShowsPlanWithoutInventingOwnship()
    {
        var plan = Plan(1, ("A", 0.0, 0.0), ("B", 0.2, 0.0));
        var view = new RouteMapService().Update(new RouteMapRequest
        {
            AircraftKey = "CCA123",
            Plan = plan,
            ArrivalRadiusMeters = 1000
        });

        Assert.IsNull(view.Ownship);
        Assert.IsFalse(view.OwnshipStale);
        Assert.AreEqual(FlightTrackFreshness.Missing, view.TrackFreshness);
        Assert.AreEqual(1, view.PlannedRoute.Count);
        Assert.AreEqual(0, view.ActualTrack.Count);
        Assert.AreEqual(RouteMapProgressState.NotStarted, view.Progress.State);
        Assert.IsFalse(view.Progress.Verified);

        var staleWithoutPosition = new RouteMapService().Update(new RouteMapRequest
        {
            AircraftKey = "CCA123",
            Plan = plan,
            ArrivalRadiusMeters = 1000,
            Track = new FlightTrackSnapshot
            {
                AircraftKey = "CCA123",
                Freshness = FlightTrackFreshness.Stale
            }
        });
        Assert.IsNull(staleWithoutPosition.Ownship);
        Assert.IsFalse(staleWithoutPosition.OwnshipStale);
        Assert.IsTrue(staleWithoutPosition.Issues.Any(i =>
            i.Code == "POSITION_STALE"));
    }

    private static RouteMapView Update(
        RouteMapService service, ActiveFlightPlan plan, double latitude, double longitude)
    {
        var sample = Sample(latitude, longitude);
        return service.Update(new RouteMapRequest
        {
            AircraftKey = "CCA123",
            Plan = plan,
            ArrivalRadiusMeters = 1000,
            Track = new FlightTrackSnapshot
            {
                AircraftKey = "CCA123",
                Freshness = FlightTrackFreshness.Fresh,
                CurrentSample = sample,
                LatestSample = sample,
                Points = new[] { Point(latitude, longitude) },
                Segments = new IReadOnlyList<FlightTrackPoint>[]
                {
                    new[] { Point(latitude, longitude) }
                }
            }
        });
    }

    private static ActiveFlightPlan Plan(
        long version, params (string Identifier, double? Latitude, double? Longitude)[] fixes) =>
        new()
        {
            PreviewVersion = version,
            Plan = new SimBriefPlanResult
            {
                Navlog = fixes.Select(f => new SimBriefNavlogFix
                {
                    Identifier = f.Identifier,
                    LatitudeDegrees = f.Latitude,
                    LongitudeDegrees = f.Longitude
                }).ToArray()
            }
        };

    private static FlightParameterSample Sample(double latitude, double longitude) =>
        new()
        {
            AircraftKey = "CCA123",
            Callsign = "CCA123",
            TimestampUtc = Start,
            Latitude = latitude,
            Longitude = longitude
        };

    private static FlightTrackPoint Point(double latitude, double longitude) =>
        new()
        {
            TimestampUtc = Start,
            Latitude = latitude,
            Longitude = longitude
        };
}
