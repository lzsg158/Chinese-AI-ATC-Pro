using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>One typed label, not a resolved navigation ID. Via describes the inbound airway, if entered.</summary>
public sealed record ManualWaypoint(int Position, string Label, int Occurrence, string? Via);

/// <summary>
/// Immutable manual input preview. Catalogue membership only verifies an airport ID.
/// No fix, airway or claimed navigation version is trusted or promoted to RoutePlan.
/// </summary>
public sealed class ManualRouteDraft
{
    public string Source => "manual";
    public bool IsResolved => false;
    public string CatalogId { get; }
    public string CatalogVersion { get; }
    public string OriginAirportId { get; }
    public string DestinationAirportId { get; }
    public string ClaimedNavigationVersion { get; }
    public IReadOnlyList<ManualWaypoint> Waypoints { get; }

    private ManualRouteDraft(AirportCatalog catalog, string origin, string destination,
        string version, List<ManualWaypoint> points)
    {
        CatalogId = catalog.CatalogId;
        CatalogVersion = catalog.CatalogVersion;
        OriginAirportId = origin;
        DestinationAirportId = destination;
        ClaimedNavigationVersion = version;
        Waypoints = points.AsReadOnly();
    }

    // Explicit syntax: point [via:airway] point ... . Never trim, case-fold,
    // disambiguate or silently skip a token. Build locally or fail the entire draft.
    public static ManualRouteDraft Preview(AirportCatalog catalog, string origin,
        string destination, string claimedNavigationVersion, IReadOnlyList<string> tokens)
    {
        static bool Valid(string? text, bool version = false) =>
            text is { Length: >= 1 and <= 64 } && char.IsAsciiLetterOrDigit(text[0])
            && char.IsAsciiLetterOrDigit(text[^1])
            && text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' || (version && c == '.'));

        if (tokens is not { Count: >= 2 and <= 511 })
            throw new ArgumentException("请按顺序输入 2 至 256 个航点，航路使用 via:航路名。");
        if (!Valid(claimedNavigationVersion, version: true))
            throw new ArgumentException("请明确输入导航版本。");
        if (catalog?.AirportRecords == null || catalog.AirportRecords.Any(r => r == null)
            || !new AirportCatalogValidator().Validate(catalog).IsValid)
            throw new ArgumentException("机场目录无效。");
        if (!catalog.AirportRecords.Any(r => r.Id == origin)
            || !catalog.AirportRecords.Any(r => r.Id == destination))
            throw new ArgumentException("起降机场须使用当前目录的准确编号。");

        var points = new List<ManualWaypoint>();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        string? via = null;
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token is { Length: <= 68 } && token.StartsWith("via:", StringComparison.Ordinal))
            {
                if (points.Count == 0 || via != null || !Valid(token[4..]))
                    throw new ArgumentException($"第 {i + 1} 项的航路名或位置无效。");
                via = token[4..];
                continue;
            }
            if (!Valid(token) || points.Count == 256)
                throw new ArgumentException($"第 {i + 1} 项航点无效或超过 256 个航点。");
            if (points.Count > 0 && points[^1].Label == token)
                throw new ArgumentException($"第 {i + 1} 项与前一航点相同，请明确区分。");
            var occurrence = counts[token] = counts.GetValueOrDefault(token) + 1;
            points.Add(new(points.Count + 1, token, occurrence, via));
            via = null;
        }
        if (via != null) throw new ArgumentException("航路后还需输入航点。");
        return new(catalog, origin, destination, claimedNavigationVersion, points);
    }
}
