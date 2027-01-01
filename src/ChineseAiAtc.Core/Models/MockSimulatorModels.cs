namespace ChineseAiAtc.Core.Models;

/// <summary>Mock 模拟器的脚本阶段（移植自 StormATC MockSimulatorConnector，MIT）。</summary>
public enum MockFlightStage
{
    AtStand = 0,
    PushedBack,
    Taxiing,
    HoldingShort,
    LiningUp,
    TakeoffRoll,
    Climbing,
    Cruise,
    Descending,
    OnApproach,
    ShortFinal,
    Landed,
    TaxiingIn,
    Parked
}

/// <summary>
/// Mock 飞机的物理状态。只描述位置/高度/速度/地面状态，不携带任何 ATC 结论（移植自 StormATC，MIT）。
/// </summary>
public sealed record MockSimulatorState
{
    public required MockFlightStage Stage { get; init; }
    public required double Latitude { get; init; }
    public required double Longitude { get; init; }
    public double? TargetLatitude { get; init; }
    public double? TargetLongitude { get; init; }
    public required double AltitudeFeet { get; init; }
    public required double TargetAltitudeFeet { get; init; }
    public required double GroundSpeedKnots { get; init; }
    public required double HeadingDegrees { get; init; }
    public required double VerticalSpeedFpm { get; init; }
    public required bool IsOnGround { get; init; }
    public required bool ParkingBrakeSet { get; init; }
    public required bool EnginesRunning { get; init; }
    public decimal Com1ActiveMHz { get; init; } = 121.800m;
}
