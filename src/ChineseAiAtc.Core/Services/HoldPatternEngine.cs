using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 等待航线入口判定（参考 FAA FIG 5-3-4 / ICAO 70°–110°–180° 扇区划分）：
/// 以到达航向相对出航航向的夹角判定 Direct/Parallel/Teardrop，左转为右转的镜像。
/// 仅做计算与训练提示，不构成等待许可。
/// </summary>
public static class HoldPatternEngine
{
    public const double TeardropOffsetDegrees = 30d;
    public const double TeardropSectorDegrees = 70d;
    public const double ParallelSectorDegrees = 110d;
    public const double DirectSectorDegrees = 180d;

    public static double NormalizeDegrees(double value)
    {
        var result = value % 360d;
        if (result < 0) result += 360d;
        return result;
    }

    /// <summary>按到达航向与入航航道判定入口类型（边界半开：Parallel [0,110)，Direct [110,290)，Teardrop [290,360)）。</summary>
    public static HoldEntryType DetermineEntry(
        double arrivalHeadingDegrees,
        double inboundCourseDegrees,
        HoldTurnDirection turns)
    {
        var arrival = NormalizeDegrees(arrivalHeadingDegrees);
        var outbound = NormalizeDegrees(inboundCourseDegrees + 180d);
        var relative = NormalizeDegrees(arrival - outbound);
        if (turns == HoldTurnDirection.Left) relative = NormalizeDegrees(-relative);

        if (relative < ParallelSectorDegrees) return HoldEntryType.Parallel;
        if (relative >= 360d - TeardropSectorDegrees) return HoldEntryType.Teardrop;
        return HoldEntryType.Direct;
    }

    public static HoldEntryPlan Plan(HoldingPatternSpec spec, double arrivalHeadingDegrees)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var inbound = DisplayHeading(spec.InboundCourseDegrees);
        var outbound = DisplayHeading(inbound + 180d);
        var entry = DetermineEntry(arrivalHeadingDegrees, inbound, spec.Turns);

        var entryHeading = entry switch
        {
            HoldEntryType.Parallel => outbound,
            HoldEntryType.Teardrop => DisplayHeading(outbound + (spec.Turns == HoldTurnDirection.Right
                ? -TeardropOffsetDegrees
                : TeardropOffsetDegrees)),
            _ => inbound
        };

        var turnName = spec.Turns == HoldTurnDirection.Right ? "右" : "左";
        var (zh, en) = entry switch
        {
            HoldEntryType.Parallel => ("平行入口：过等待点后转向出航航向飞一分钟，再向等待侧转弯切入入航航道。",
                "Parallel entry: cross the fix, fly the outbound heading for one minute, then turn toward the holding side to intercept the inbound course."),
            HoldEntryType.Teardrop => ("偏置（泪滴）入口：过等待点后向等待侧偏 30° 飞一分钟，再向等待方向转弯切入入航航道。",
                "Teardrop entry: cross the fix, fly 30 degrees off the outbound course on the holding side for one minute, then turn to intercept the inbound course."),
            _ => ("直接入口：过等待点后按等待方向转弯，建立出航边。",
                "Direct entry: cross the fix, turn in the holding direction and establish on the outbound leg.")
        };

        var descriptionZh = $"{zh}（入航 {inbound:0}°，出航 {outbound:0}°，{turnName}转等待）";
        return new HoldEntryPlan
        {
            Entry = entry,
            OutboundCourseDegrees = outbound,
            EntryHeadingDegrees = entryHeading,
            TeardropOffsetDegrees = TeardropOffsetDegrees,
            ParallelOffsetDegrees = ParallelSectorDegrees,
            DescriptionZh = descriptionZh,
            DescriptionEn = en
        };
    }

    private static double DisplayHeading(double value)
    {
        var normalized = NormalizeDegrees(value);
        return normalized == 0d ? 360d : normalized;
    }

    public static string EntryNameZh(HoldEntryType entry) => entry switch
    {
        HoldEntryType.Parallel => "平行入口",
        HoldEntryType.Teardrop => "偏置入口",
        _ => "直接入口"
    };
}
