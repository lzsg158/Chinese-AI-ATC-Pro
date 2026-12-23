namespace ChineseAiAtc.Core.Models;

/// <summary>Freshness of an ownship flight strip; stale data is labelled, never hidden.</summary>
public enum OwnshipStripFreshness
{
    Fresh,
    Aging,
    Stale,
    Missing
}

/// <summary>
/// One ownship observation. Every field may be missing; missing values stay
/// missing on the strip and are never fabricated (R04.01 offline).
/// </summary>
public sealed record OwnshipObservation
{
    public string? Callsign { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double? AltitudeFeet { get; init; }
    public double? GroundSpeedKnots { get; init; }
    public double? HeadingDegrees { get; init; }
    public string? FlightPhase { get; init; }
    public DateTimeOffset ObservedAtUtc { get; init; }
}

public sealed record OwnshipFlightStrip
{
    public string? Callsign { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double? AltitudeFeet { get; init; }
    public double? GroundSpeedKnots { get; init; }
    public double? HeadingDegrees { get; init; }
    public string? FlightPhase { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }
    public OwnshipStripFreshness Freshness { get; init; } = OwnshipStripFreshness.Missing;
    public IReadOnlyList<string> MissingFields { get; init; } = [];
    public IReadOnlyList<string> Issues { get; init; } = [];

    /// <summary>One-line strip text; missing fields show as -- instead of guesses.</summary>
    public string DisplayText =>
        $"{Callsign ?? "--"} ALT {(AltitudeFeet is { } alt ? $"{alt:0}ft" : "--")} " +
        $"GS {(GroundSpeedKnots is { } gs ? $"{gs:0}kt" : "--")} " +
        $"HDG {(HeadingDegrees is { } hdg ? $"{hdg:000}" : "---")} " +
        $"{FlightPhase ?? "--"} [{Freshness}]";
}

public sealed record OwnshipFlightStripOptions
{
    /// <summary>Minimum interval between accepted updates (throttling).</summary>
    public TimeSpan MinUpdateInterval { get; init; } = TimeSpan.FromMilliseconds(500);
    public TimeSpan AgingAfter { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan StaleAfter { get; init; } = TimeSpan.FromSeconds(15);
}
