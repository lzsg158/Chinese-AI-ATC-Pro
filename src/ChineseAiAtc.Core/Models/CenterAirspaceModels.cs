namespace ChineseAiAtc.Core.Models;

/// <summary>经纬度点（区调扇区几何用）。</summary>
public sealed record CenterGeoPoint
{
    public double Latitude { get; init; }
    public double Longitude { get; init; }
}

/// <summary>
/// 区调扇区：unitId + 自绘 rings + 高度带（floorM..ceilingM）。
/// 几何与编号为项目自绘，verified=false 时不对标官方边界。
/// </summary>
public sealed record CenterSector
{
    public string Id { get; init; } = string.Empty;
    public string UnitId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public double FrequencyMHz { get; init; }
    public double FloorM { get; init; }
    public double CeilingM { get; init; }
    public IReadOnlyList<IReadOnlyList<CenterGeoPoint>> Rings { get; init; } =
        Array.Empty<IReadOnlyList<CenterGeoPoint>>();
    public IReadOnlyList<CenterGeoPoint> HandoffPoints { get; init; } = Array.Empty<CenterGeoPoint>();
    public bool Verified { get; init; }
}

/// <summary>数据校验问题。</summary>
public sealed record CenterAirspaceValidationFinding
{
    public string Code { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? SectorId { get; init; }
}

/// <summary>区调进入/退出条件判定结果。</summary>
public sealed record CenterPhaseGateResult
{
    public bool ShouldContactCenter { get; init; }
    public bool ShouldExitCenter { get; init; }
    public string Reason { get; init; } = string.Empty;
}
