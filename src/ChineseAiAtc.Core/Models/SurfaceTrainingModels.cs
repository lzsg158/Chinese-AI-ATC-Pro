namespace ChineseAiAtc.Core.Models;

/// <summary>场面训练显示中的单条提示。</summary>
public sealed record SurfaceTrainingHint(string Kind, string Text, bool IsWarning);

/// <summary>场面训练/滑行 HUD 的展示模型（由 TaxiRouteProgress 推导）。</summary>
public sealed record SurfaceTrainingDisplay
{
    public bool RouteAvailable { get; init; }
    public bool OnRoute { get; init; }
    public bool AtDestination { get; init; }
    public bool ApproachingHoldShort { get; init; }
    public string? CurrentTaxiway { get; init; }
    public string? NextTaxiway { get; init; }
    public TaxiTurnDirection? NextTurn { get; init; }
    public double RemainingDistanceMeters { get; init; }
    public double DistanceToNextInstructionMeters { get; init; }
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<SurfaceTrainingHint> Hints { get; init; } = Array.Empty<SurfaceTrainingHint>();
}
