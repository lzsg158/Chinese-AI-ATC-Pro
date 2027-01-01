namespace ChineseAiAtc.Core.Models;

/// <summary>区调移交计划中的一个扇区/席位段。</summary>
public sealed record HandoffSector
{
    public string UnitName { get; init; } = string.Empty;
    public double FrequencyMHz { get; init; }
    public string Role { get; init; } = string.Empty;
    /// <summary>计划驻留秒数（演示/训练数据，不代表真实飞行时间）。</summary>
    public double PlannedSeconds { get; init; }
}

public enum HandoffEventKind
{
    Contact,
    Residency,
    Retry,
    Transfer,
    Guard,
    Fallback
}

public sealed record HandoffEvent
{
    public double AtSeconds { get; init; }
    public HandoffEventKind Kind { get; init; }
    public string UnitName { get; init; } = string.Empty;
    public double FrequencyMHz { get; init; }
    public string Text { get; init; } = string.Empty;
}

public sealed record HandoffPlan
{
    public string Callsign { get; init; } = string.Empty;
    public IReadOnlyList<HandoffEvent> Events { get; init; } = Array.Empty<HandoffEvent>();
    public IReadOnlyList<string> SkippedUnits { get; init; } = Array.Empty<string>();
    public double TotalSeconds { get; init; }
}
