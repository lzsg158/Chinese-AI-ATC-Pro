namespace ChineseAiAtc.Core.Models;

/// <summary>一次 2Hz 采样（字段取自 OpenFrequency core/black_box.py 的记录结构，MIT）。</summary>
public sealed record FlightRecorderSample
{
    public double TimestampSeconds { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double AltitudeFeet { get; init; }
    public double AirspeedKnots { get; init; }
    public double HeadingDegrees { get; init; }
    public double GForce { get; init; } = 1.0;
    public bool IsOnGround { get; init; } = true;
    public double Throttle { get; init; }
    public double Flaps { get; init; }
    public double N1Percent { get; init; }
    public double EgtCelsius { get; init; }
    public double VerticalSpeedFpm { get; init; }
    public double PitchDegrees { get; init; }
    public double BankDegrees { get; init; }
    public double WindDirectionDegrees { get; init; }
    public double WindSpeedKnots { get; init; }
    public double FuelFlowPph { get; init; }
    public bool ParkingBrakeSet { get; init; }
    public double GearPercent { get; init; }
    public bool EngineCombustion { get; init; } = true;
}

public enum PassengerReaction
{
    Normal,
    Applause,
    Scream
}

public sealed record LandingCapture
{
    public double TimestampSeconds { get; init; }
    public double GForce { get; init; }
    public int Bounces { get; init; }
    public double HeadingStabilityDegrees { get; init; }
    public double TouchdownSpeedKnots { get; init; }
    public double Flaps { get; init; }
    public double PitchDegrees { get; init; }
    public double VerticalSpeedFpm { get; init; }
    public PassengerReaction Reaction { get; init; }
}

public sealed record FlightStats
{
    public double MaxAltitudeFeet { get; init; }
    public double MaxAirspeedKnots { get; init; }
    public double MaxGForce { get; init; }
    public double MinGForce { get; init; }
    public double MaxBankAngleDegrees { get; init; }
    public double MaxPitchAngleDegrees { get; init; }
    public double AvgFuelFlowPph { get; init; }
    public double AirborneTimeSeconds { get; init; }
    public double MaxClimbRateFpm { get; init; }
    public double MaxDescentRateFpm { get; init; }
    public int TotalRecords { get; init; }

    public static FlightStats Empty { get; } = new();
}

public sealed record FlightRecorderReport
{
    public string ReportId { get; init; } = string.Empty;
    public DateTimeOffset GeneratedAt { get; init; }
    public double DurationMinutes { get; init; }
    public double MaxAltitudeFeet { get; init; }
    public double MaxAirspeedKnots { get; init; }
    public double MaxVerticalSpeedFpm { get; init; }
    public double? LandingGNumber { get; init; }
    public double? LandingVerticalSpeedFpm { get; init; }
    public double? LandingSpeedKnots { get; init; }
    public int Bounces { get; init; }
    public int DataPoints { get; init; }
    public PassengerReaction Reaction { get; init; }
    public FlightStats Stats { get; init; } = FlightStats.Empty;
}
