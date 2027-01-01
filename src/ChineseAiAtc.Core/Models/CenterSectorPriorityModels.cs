namespace ChineseAiAtc.Core.Models;

/// <summary>区调扇区数据来源，数值越大优先级越高（飞行员扇区表 > VatGlasses > FAA NASR > FIR > 机场借用 > 自造）。</summary>
public enum CenterSectorSource
{
    Invented = 0,
    AirportBorrowed = 1,
    Fir = 2,
    FaaNasr = 3,
    VatGlasses = 4,
    PilotSectors = 5
}

/// <summary>某一数据来源提供的一层扇区。</summary>
public sealed record CenterSectorSourceLayer
{
    public CenterSectorSource Source { get; init; }
    public string Label { get; init; } = string.Empty;
    public IReadOnlyList<CenterSector> Sectors { get; init; } = Array.Empty<CenterSector>();
}

/// <summary>按来源优先级选出的扇区。</summary>
public sealed record CenterSectorSourceMatch
{
    public CenterSector Sector { get; init; } = new();
    public CenterSectorSource Source { get; init; }
    public string Label { get; init; } = string.Empty;
}
