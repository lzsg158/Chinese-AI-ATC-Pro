using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Assembles the ownship radar target / flight strip from observations
/// (R04.01 offline). Updates are throttled, out-of-order or invalid
/// observations are rejected, missing fields stay missing, and freshness
/// degrades Fresh → Aging → Stale with age. Pure and clock-injected.
/// </summary>
public sealed class OwnshipFlightStripAssembler
{
    private readonly OwnshipFlightStripOptions options;
    private OwnshipObservation? lastAccepted;

    public OwnshipFlightStripAssembler(OwnshipFlightStripOptions? options = null)
    {
        this.options = options ?? new OwnshipFlightStripOptions();
        if (this.options.MinUpdateInterval < TimeSpan.Zero
            || this.options.AgingAfter <= TimeSpan.Zero
            || this.options.StaleAfter <= this.options.AgingAfter)
            throw new ArgumentException("Invalid ownship strip timing options.", nameof(options));
    }

    /// <summary>Returns true when the observation was accepted.</summary>
    public bool TryUpdate(OwnshipObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        if (observation.ObservedAtUtc.Offset != TimeSpan.Zero)
            return false;
        if (lastAccepted is not null)
        {
            if (observation.ObservedAtUtc <= lastAccepted.ObservedAtUtc)
                return false; // out of order / duplicate
            if (observation.ObservedAtUtc - lastAccepted.ObservedAtUtc
                < options.MinUpdateInterval)
                return false; // throttled
        }
        lastAccepted = observation;
        return true;
    }

    public OwnshipFlightStrip Build(DateTimeOffset nowUtc)
    {
        if (nowUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Timestamp must be UTC.", nameof(nowUtc));
        if (lastAccepted is null)
        {
            return new OwnshipFlightStrip
            {
                MissingFields = ["callsign", "position", "altitude", "groundSpeed", "heading", "flightPhase"]
            };
        }

        var observation = lastAccepted;
        var issues = new List<string>();
        var missing = new List<string>();

        string? callsign = string.IsNullOrWhiteSpace(observation.Callsign)
            ? null : observation.Callsign.Trim();
        if (callsign is null) missing.Add("callsign");

        double? latitude = Valid(observation.Latitude, -90, 90, "latitude", issues, missing);
        double? longitude = Valid(observation.Longitude, -180, 180, "longitude", issues, missing);
        if (latitude is null || longitude is null)
        {
            latitude = null;
            longitude = null;
            if (!missing.Contains("position")) missing.Add("position");
        }
        double? altitude = Valid(observation.AltitudeFeet, -2000, 60000, "altitude", issues, missing);
        double? groundSpeed = Valid(observation.GroundSpeedKnots, 0, 1200, "groundSpeed", issues, missing);
        double? heading = observation.HeadingDegrees is { } rawHeading
            && double.IsFinite(rawHeading)
            ? ((rawHeading % 360) + 360) % 360
            : null;
        if (heading is null)
        {
            missing.Add("heading");
            if (observation.HeadingDegrees is not null) issues.Add("INVALID_HEADING");
        }

        string? phase = string.IsNullOrWhiteSpace(observation.FlightPhase)
            ? null : observation.FlightPhase.Trim();
        if (phase is null) missing.Add("flightPhase");

        var age = nowUtc - observation.ObservedAtUtc;
        var freshness = age < TimeSpan.Zero
            ? OwnshipStripFreshness.Stale
            : age <= options.AgingAfter ? OwnshipStripFreshness.Fresh
            : age <= options.StaleAfter ? OwnshipStripFreshness.Aging
            : OwnshipStripFreshness.Stale;
        if (age < TimeSpan.Zero) issues.Add("OBSERVATION_IN_FUTURE");

        return new OwnshipFlightStrip
        {
            Callsign = callsign,
            Latitude = latitude,
            Longitude = longitude,
            AltitudeFeet = altitude,
            GroundSpeedKnots = groundSpeed,
            HeadingDegrees = heading,
            FlightPhase = phase,
            ObservedAtUtc = observation.ObservedAtUtc,
            Freshness = freshness,
            MissingFields = missing,
            Issues = issues
        };
    }

    private static double? Valid(
        double? value, double min, double max,
        string field, List<string> issues, List<string> missing)
    {
        if (value is null)
        {
            missing.Add(field);
            return null;
        }
        if (!double.IsFinite(value.Value) || value.Value < min || value.Value > max)
        {
            missing.Add(field);
            issues.Add($"INVALID_{field.ToUpperInvariant()}");
            return null;
        }
        return value;
    }
}
