using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Explicit project policy. No operational minima are silently selected by the evaluator.
/// Values must be supplied by the trusted host/configuration layer.
/// </summary>
public sealed record TrafficSeparationPolicy(
    double RequiredCoverageRadiusMeters,
    double AirborneMinimumHorizontalMeters,
    double AirborneMinimumVerticalFeet,
    double GroundMinimumHorizontalMeters,
    double PredictionHorizonSeconds,
    double MaximumSnapshotAgeSeconds,
    double MaximumSampleAgeSeconds,
    double MaximumAlignmentSeconds,
    double MovingTrackMinimumGroundSpeedKnots)
{
    public bool IsValid =>
        Positive(RequiredCoverageRadiusMeters, 200_000)
        && Positive(AirborneMinimumHorizontalMeters, 200_000)
        && Positive(AirborneMinimumVerticalFeet, 100_000)
        && Positive(GroundMinimumHorizontalMeters, 20_000)
        && Positive(PredictionHorizonSeconds, 300)
        && Positive(MaximumSnapshotAgeSeconds, 5)
        && Positive(MaximumSampleAgeSeconds, 5)
        && Positive(MaximumAlignmentSeconds, 5)
        && Positive(MovingTrackMinimumGroundSpeedKnots, 50);

    private static bool Positive(double value, double maximum) =>
        double.IsFinite(value) && value > 0 && value <= maximum;
}

/// <summary>
/// Projection-only status. Deliberately distinct from the operational clearance
/// TrafficSeparationStatus so this evaluator cannot be wired to a positive clearance
/// without a separate reviewed evidence adapter.
/// </summary>
public enum TrafficProjectionStatus
{
    Unknown,
    NoConflictWithinProjection,
    ConflictPredicted
}

public enum TrafficSeparationEvaluationReason
{
    NoConflictWithinConfiguredModel,
    ConflictDetected,
    PolicyInvalid,
    TrafficSnapshotUnavailable,
    TrafficSnapshotIncomplete,
    TrafficSnapshotStale,
    TelemetryBindingMismatch,
    TelemetryInvalid,
    SampleTimeMisaligned,
    AircraftTrackUnavailable,
    TargetSampleInvalid,
    DescentTargetInvalid
}

public sealed record TrafficConflictPair(
    string FirstAircraft,
    string SecondAircraft,
    bool BothOnGround,
    double MinimumHorizontalSeparationMeters,
    double? VerticalSeparationAtHorizontalClosestApproachFeet,
    double TimeToHorizontalClosestApproachSeconds,
    double TimeToConflictSeconds);

public sealed record TrafficSeparationAssessment(
    TrafficProjectionStatus Status,
    TrafficSeparationEvaluationReason Reason,
    double EvaluatedAtElapsedSeconds,
    double CoverageRadiusMeters,
    int ComparedPairCount,
    IReadOnlyList<TrafficConflictPair> Conflicts)
{
    /// <summary>
    /// The result covers only the complete SimConnect aircraft-object set supplied
    /// in this snapshot. It does not assert visibility of external traffic providers.
    /// </summary>
    public const string CoverageScope =
        "SimConnect aircraft objects within the supplied radius; external traffic-provider coverage is not asserted.";
}

/// <summary>
/// Deterministic constant-ground-track/constant-vertical-rate conflict projection.
/// This is a simulation analysis layer, not a regulatory separation standard or
/// an operational clearance. Incomplete, stale or unbound inputs always return Unknown.
/// </summary>
public sealed class TrafficSeparationEvaluator
{
    private const double EarthRadiusMeters = 6_371_008.8;
    private const double KnotsToMetersPerSecond = 0.5144444444444445;
    private const double DegreesToRadians = Math.PI / 180.0;
    private const double Epsilon = 1e-9;

    private sealed record Aircraft(
        string Identifier,
        double Latitude,
        double Longitude,
        double AltitudeFeet,
        double GroundSpeedKnots,
        double VerticalSpeedFpm,
        double TrackDegreesTrue,
        bool OnGround,
        double SampleElapsedSeconds);

    private sealed record ProjectedAircraft(
        string Identifier,
        double EastMeters,
        double NorthMeters,
        double AltitudeFeet,
        double EastVelocityMetersPerSecond,
        double NorthVelocityMetersPerSecond,
        double VerticalVelocityFeetPerSecond,
        bool OnGround);

    private readonly record struct Interval(double Start, double End);

    public TrafficSeparationAssessment Evaluate(
        BridgeTelemetryObservation? userTelemetry,
        BridgeTrafficObservation? traffic,
        TrafficSeparationPolicy policy) =>
        EvaluateCore(userTelemetry, traffic, policy, null);

    /// <summary>Simulation-only projection of the whole proposed altitude band,
    /// not the aircraft's present vertical rate. Uses the native complete traffic
    /// observations and the same freshness/coverage checks as the ordinary model.
    /// The horizontal track is still linear; this is not a real-world standard.</summary>
    public TrafficSeparationAssessment EvaluateDescentEnvelope(
        BridgeTelemetryObservation? userTelemetry, BridgeTrafficObservation? traffic,
        TrafficSeparationPolicy policy, int targetAltitudeFeet) =>
        EvaluateCore(userTelemetry, traffic, policy, targetAltitudeFeet);

    private TrafficSeparationAssessment EvaluateCore(
        BridgeTelemetryObservation? userTelemetry, BridgeTrafficObservation? traffic,
        TrafficSeparationPolicy policy, int? descentTargetFeet)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (!policy.IsValid)
            return Unknown(TrafficSeparationEvaluationReason.PolicyInvalid);

        if (userTelemetry is null || traffic is null)
            return Unknown(TrafficSeparationEvaluationReason.TrafficSnapshotUnavailable);

        if (traffic.CurrentAgeSeconds < 0
            || !double.IsFinite(traffic.CurrentAgeSeconds)
            || traffic.CurrentAgeSeconds > policy.MaximumSnapshotAgeSeconds)
            return Unknown(TrafficSeparationEvaluationReason.TrafficSnapshotStale);

        if (userTelemetry.ProcessInstance == Guid.Empty || userTelemetry.Generation == 0
            || userTelemetry.Sequence == 0 || traffic.ProcessInstance != userTelemetry.ProcessInstance
            || traffic.Generation != userTelemetry.Generation
            || userTelemetry.Sequence < traffic.BaseTelemetrySequence
            || userTelemetry.Sequence - traffic.BaseTelemetrySequence > 10)
            return Unknown(TrafficSeparationEvaluationReason.TelemetryBindingMismatch);

        var requestToAssessmentSeconds = traffic.ObservedElapsedSeconds
            - traffic.RequestElapsedSeconds + traffic.CurrentAgeSeconds;
        var maximumClosureMetersPerSecond = 2 * 1500 * KnotsToMetersPerSecond;
        var largestHorizontalMinimum = Math.Max(
            policy.AirborneMinimumHorizontalMeters, policy.GroundMinimumHorizontalMeters);
        var coverageRequiredForHorizon = maximumClosureMetersPerSecond
            * (policy.PredictionHorizonSeconds + requestToAssessmentSeconds)
            + largestHorizontalMinimum;

        if (!traffic.IsComplete
            || !traffic.EnumerationComplete
            || traffic.IsTruncated
            || traffic.ProtocolError
            || traffic.ExpectedCount is null
            || traffic.ExpectedCount != traffic.ReceivedCount
            || traffic.ReceivedCount != traffic.TargetCount + traffic.UserAircraftCount + traffic.InvalidCount
            || traffic.UserAircraftCount != 1
            || traffic.InvalidCount != 0
            || traffic.DuplicateCount != 0
            || traffic.TargetCount != traffic.Targets.Count
            || !double.IsFinite(requestToAssessmentSeconds)
            || requestToAssessmentSeconds < 0
            || requestToAssessmentSeconds > policy.MaximumAlignmentSeconds + policy.MaximumSnapshotAgeSeconds
            || traffic.ObservedElapsedSeconds - traffic.RequestElapsedSeconds > policy.MaximumAlignmentSeconds
            || !double.IsFinite(traffic.RadiusMeters)
            || traffic.RadiusMeters < Math.Max(
                policy.RequiredCoverageRadiusMeters, coverageRequiredForHorizon)
            || traffic.RequestElapsedSeconds < 0
            || traffic.ObservedElapsedSeconds < traffic.RequestElapsedSeconds
            || !double.IsFinite(traffic.RequestElapsedSeconds)
            || !double.IsFinite(traffic.ObservedElapsedSeconds))
            return Unknown(TrafficSeparationEvaluationReason.TrafficSnapshotIncomplete);

        if (!TryReadUserAircraft(userTelemetry, policy.MovingTrackMinimumGroundSpeedKnots, out var user,
                requireNormalSimulation: descentTargetFeet.HasValue))
            return Unknown(TrafficSeparationEvaluationReason.TelemetryInvalid);

        if (Math.Abs(traffic.ObservedElapsedSeconds - user.SampleElapsedSeconds)
            > policy.MaximumAlignmentSeconds)
            return Unknown(TrafficSeparationEvaluationReason.SampleTimeMisaligned);

        var userReceiptAge = userTelemetry.CurrentAgeSeconds;
        if (!double.IsFinite(userReceiptAge) || userReceiptAge < 0
            || userReceiptAge > policy.MaximumSampleAgeSeconds)
            return Unknown(TrafficSeparationEvaluationReason.TelemetryInvalid);

        // Use both Host receipt clocks and the Bridge's monotonic sample times.
        // Taking the later estimate avoids understating age when pipe delivery is delayed.
        var currentElapsedSeconds = Math.Max(
            traffic.ObservedElapsedSeconds + traffic.CurrentAgeSeconds,
            user.SampleElapsedSeconds + userReceiptAge);
        var userAge = currentElapsedSeconds - user.SampleElapsedSeconds;
        if (!double.IsFinite(userAge) || userAge < 0 || userAge > policy.MaximumSampleAgeSeconds)
            return Unknown(TrafficSeparationEvaluationReason.TelemetryInvalid);

        var aircraft = new List<Aircraft>(traffic.Targets.Count + 1) { user };
        var objectIds = new HashSet<uint>();
        var entryNumbers = new HashSet<uint>();

        foreach (var target in traffic.Targets)
        {
            if (target.ObjectId == 0
                || !objectIds.Add(target.ObjectId)
                || target.EntryNumber == 0
                || target.EntryNumber > traffic.ExpectedCount.Value
                || !entryNumbers.Add(target.EntryNumber)
                || !ValidTarget(target))
                return Unknown(TrafficSeparationEvaluationReason.TargetSampleInvalid);

            if (target.GroundSpeedKnots > policy.MovingTrackMinimumGroundSpeedKnots
                && !ValidTrack(target.TrackDegreesTrue))
                return Unknown(TrafficSeparationEvaluationReason.AircraftTrackUnavailable);

            var sampleAgeAtSnapshot = traffic.ObservedElapsedSeconds - target.SampleElapsedSeconds;
            var sampleAgeNow = currentElapsedSeconds - target.SampleElapsedSeconds;
            if (target.SampleElapsedSeconds < traffic.RequestElapsedSeconds
                || target.SampleElapsedSeconds > traffic.ObservedElapsedSeconds
                || !double.IsFinite(sampleAgeAtSnapshot)
                || sampleAgeAtSnapshot < 0
                || sampleAgeAtSnapshot > policy.MaximumAlignmentSeconds
                || Math.Abs(sampleAgeAtSnapshot - target.SampleAgeSecondsAtReceipt) > 0.05
                || !double.IsFinite(sampleAgeNow)
                || sampleAgeNow < 0
                || sampleAgeNow > policy.MaximumSampleAgeSeconds)
                return Unknown(TrafficSeparationEvaluationReason.SampleTimeMisaligned);

            if (target.GroundSpeedKnots > policy.MovingTrackMinimumGroundSpeedKnots
                && !ValidTrack(target.TrackDegreesTrue))
                return Unknown(TrafficSeparationEvaluationReason.AircraftTrackUnavailable);

            aircraft.Add(new Aircraft(
                Identifier(target.Callsign, target.ObjectId),
                target.Latitude,
                target.Longitude,
                target.AltitudeFt,
                target.GroundSpeedKnots,
                target.VerticalSpeedFpm,
                ValidTrack(target.TrackDegreesTrue) ? target.TrackDegreesTrue : 0,
                target.OnGround,
                target.SampleElapsedSeconds));
        }

        var projected = aircraft
            .Select(sample => Project(sample, user.Latitude, user.Longitude, currentElapsedSeconds))
            .ToArray();

        var conflicts = new List<TrafficConflictPair>();
        var comparedPairs = 0;
        if (descentTargetFeet is int targetFeet)
        {
            var own = projected[0];
            if (own.OnGround || targetFeet <= 0 || targetFeet >= user.AltitudeFeet
                || targetFeet >= own.AltitudeFeet || !double.IsFinite(own.AltitudeFeet))
                return Unknown(TrafficSeparationEvaluationReason.DescentTargetInvalid);
            // Check every height in the entire descent interval. Do not assume
            // the pilot starts descending now or follows a chosen vertical rate.
            var top = Math.Max(user.AltitudeFeet, own.AltitudeFeet);
            for (var i = 1; i < projected.Length; i++)
            {
                comparedPairs++;
                var conflict = FindDescentConflict(own, projected[i], targetFeet, top, policy);
                if (conflict is not null) conflicts.Add(conflict);
            }
        }
        else
        {
            for (var first = 0; first < projected.Length; first++)
            {
                for (var second = first + 1; second < projected.Length; second++)
                {
                    comparedPairs++;
                    var conflict = FindConflict(projected[first], projected[second], policy);
                    if (conflict is not null)
                        conflicts.Add(conflict);
                }
            }
        }

        return new TrafficSeparationAssessment(
            conflicts.Count == 0 ? TrafficProjectionStatus.NoConflictWithinProjection : TrafficProjectionStatus.ConflictPredicted,
            conflicts.Count == 0
                ? TrafficSeparationEvaluationReason.NoConflictWithinConfiguredModel
                : TrafficSeparationEvaluationReason.ConflictDetected,
            currentElapsedSeconds,
            traffic.RadiusMeters,
            comparedPairs,
            Array.AsReadOnly(conflicts.ToArray()));
    }

    private static bool TryReadUserAircraft(
        BridgeTelemetryObservation observation,
        double movingTrackMinimumKnots,
        out Aircraft aircraft, bool requireNormalSimulation = false)
    {
        aircraft = null!;
        try
        {
            using var document = JsonDocument.Parse(observation.Json, new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            if (!TryString(root, "type", out var type) || type != "telemetry"
                || !TryString(root, "source", out var source) || source != "MSFS2024_SIMCONNECT"
                || !TryUInt64(root, "seq", out var sequence) || sequence != observation.Sequence
                || !TryUInt64(root, "generation", out var generation) || generation != observation.Generation
                || !TryDouble(root, "elapsedSeconds", out var elapsed)
                || !TryDouble(root, "lat", out var latitude) || latitude is < -90 or > 90
                || !TryDouble(root, "lon", out var longitude) || longitude is < -180 or > 180
                || !TryDouble(root, "altitudeFt", out var altitude) || altitude is < -2000 or > 100000
                || !TryDouble(root, "groundSpeedKt", out var speed) || speed is < 0 or > 1500
                || !TryDouble(root, "verticalFpm", out var verticalSpeed) || verticalSpeed is < -30000 or > 30000
                || !TryBoolean(root, "onGround", out var onGround))
                return false;

            // Bridge and target elapsed times are wall-clock based. At a
            // paused or accelerated/unknown simulation rate the descent model
            // must not interpret these seconds as aircraft trajectory seconds.
            if (requireNormalSimulation && (!TryBoolean(root, "paused", out var paused) || paused
                || !TryDouble(root, "simRate", out var simRate) || Math.Abs(simRate - 1.0) > 1e-6))
                return false;
            var hasTrack = TryNullableDouble(root, "trackDeg", out var track);
            if (!hasTrack && speed > movingTrackMinimumKnots)
                return false;
            if (!hasTrack) track = 0;
            if (!ValidTrack(track) || elapsed < 0 || !double.IsFinite(elapsed))
                return false;

            aircraft = new Aircraft(
                "USER", latitude, longitude, altitude, speed, verticalSpeed, track, onGround, elapsed);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static bool ValidTarget(BridgeTrafficTarget target) =>
        double.IsFinite(target.Latitude) && target.Latitude is >= -90 and <= 90
        && double.IsFinite(target.Longitude) && target.Longitude is >= -180 and <= 180
        && double.IsFinite(target.AltitudeFt) && target.AltitudeFt is >= -2000 and <= 100000
        && double.IsFinite(target.GroundSpeedKnots) && target.GroundSpeedKnots is >= 0 and <= 1500
        && double.IsFinite(target.VerticalSpeedFpm) && target.VerticalSpeedFpm is >= -30000 and <= 30000
        && double.IsFinite(target.SampleElapsedSeconds)
        && double.IsFinite(target.SampleAgeSecondsAtReceipt) && target.SampleAgeSecondsAtReceipt >= 0;

    private static bool ValidTrack(double value) =>
        double.IsFinite(value) && value is >= 0 and <= 360;

    private static string Identifier(string? callsign, uint objectId) =>
        string.IsNullOrWhiteSpace(callsign) ? $"SIMOBJECT-{objectId}" : callsign;

    private static ProjectedAircraft Project(
        Aircraft sample,
        double originLatitude,
        double originLongitude,
        double referenceElapsedSeconds)
    {
        var originLat = originLatitude * DegreesToRadians;
        var sampleLat = sample.Latitude * DegreesToRadians;
        var deltaLon = (sample.Longitude - originLongitude) * DegreesToRadians;
        if (deltaLon > Math.PI) deltaLon -= 2 * Math.PI;
        if (deltaLon < -Math.PI) deltaLon += 2 * Math.PI;

        // Great-circle range and initial bearing avoid equirectangular distortion
        // near high latitudes across the 100 km observation radius.
        var halfLat = Math.Sin((sampleLat - originLat) / 2);
        var halfLon = Math.Sin(deltaLon / 2);
        var haversine = halfLat * halfLat
            + Math.Cos(originLat) * Math.Cos(sampleLat) * halfLon * halfLon;
        var centralAngle = 2 * Math.Atan2(
            Math.Sqrt(Math.Clamp(haversine, 0, 1)),
            Math.Sqrt(Math.Clamp(1 - haversine, 0, 1)));
        var bearing = Math.Atan2(
            Math.Sin(deltaLon) * Math.Cos(sampleLat),
            Math.Cos(originLat) * Math.Sin(sampleLat)
                - Math.Sin(originLat) * Math.Cos(sampleLat) * Math.Cos(deltaLon));
        var distance = EarthRadiusMeters * centralAngle;
        var east = distance * Math.Sin(bearing);
        var north = distance * Math.Cos(bearing);
        var radians = sample.TrackDegreesTrue * DegreesToRadians;
        var speed = sample.GroundSpeedKnots * KnotsToMetersPerSecond;
        var eastVelocity = speed * Math.Sin(radians);
        var northVelocity = speed * Math.Cos(radians);
        var deltaSeconds = referenceElapsedSeconds - sample.SampleElapsedSeconds;

        return new ProjectedAircraft(
            sample.Identifier,
            east + eastVelocity * deltaSeconds,
            north + northVelocity * deltaSeconds,
            sample.AltitudeFeet + sample.VerticalSpeedFpm * deltaSeconds / 60.0,
            eastVelocity,
            northVelocity,
            sample.VerticalSpeedFpm / 60.0,
            sample.OnGround);
    }

    private static TrafficConflictPair? FindConflict(
        ProjectedAircraft first,
        ProjectedAircraft second,
        TrafficSeparationPolicy policy)
    {
        var relativeEast = second.EastMeters - first.EastMeters;
        var relativeNorth = second.NorthMeters - first.NorthMeters;
        var relativeEastVelocity = second.EastVelocityMetersPerSecond - first.EastVelocityMetersPerSecond;
        var relativeNorthVelocity = second.NorthVelocityMetersPerSecond - first.NorthVelocityMetersPerSecond;
        var relativeSpeedSquared = relativeEastVelocity * relativeEastVelocity
            + relativeNorthVelocity * relativeNorthVelocity;

        var bothOnGround = first.OnGround && second.OnGround;
        var horizontalMinimum = bothOnGround
            ? policy.GroundMinimumHorizontalMeters
            : policy.AirborneMinimumHorizontalMeters;

        var horizontalInterval = HorizontalConflictInterval(
            relativeEast, relativeNorth,
            relativeEastVelocity, relativeNorthVelocity,
            horizontalMinimum, policy.PredictionHorizonSeconds);
        if (horizontalInterval is null)
            return null;

        var timeToConflict = horizontalInterval.Value.Start;
        var timeToClosest = relativeSpeedSquared < Epsilon
            ? 0
            : Math.Clamp(
                -(relativeEast * relativeEastVelocity + relativeNorth * relativeNorthVelocity)
                    / relativeSpeedSquared,
                0,
                policy.PredictionHorizonSeconds);

        var horizontalAtClosest = Math.Sqrt(
            Square(relativeEast + relativeEastVelocity * timeToClosest)
            + Square(relativeNorth + relativeNorthVelocity * timeToClosest));

        double? verticalAtClosest = null;
        if (!bothOnGround)
        {
            var relativeAltitude = second.AltitudeFeet - first.AltitudeFeet;
            var relativeVerticalSpeed = second.VerticalVelocityFeetPerSecond
                - first.VerticalVelocityFeetPerSecond;
            var verticalInterval = VerticalConflictInterval(
                relativeAltitude, relativeVerticalSpeed,
                policy.AirborneMinimumVerticalFeet, policy.PredictionHorizonSeconds);
            if (verticalInterval is null)
                return null;

            var start = Math.Max(horizontalInterval.Value.Start, verticalInterval.Value.Start);
            var end = Math.Min(horizontalInterval.Value.End, verticalInterval.Value.End);
            if (start > end)
                return null;

            timeToConflict = start;
            verticalAtClosest = Math.Abs(relativeAltitude + relativeVerticalSpeed * timeToClosest);
        }

        return new TrafficConflictPair(
            first.Identifier,
            second.Identifier,
            bothOnGround,
            horizontalAtClosest,
            verticalAtClosest,
            timeToClosest,
            timeToConflict);
    }

    private static TrafficConflictPair? FindDescentConflict(ProjectedAircraft own,
        ProjectedAircraft other, double bottomFeet, double topFeet, TrafficSeparationPolicy policy)
    {
        var east = other.EastMeters - own.EastMeters;
        var north = other.NorthMeters - own.NorthMeters;
        var ve = other.EastVelocityMetersPerSecond - own.EastVelocityMetersPerSecond;
        var vn = other.NorthVelocityMetersPerSecond - own.NorthVelocityMetersPerSecond;
        var horizontal = HorizontalConflictInterval(east, north, ve, vn,
            policy.AirborneMinimumHorizontalMeters, policy.PredictionHorizonSeconds);
        if (horizontal is null) return null;
        var mid = (bottomFeet + topFeet) / 2;
        // Intersection of a moving target with the entire ownship altitude band
        // expanded by the configured simulation separation minimum.
        var vertical = VerticalConflictInterval(other.AltitudeFeet - mid,
            other.VerticalVelocityFeetPerSecond, (topFeet - bottomFeet) / 2 + policy.AirborneMinimumVerticalFeet,
            policy.PredictionHorizonSeconds);
        if (vertical is null) return null;
        var firstConflict = Math.Max(horizontal.Value.Start, vertical.Value.Start);
        if (firstConflict > Math.Min(horizontal.Value.End, vertical.Value.End)) return null;
        var relativeSpeedSq = Square(ve) + Square(vn);
        var closest = relativeSpeedSq < Epsilon ? 0 : Math.Clamp(-(east * ve + north * vn) / relativeSpeedSq,
            0, policy.PredictionHorizonSeconds);
        var otherHeight = other.AltitudeFeet + other.VerticalVelocityFeetPerSecond * closest;
        var bandDistance = Math.Max(0, Math.Max(bottomFeet - otherHeight, otherHeight - topFeet));
        return new TrafficConflictPair(own.Identifier, other.Identifier, false,
            Math.Sqrt(Square(east + ve * closest) + Square(north + vn * closest)),
            bandDistance, closest, firstConflict);
    }

    private static Interval? HorizontalConflictInterval(
        double east,
        double north,
        double eastVelocity,
        double northVelocity,
        double minimumMeters,
        double horizonSeconds)
    {
        var a = eastVelocity * eastVelocity + northVelocity * northVelocity;
        var b = 2 * (east * eastVelocity + north * northVelocity);
        var c = east * east + north * north - minimumMeters * minimumMeters;

        if (a < Epsilon)
            return c <= 0 ? new Interval(0, horizonSeconds) : null;

        var discriminant = b * b - 4 * a * c;
        if (discriminant < 0)
            return null;

        var root = Math.Sqrt(Math.Max(0, discriminant));
        var first = (-b - root) / (2 * a);
        var second = (-b + root) / (2 * a);
        var start = Math.Max(0, Math.Min(first, second));
        var end = Math.Min(horizonSeconds, Math.Max(first, second));
        return start <= end ? new Interval(start, end) : null;
    }

    private static Interval? VerticalConflictInterval(
        double altitudeDifferenceFeet,
        double relativeVerticalFeetPerSecond,
        double minimumFeet,
        double horizonSeconds)
    {
        if (Math.Abs(relativeVerticalFeetPerSecond) < Epsilon)
            return Math.Abs(altitudeDifferenceFeet) <= minimumFeet
                ? new Interval(0, horizonSeconds)
                : null;

        var first = (-minimumFeet - altitudeDifferenceFeet) / relativeVerticalFeetPerSecond;
        var second = (minimumFeet - altitudeDifferenceFeet) / relativeVerticalFeetPerSecond;
        var start = Math.Max(0, Math.Min(first, second));
        var end = Math.Min(horizonSeconds, Math.Max(first, second));
        return start <= end ? new Interval(start, end) : null;
    }

    private static bool TryString(JsonElement root, string name, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
            return false;
        value = property.GetString() ?? string.Empty;
        return value.Length > 0;
    }

    private static bool TryUInt64(JsonElement root, string name, out ulong value)
    {
        value = 0;
        return root.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetUInt64(out value);
    }

    private static bool TryDouble(JsonElement root, string name, out double value)
    {
        value = 0;
        return root.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetDouble(out value)
            && double.IsFinite(value);
    }

    private static bool TryNullableDouble(JsonElement root, string name, out double value)
    {
        value = 0;
        return root.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetDouble(out value)
            && double.IsFinite(value);
    }

    private static bool TryBoolean(JsonElement root, string name, out bool value)
    {
        value = false;
        if (!root.TryGetProperty(name, out var property))
            return false;
        if (property.ValueKind == JsonValueKind.True) { value = true; return true; }
        if (property.ValueKind == JsonValueKind.False) { value = false; return true; }
        return false;
    }

    private static double Square(double value) => value * value;

    private static TrafficSeparationAssessment Unknown(TrafficSeparationEvaluationReason reason) =>
        new(TrafficProjectionStatus.Unknown, reason, 0, 0, 0,
            Array.Empty<TrafficConflictPair>());
}
