namespace ChineseAiAtc.Core.Models;

/// <summary>区调席位命名候选机场（含最长跑道长度，用于 LocalTC 思路的席位命名）。</summary>
public sealed record CenterNamedAirport
{
    public string Icao { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double LongestRunwayMeters { get; init; }
}

/// <summary>区调席位显示名建议。</summary>
public sealed record CenterSectorName
{
    public string SuggestedName { get; init; } = string.Empty;
    public string? AirportIcao { get; init; }
    public double? DistanceNm { get; init; }
}
