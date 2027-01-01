namespace ChineseAiAtc.Core.Models;

/// <summary>当前位置对应的机位/滑行道（移植自 StormATC TaxiSurfacePosition，MIT）。</summary>
public sealed record TaxiSurfacePosition
{
    public static TaxiSurfacePosition NotFound { get; } = new() { Found = false };
    public bool Found { get; init; }
    public string? StandName { get; init; }
    public string? TaxiwayName { get; init; }
    public string? NearestNodeName { get; init; }
    public double OffsetMeters { get; init; }
}

public enum TaxiTurnDirection
{
    Straight = 0,
    Left,
    Right
}

/// <summary>路口指示牌提示。</summary>
public sealed record TaxiwaySignCue
{
    public string TaxiwayName { get; init; } = string.Empty;
    public TaxiTurnDirection Direction { get; init; }
    public bool IsClearedRoute { get; init; }
}

/// <summary>沿一条确定性滑行路线的实时进度（移植自 StormATC TaxiRouteProgress，MIT）。</summary>
public sealed record TaxiRouteProgress
{
    public static TaxiRouteProgress NotFound { get; } = new()
    {
        Found = false,
        SurfacePosition = TaxiSurfacePosition.NotFound
    };

    public bool Found { get; init; }
    public bool IsOnRoute { get; init; }
    public bool IsAtDestination { get; init; }
    public bool IsApproachingHoldShort { get; init; }
    public TaxiSurfacePosition SurfacePosition { get; init; } = TaxiSurfacePosition.NotFound;
    public string? CurrentTaxiway { get; init; }
    public string? NextTaxiway { get; init; }
    public TaxiTurnDirection? NextTurn { get; init; }
    public double DistanceToNextInstructionMeters { get; init; }
    public double RemainingDistanceMeters { get; init; }
    public IReadOnlyList<TaxiwaySignCue> JunctionSignCues { get; init; } = Array.Empty<TaxiwaySignCue>();
}
