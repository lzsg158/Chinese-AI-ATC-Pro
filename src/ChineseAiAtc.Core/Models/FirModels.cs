namespace ChineseAiAtc.Core.Models;

/// <summary>飞行情报区（FIR）简化资料：多边形为示意范围，不是官方边界。</summary>
public sealed record FirInfo
{
    public string Code { get; init; } = string.Empty;
    public string NameZh { get; init; } = string.Empty;
    public string NameEn { get; init; } = string.Empty;
    public IReadOnlyList<CenterGeoPoint> Polygon { get; init; } = Array.Empty<CenterGeoPoint>();
    public double CenterFrequencyMHz { get; init; }
    public IReadOnlyList<string> Languages { get; init; } = Array.Empty<string>();
    public bool Verified { get; init; }
}
