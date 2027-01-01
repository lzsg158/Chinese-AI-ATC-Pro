namespace ChineseAiAtc.Core.Models;

/// <summary>ATC 指令监测问题类型（移植自 OpenFrequency core/atc_monitor.py，MIT）。</summary>
public static class AtcMonitorIssueTypes
{
    public const string RadarContactInitial = "radar_contact_initial";
    public const string AltitudeDeviation = "altitude_deviation";
    public const string HeadingDeviation = "heading_deviation";
    public const string SpeedDeviation = "speed_deviation";
    public const string VfrPatternHighDeparture = "vfr_pattern_high_departure";
    public const string VfrBaseFinalNoClearance = "vfr_base_final_no_clearance";
    public const string Below10000Speed = "below_10000_speed";
    public const string HandoffNotCompleted = "handoff_not_completed";
    public const string HoldShortPossibleViolation = "hold_short_possible_violation";
    public const string LandingClearanceMissing = "landing_clearance_missing";
    public const string TrafficProximityConflict = "traffic_proximity_conflict";
}

/// <summary>当前跟踪的 ATC 指令状态（只保存最近一次有效许可）。</summary>
public sealed record AtcInstructionState
{
    public double? AltitudeFeet { get; init; }
    public double? HeadingDegrees { get; init; }
    public double? SpeedKnots { get; init; }
    public string? HoldShortRunway { get; init; }
    public bool TakeoffCleared { get; init; }
    public bool LandingCleared { get; init; }
    public double? HandoffFrequencyMHz { get; init; }
    public DateTimeOffset UpdatedAtUtc { get; init; }
    public string Text { get; init; } = string.Empty;
}

public sealed record AtcMonitorTelemetry
{
    public bool IsOnGround { get; init; } = true;
    public double AltitudeFeet { get; init; }
    public double IndicatedAirspeedKnots { get; init; }
    public double HeadingDegrees { get; init; }
    public double VerticalSpeedFpm { get; init; }
    public double? Com1FrequencyMHz { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
}

public sealed record AtcTrafficTarget
{
    public string Callsign { get; init; } = "traffic";
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double AltitudeFeet { get; init; }
}

public sealed record AtcMonitorIssue
{
    public required string Type { get; init; }
    public required string Role { get; init; }
    public required string Detail { get; init; }
    public string InstructionText { get; init; } = string.Empty;
    public bool LowPriority { get; init; }
}
