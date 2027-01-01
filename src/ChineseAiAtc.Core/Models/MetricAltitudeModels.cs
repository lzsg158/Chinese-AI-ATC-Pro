namespace ChineseAiAtc.Core.Models;

/// <summary>解析后的高度值，对应 OpenFrequency china_airspace.AltitudeValue（MIT）。</summary>
public sealed record MetricAltitude(int? Metres, int? Feet, bool IsMetric, string Raw)
{
    public string ToCaacString() => Metres is int metres ? $"M{metres / 10}" : Raw;
    public string ToFullMetresString() => Metres is int metres ? $"{metres}米" : Raw;
}

public sealed record RvsmLevel(int Metres, int Feet, string CaacString, string FlightLevel);
