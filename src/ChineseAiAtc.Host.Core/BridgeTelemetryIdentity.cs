using System.Text.Json;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Extracts the bounded, ASCII user callsign from a Bridge telemetry payload.
/// Missing, malformed or unsafe values are rejected instead of being guessed.
/// </summary>
public static class BridgeTelemetryIdentity
{
    public static bool TryReadCallsign(string? telemetryJson, out string callsign)
    {
        callsign = string.Empty;
        if (string.IsNullOrWhiteSpace(telemetryJson))
            return false;

        try
        {
            using var document = JsonDocument.Parse(telemetryJson, new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("callsign", out var value)
                || value.ValueKind != JsonValueKind.String)
                return false;

            var candidate = value.GetString()?.Trim() ?? string.Empty;
            if (candidate.Length is 0 or > 32
                || string.Equals(candidate, "未知呼号", StringComparison.Ordinal)
                || !candidate.All(character => character is >= ' ' and <= '~'))
                return false;

            callsign = candidate;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
    /// <summary>
    /// Reads the Bridge flight identity sequence. The field is required for simulator-backed
    /// session tracking; a missing, zero or malformed value is rejected.
    /// </summary>
    public static bool TryReadFlightSequence(string? telemetryJson, out ulong flightSequence)
    {
        flightSequence = 0;
        if (string.IsNullOrWhiteSpace(telemetryJson))
            return false;

        try
        {
            using var document = JsonDocument.Parse(telemetryJson, new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("flightSequence", out var value)
                || value.ValueKind != JsonValueKind.Number
                || !value.TryGetUInt64(out var sequence)
                || sequence == 0)
                return false;

            flightSequence = sequence;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
