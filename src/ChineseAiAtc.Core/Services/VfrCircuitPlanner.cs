using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// VFR/SVFR 起落航线规划（参考 LocalTC、WilcoATC 的 VFR 起落航线训练思路）：
/// 按跑道方向、左/右航线生成侧风边、三边、四边、五边的航向/高度/速度提示。
/// 仅供训练，不生成管控许可；SVFR 仅给出需管制明确批准的说明。
/// </summary>
public static class VfrCircuitPlanner
{
    public const int CrosswindAltitudeOffsetFeet = 0;
    public const int BaseAltitudeOffsetFeet = -300;
    public const int FinalAltitudeFeet = 500;

    public static VfrCircuitPlan Plan(VfrCircuitSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        if (!RunwayIdentifier.TryCreate(spec.RunwayDesignator, out var runway))
        {
            return new VfrCircuitPlan
            {
                Spec = spec,
                RunwayValid = false,
                SummaryZh = $"跑道 {spec.RunwayDesignator} 无法识别，未生成起落航线。"
            };
        }

        var runwayHeading = runway.CenterlineHeading.Degrees;
        var patternAltitude = Math.Max(500, spec.PatternAltitudeFeet);
        var crosswindAltitude = patternAltitude + CrosswindAltitudeOffsetFeet;
        var downwindAltitude = patternAltitude;
        var baseAltitude = Math.Max(FinalAltitudeFeet + 200, patternAltitude + BaseAltitudeOffsetFeet);
        var finalAltitude = Math.Min(FinalAltitudeFeet, baseAltitude);

        var direction = spec.LeftTraffic ? -1 : 1;
        var crosswindHeading = Normalize(runwayHeading + 90 * direction);
        var downwindHeading = Normalize(runwayHeading + 180);
        var baseHeading = Normalize(runwayHeading - 90 * direction);

        var legs = new List<VfrCircuitLegInstruction>
        {
            BuildLeg(VfrCircuitLeg.Crosswind, "侧风边", "Crosswind", crosswindHeading, crosswindAltitude, 80),
            BuildLeg(VfrCircuitLeg.Downwind, "三边", "Downwind", downwindHeading, downwindAltitude, 90),
            BuildLeg(VfrCircuitLeg.Base, "四边", "Base", baseHeading, baseAltitude, 75),
            BuildLeg(VfrCircuitLeg.Final, "五边", "Final", runwayHeading, finalAltitude, 65)
        };

        var traffic = spec.LeftTraffic ? "左" : "右";
        var summary = $"{runway.ToDisplay()} {traffic}起落航线：三边高度 {downwindAltitude} 英尺、距跑道 {spec.DownwindDistanceNm} 海里，五边高度 {finalAltitude} 英尺。";
        return new VfrCircuitPlan
        {
            Spec = spec,
            RunwayValid = true,
            CrosswindAltitudeFeet = crosswindAltitude,
            DownwindAltitudeFeet = downwindAltitude,
            BaseAltitudeFeet = baseAltitude,
            FinalAltitudeFeet = finalAltitude,
            Legs = legs,
            SummaryZh = summary,
            SpecialVfrNoteZh = spec.SpecialVfr
                ? "SVFR（特殊目视飞行）：必须取得管制明确许可，并满足适用的能见度与云底条件；未获批准前不得按本航线起飞或进近。"
                : null
        };
    }

    private static VfrCircuitLegInstruction BuildLeg(
        VfrCircuitLeg leg, string zh, string en, int heading, int altitude, int speed) =>
        new()
        {
            Leg = leg,
            LegNameZh = zh,
            LegNameEn = en,
            HeadingDegrees = heading,
            TargetAltitudeFeet = altitude,
            TargetSpeedKnots = speed,
            InstructionZh = $"{zh}：航向 {heading:000}°，高度 {altitude} 英尺，目标速度 {speed} 节。"
        };

    private static int Normalize(int degrees)
    {
        var result = degrees % 360;
        if (result <= 0) result += 360;
        return result;
    }
}
