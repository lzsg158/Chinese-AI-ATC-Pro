namespace ChineseAiAtc.Core.Models;

public enum ReplayTimelineEventKind
{
    PilotCall = 0,
    ControllerInstruction = 1,
    Readback = 2,
    Handoff = 3,
    PhaseChange = 4,
    Notification = 5
}

/// <summary>回放时间线上的单条事件。</summary>
public sealed record ReplayTimelineEvent
{
    public DateTimeOffset TimestampUtc { get; init; }
    public ReplayTimelineEventKind Kind { get; init; }
    public string Speaker { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public string? Station { get; init; }
    public string FlightPhase { get; init; } = string.Empty;
}

/// <summary>回放时间线的阶段分段（按管制席位或飞行阶段聚合）。</summary>
public sealed record ReplayTimelineSegment
{
    public string Label { get; init; } = string.Empty;
    public TimeSpan StartOffset { get; init; }
    public TimeSpan Duration { get; init; }
    public int EventCount { get; init; }
}

/// <summary>分享卡/统计卡上的一个字段。</summary>
public sealed record ReplayStatCard
{
    public string Label { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
}

/// <summary>一次完整通话的回放时间线与分享摘要（参考 LocalTC/WilcoATC 回放卡片与年度总结思路）。</summary>
public sealed record ReplayTimeline
{
    public string Title { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public DateTimeOffset StartUtc { get; init; }
    public DateTimeOffset EndUtc { get; init; }
    public TimeSpan Duration { get; init; }
    public IReadOnlyList<ReplayTimelineEvent> Events { get; init; } = Array.Empty<ReplayTimelineEvent>();
    public IReadOnlyList<ReplayTimelineSegment> Segments { get; init; } = Array.Empty<ReplayTimelineSegment>();
    public IReadOnlyList<ReplayStatCard> Cards { get; init; } = Array.Empty<ReplayStatCard>();
    public string ShareText { get; init; } = string.Empty;
}
