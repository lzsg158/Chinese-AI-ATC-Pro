namespace ChineseAiAtc.Core.Models;

/// <summary>
/// 复诵严格度。移植自 StormATC 的 TranscriptToleranceMode（MIT）思路，并适配中文通话。
/// </summary>
public enum ReadbackStrictness
{
    Strict,
    Standard,
    Relaxed,
    /// <summary>近音/近数字确认：不放行，先让飞行员确认。</summary>
    Confirm
}

public enum ReadbackItemKind
{
    Callsign,
    Runway,
    Altitude,
    Heading,
    Speed,
    TaxiRoute,
    HoldShort
}

public enum ReadbackItemOutcome
{
    Correct,
    Incorrect,
    Missing,
    NotChecked
}

public sealed record ReadbackItemResult
{
    public ReadbackItemKind Kind { get; init; }
    public string Label { get; init; } = string.Empty;
    public string Expected { get; init; } = string.Empty;
    public string? Heard { get; init; }
    public ReadbackItemOutcome Outcome { get; init; }
    public bool IsCritical { get; init; }
    /// <summary>听数值/呼号只差一位，是否需要飞行员确认。</summary>
    public bool NeedsConfirmation { get; init; }
}

public sealed record ReadbackEvaluation
{
    public ReadbackStatus Status { get; init; } = ReadbackStatus.NoPendingInstruction;
    public bool IsAccepted => Status == ReadbackStatus.Correct;
    public IReadOnlyList<ReadbackItemResult> Items { get; init; } = Array.Empty<ReadbackItemResult>();
    public string CorrectionText { get; init; } = string.Empty;
    public double Confidence { get; init; }
    public bool NeedsConfirmation { get; init; }
}
