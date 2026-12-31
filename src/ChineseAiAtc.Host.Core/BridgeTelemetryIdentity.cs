using System.Text.Json;
using ChineseAiAtc.Core.Services;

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
    /// <summary>Match the same aircraft identity, including simulator registrations
    /// (e.g. N7378B), without claiming that they are airline aliases. Never accept
    /// two different registrations or missing/unknown callsigns.</summary>
    public static bool CallsignsMatch(string? observed, string? session)
    {
        if (AirlineCallsignCatalog.TryNormalizeCallsign(observed, out var actual)
            && AirlineCallsignCatalog.TryNormalizeCallsign(session, out var expected))
            return string.Equals(actual, expected, StringComparison.Ordinal);
        static bool IsRegistration(string? value) => value is { Length: >= 2 and <= 16 }
            && value.All(c => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9')
            && value.Any(c => c is >= '0' and <= '9')
            && value.Any(c => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z');
        observed = observed?.Trim();
        session = session?.Trim();
        return IsRegistration(observed) && IsRegistration(session)
            && string.Equals(observed, session, StringComparison.OrdinalIgnoreCase);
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
