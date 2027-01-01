using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Parses one Bridge user-telemetry payload into an aircraft snapshot for
/// R01.04 phase inference. Required motion fields must be present, finite
/// and in range; missing, malformed, out-of-range or paused samples are
/// rejected instead of being filled with defaults. Only the live observation overload may consume the independently sampled
/// IAS. Missing IAS stays null, never filled from ground speed.
/// </summary>
public static class BridgeTelemetrySnapshotParser
{
    public static bool TryParseLive(BridgeTelemetryObservation telemetry, string callsign,
        DateTimeOffset timestamp, out AircraftSnapshot snapshot, out double? heightAboveGroundFeet)
    {
        if (!TryParse(telemetry.Json, callsign, timestamp, out snapshot, out heightAboveGroundFeet))
            return false;
        snapshot = snapshot with { IndicatedAirspeedKnots = BridgeAircraftControlsReader.Read(telemetry).IndicatedAirspeedKnots };
        return true;
    }

    public static bool TryParse(
        string? telemetryJson,
        string callsign,
        DateTimeOffset timestamp,
        out AircraftSnapshot snapshot,
        out double? heightAboveGroundFeet)
    {
        snapshot = new AircraftSnapshot();
        heightAboveGroundFeet = null;
        if (string.IsNullOrWhiteSpace(telemetryJson)
            || string.IsNullOrWhiteSpace(callsign))
            return false;

        try
        {
            using var document = JsonDocument.Parse(
                telemetryJson, new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;

            if (root.TryGetProperty("paused", out var paused)
                && paused.ValueKind == JsonValueKind.True)
                return false;

            var latitude = Number(root, "lat", -90, 90);
            var longitude = Number(root, "lon", -180, 180);
            var altitude = Number(root, "altitudeFt", -2000, 100000);
            var groundSpeed = Number(root, "groundSpeedKt", 0, 1500);
            var verticalSpeed = Number(root, "verticalFpm", -30000, 30000);
            var heading = Number(root, "headingDeg", 0, 360);
            if (latitude is null || longitude is null || altitude is null
                || groundSpeed is null || verticalSpeed is null || heading is null
                || !root.TryGetProperty("onGround", out var onGround)
                || onGround.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return false;

            heightAboveGroundFeet = Number(root, "aglFt", -2000, 100000);
            snapshot = new AircraftSnapshot
            {
                Callsign = callsign.Trim(),
                Latitude = latitude.Value,
                Longitude = longitude.Value,
                AltitudeFeet = altitude.Value,
                IndicatedAirspeedKnots = null, // Raw JSON alone cannot establish fresh IAS.
                GroundSpeedKnots = groundSpeed.Value,
                HeadingDegrees = heading.Value,
                VerticalSpeedFpm = verticalSpeed.Value,
                IsOnGround = onGround.ValueKind == JsonValueKind.True,
                Timestamp = timestamp
            };
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static double? Number(
        JsonElement root, string name, double minimum, double maximum)
    {
        if (!root.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetDouble(out var number)
            || !double.IsFinite(number)
            || number < minimum || number > maximum)
            return null;

        return number;
    }
}
