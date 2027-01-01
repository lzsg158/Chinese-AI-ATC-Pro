namespace ChineseAiAtc.Core.Models;

/// <summary>确定性话音路由的三种结果模式。</summary>
public enum AtcRouterMode
{
    /// <summary>命中规则，已归一化为本地可处理的意图。</summary>
    Normalized,
    /// <summary>复杂或高风险语句，应升级给上层（语义模型或人工）。</summary>
    Escalate,
    /// <summary>无法识别，请飞行员重说。</summary>
    Clarify
}

/// <summary>从飞行员话音中提取出的槽位。</summary>
public sealed record AtcRouterEntities
{
    public string? Atis { get; init; }
    public string? Altitude { get; init; }
    public string? Runway { get; init; }
    public bool HoldShort { get; init; }
}

/// <summary>话音路由结果。</summary>
public sealed record AtcRoutingResult
{
    public AtcRouterMode Mode { get; init; }
    public string Intent { get; init; } = string.Empty;
    public string NormalizedText { get; init; } = string.Empty;
    public string Reply { get; init; } = string.Empty;
    public double Confidence { get; init; }
    public string Reason { get; init; } = string.Empty;
    public AtcRouterEntities? Entities { get; init; }
}
