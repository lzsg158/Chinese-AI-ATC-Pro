using System.Text.Json;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Explicit limits for the projection-only runway observation. These values are
/// supplied by the trusted host; the evaluator never creates an operational
/// runway-clearance decision or silently selects a policy.
/// </summary>
public sealed record RunwayOccupancyPolicy(
    double MaximumTrafficSnapshotAgeSeconds,
    double MaximumUserTelemetryAgeSeconds,
    double MaximumSampleAgeSeconds,
    double MaximumTimeAlignmentSeconds,
    double AircraftReferencePointMarginMeters,
    double LowAircraftProtectionHeightFeet)
{
    public bool IsValid =>
        Positive(MaximumTrafficSnapshotAgeSeconds, 5)
        && Positive(MaximumUserTelemetryAgeSeconds, 5)
        && Positive(MaximumSampleAgeSeconds, 5)
        && Positive(MaximumTimeAlignmentSeconds, 5)
        && NonNegative(AircraftReferencePointMarginMeters, 500)
        && NonNegative(LowAircraftProtectionHeightFeet, 1000);

    private static bool Positive(double value, double maximum) =>
        double.IsFinite(value) && value > 0 && value <= maximum;

    private static bool NonNegative(double value, double maximum) =>
        double.IsFinite(value) && value >= 0 && value <= maximum;
}

/// <summary>
/// Observation-only states. NoSurfaceOrLowAircraftDetectedWithinObservedSet is deliberately
/// not RunwayOccupancyStatus.Clear and is not operational clearance evidence.
/// </summary>
public enum RunwayObservationStatus
{
    Unknown,
    AircraftOnRunway,
    LowAircraftWithinRunwayFootprint,
    NoSurfaceOrLowAircraftDetectedWithinObservedSet
}

public enum RunwayOccupancyEvaluationReason
{
    PolicyInvalid,
    FacilityUnavailableOrStale,
    FacilityEvidenceMismatch,
    FacilityBatchIncomplete,
    FacilityGenerationMismatch,
    TrafficSnapshotUnavailable,
    TrafficSnapshotIncomplete,
    TrafficSnapshotStale,
    UserTelemetryUnavailable,
    UserTelemetryInvalid,
    UserTelemetryStale,
    TelemetryBindingMismatch,
    SampleTimeMisaligned,
    RunwayDesignationInvalid,
    RunwayDataIncomplete,
    RunwayGeometryInvalid,
    RunwayNotFound,
    RunwayAmbiguous,
    TrafficCoverageInsufficient,
    AircraftSampleInvalid,
    AircraftDetectedOnRunway,
    LowAircraftDetectedWithinRunwayFootprint,
    NoSurfaceOrLowAircraftDetectedWithinObservedSet
}

public sealed record RunwayAircraftContact(
    string Identifier,
    bool IsUserAircraft,
    bool OnGround,
    double AglFeet,
    double AlongRunwayMeters,
    double CrossRunwayMeters);

public sealed record RunwayOccupancyAssessment(
    RunwayObservationStatus Status,
    RunwayOccupancyEvaluationReason Reason,
    string? AirportRecordId,
    string? AirportIcao,
    string? RequestedRunway,
    string? PhysicalRunway,
    int? RunwayFacilityIndex,
    int ExaminedAircraftCount,
    double? RunwayCenterDistanceMeters,
    double? TrafficCoverageRadiusMeters,
    double? EvaluatedAtElapsedSeconds,
    IReadOnlyList<RunwayAircraftContact> AircraftInRunwayArea)
{
    /// <summary>
    /// Coverage is limited to the complete SimConnect aircraft-object set.
    /// Ground vehicles and external multiplayer-provider coverage are not asserted.
    /// </summary>
    public const string CoverageScope =
        "Complete supplied SimConnect aircraft-object set within the observed radius; ground vehicles and external traffic-provider coverage are not asserted.";
}

/// <summary>
/// Complete airport/runway rows from the runtime facility query, not a
/// reviewed scene or a clearance evidence binding. Only for observation.
/// </summary>
public sealed record ObservedRunwayFacility(string Icao, string Region, IReadOnlyList<JsonElement> Rows);

/// <summary>
/// Detects aircraft physically on, or very low above, one uniquely identified
/// runway rectangle. Separate reviewed and simulator-only observation entries
/// share geometry, traffic, time and coverage checks.
/// This is an observation layer, not a runway-clearance or regulatory decision.
/// </summary>
public sealed class RunwayOccupancyEvaluator
{
    private const double EarthRadiusMeters = 6_371_008.8;
    private const double DegreesToRadians = Math.PI / 180.0;
    private const double Epsilon = 1e-6;
    private const int MaximumTrafficObjects = 256;

    private readonly record struct RunwayEnd(int Number, int Designator)
    {
        public string Label
        {
            get
            {
                var number = Number switch
                {
                    37 => "N",
                    38 => "NE",
                    39 => "E",
                    40 => "SE",
                    41 => "S",
                    42 => "SW",
                    43 => "W",
                    44 => "NW",
                    _ => Number.ToString("00", System.Globalization.CultureInfo.InvariantCulture)
                };
                var suffix = Designator switch
                {
                    0 => "",
                    1 => "L",
                    2 => "R",
                    3 => "C",
                    4 => "W",
                    5 => "A",
                    6 => "B",
                    _ => "?"
                };
                return number + suffix;
            }
        }

        public bool IsValid =>
            Number is >= 1 and <= 44
            && Designator is >= 0 and <= 6
            && (Number <= 36 || Designator == 0);
    }

    private sealed record RunwayGeometry(
        int Index,
        double Latitude,
        double Longitude,
        double ElevationMeters,
        double HeadingDegreesTrue,
        double LengthMeters,
        double WidthMeters,
        RunwayEnd Primary,
        RunwayEnd Secondary)
    {
        public string Label => $"{Primary.Label}/{Secondary.Label}";
    }

    private sealed record AircraftSample(
        string Identifier,
        bool IsUserAircraft,
        double Latitude,
        double Longitude,
        bool OnGround,
        double AglFeet,
        double SampleElapsedSeconds);

    private readonly record struct LocalPosition(
        double EastMeters,
        double NorthMeters,
        double DistanceMeters);

    public RunwayOccupancyAssessment Evaluate(
        LiveAirportFacilityReceiver? facilityReceiver,
        LiveAirportEvidence? currentEvidence,
        BridgeTelemetryObservation? userTelemetry,
        BridgeTrafficObservation? traffic,
        string? requestedRunway,
        RunwayOccupancyPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (!policy.IsValid)
            return Unknown(RunwayOccupancyEvaluationReason.PolicyInvalid);

        if (facilityReceiver is null || currentEvidence is null)
            return Unknown(RunwayOccupancyEvaluationReason.FacilityUnavailableOrStale);

        // Current() rechecks the approved evidence binding and the receiver's
        // monotonic telemetry freshness. A manually constructed batch is not accepted.
        var facility = facilityReceiver.Current(currentEvidence);
        if (facility is null)
            return Unknown(RunwayOccupancyEvaluationReason.FacilityUnavailableOrStale);

        if (currentEvidence.ProcessInstance == Guid.Empty
            || string.IsNullOrWhiteSpace(currentEvidence.AirportRecordId)
            || facility.Evidence != currentEvidence
            || string.IsNullOrWhiteSpace(facility.Icao)
            || string.IsNullOrWhiteSpace(facility.Region)
            || facility.Generation == 0
            || facility.RequestId == 0
            || facility.Attempt is < 1 or > 3)
            return Unknown(RunwayOccupancyEvaluationReason.FacilityEvidenceMismatch);

        return EvaluateFacility(currentEvidence.ProcessInstance, facility.Generation,
            currentEvidence.AirportRecordId, facility.Icao, facility.Region, facility.Rows,
            userTelemetry, traffic, requestedRunway, policy);
    }

    /// <summary>Observed game-only runway occupancy for the current flight.
    /// This entry never constructs LiveAirportEvidence or authorizes a clearance.
    /// All geometry, time, aircraft and coverage checks are shared with Evaluate.</summary>
    public IReadOnlyList<RunwayOccupancyAssessment> EvaluateObserved(
        ObservedRunwayFacility? facility, Guid process, ulong generation, ulong flightSequence,
        string? airportRecordId, BridgeTelemetryObservation? userTelemetry,
        BridgeTrafficObservation? traffic, RunwayOccupancyPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (!policy.IsValid) return [Unknown(RunwayOccupancyEvaluationReason.PolicyInvalid)];
        if (facility is null || process == Guid.Empty || generation == 0 || flightSequence == 0
            || string.IsNullOrWhiteSpace(airportRecordId)
            || string.IsNullOrWhiteSpace(facility.Icao) || string.IsNullOrWhiteSpace(facility.Region))
            return [Unknown(RunwayOccupancyEvaluationReason.FacilityUnavailableOrStale)];
        if (userTelemetry is null || traffic is null)
            return [Unknown(RunwayOccupancyEvaluationReason.TrafficSnapshotUnavailable)];
        try
        {
            if (string.IsNullOrWhiteSpace(userTelemetry.Json) || userTelemetry.Json.Length > 65536)
                return [Unknown(RunwayOccupancyEvaluationReason.UserTelemetryInvalid)];
            using var document = JsonDocument.Parse(userTelemetry.Json, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !TryUInt64(root, "flightSequence", out var flight) || flight != flightSequence
                || !TryBoolean(root, "paused", out var paused) || paused)
                return [Unknown(RunwayOccupancyEvaluationReason.TelemetryBindingMismatch)];
        }
        catch (JsonException)
        {
            return [Unknown(RunwayOccupancyEvaluationReason.UserTelemetryInvalid)];
        }
        if (!TryReadRunways(facility.Rows, facility.Icao, facility.Region, out var runways, out var reason))
            return [Unknown(reason)];
        // Bound the amount of work per UI refresh; do not display a partial
        // airport as complete. Duplicate end identifiers are not resolved.
        if (runways.Count is < 1 or > 32
            || runways.SelectMany(r => new[] { r.Primary, r.Secondary }).Distinct().Count() != 2 * runways.Count)
            return [Unknown(RunwayOccupancyEvaluationReason.RunwayAmbiguous)];
        return Array.AsReadOnly(runways.Select(runway => EvaluateFacility(process, generation,
            airportRecordId, facility.Icao, facility.Region, facility.Rows, userTelemetry,
            traffic, runway.Primary.Label, policy) with
            {
                // Identify the physical row even on an unavailable traffic
                // assessment; never turn an Unknown into positive evidence.
                PhysicalRunway = runway.Label,
                AirportIcao = facility.Icao,
                AirportRecordId = airportRecordId,
                RunwayFacilityIndex = runway.Index
            }).ToArray());
    }

    private static RunwayOccupancyAssessment EvaluateFacility(Guid process, ulong generation,
        string airportRecordId, string icao, string region, IReadOnlyList<JsonElement> rows,
        BridgeTelemetryObservation? userTelemetry, BridgeTrafficObservation? traffic,
        string? requestedRunway, RunwayOccupancyPolicy policy)
    {
        if (userTelemetry is null || traffic is null)
            return Unknown(RunwayOccupancyEvaluationReason.TrafficSnapshotUnavailable);

        if (traffic.ProcessInstance != process || userTelemetry.ProcessInstance != process
            || traffic.Generation != generation || userTelemetry.Generation != generation)
            return Unknown(RunwayOccupancyEvaluationReason.TelemetryBindingMismatch);

        if (!double.IsFinite(traffic.CurrentAgeSeconds) || traffic.CurrentAgeSeconds < 0
            || traffic.CurrentAgeSeconds > policy.MaximumTrafficSnapshotAgeSeconds)
            return Unknown(RunwayOccupancyEvaluationReason.TrafficSnapshotStale);

        if (!double.IsFinite(userTelemetry.CurrentAgeSeconds) || userTelemetry.CurrentAgeSeconds < 0
            || userTelemetry.CurrentAgeSeconds > policy.MaximumUserTelemetryAgeSeconds)
            return Unknown(RunwayOccupancyEvaluationReason.UserTelemetryStale);

        if (!TryReadUserAircraft(userTelemetry, out var user))
            return Unknown(RunwayOccupancyEvaluationReason.UserTelemetryInvalid);

        if (!ValidTrafficSnapshot(traffic, userTelemetry, user, policy, out var currentElapsedSeconds))
            return Unknown(RunwayOccupancyEvaluationReason.TrafficSnapshotIncomplete);

        if (Math.Abs(traffic.ObservedElapsedSeconds - user.SampleElapsedSeconds)
            > policy.MaximumTimeAlignmentSeconds)
            return Unknown(RunwayOccupancyEvaluationReason.SampleTimeMisaligned);

        var aircraft = new List<AircraftSample>(traffic.Targets.Count + 1) { user };
        var objectIds = new HashSet<uint>();
        var entryNumbers = new HashSet<uint>();
        foreach (var target in traffic.Targets)
        {
            if (target.ObjectId == 0
                || !objectIds.Add(target.ObjectId)
                || target.EntryNumber == 0
                || target.EntryNumber > traffic.ExpectedCount!.Value
                || !entryNumbers.Add(target.EntryNumber)
                || !ValidTarget(target))
                return Unknown(RunwayOccupancyEvaluationReason.AircraftSampleInvalid);

            var ageAtSnapshot = traffic.ObservedElapsedSeconds - target.SampleElapsedSeconds;
            var ageNow = currentElapsedSeconds - target.SampleElapsedSeconds;
            if (target.SampleElapsedSeconds < traffic.RequestElapsedSeconds
                || target.SampleElapsedSeconds > traffic.ObservedElapsedSeconds
                || !double.IsFinite(ageAtSnapshot) || ageAtSnapshot < 0
                || ageAtSnapshot > policy.MaximumSampleAgeSeconds
                || Math.Abs(ageAtSnapshot - target.SampleAgeSecondsAtReceipt) > 0.05
                || !double.IsFinite(ageNow) || ageNow < 0
                || ageNow > policy.MaximumSampleAgeSeconds)
                return Unknown(RunwayOccupancyEvaluationReason.SampleTimeMisaligned);

            aircraft.Add(new AircraftSample(
                string.IsNullOrWhiteSpace(target.Callsign)
                    ? $"SIMOBJECT-{target.ObjectId}"
                    : target.Callsign!,
                false,
                target.Latitude,
                target.Longitude,
                target.OnGround,
                target.AglFt,
                target.SampleElapsedSeconds));
        }

        if (!TryReadRunways(rows, icao, region, out var runways, out var facilityReason))
            return Unknown(facilityReason);

        if (!TryParseRunwayEnd(requestedRunway, out var requestedEnd))
            return Unknown(RunwayOccupancyEvaluationReason.RunwayDesignationInvalid);

        var matches = runways
            .Where(runway => runway.Primary == requestedEnd || runway.Secondary == requestedEnd)
            .ToArray();

        if (matches.Length == 0)
            return Unknown(RunwayOccupancyEvaluationReason.RunwayNotFound);
        if (matches.Length != 1)
            return Unknown(RunwayOccupancyEvaluationReason.RunwayAmbiguous);

        var runway = matches[0];
        var userPosition = ProjectToRunway(user.Latitude, user.Longitude, runway);
        var halfLengthWithMargin = runway.LengthMeters / 2 + policy.AircraftReferencePointMarginMeters;
        var halfWidthWithMargin = runway.WidthMeters / 2 + policy.AircraftReferencePointMarginMeters;
        var runwayFootprintRadius = Math.Sqrt(
            halfLengthWithMargin * halfLengthWithMargin
            + halfWidthWithMargin * halfWidthWithMargin);

        // SimConnect's nearby-aircraft enumeration is centered on the user
        // aircraft. Require the entire runway rectangle to fit inside that
        // observation circle before reporting a negative observation.
        if (userPosition.DistanceMeters + runwayFootprintRadius
            > traffic.RadiusMeters + Epsilon)
            return Unknown(RunwayOccupancyEvaluationReason.TrafficCoverageInsufficient);

        var contacts = new List<RunwayAircraftContact>();
        foreach (var sample in aircraft)
        {
            var position = ProjectToRunway(sample.Latitude, sample.Longitude, runway);
            var along = position.EastMeters * Math.Sin(runway.HeadingDegreesTrue * DegreesToRadians)
                + position.NorthMeters * Math.Cos(runway.HeadingDegreesTrue * DegreesToRadians);
            var across = position.EastMeters * Math.Cos(runway.HeadingDegreesTrue * DegreesToRadians)
                - position.NorthMeters * Math.Sin(runway.HeadingDegreesTrue * DegreesToRadians);

            if (Math.Abs(along) > halfLengthWithMargin || Math.Abs(across) > halfWidthWithMargin)
                continue;

            if (sample.OnGround || sample.AglFeet <= policy.LowAircraftProtectionHeightFeet)
            {
                contacts.Add(new RunwayAircraftContact(
                    sample.Identifier,
                    sample.IsUserAircraft,
                    sample.OnGround,
                    sample.AglFeet,
                    along,
                    across));
            }
        }

        var hasGroundAircraft = contacts.Any(contact => contact.OnGround);
        var status = hasGroundAircraft
            ? RunwayObservationStatus.AircraftOnRunway
            : contacts.Count > 0
                ? RunwayObservationStatus.LowAircraftWithinRunwayFootprint
                : RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet;
        var reason = hasGroundAircraft
            ? RunwayOccupancyEvaluationReason.AircraftDetectedOnRunway
            : contacts.Count > 0
                ? RunwayOccupancyEvaluationReason.LowAircraftDetectedWithinRunwayFootprint
                : RunwayOccupancyEvaluationReason.NoSurfaceOrLowAircraftDetectedWithinObservedSet;

        return new RunwayOccupancyAssessment(
            status,
            reason,
            airportRecordId,
            icao,
            requestedEnd.Label,
            runway.Label,
            runway.Index,
            aircraft.Count,
            userPosition.DistanceMeters,
            traffic.RadiusMeters,
            currentElapsedSeconds,
            Array.AsReadOnly(contacts.ToArray()));
    }

    private static bool ValidTrafficSnapshot(
        BridgeTrafficObservation traffic,
        BridgeTelemetryObservation userTelemetry,
        AircraftSample user,
        RunwayOccupancyPolicy policy,
        out double currentElapsedSeconds)
    {
        currentElapsedSeconds = 0;
        if (traffic.RequestId == 0
            || traffic.ExpectedCount is null or < 1 or > MaximumTrafficObjects
            || traffic.ExpectedCount != traffic.ReceivedCount
            || traffic.ReceivedCount != traffic.TargetCount + traffic.UserAircraftCount + traffic.InvalidCount
            || traffic.UserAircraftCount != 1
            || traffic.InvalidCount != 0
            || traffic.DuplicateCount != 0
            || traffic.TargetCount != traffic.Targets.Count
            || !traffic.EnumerationComplete
            || !traffic.IsComplete
            || traffic.IsTruncated
            || traffic.ProtocolError
            || !double.IsFinite(traffic.RadiusMeters)
            || traffic.RadiusMeters <= 0
            || traffic.RadiusMeters > 200_000
            || !double.IsFinite(traffic.RequestElapsedSeconds)
            || !double.IsFinite(traffic.ObservedElapsedSeconds)
            || traffic.RequestElapsedSeconds < 0
            || traffic.ObservedElapsedSeconds < traffic.RequestElapsedSeconds
            || traffic.ObservedElapsedSeconds - traffic.RequestElapsedSeconds
                > policy.MaximumTimeAlignmentSeconds
            || traffic.BaseTelemetrySequence == 0
            || userTelemetry.Sequence < traffic.BaseTelemetrySequence
            || userTelemetry.Sequence - traffic.BaseTelemetrySequence > 10)
            return false;

        var userAgeNow = userTelemetry.CurrentAgeSeconds;
        if (!double.IsFinite(userAgeNow) || userAgeNow < 0
            || userAgeNow > policy.MaximumSampleAgeSeconds)
            return false;

        currentElapsedSeconds = Math.Max(
            traffic.ObservedElapsedSeconds + traffic.CurrentAgeSeconds,
            user.SampleElapsedSeconds + userAgeNow);
        var alignedUserAge = currentElapsedSeconds - user.SampleElapsedSeconds;
        return double.IsFinite(currentElapsedSeconds)
            && double.IsFinite(alignedUserAge)
            && alignedUserAge >= 0
            && alignedUserAge <= policy.MaximumSampleAgeSeconds;
    }

    private static bool TryReadUserAircraft(
        BridgeTelemetryObservation observation,
        out AircraftSample sample)
    {
        sample = null!;
        try
        {
            using var document = JsonDocument.Parse(
                observation.Json, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;

            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
                if (!names.Add(property.Name))
                    return false;

            if (!TryString(root, "type", out var type) || type != "telemetry"
                || !TryString(root, "source", out var source) || source != "MSFS2024_SIMCONNECT"
                || !TryUInt64(root, "seq", out var sequence) || sequence != observation.Sequence
                || !TryUInt64(root, "generation", out var generation) || generation != observation.Generation
                || !TryDouble(root, "elapsedSeconds", out var elapsed) || elapsed < 0
                || !TryDouble(root, "lat", out var latitude) || latitude is < -90 or > 90
                || !TryDouble(root, "lon", out var longitude) || longitude is < -180 or > 180
                || !TryDouble(root, "altitudeFt", out var altitude) || altitude is < -2000 or > 100000
                || !TryDouble(root, "groundSpeedKt", out var speed) || speed is < 0 or > 1500
                || !TryDouble(root, "verticalFpm", out var vertical) || vertical is < -30000 or > 30000
                || !TryDouble(root, "aglFt", out var agl) || agl is < -2000 or > 100000
                || !TryBoolean(root, "onGround", out var onGround))
                return false;

            sample = new AircraftSample("USER", true, latitude, longitude, onGround, agl, elapsed);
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
        && double.IsFinite(target.AglFt) && target.AglFt is >= -2000 and <= 100000
        && double.IsFinite(target.SampleElapsedSeconds)
        && double.IsFinite(target.SampleAgeSecondsAtReceipt)
        && target.SampleAgeSecondsAtReceipt >= 0;

    private static bool TryReadRunways(
        IReadOnlyList<JsonElement> rows, string icao, string expectedRegion,
        out List<RunwayGeometry> runways,
        out RunwayOccupancyEvaluationReason reason)
    {
        runways = [];
        reason = RunwayOccupancyEvaluationReason.RunwayDataIncomplete;
        JsonElement? airportRoot = null;
        var runwayRows = new List<JsonElement>();

        foreach (var row in rows)
        {
            if (row.ValueKind != JsonValueKind.Object
                || row.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != row.EnumerateObject().Count()
                || !TryString(row, "kind", out var kind))
                return false;
            if (kind == "airport")
            {
                if (airportRoot is not null)
                    return false;
                airportRoot = row;
            }
            else if (kind == "runway")
            {
                runwayRows.Add(row);
            }
        }

        if (airportRoot is null
            || !TryString(airportRoot.Value, "reportedIcao", out var reportedIcao)
            || !TryString(airportRoot.Value, "region", out var region)
            || !string.Equals(reportedIcao, icao, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(region, expectedRegion, StringComparison.OrdinalIgnoreCase)
            || !TryInt(airportRoot.Value, "runways", out var expectedRunways)
            || expectedRunways is < 0 or > 1000
            || runwayRows.Count != expectedRunways)
            return false;

        var indices = new HashSet<int>();
        foreach (var row in runwayRows)
        {
            if (!TryInt(row, "index", out var index)
                || index < 0 || index >= expectedRunways
                || !indices.Add(index)
                || !TryDouble(row, "lat", out var latitude) || latitude is < -90 or > 90
                || !TryDouble(row, "lon", out var longitude) || longitude is < -180 or > 180
                || !TryDouble(row, "elevationM", out var elevation) || elevation is < -1000 or > 10000
                || !TryDouble(row, "headingDeg", out var heading) || heading is < 0 or > 360
                || !TryDouble(row, "lengthM", out var length) || length is <= 0 or > 15000
                || !TryDouble(row, "widthM", out var width) || width is <= 0 or > 300
                || !TryInt(row, "primaryNumber", out var primaryNumber)
                || !TryInt(row, "primaryDesignator", out var primaryDesignator)
                || !TryInt(row, "secondaryNumber", out var secondaryNumber)
                || !TryInt(row, "secondaryDesignator", out var secondaryDesignator)
                || !TryInt(row, "primaryClosed", out var primaryClosed)
                || !TryInt(row, "secondaryClosed", out var secondaryClosed)
                || !TryInt(row, "primaryTakeoff", out var primaryTakeoff)
                || !TryInt(row, "primaryLanding", out var primaryLanding)
                || !TryInt(row, "secondaryTakeoff", out var secondaryTakeoff)
                || !TryInt(row, "secondaryLanding", out var secondaryLanding))
            {
                reason = RunwayOccupancyEvaluationReason.RunwayGeometryInvalid;
                return false;
            }

            var primary = new RunwayEnd(primaryNumber, primaryDesignator);
            var secondary = new RunwayEnd(secondaryNumber, secondaryDesignator);
            if (!primary.IsValid || !secondary.IsValid || primary == secondary
                || !BooleanFlag(primaryClosed) || !BooleanFlag(secondaryClosed)
                || !BooleanFlag(primaryTakeoff) || !BooleanFlag(primaryLanding)
                || !BooleanFlag(secondaryTakeoff) || !BooleanFlag(secondaryLanding))
            {
                reason = RunwayOccupancyEvaluationReason.RunwayGeometryInvalid;
                return false;
            }

            runways.Add(new RunwayGeometry(
                index, latitude, longitude, elevation, heading, length, width, primary, secondary));
        }

        if (indices.Count != expectedRunways)
            return false;

        runways.Sort((left, right) => left.Index.CompareTo(right.Index));
        return true;
    }

    private static bool TryParseRunwayEnd(string? value, out RunwayEnd end)
    {
        end = default;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var normalized = string.Concat(value.Trim().ToUpperInvariant()
            .Where(character => !char.IsWhiteSpace(character)));
        if (normalized.StartsWith("RUNWAY", StringComparison.Ordinal))
            normalized = normalized[6..];
        else if (normalized.StartsWith("RWY", StringComparison.Ordinal))
            normalized = normalized[3..];

        var cardinal = normalized switch
        {
            "N" or "NORTH" => 37,
            "NE" or "NORTHEAST" => 38,
            "E" or "EAST" => 39,
            "SE" or "SOUTHEAST" => 40,
            "S" or "SOUTH" => 41,
            "SW" or "SOUTHWEST" => 42,
            "W" or "WEST" => 43,
            "NW" or "NORTHWEST" => 44,
            _ => 0
        };
        if (cardinal != 0)
        {
            end = new RunwayEnd(cardinal, 0);
            return true;
        }

        var digits = 0;
        while (digits < normalized.Length && char.IsAsciiDigit(normalized[digits]))
            digits++;
        if (digits is < 1 or > 2 || !int.TryParse(
                normalized[..digits], System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var number))
            return false;

        var suffix = normalized[digits..];
        var designator = suffix switch
        {
            "" => 0,
            "L" => 1,
            "R" => 2,
            "C" => 3,
            "W" => 4,
            "A" => 5,
            "B" => 6,
            _ => -1
        };
        end = new RunwayEnd(number, designator);
        return end.IsValid;
    }

    private static LocalPosition ProjectToRunway(
        double latitude,
        double longitude,
        RunwayGeometry runway)
    {
        var originLat = runway.Latitude * DegreesToRadians;
        var sampleLat = latitude * DegreesToRadians;
        var deltaLon = (longitude - runway.Longitude) * DegreesToRadians;
        if (deltaLon > Math.PI) deltaLon -= 2 * Math.PI;
        if (deltaLon < -Math.PI) deltaLon += 2 * Math.PI;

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
        return new LocalPosition(
            distance * Math.Sin(bearing),
            distance * Math.Cos(bearing),
            distance);
    }

    private static bool BooleanFlag(int value) => value is 0 or 1;

    private static bool TryString(JsonElement root, string name, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(name, out var property)
            || property.ValueKind != JsonValueKind.String)
            return false;
        value = property.GetString() ?? string.Empty;
        return value.Length > 0;
    }

    private static bool TryInt(JsonElement root, string name, out int value)
    {
        value = 0;
        return root.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out value);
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

    private static bool TryBoolean(JsonElement root, string name, out bool value)
    {
        value = false;
        if (!root.TryGetProperty(name, out var property))
            return false;
        if (property.ValueKind == JsonValueKind.True) { value = true; return true; }
        if (property.ValueKind == JsonValueKind.False) { value = false; return true; }
        return false;
    }

    private static RunwayOccupancyAssessment Unknown(RunwayOccupancyEvaluationReason reason) =>
        new(RunwayObservationStatus.Unknown, reason, null, null, null, null, null,
            0, null, null, null, Array.Empty<RunwayAircraftContact>());
}
