namespace ChineseAiAtc.Core.Models;

/// <summary>
/// AI 航空器运动阶段（移植 OpenFrequency core/traffic_manager.py 的 TrafficState）。
/// </summary>
public enum AiTrafficState
{
    Unknown = 0,
    Parked,
    Pushback,
    Taxiing,
    TakeoffRoll,
    Airborne,
    Approach,
    Landing,
    Vacating
}

/// <summary>一次外部交通遥测输入（缺失字段保持上一次值）。</summary>
public sealed record TrafficAircraftUpdate
{
    public string Callsign { get; init; } = string.Empty;
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double? AltitudeFeet { get; init; }
    public double? HeadingDegrees { get; init; }
    public double? AirspeedKnots { get; init; }
    public double? VerticalSpeedFpm { get; init; }
    public bool? OnGround { get; init; }
}

/// <summary>交通跟踪快照（由调用方读取，不可写）。</summary>
public sealed record AiTrafficTrackSnapshot
{
    public string Callsign { get; init; } = string.Empty;
    public AiTrafficState State { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double AltitudeFeet { get; init; }
    public double HeadingDegrees { get; init; }
    public double AirspeedKnots { get; init; }
    public double VerticalSpeedFpm { get; init; }
    public bool OnGround { get; init; }
    public DateTimeOffset LastSeenUtc { get; init; }
    public string VoiceId { get; init; } = string.Empty;
    public int ModeSId { get; init; }
}

/// <summary>状态迁移事件（经迟滞确认后才产生）。</summary>
public sealed record AiTrafficStateChange
{
    public string Callsign { get; init; } = string.Empty;
    public AiTrafficState From { get; init; }
    public AiTrafficState To { get; init; }
    public DateTimeOffset TimestampUtc { get; init; }
}

/// <summary>按频率语境筛出的交通条目。</summary>
public sealed record AiTrafficContextEntry
{
    public string Callsign { get; init; } = string.Empty;
    public AiTrafficState State { get; init; }
    public double AltitudeFeet { get; init; }
    public double AirspeedKnots { get; init; }
}
