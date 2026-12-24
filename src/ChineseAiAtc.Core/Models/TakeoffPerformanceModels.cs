namespace ChineseAiAtc.Core.Models;

public enum TakeoffSpeedUnit
{
    Knots,
    KilometersPerHour
}

/// <summary>
/// Where takeoff V-speeds came from. Only pilot input is supported in this offline build;
/// a validated aircraft/performance-data adapter is deliberately not invented here.
/// </summary>
public enum TakeoffPerformanceSource
{
    PilotInput
}

public sealed record TakeoffPerformanceProfile
{
    public TakeoffPerformanceSource Source { get; init; } = TakeoffPerformanceSource.PilotInput;
    public TakeoffSpeedUnit Unit { get; init; } = TakeoffSpeedUnit.Knots;
    public double? V1 { get; init; }
    public double? Vr { get; init; }
    public double? V2 { get; init; }
    public bool PilotConfirmed { get; init; }
    public string? AircraftLabel { get; init; }
}

public sealed record TakeoffPerformanceValidation(
    bool IsValid,
    double? V1Knots,
    double? VrKnots,
    double? V2Knots,
    IReadOnlyList<string> Issues);

public enum TakeoffCalloutKind
{
    V1,
    Vr,
    V2,
    Rotate,
    PositiveRate,
    GearUp,
    GearDown,
    Flaps
}

public sealed record TakeoffTelemetrySnapshot(
    double AirspeedKnots,
    bool OnGround,
    bool GearDown,
    int FlapsDegrees,
    double VerticalSpeedFeetPerMinute);

public sealed record TakeoffCalloutEvent(TakeoffCalloutKind Kind, double? Value, string Text);
