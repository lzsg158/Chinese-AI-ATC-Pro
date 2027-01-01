namespace ChineseAiAtc.Core.Models;

/// <summary>ATIS → 放行 → 场面 → 塔台 → 离场 → 区调 → 进近 → 塔台 → 场面 → 停机位 的十阶段。</summary>
public enum AtcHandoffStage
{
    Atis = 0,
    ClearanceDelivery = 1,
    Ground = 2,
    Tower = 3,
    Departure = 4,
    Center = 5,
    Approach = 6,
    ArrivalTower = 7,
    ArrivalGround = 8,
    Parked = 9
}
