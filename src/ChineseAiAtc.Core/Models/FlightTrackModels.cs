namespace ChineseAiAtc.Core.Models;

/// <summary>
/// MOD-06 / R04.04 offline flight-parameter sample. Every measured field is
/// nullable: a missing value stays missing and degrades the track instead of
/// being fabricated. Units: degrees, feet, knots, feet per minute.
/// </summary>
public sealed record FlightParameterSample
{
    public string AircraftKey { get; init; } = string.Empty;
    public string? Callsign { get; init; }
    public DateTimeOffset TimestampUtc { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double? AltitudeFeet { get; init; }
    public double? IndicatedAirspeedKnots { get; init; }
    public double? GroundSpeedKnots { get; init; }
    public double? HeadingDegrees { get; init; }
    public double? VerticalSpeedFpm { get; init; }
    public bool? IsOnGround { get; init; }

    /// <summary>Declared origin of the sample, e.g. a bridge adapter name. Never invented here.</summary>
    public string Source { get; init; } = string.Empty;

    public bool HasPosition => Latitude is not null && Longitude is not null;
}

/// <summary>One recorded track point, derived only from a sample that carried a position.</summary>
public sealed record FlightTrackPoint
{
    public DateTimeOffset TimestampUtc { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double? AltitudeFeet { get; init; }
    public double? GroundSpeedKnots { get; init; }
    public double? HeadingDegrees { get; init; }
    public bool? IsOnGround { get; init; }
}

public enum FlightSampleAppendStatus
{
    Accepted,
    /// <summary>Same aircraft and timestamp with identical values; not stored twice.</summary>
    Duplicate,
    /// <summary>Same aircraft and timestamp but different values; rejected, original kept.</summary>
    ConflictingTimestamp,
    OutOfOrder,
    Stale,
    FutureSkew,
    Invalid
}

public sealed record FlightSampleAppendResult
{
    public FlightSampleAppendStatus Status { get; init; }
    public IReadOnlyList<string> Issues { get; init; } = Array.Empty<string>();
    public bool Accepted => Status == FlightSampleAppendStatus.Accepted;
}

public enum FlightTrackFreshness
{
    Missing,
    Fresh,
    Stale
}

/// <summary>
/// Read view of one aircraft's recorded parameters and track. When stale,
/// <see cref="CurrentSample"/> is null: old values are history, not current
/// flight parameters, and are never extrapolated.
/// </summary>
public sealed record FlightTrackSnapshot
{
    public string AircraftKey { get; init; } = string.Empty;
    public FlightTrackFreshness Freshness { get; init; } = FlightTrackFreshness.Missing;
    public FlightParameterSample? CurrentSample { get; init; }
    public FlightParameterSample? LatestSample { get; init; }
    public TimeSpan? LatestAge { get; init; }
    public IReadOnlyList<FlightTrackPoint> Points { get; init; } = Array.Empty<FlightTrackPoint>();

    /// <summary>Points split at recording gaps; no interpolation across a gap.</summary>
    public IReadOnlyList<IReadOnlyList<FlightTrackPoint>> Segments { get; init; } =
        Array.Empty<IReadOnlyList<FlightTrackPoint>>();

    public int SampleCount { get; init; }
    public int PrunedPointCount { get; init; }
}

public sealed record FlightTrackRecorderOptions
{
    /// <summary>Oldest sample age accepted as current data.</summary>
    public TimeSpan MaxSampleAge { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan MaxFutureSkew { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gap longer than this splits the track into separate segments.</summary>
    public TimeSpan GapThreshold { get; init; } = TimeSpan.FromSeconds(60);
    public int MaxPointsPerAircraft { get; init; } = 3600;

    public void Validate()
    {
        if (MaxSampleAge <= TimeSpan.Zero)
            throw new ArgumentException("Maximum sample age must be positive.", nameof(MaxSampleAge));
        if (MaxFutureSkew < TimeSpan.Zero)
            throw new ArgumentException("Maximum future skew must not be negative.", nameof(MaxFutureSkew));
        if (GapThreshold <= TimeSpan.Zero)
            throw new ArgumentException("Gap threshold must be positive.", nameof(GapThreshold));
        if (MaxPointsPerAircraft < 2)
            throw new ArgumentException("At least two track points must be retainable.", nameof(MaxPointsPerAircraft));
    }
}
