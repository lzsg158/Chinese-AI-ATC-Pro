using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// MOD-06 / R04.04 offline flight-parameter and track recorder. Validates
/// samples, keeps per-aircraft parameter history and position track points,
/// decimates points deterministically, and degrades on stale or missing
/// data instead of fabricating values. It does not read MSFS itself; live
/// samples arrive through an adapter that declares its source.
/// </summary>
public sealed class FlightTrackRecorder
{
    private sealed class AircraftTrack
    {
        public List<FlightParameterSample> Samples { get; } = [];
        public List<FlightTrackPoint> Points { get; } = [];
        public int PrunedPointCount { get; set; }
    }

    private readonly FlightTrackRecorderOptions _options;
    private readonly Dictionary<string, AircraftTrack> _tracks = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public FlightTrackRecorder(FlightTrackRecorderOptions? options = null)
    {
        _options = options ?? new FlightTrackRecorderOptions();
        _options.Validate();
    }

    public FlightSampleAppendResult Append(FlightParameterSample sample, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(sample);
        var issues = Validate(sample);
        if (issues.Count != 0)
            return new FlightSampleAppendResult { Status = FlightSampleAppendStatus.Invalid, Issues = issues };
        if (nowUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Current time must be UTC.", nameof(nowUtc));
        if (sample.TimestampUtc > nowUtc + _options.MaxFutureSkew)
            return Result(FlightSampleAppendStatus.FutureSkew, "SAMPLE_IN_FUTURE");
        if (sample.TimestampUtc < nowUtc - _options.MaxSampleAge)
            return Result(FlightSampleAppendStatus.Stale, "SAMPLE_STALE");

        lock (_gate)
        {
            if (!_tracks.TryGetValue(sample.AircraftKey, out var track))
            {
                track = new AircraftTrack();
                _tracks[sample.AircraftKey] = track;
            }

            var latest = track.Samples.Count == 0 ? null : track.Samples[^1];
            if (latest is not null)
            {
                if (sample.TimestampUtc < latest.TimestampUtc)
                    return Result(FlightSampleAppendStatus.OutOfOrder, "SAMPLE_OUT_OF_ORDER");
                if (sample.TimestampUtc == latest.TimestampUtc)
                    return SameValues(sample, latest)
                        ? Result(FlightSampleAppendStatus.Duplicate, "SAMPLE_DUPLICATE")
                        : Result(FlightSampleAppendStatus.ConflictingTimestamp, "SAMPLE_TIMESTAMP_CONFLICT");
            }

            track.Samples.Add(sample);
            if (sample.HasPosition)
            {
                track.Points.Add(new FlightTrackPoint
                {
                    TimestampUtc = sample.TimestampUtc,
                    Latitude = sample.Latitude!.Value,
                    Longitude = sample.Longitude!.Value,
                    AltitudeFeet = sample.AltitudeFeet,
                    GroundSpeedKnots = sample.GroundSpeedKnots,
                    HeadingDegrees = sample.HeadingDegrees,
                    IsOnGround = sample.IsOnGround
                });
                while (track.Points.Count > _options.MaxPointsPerAircraft)
                {
                    track.Points.RemoveAt(0);
                    track.PrunedPointCount++;
                }
            }
            return new FlightSampleAppendResult { Status = FlightSampleAppendStatus.Accepted };
        }
    }

    public FlightTrackSnapshot GetSnapshot(string aircraftKey, DateTimeOffset nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(aircraftKey);
        if (nowUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Current time must be UTC.", nameof(nowUtc));
        lock (_gate)
        {
            if (!_tracks.TryGetValue(aircraftKey, out var track) || track.Samples.Count == 0)
                return new FlightTrackSnapshot { AircraftKey = aircraftKey };

            var latest = track.Samples[^1];
            var age = nowUtc - latest.TimestampUtc;
            var fresh = age <= _options.MaxSampleAge && age >= -_options.MaxFutureSkew;
            var points = track.Points.ToList();
            return new FlightTrackSnapshot
            {
                AircraftKey = aircraftKey,
                Freshness = fresh ? FlightTrackFreshness.Fresh : FlightTrackFreshness.Stale,
                CurrentSample = fresh ? latest : null,
                LatestSample = latest,
                LatestAge = age,
                Points = points,
                Segments = SplitSegments(points, _options.GapThreshold),
                SampleCount = track.Samples.Count,
                PrunedPointCount = track.PrunedPointCount
            };
        }
    }

    /// <summary>
    /// Deterministic decimation: keep the first and last point, and any point
    /// at least <paramref name="minInterval"/> after or
    /// <paramref name="minDistanceMeters"/> away from the last kept point.
    /// Removed points are dropped, never averaged or interpolated.
    /// </summary>
    public static IReadOnlyList<FlightTrackPoint> Decimate(
        IReadOnlyList<FlightTrackPoint> points,
        TimeSpan minInterval,
        double minDistanceMeters)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (minInterval < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(minInterval));
        if (!double.IsFinite(minDistanceMeters) || minDistanceMeters < 0)
            throw new ArgumentOutOfRangeException(nameof(minDistanceMeters));
        if (points.Count <= 2)
            return points.ToList();

        var kept = new List<FlightTrackPoint> { points[0] };
        for (var i = 1; i < points.Count - 1; i++)
        {
            var last = kept[^1];
            var point = points[i];
            if (point.TimestampUtc - last.TimestampUtc >= minInterval
                || DistanceMeters(last, point) >= minDistanceMeters)
                kept.Add(point);
        }
        kept.Add(points[^1]);
        return kept;
    }

    public static double DistanceMeters(FlightTrackPoint a, FlightTrackPoint b)
    {
        const double earthRadiusMeters = 6371000d;
        var lat1 = DegreesToRadians(a.Latitude);
        var lat2 = DegreesToRadians(b.Latitude);
        var dLat = lat2 - lat1;
        var dLon = DegreesToRadians(b.Longitude - a.Longitude);
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * earthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    private static IReadOnlyList<IReadOnlyList<FlightTrackPoint>> SplitSegments(
        List<FlightTrackPoint> points, TimeSpan gapThreshold)
    {
        if (points.Count == 0)
            return Array.Empty<IReadOnlyList<FlightTrackPoint>>();
        var segments = new List<IReadOnlyList<FlightTrackPoint>>();
        var current = new List<FlightTrackPoint> { points[0] };
        for (var i = 1; i < points.Count; i++)
        {
            if (points[i].TimestampUtc - points[i - 1].TimestampUtc > gapThreshold)
            {
                segments.Add(current);
                current = [];
            }
            current.Add(points[i]);
        }
        segments.Add(current);
        return segments;
    }

    private static List<string> Validate(FlightParameterSample sample)
    {
        var issues = new List<string>();
        if (string.IsNullOrWhiteSpace(sample.AircraftKey)) issues.Add("AIRCRAFT_KEY_REQUIRED");
        if (string.IsNullOrWhiteSpace(sample.Source)) issues.Add("SAMPLE_SOURCE_REQUIRED");
        if (sample.TimestampUtc.Offset != TimeSpan.Zero) issues.Add("TIMESTAMP_NOT_UTC");
        if ((sample.Latitude is null) != (sample.Longitude is null)) issues.Add("POSITION_INCOMPLETE");
        CheckRange(sample.Latitude, -90, 90, "LATITUDE_OUT_OF_RANGE", issues);
        CheckRange(sample.Longitude, -180, 180, "LONGITUDE_OUT_OF_RANGE", issues);
        CheckRange(sample.AltitudeFeet, -2000, 100000, "ALTITUDE_OUT_OF_RANGE", issues);
        CheckRange(sample.IndicatedAirspeedKnots, 0, 2000, "IAS_OUT_OF_RANGE", issues);
        CheckRange(sample.GroundSpeedKnots, 0, 3000, "GROUND_SPEED_OUT_OF_RANGE", issues);
        if (sample.HeadingDegrees is { } heading
            && (!double.IsFinite(heading) || heading < 0 || heading >= 360))
            issues.Add("HEADING_OUT_OF_RANGE");
        CheckRange(sample.VerticalSpeedFpm, -30000, 30000, "VERTICAL_SPEED_OUT_OF_RANGE", issues);
        return issues;
    }

    private static void CheckRange(
        double? value, double min, double max, string code, List<string> issues)
    {
        if (value is { } v && (!double.IsFinite(v) || v < min || v > max))
            issues.Add(code);
    }

    private static bool SameValues(FlightParameterSample a, FlightParameterSample b) =>
        a.Latitude == b.Latitude && a.Longitude == b.Longitude
        && a.AltitudeFeet == b.AltitudeFeet
        && a.IndicatedAirspeedKnots == b.IndicatedAirspeedKnots
        && a.GroundSpeedKnots == b.GroundSpeedKnots
        && a.HeadingDegrees == b.HeadingDegrees
        && a.VerticalSpeedFpm == b.VerticalSpeedFpm
        && a.IsOnGround == b.IsOnGround;

    private static FlightSampleAppendResult Result(FlightSampleAppendStatus status, string issue) =>
        new() { Status = status, Issues = [issue] };

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180d;
}
