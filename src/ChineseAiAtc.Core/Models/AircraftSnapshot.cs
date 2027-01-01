namespace ChineseAiAtc.Core.Models;

/// <summary>
/// 飞机状态快照。当前由演示程序提供；后续由 MSFS 2024 SimConnect Bridge 填充。
/// 单位：纬度/经度为度，高度为英尺，速度为节，航向为度，垂直速度为英尺/分钟。
/// </summary>
public sealed record AircraftSnapshot
{
    public string Callsign { get; init; } = "未知呼号";
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double AltitudeFeet { get; init; }

    /// <summary>
    /// Indicated airspeed in knots, or null when the source does not supply
    /// it (including older Bridge versions and stale IAS probes). Unknown must stay
    /// unknown: never fill 0, never derive it from ground speed, and never
    /// release a conclusion that depends on airspeed from a null value.
    /// </summary>
    public double? IndicatedAirspeedKnots { get; init; }
    public double GroundSpeedKnots { get; init; }
    public double HeadingDegrees { get; init; }
    public double VerticalSpeedFpm { get; init; }
    public bool IsOnGround { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
}
