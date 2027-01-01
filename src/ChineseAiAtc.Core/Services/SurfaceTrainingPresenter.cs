using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 把滑行路线进度转换成训练界面可直接显示的 HUD 文本与提示
/// （参考 StormATC DashboardViewModel 的场面展示思路）。
/// 仅做提示，不下发任何指令。
/// </summary>
public sealed class SurfaceTrainingPresenter
{
    public SurfaceTrainingDisplay Present(TaxiRouteProgress? progress, string? destinationName = null)
    {
        var p = progress ?? TaxiRouteProgress.NotFound;
        var hints = new List<SurfaceTrainingHint>();

        if (!p.Found)
        {
            hints.Add(new SurfaceTrainingHint("route_missing", "未定位到滑行路线，请检查机位与滑行路径。", true));
            return new SurfaceTrainingDisplay
            {
                RouteAvailable = false,
                Summary = "无可用滑行进度",
                Hints = hints
            };
        }

        if (p.IsAtDestination)
        {
            var name = string.IsNullOrWhiteSpace(destinationName) ? "目的地" : destinationName;
            hints.Add(new SurfaceTrainingHint("arrived", $"已到达{name}：按管制指令停止、设置停留刹车并报告。", false));
        }
        else if (p.IsApproachingHoldShort)
        {
            hints.Add(new SurfaceTrainingHint("hold_short", "接近跑道等待点：减速、在等待标记前刹停并联系塔台。", true));
        }
        else if (!p.IsOnRoute)
        {
            hints.Add(new SurfaceTrainingHint("off_route", "已偏离计划滑行路线：请停车并联系管制确认位置。", true));
        }
        else
        {
            hints.Add(new SurfaceTrainingHint("next_instruction", BuildNextInstruction(p), false));
        }

        if (p.IsOnRoute && p.JunctionSignCues.Count > 0)
        {
            var cues = string.Join("；", p.JunctionSignCues.Select(cue =>
                $"{cue.TaxiwayName} {TurnName(cue.Direction)}"));
            hints.Add(new SurfaceTrainingHint("sign_cue", $"路口指示牌：{cues}", false));
        }

        var summary = $"当前滑行道 {p.CurrentTaxiway ?? "未知"}，剩余 {p.RemainingDistanceMeters:0} 米";
        if (p.NextTaxiway is not null)
            summary += $"，下一滑行道 {p.NextTaxiway}" + (p.DistanceToNextInstructionMeters > 0
                ? $"（约 {p.DistanceToNextInstructionMeters:0} 米）"
                : string.Empty);

        return new SurfaceTrainingDisplay
        {
            RouteAvailable = true,
            OnRoute = p.IsOnRoute,
            AtDestination = p.IsAtDestination,
            ApproachingHoldShort = p.IsApproachingHoldShort,
            CurrentTaxiway = p.CurrentTaxiway,
            NextTaxiway = p.NextTaxiway,
            NextTurn = p.NextTurn,
            RemainingDistanceMeters = p.RemainingDistanceMeters,
            DistanceToNextInstructionMeters = p.DistanceToNextInstructionMeters,
            Summary = summary,
            Hints = hints
        };
    }

    private static string BuildNextInstruction(TaxiRouteProgress p)
    {
        if (p.NextTaxiway is null && p.NextTurn is null)
            return "沿当前滑行道继续滑行。";

        var builder = new System.Text.StringBuilder();
        builder.Append("继续通过当前滑行道");
        if (p.NextTurn is { } turn && turn != TaxiTurnDirection.Straight)
            builder.Append($"，{TurnName(turn)}");
        if (p.NextTaxiway is not null)
            builder.Append($"进入 {p.NextTaxiway}");
        if (p.DistanceToNextInstructionMeters > 0)
            builder.Append($"（约 {p.DistanceToNextInstructionMeters:0} 米）");
        builder.Append('。');
        return builder.ToString();
    }

    private static string TurnName(TaxiTurnDirection direction) => direction switch
    {
        TaxiTurnDirection.Left => "左转",
        TaxiTurnDirection.Right => "右转",
        _ => "直行"
    };
}
