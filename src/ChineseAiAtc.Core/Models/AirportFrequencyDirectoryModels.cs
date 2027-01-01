namespace ChineseAiAtc.Core.Models;

/// <summary>机场频率条目（来自 OurAirports CSV 或调用方提供的模拟器条目）。</summary>
public sealed record AirportFrequencyEntry
{
    public string Id { get; init; } = string.Empty;
    public string AirportIdent { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public double FrequencyMHz { get; init; }
    public string Label { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public bool Synthetic { get; init; }
}

/// <summary>机场位置与基础信息。</summary>
public sealed record AirportPosition
{
    public string Ident { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public string IsoCountry { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string ScheduledService { get; init; } = string.Empty;
}

/// <summary>跑道端及其磁/真航向。</summary>
public sealed record AirportRunwayEnd
{
    public string AirportIdent { get; init; } = string.Empty;
    public string Ident { get; init; } = string.Empty;
    public double HeadingDegrees { get; init; }
}

/// <summary>附近机场（带频率），距离单位为海里。</summary>
public sealed record NearbyAirport
{
    public string Ident { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double DistanceNm { get; init; }
    public IReadOnlyList<AirportFrequencyEntry> Frequencies { get; init; } =
        Array.Empty<AirportFrequencyEntry>();
}
