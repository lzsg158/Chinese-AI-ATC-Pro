using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>Explicit user-requested phrases for the existing dialogue/approval path.
/// No button issues a clearance, changes station, actuates the simulator or fabricates evidence.</summary>
public static class HostQuickAtcRequests
{
    public static string? Message(AtcIntent intent) => intent switch
    {
        AtcIntent.CheckIn => "首次联系",
        AtcIntent.RequestDepartureClearance => "申请放行",
        AtcIntent.RequestPushback => "申请推出",
        AtcIntent.RequestTaxi => "申请滑行",
        AtcIntent.ReadyForDeparture => "准备起飞",
        AtcIntent.RequestTakeoff => "申请起飞",
        AtcIntent.RequestLanding => "申请着陆",
        AtcIntent.GoAround => "报告复飞",
        _ => null
    };
}
