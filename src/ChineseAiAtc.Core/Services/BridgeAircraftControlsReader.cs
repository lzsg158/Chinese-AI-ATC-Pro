using System.Text.Json;

namespace ChineseAiAtc.Core.Services;

/// <summary>Read-only observations from independent simulator capability probes.
/// A returned flag/handle is not a command capability or a verified custom-aircraft API.</summary>
public sealed record BridgeAircraftControlObservation(bool? AutopilotAvailable = null,
    bool? AutopilotMaster = null, bool? FlapsAvailable = null, int? FlapsHandleIndex = null,
    bool? GearRetractable = null, double? GearHandleFraction = null, double? IndicatedAirspeedKnots = null);

public static class BridgeAircraftControlsReader
{
    public static BridgeAircraftControlObservation Read(BridgeTelemetryObservation? telemetry)
    {
        if (telemetry is null || telemetry.ProcessInstance == Guid.Empty
            || telemetry.Generation == 0 || telemetry.Sequence == 0
            || telemetry.CurrentAgeSeconds is not (>= 0 and <= 2)
            || string.IsNullOrEmpty(telemetry.Json) || telemetry.Json.Length > 65536) return new();
        try
        {
            using var document = JsonDocument.Parse(telemetry.Json, new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || root.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()
                    != root.EnumerateObject().Count()
                || !root.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String || type.GetString() != "telemetry"
                || !root.TryGetProperty("source", out var source) || source.ValueKind != JsonValueKind.String || source.GetString() != "MSFS2024_SIMCONNECT"
                || !root.TryGetProperty("generation", out var generation) || generation.ValueKind != JsonValueKind.Number
                || !generation.TryGetUInt64(out var g) || g != telemetry.Generation
                || !root.TryGetProperty("seq", out var sequence) || sequence.ValueKind != JsonValueKind.Number
                || !sequence.TryGetUInt64(out var s) || s != telemetry.Sequence
                || !root.TryGetProperty("paused", out var paused) || paused.ValueKind != JsonValueKind.False
                || !root.TryGetProperty("flightSequence", out var flight) || flight.ValueKind != JsonValueKind.Number
                || !flight.TryGetUInt64(out var flightSequence) || flightSequence == 0
                || !BridgeAircraftIdentityReader.Read(telemetry).IsAvailable)
                return new();

            bool? Bool(string name) => root.TryGetProperty(name, out var v) ? v.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null
            } : null;
            double? Number(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
                && v.TryGetDouble(out var number) && double.IsFinite(number) ? number : null;
            bool Fresh(string name) => Number(name) is { } age && age >= 0 && age + telemetry.CurrentAgeSeconds <= 2;

            var ap = Fresh("apAgeSeconds") ? Bool("apAvailable") : null;
            var master = ap == true ? Bool("apMaster") : null;
            if (ap == true && master is null) ap = null;
            var flap = Fresh("flapsAgeSeconds") ? Bool("flapsAvailable") : null;
            var flapNumber = Number("flapsHandleIndex");
            int? index = flap == true && flapNumber is { } n && n is >= 0 and <= 64
                && Math.Truncate(n) == n ? (int)n : null;
            if (flap == true && index is null) flap = null;
            var gear = Fresh("gearAgeSeconds") ? Bool("gearRetractable") : null;
            var gearNumber = Number("gearHandleFraction");
            double? fraction = gear == true && gearNumber is >= 0 and <= 1 ? gearNumber : null;
            if (gear == true && fraction is null) gear = null;
            var ias = Fresh("iasAgeSeconds") && Bool("iasAvailable") == true ? Number("iasKt") : null;
            return new(ap, master, flap, index, gear, fraction, ias is >= 0 and <= 1500 ? ias : null);
        }
        catch (JsonException) { return new(); }
    }
}
