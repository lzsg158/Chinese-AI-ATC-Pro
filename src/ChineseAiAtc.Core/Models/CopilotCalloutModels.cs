namespace ChineseAiAtc.Core.Models;

public enum CopilotCalloutSeverity
{
    Info = 0,
    Caution = 1,
    Warning = 2
}

/// <summary>副驾驶/PM 的监控告警一条。</summary>
public sealed record CopilotCallout(
    string Id,
    string TextZh,
    string TextEn,
    CopilotCalloutSeverity Severity,
    string Trigger);

/// <summary>副驾驶告警引擎输入（全部可空，仅按提供的量判断）。</summary>
public sealed record CopilotCalloutInput
{
    public double? AltitudeFeet { get; init; }
    public double? TargetAltitudeFeet { get; init; }
    public double? VerticalSpeedFpm { get; init; }
    public double? IndicatedAirspeedKnots { get; init; }
    public double? TargetSpeedKnots { get; init; }
    public double? HeadingDegrees { get; init; }
    public double? TargetHeadingDegrees { get; init; }
    public double? LocalizerDeviationDots { get; init; }
    public double? GlideslopeDeviationDots { get; init; }
    public bool? IsOnGround { get; init; }
    public bool? GearDown { get; init; }
    public bool? FlapsExtended { get; init; }
    public string? FlightPhase { get; init; }
    public double? RadioAltitudeFeet { get; init; }
    public double? FuelRemainingMinutes { get; init; }
    public double? BankAngleDegrees { get; init; }
    public bool? Overspeed { get; init; }
    public bool? StallWarning { get; init; }
}
