using System.Text;
using System.Text.Json;

namespace ChineseAiAtc.Core.Services;

public sealed record CoherentMetarPayload(
    Guid RequestId,
    string AirportIdent,
    string RawReport,
    MetarObservation Observation);

/// <summary>
/// Validates the versioned JSON envelope received through MSFS 2024 SimConnect
/// CommBus. It validates syntax and station identity, not sender authenticity
/// or operational weather fitness.
/// </summary>
public static class CoherentMetarMessageParser
{
    public const int SchemaVersion = 1;
    public const int MaximumPayloadBytes = 1024;
    public const int MaximumRawReportLength = 512;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static bool TryParse(string? payload, out CoherentMetarPayload? result, out string reason)
    {
        result = null;
        reason = "invalid_payload";
        if (string.IsNullOrWhiteSpace(payload))
        {
            reason = "payload_size_invalid";
            return false;
        }

        try
        {
            if (StrictUtf8.GetByteCount(payload) > MaximumPayloadBytes)
            {
                reason = "payload_size_invalid";
                return false;
            }

            using var document = JsonDocument.Parse(payload,
                new JsonDocumentOptions { MaxDepth = 4, CommentHandling = JsonCommentHandling.Disallow });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                reason = "payload_not_object";
                return false;
            }

            JsonElement schemaVersion = default;
            JsonElement messageType = default;
            JsonElement requestId = default;
            JsonElement airportIdent = default;
            JsonElement rawReport = default;
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    reason = "duplicate_property";
                    return false;
                }
                switch (property.Name)
                {
                    case "schemaVersion": schemaVersion = property.Value; break;
                    case "messageType": messageType = property.Value; break;
                    case "requestId": requestId = property.Value; break;
                    case "airportIdent": airportIdent = property.Value; break;
                    case "rawReport": rawReport = property.Value; break;
                    default:
                        reason = "unknown_property";
                        return false;
                }
            }

            if (names.Count != 5
                || schemaVersion.ValueKind != JsonValueKind.Number
                || !schemaVersion.TryGetInt32(out var version)
                || version != SchemaVersion)
            {
                reason = "schema_version_invalid";
                return false;
            }

            if (messageType.ValueKind != JsonValueKind.String
                || messageType.GetString() != "metarReport")
            {
                reason = "message_type_invalid";
                return false;
            }

            if (requestId.ValueKind != JsonValueKind.String
                || !Guid.TryParseExact(requestId.GetString(), "D", out var parsedRequestId)
                || parsedRequestId == Guid.Empty)
            {
                reason = "request_id_invalid";
                return false;
            }

            if (airportIdent.ValueKind != JsonValueKind.String)
            {
                reason = "airport_ident_invalid";
                return false;
            }
            var parsedAirportIdent = airportIdent.GetString();
            if (parsedAirportIdent is null || parsedAirportIdent.Length != 4
                || parsedAirportIdent.Any(c => !char.IsAsciiLetterOrDigit(c) || c is >= 'a' and <= 'z'))
            {
                reason = "airport_ident_invalid";
                return false;
            }

            if (rawReport.ValueKind != JsonValueKind.String)
            {
                reason = "raw_report_invalid";
                return false;
            }
            var parsedRawReport = rawReport.GetString();
            if (string.IsNullOrWhiteSpace(parsedRawReport)
                || parsedRawReport.Length > MaximumRawReportLength
                || parsedRawReport.Any(c => c < ' ' || c > '~'))
            {
                reason = "raw_report_invalid";
                return false;
            }

            var parse = MetarReportParser.Parse(parsedRawReport);
            if (!parse.Success || parse.Observation is null)
            {
                reason = "metar_report_invalid";
                return false;
            }
            if (!string.Equals(parse.Observation.StationId, parsedAirportIdent, StringComparison.Ordinal))
            {
                reason = "station_airport_mismatch";
                return false;
            }

            result = new CoherentMetarPayload(
                parsedRequestId, parsedAirportIdent, parsedRawReport, parse.Observation);
            reason = "accepted";
            return true;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException
            or ArgumentException or FormatException)
        {
            reason = "payload_parse_failed";
            return false;
        }
    }
}
