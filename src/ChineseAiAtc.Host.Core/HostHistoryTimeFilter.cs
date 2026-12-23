using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Parses the Host history window's UTC start/end filter text and builds the
/// existing Core search query (R01.09). Blank means unbounded. Parsing never
/// touches history files; invalid input yields an error message only.
/// Accepted formats: yyyy-MM-dd, yyyy-MM-dd HH:mm, yyyy-MM-dd HH:mm:ss
/// (space or 'T' separator, optional trailing 'Z'). A date-only end means
/// the whole UTC day, matching the query's inclusive ToUtc.
/// </summary>
public static class HostHistoryTimeFilter
{
    private static readonly string[] Formats =
    [
        "yyyy-MM-dd",
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd'T'HH:mm",
        "yyyy-MM-dd'T'HH:mm:ss"
    ];

    public static bool TryParseUtcRange(
        string? fromText,
        string? toText,
        out DateTimeOffset? fromUtc,
        out DateTimeOffset? toUtc,
        out string? error)
    {
        fromUtc = null;
        toUtc = null;
        error = null;

        if (!TryParseOne(fromText, isEnd: false, out fromUtc))
        {
            error = "开始时间 (UTC) 格式无效，请使用 yyyy-MM-dd 或 yyyy-MM-dd HH:mm:ss，留空表示不限。";
            return false;
        }
        if (!TryParseOne(toText, isEnd: true, out toUtc))
        {
            error = "结束时间 (UTC) 格式无效，请使用 yyyy-MM-dd 或 yyyy-MM-dd HH:mm:ss，留空表示不限。";
            return false;
        }
        if (fromUtc is { } from && toUtc is { } to && from > to)
        {
            error = "开始时间 (UTC) 不能晚于结束时间 (UTC)。";
            return false;
        }
        return true;
    }

    /// <summary>
    /// Builds a call-history query combining session, callsign, text, station
    /// and UTC range filters. Returns false with an error for invalid times.
    /// </summary>
    public static bool TryBuildQuery(
        string? sessionId,
        string? callsign,
        string? text,
        AtcStation? controllerStation,
        string? fromText,
        string? toText,
        out AtcCallHistorySearchQuery? query,
        out string? error,
        int maxResults = 500)
    {
        query = null;
        if (!TryParseUtcRange(fromText, toText, out var fromUtc, out var toUtc, out error))
            return false;

        query = new AtcCallHistorySearchQuery
        {
            SessionId = TrimOrNull(sessionId),
            Callsign = TrimOrNull(callsign),
            Text = TrimOrNull(text),
            ControllerStation = controllerStation,
            FromUtc = fromUtc,
            ToUtc = toUtc,
            MaxResults = maxResults
        };
        return true;
    }

    private static bool TryParseOne(
        string? text, bool isEnd, out DateTimeOffset? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;

        var trimmed = text.Trim();
        if (trimmed.EndsWith('Z') || trimmed.EndsWith('z'))
            trimmed = trimmed[..^1].TrimEnd();
        if (!DateTime.TryParseExact(
                trimmed, Formats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed))
            return false;

        var utc = new DateTimeOffset(
            DateTime.SpecifyKind(parsed, DateTimeKind.Utc));
        // Date-only end covers the whole UTC day (ToUtc is inclusive).
        if (isEnd && trimmed.Length == 10)
            utc = utc.AddDays(1).AddTicks(-1);
        value = utc;
        return true;
    }

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
