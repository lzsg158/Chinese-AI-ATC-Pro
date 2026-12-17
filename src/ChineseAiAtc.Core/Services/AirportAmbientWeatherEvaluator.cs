using System.Text.Json;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Locality/freshness limits for a ground-level ambient SimVar observation.
/// These limits do not define weather minima or authorize an operational decision.
/// </summary>
public sealed record AirportAmbientWeatherPolicy(
    double MaximumWeatherAgeSeconds,
    double MaximumUserTelemetryAgeSeconds,
    double MaximumSampleToUserDistanceMeters,
    double MaximumAirportReferenceDistanceMeters,
    double MaximumUserAglFeet)
{
    public bool IsValid =>
        Positive(MaximumWeatherAgeSeconds, 6)
        && Positive(MaximumUserTelemetryAgeSeconds, 6)
        && NonNegative(MaximumSampleToUserDistanceMeters, 2000)
        && Positive(MaximumAirportReferenceDistanceMeters, 10000)
        && NonNegative(MaximumUserAglFeet, 200);

    private static bool Positive(double value, double maximum) =>
        double.IsFinite(value) && value > 0 && value <= maximum;

    private static bool NonNegative(double value, double maximum) =>
        double.IsFinite(value) && value >= 0 && value <= maximum;
}

/// <summary>
/// A local ambient SimVar sample is not METAR, RVR, cloud base or an
/// operational weather clearance state.
/// </summary>
public enum AirportAmbientWeatherStatus
{
    Unknown,
    LocalAmbientSampleAvailable
}

public enum AirportAmbientWeatherReason
{
    PolicyInvalid,
    FacilityUnavailableOrStale,
    FacilityEvidenceMismatch,
    AirportFacilityDataIncomplete,
    UserTelemetryUnavailable,
    WeatherUnavailable,
    TelemetryBindingMismatch,
    WeatherTelemetrySequenceMismatch,
    UserTelemetryStale,
    WeatherSampleStale,
    UserNotOnAirportSurface,
    WeatherSampleInvalid,
    WeatherSampleTimeMisaligned,
    WeatherSampleNotCoLocatedWithUser,
    WeatherSampleNotLocalToAirport,
    LocalAmbientSampleAvailable
}

public sealed record AirportAmbientWeatherAssessment(
    AirportAmbientWeatherStatus Status,
    AirportAmbientWeatherReason Reason,
    string? AirportRecordId,
    string? AirportIcao,
    double? DistanceFromSampleToUserMeters,
    double? DistanceFromSampleToAirportReferenceMeters,
    double? SampleAgeSeconds,
    BridgeWeatherObservation? Observation);

/// <summary>
/// Qualifies raw ambient SimVars as a nearby ground-level airport observation.
/// MSFS 2024's ambient weather SimVars are calculated at the user aircraft
/// position; this evaluator does not request weather at arbitrary coordinates.
/// It never creates WeatherOperationalStatus.WithinLimits.
/// </summary>
public sealed class AirportAmbientWeatherEvaluator
{
    private const double EarthRadiusMeters = 6_371_008.8;
    private const double DegreesToRadians = Math.PI / 180.0;

    private sealed record UserSample(
        double Latitude,
        double Longitude,
        double AglFeet,
        bool OnGround,
        double ElapsedSeconds);

    public AirportAmbientWeatherAssessment Evaluate(
        LiveAirportFacilityReceiver? facilityReceiver,
        LiveAirportEvidence? currentEvidence,
        BridgeTelemetryObservation? userTelemetry,
        BridgeWeatherObservation? weather,
        AirportAmbientWeatherPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (!policy.IsValid)
            return Unknown(AirportAmbientWeatherReason.PolicyInvalid);

        if (facilityReceiver is null || currentEvidence is null)
            return Unknown(AirportAmbientWeatherReason.FacilityUnavailableOrStale);

        var facility = facilityReceiver.Current(currentEvidence);
        if (facility is null)
            return Unknown(AirportAmbientWeatherReason.FacilityUnavailableOrStale);

        if (currentEvidence.ProcessInstance == Guid.Empty
            || string.IsNullOrWhiteSpace(currentEvidence.AirportRecordId)
            || facility.Evidence != currentEvidence
            || facility.Generation == 0
            || string.IsNullOrWhiteSpace(facility.Icao)
            || string.IsNullOrWhiteSpace(facility.Region))
            return Unknown(AirportAmbientWeatherReason.FacilityEvidenceMismatch);

        if (userTelemetry is null)
            return Unknown(AirportAmbientWeatherReason.UserTelemetryUnavailable);
        if (weather is null)
            return Unknown(AirportAmbientWeatherReason.WeatherUnavailable);

        if (userTelemetry.ProcessInstance != currentEvidence.ProcessInstance
            || weather.ProcessInstance != currentEvidence.ProcessInstance
            || userTelemetry.Generation != facility.Generation
            || weather.Generation != facility.Generation)
            return Unknown(AirportAmbientWeatherReason.TelemetryBindingMismatch);

        if (weather.Sequence != userTelemetry.Sequence)
            return Unknown(AirportAmbientWeatherReason.WeatherTelemetrySequenceMismatch);

        if (!double.IsFinite(userTelemetry.CurrentAgeSeconds)
            || userTelemetry.CurrentAgeSeconds < 0
            || userTelemetry.CurrentAgeSeconds > policy.MaximumUserTelemetryAgeSeconds)
            return Unknown(AirportAmbientWeatherReason.UserTelemetryStale);

        if (!double.IsFinite(weather.CurrentAgeSeconds)
            || weather.CurrentAgeSeconds < 0
            || weather.CurrentAgeSeconds > policy.MaximumWeatherAgeSeconds
            || !double.IsFinite(weather.SampleAgeSecondsAtReceipt)
            || weather.SampleAgeSecondsAtReceipt < 0
            || weather.SampleAgeSecondsAtReceipt > policy.MaximumWeatherAgeSeconds)
            return Unknown(AirportAmbientWeatherReason.WeatherSampleStale);

        if (!TryReadUser(userTelemetry, out var user))
            return Unknown(AirportAmbientWeatherReason.UserTelemetryUnavailable);

        if (!user.OnGround || user.AglFeet > policy.MaximumUserAglFeet)
            return Unknown(AirportAmbientWeatherReason.UserNotOnAirportSurface);

        if (!ValidWeather(weather))
            return Unknown(AirportAmbientWeatherReason.WeatherSampleInvalid);

        var elapsedAge = user.ElapsedSeconds - weather.SampleElapsedSeconds;
        if (!double.IsFinite(weather.SampleElapsedSeconds)
            || weather.SampleElapsedSeconds < 0
            || !double.IsFinite(elapsedAge)
            || elapsedAge < -0.25
            || elapsedAge > policy.MaximumWeatherAgeSeconds
            || Math.Abs(elapsedAge - weather.SampleAgeSecondsAtReceipt) > 0.25)
            return Unknown(AirportAmbientWeatherReason.WeatherSampleTimeMisaligned);

        var userDistance = DistanceMeters(
            weather.SampleLatitude, weather.SampleLongitude, user.Latitude, user.Longitude);
        if (!double.IsFinite(userDistance)
            || userDistance > policy.MaximumSampleToUserDistanceMeters)
            return Unknown(AirportAmbientWeatherReason.WeatherSampleNotCoLocatedWithUser);

        if (!TryReadAirportReference(facility, out var airportLatitude, out var airportLongitude))
            return Unknown(AirportAmbientWeatherReason.AirportFacilityDataIncomplete);

        var airportDistance = DistanceMeters(
            weather.SampleLatitude, weather.SampleLongitude, airportLatitude, airportLongitude);
        if (!double.IsFinite(airportDistance)
            || airportDistance > policy.MaximumAirportReferenceDistanceMeters)
            return Unknown(AirportAmbientWeatherReason.WeatherSampleNotLocalToAirport);

        return new AirportAmbientWeatherAssessment(
            AirportAmbientWeatherStatus.LocalAmbientSampleAvailable,
            AirportAmbientWeatherReason.LocalAmbientSampleAvailable,
            currentEvidence.AirportRecordId,
            facility.Icao,
            userDistance,
            airportDistance,
            weather.CurrentAgeSeconds,
            weather);
    }

    private static bool TryReadUser(
        BridgeTelemetryObservation observation,
        out UserSample sample)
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
                || !TryDouble(root, "aglFt", out var agl) || agl is < -2000 or > 100000
                || !TryBoolean(root, "onGround", out var onGround))
                return false;

            sample = new UserSample(latitude, longitude, agl, onGround, elapsed);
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

    private static bool TryReadAirportReference(
        LiveAirportFacilityBatch facility,
        out double latitude,
        out double longitude)
    {
        latitude = 0;
        longitude = 0;
        JsonElement? root = null;
        foreach (var row in facility.Rows)
        {
            if (row.ValueKind != JsonValueKind.Object
                || !TryString(row, "kind", out var kind))
                return false;
            if (kind != "airport") continue;
            if (root is not null) return false;
            root = row;
        }

        return root is not null
            && TryString(root.Value, "reportedIcao", out var reportedIcao)
            && string.Equals(reportedIcao, facility.Icao, StringComparison.OrdinalIgnoreCase)
            && TryString(root.Value, "region", out var region)
            && string.Equals(region, facility.Region, StringComparison.OrdinalIgnoreCase)
            && TryDouble(root.Value, "lat", out latitude)
            && latitude is >= -90 and <= 90
            && TryDouble(root.Value, "lon", out longitude)
            && longitude is >= -180 and <= 180;
    }

    private static bool ValidWeather(BridgeWeatherObservation weather)
    {
        static bool Optional(double? value, double minimum, double maximum) =>
            value is null || (double.IsFinite(value.Value)
                && value.Value >= minimum && value.Value <= maximum);

        var hasAmbientValue = weather.AmbientPressureHpa is not null
            || weather.AmbientWindVelocityKnots is not null
            || weather.AmbientWindDirectionDegreesTrue is not null
            || weather.AmbientVisibilityMeters is not null
            || weather.AmbientTemperatureCelsius is not null
            || weather.AmbientPrecipitationRateMm is not null
            || weather.AmbientPrecipitationStateMask is not null;

        return double.IsFinite(weather.SampleLatitude)
            && weather.SampleLatitude is >= -90 and <= 90
            && double.IsFinite(weather.SampleLongitude)
            && weather.SampleLongitude is >= -180 and <= 180
            && Optional(weather.PressureAltitudeFt, -2000, 100000)
            && Optional(weather.BarometerHpa, 800, 1100)
            && Optional(weather.AmbientPressureHpa, 100, 1100)
            && Optional(weather.AmbientWindVelocityKnots, 0, 400)
            && Optional(weather.AmbientWindDirectionDegreesTrue, 0, 360)
            && Optional(weather.AmbientVisibilityMeters, 0, 100000)
            && Optional(weather.AmbientTemperatureCelsius, -100, 80)
            && Optional(weather.AmbientPrecipitationRateMm, 0, 1000)
            && (weather.AmbientPrecipitationStateMask is null
                or 2 or 4 or 8 or 12)
            && hasAmbientValue;
    }

    private static double DistanceMeters(
        double latitudeA, double longitudeA, double latitudeB, double longitudeB)
    {
        var latA = latitudeA * DegreesToRadians;
        var latB = latitudeB * DegreesToRadians;
        var deltaLat = latB - latA;
        var deltaLon = (longitudeB - longitudeA) * DegreesToRadians;
        if (deltaLon > Math.PI) deltaLon -= 2 * Math.PI;
        if (deltaLon < -Math.PI) deltaLon += 2 * Math.PI;
        var halfLat = Math.Sin(deltaLat / 2);
        var halfLon = Math.Sin(deltaLon / 2);
        var haversine = halfLat * halfLat
            + Math.Cos(latA) * Math.Cos(latB) * halfLon * halfLon;
        var angle = 2 * Math.Atan2(
            Math.Sqrt(Math.Clamp(haversine, 0, 1)),
            Math.Sqrt(Math.Clamp(1 - haversine, 0, 1)));
        return EarthRadiusMeters * angle;
    }

    private static bool TryString(JsonElement root, string name, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(name, out var property)
            || property.ValueKind != JsonValueKind.String)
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

    private static bool TryBoolean(JsonElement root, string name, out bool value)
    {
        value = false;
        if (!root.TryGetProperty(name, out var property))
            return false;
        if (property.ValueKind == JsonValueKind.True) { value = true; return true; }
        if (property.ValueKind == JsonValueKind.False) { value = false; return true; }
        return false;
    }

    private static AirportAmbientWeatherAssessment Unknown(AirportAmbientWeatherReason reason) =>
        new(AirportAmbientWeatherStatus.Unknown, reason, null, null, null, null, null, null);
}
