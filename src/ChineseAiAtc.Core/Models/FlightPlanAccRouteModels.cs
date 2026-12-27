namespace ChineseAiAtc.Core.Models;

/// <summary>
/// R17.04: one flight-plan waypoint with caller-supplied trusted city
/// attribution and/or coordinates. Attribution without a source is not
/// trusted; coordinates alone never invent a city — they only resolve
/// against caller-supplied city anchors.
/// </summary>
public sealed record RouteWaypointClaim(
    string FixId,
    string? CityId,
    double? Latitude,
    double? Longitude,
    string? AttributionSource);

/// <summary>Caller-supplied trusted city anchor for coordinate resolution.</summary>
public sealed record CityAccAnchor(
    string CityId,
    double Latitude,
    double Longitude,
    double RadiusKm);

/// <summary>One responsible ACC sector in the resolved enroute chain.</summary>
public sealed record ResolvedAccSectorLeg(
    int LegIndex,
    string FromFixId,
    string ToFixId,
    string CityId,
    string CityName,
    string SectorId,
    string SectorName,
    decimal FrequencyMHz)
{
    /// <summary>True when a multi-sector city used its deterministic primary sector.</summary>
    public bool UsedDefaultPrimarySector { get; init; }

    /// <summary>How the responsible sector was selected (explicit claim or default primary).</summary>
    public string? SelectionBasis { get; init; }
}
