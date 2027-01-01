using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>十阶段移交顺序机：只允许相邻推进，或从任意阶段重新开始。</summary>
public static class AtcHandoffPhaseMachine
{
    public static IReadOnlyList<AtcHandoffStage> Sequence { get; } = Enum.GetValues<AtcHandoffStage>();

    public static AtcHandoffStage? Next(AtcHandoffStage current)
    {
        var index = (int)current;
        return index + 1 < Sequence.Count ? (AtcHandoffStage)(index + 1) : null;
    }

    public static bool CanTransition(AtcHandoffStage from, AtcHandoffStage to) =>
        to == from || Next(from) == to;

    public static string ChineseName(AtcHandoffStage stage) => stage switch
    {
        AtcHandoffStage.Atis => "ATIS",
        AtcHandoffStage.ClearanceDelivery => "放行",
        AtcHandoffStage.Ground => "地面",
        AtcHandoffStage.Tower => "塔台",
        AtcHandoffStage.Departure => "离场",
        AtcHandoffStage.Center => "区调",
        AtcHandoffStage.Approach => "进近",
        AtcHandoffStage.ArrivalTower => "到达塔台",
        AtcHandoffStage.ArrivalGround => "到达地面",
        AtcHandoffStage.Parked => "停机位",
        _ => stage.ToString()
    };
}
