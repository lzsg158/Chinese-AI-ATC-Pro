using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 副驾驶/PM 监控告警（参考 LocalTC / WilcoATC 的副驾驶喊话与监视思路）：
/// 依据给定飞行量与飞行阶段给出确定性告警，不预测、不替代机组判断。
/// </summary>
public static class CopilotCalloutEngine
{
    public const double AltitudeDeviationFeet = 300d;
    public const double SpeedDeviationKnots = 15d;
    public const double HeadingDeviationDegrees = 15d;
    public const double BankAngleCautionDegrees = 45d;
    public const double LocalizerDeviationDots = 1.0d;
    public const double GlideslopeDeviationDots = 1.0d;
    public const double ExcessiveDescentRateFpm = -1200d;
    public const double LowFuelMinutes = 30d;
    public const double GearWarningRadioAltitudeFeet = 1000d;

    public static IReadOnlyList<CopilotCallout> Evaluate(CopilotCalloutInput? input)
    {
        var callouts = new List<CopilotCallout>();
        if (input is null) return callouts;

        var phase = input.FlightPhase ?? string.Empty;
        var isApproach = Contains(phase, "Approach") || Contains(phase, "Landing") || Contains(phase, "Final");
        var airborne = input.IsOnGround != true;

        if (input.StallWarning == true)
            callouts.Add(new("stall_warning", "失速警告！立即推杆减小迎角并加满油门。", "Stall warning! Lower the nose and apply full power.", CopilotCalloutSeverity.Warning, "stall_warning"));

        if (input.Overspeed == true)
            callouts.Add(new("overspeed", "超速警告！减小油门并减速。", "Overspeed! Reduce thrust and slow down.", CopilotCalloutSeverity.Warning, "overspeed"));

        if (input.BankAngleDegrees is { } bank && Math.Abs(bank) > BankAngleCautionDegrees)
            callouts.Add(new("bank_angle", $"坡度大（{bank:0}°），注意改平。", $"Bank angle {bank:0} degrees.", CopilotCalloutSeverity.Caution, "bank_angle"));

        if (input.AltitudeFeet is { } altitude && input.TargetAltitudeFeet is { } targetAltitude && Math.Abs(altitude - targetAltitude) > AltitudeDeviationFeet)
        {
            var delta = altitude - targetAltitude;
            callouts.Add(new("altitude_deviation",
                delta > 0 ? $"高度偏差 +{delta:0} 英尺，高于指令高度 {targetAltitude:0} 英尺。" : $"高度偏差 {delta:0} 英尺，低于指令高度 {targetAltitude:0} 英尺。",
                delta > 0 ? $"Altitude deviation {delta:0} feet high, assigned {targetAltitude:0}." : $"Altitude deviation {delta:0} feet low, assigned {targetAltitude:0}.",
                CopilotCalloutSeverity.Caution, "altitude_deviation"));
        }

        if (input.VerticalSpeedFpm is { } verticalSpeed && isApproach && verticalSpeed < ExcessiveDescentRateFpm)
            callouts.Add(new("sink_rate", $"下降率过大（{verticalSpeed:0} 英尺/分）。", $"Excessive sink rate, {verticalSpeed:0} feet per minute.", CopilotCalloutSeverity.Caution, "sink_rate"));

        if (input.IndicatedAirspeedKnots is { } speed && input.TargetSpeedKnots is { } targetSpeed && Math.Abs(speed - targetSpeed) > SpeedDeviationKnots)
            callouts.Add(new("speed_deviation", $"速度偏差 {speed - targetSpeed:+0;-0} 节（目标 {targetSpeed:0} 节）。", $"Speed deviation {speed - targetSpeed:+0;-0} knots, target {targetSpeed:0}.", CopilotCalloutSeverity.Caution, "speed_deviation"));

        if (input.HeadingDegrees is { } heading && input.TargetHeadingDegrees is { } targetHeading)
        {
            var deviation = Math.Abs(NormalizeDelta(heading - targetHeading));
            if (deviation > HeadingDeviationDegrees)
                callouts.Add(new("heading_deviation", $"航向偏差 {deviation:0}°（目标 {targetHeading:000}°）。", $"Heading deviation {deviation:0} degrees, assigned {targetHeading:000}.", CopilotCalloutSeverity.Caution, "heading_deviation"));
        }

        if (input.LocalizerDeviationDots is { } loc && Math.Abs(loc) > LocalizerDeviationDots)
            callouts.Add(new("localizer", $"航道偏离 {Math.Abs(loc):0.0} 点。", $"Localizer deviation {Math.Abs(loc):0.0} dots.", CopilotCalloutSeverity.Warning, "localizer"));

        if (input.GlideslopeDeviationDots is { } gs && Math.Abs(gs) > GlideslopeDeviationDots)
            callouts.Add(new("glideslope", $"下滑道偏离 {Math.Abs(gs):0.0} 点。", $"Glideslope deviation {Math.Abs(gs):0.0} dots.", CopilotCalloutSeverity.Warning, "glideslope"));

        if (airborne && isApproach && input.GearDown == false && (input.RadioAltitudeFeet ?? double.MaxValue) < GearWarningRadioAltitudeFeet)
            callouts.Add(new("gear_not_down", "起落架未放下。", "Landing gear is not down.", CopilotCalloutSeverity.Warning, "gear_not_down"));

        if (airborne && isApproach && input.FlapsExtended == false)
            callouts.Add(new("flaps_not_extended", "襟翼未放出，检查襟翼构型。", "Flaps are not extended.", CopilotCalloutSeverity.Caution, "flaps_not_extended"));

        if (input.FuelRemainingMinutes is { } fuel && fuel < LowFuelMinutes)
            callouts.Add(new("low_fuel", $"剩余燃油约 {fuel:0} 分钟，注意落地决定。", $"Fuel remaining about {fuel:0} minutes.", CopilotCalloutSeverity.Caution, "low_fuel"));

        return callouts;
    }

    private static bool Contains(string text, string value) => text.Contains(value, StringComparison.OrdinalIgnoreCase);

    private static double NormalizeDelta(double degrees)
    {
        var result = degrees % 360d;
        if (result > 180d) result -= 360d;
        if (result < -180d) result += 360d;
        return result;
    }
}
