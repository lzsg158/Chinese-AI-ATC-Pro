namespace ChineseAiAtc.Core.Models;

/// <summary>从管制指令中提取出的一张“指令卡”。</summary>
public sealed record AtcInstructionCard
{
    /// <summary>卡片类型：ALT / HDG / SPD / QNH / ALTIM / APP / FREQ / SQ / TAXI。</summary>
    public string Type { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
}
