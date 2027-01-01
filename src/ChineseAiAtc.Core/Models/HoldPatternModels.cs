namespace ChineseAiAtc.Core.Models;

/// <summary>等待航线入口类型（FAA/ICAO 三种入口程序）。</summary>
public enum HoldEntryType
{
    Direct = 0,
    Parallel = 1,
    Teardrop = 2
}

public enum HoldTurnDirection
{
    Left = 0,
    Right = 1
}

/// <summary>等待航线参数（“按公布等待航线等待”式的标准化描述）。</summary>
public sealed record HoldingPatternSpec
{
    public string FixName { get; init; } = string.Empty;
    public double InboundCourseDegrees { get; init; }
    public HoldTurnDirection Turns { get; init; } = HoldTurnDirection.Right;
    public double? LegTimeMinutes { get; init; }
    public double? LegDistanceNauticalMiles { get; init; }
    public double? MinimumAltitudeFeet { get; init; }
    public double? MaximumAirspeedKnots { get; init; }
}

/// <summary>入口判定结果与建议航向。</summary>
public sealed record HoldEntryPlan
{
    public HoldEntryType Entry { get; init; }
    public double OutboundCourseDegrees { get; init; }
    public double EntryHeadingDegrees { get; init; }
    public double TeardropOffsetDegrees { get; init; }
    public double ParallelOffsetDegrees { get; init; }
    public string DescriptionZh { get; init; } = string.Empty;
    public string DescriptionEn { get; init; } = string.Empty;
}
