namespace ChineseAiAtc.Core.Models;

/// <summary>起落航线航段。</summary>
public enum VfrCircuitLeg
{
    Crosswind = 0,
    Downwind = 1,
    Base = 2,
    Final = 3
}

/// <summary>VFR/SVFR 起落航线参数（训练用，非实际许可）。</summary>
public sealed record VfrCircuitSpec
{
    public string AirportIcao { get; init; } = string.Empty;
    public string RunwayDesignator { get; init; } = string.Empty;
    public int PatternAltitudeFeet { get; init; } = 1000;
    public int DownwindDistanceNm { get; init; } = 1;
    public bool LeftTraffic { get; init; } = true;
    public bool SpecialVfr { get; init; }
}

public sealed record VfrCircuitLegInstruction
{
    public VfrCircuitLeg Leg { get; init; }
    public string LegNameZh { get; init; } = string.Empty;
    public string LegNameEn { get; init; } = string.Empty;
    public int HeadingDegrees { get; init; }
    public int TargetAltitudeFeet { get; init; }
    public int TargetSpeedKnots { get; init; }
    public string InstructionZh { get; init; } = string.Empty;
}

public sealed record VfrCircuitPlan
{
    public VfrCircuitSpec Spec { get; init; } = new();
    public bool RunwayValid { get; init; }
    public int CrosswindAltitudeFeet { get; init; }
    public int DownwindAltitudeFeet { get; init; }
    public int BaseAltitudeFeet { get; init; }
    public int FinalAltitudeFeet { get; init; }
    public IReadOnlyList<VfrCircuitLegInstruction> Legs { get; init; } = Array.Empty<VfrCircuitLegInstruction>();
    public string SummaryZh { get; init; } = string.Empty;
    public string? SpecialVfrNoteZh { get; init; }
}
