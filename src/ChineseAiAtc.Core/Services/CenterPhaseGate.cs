using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 区调进入/退出条件。改写自 OpenFrequency core/atc_handoff.py（MIT）思路：
/// 进入：高度 &gt; 18000 ft 且 |垂直速度| &lt; 500 fpm；退出：下降率 &gt; 300 fpm 且低于巡航高度 80%。
/// 垂直速度以带符号 fpm 传入（下降为负）。
/// </summary>
public static class CenterPhaseGate
{
    public const double EnterAltitudeFeet = 18000d;
    public const double EnterVerticalSpeedLimitFpm = 500d;
    public const double ExitDescentRateFpm = 300d;
    public const double ExitCruiseFraction = 0.80d;

    public static CenterPhaseGateResult Evaluate(
        double altitudeFeet,
        double verticalSpeedFpm,
        double cruiseAltitudeFeet)
    {
        if (verticalSpeedFpm < -ExitDescentRateFpm && cruiseAltitudeFeet > 0
            && altitudeFeet < cruiseAltitudeFeet * ExitCruiseFraction)
        {
            return new CenterPhaseGateResult
            {
                ShouldExitCenter = true,
                Reason = "下降率超过 300 fpm 且低于巡航高度 80%，应准备退出区调。"
            };
        }

        if (altitudeFeet > EnterAltitudeFeet && Math.Abs(verticalSpeedFpm) < EnterVerticalSpeedLimitFpm)
        {
            return new CenterPhaseGateResult
            {
                ShouldContactCenter = true,
                Reason = "高于 18000 ft 且垂直速度稳定，可联系区调。"
            };
        }

        return new CenterPhaseGateResult { Reason = "保持当前管制单位。" };
    }
}
