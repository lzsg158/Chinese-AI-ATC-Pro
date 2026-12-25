namespace ChineseAiAtc.Core.Models;

/// <summary>
/// MOD-35 / R06.04、R16.01 offline route-map view. Layers are kept separate so
/// the planned route, recorded actual track, ownship and verified progress are
/// never merged into one fabricated line. Missing coordinates stay missing.
/// </summary>
public enum RouteMapProgressState
{
    Unknown,
    NotStarted,
    InProgress,
    Completed
}

public enum RouteMapIssueSeverity
{
    Info,
    Warning,
    Error
}

public sealed record RouteMapIssue
{
    public string Code { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public RouteMapIssueSeverity Severity { get; init; } = RouteMapIssueSeverity.Warning;
}

public sealed record RouteMapPoint
{
    public double LatitudeDegrees { get; init; }
    public double LongitudeDegrees { get; init; }
    public DateTimeOffset? TimestampUtc { get; init; }
    public double? AltitudeFeet { get; init; }
}

public sealed record RouteMapWaypoint
{
    public int Ordinal { get; init; }
    public string Identifier { get; init; } = string.Empty;
    public double? LatitudeDegrees { get; init; }
    public double? LongitudeDegrees { get; init; }
    public bool HasCoordinates => LatitudeDegrees is not null && LongitudeDegrees is not null;
}

/// <summary>One rendered line in its own layer; empty lists mean no line, never a straight-line guess.</summary>
public sealed record RouteMapLine
{
    public string Id { get; init; } = string.Empty;
    public IReadOnlyList<RouteMapPoint> Points { get; init; } = Array.Empty<RouteMapPoint>();
}

public sealed record RouteMapProgress
{
    public long PlanVersion { get; init; }
    public RouteMapProgressState State { get; init; } = RouteMapProgressState.Unknown;
    public int? FromOrdinal { get; init; }
    public int? ToOrdinal { get; init; }
    public bool Verified { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed record RouteMapRequest
{
    public string AircraftKey { get; init; } = string.Empty;
    public ActiveFlightPlan? Plan { get; init; }
    public FlightTrackSnapshot? Track { get; init; }
    public DateTimeOffset NowUtc { get; init; }

    /// <summary>Distance to a waypoint that counts as reaching it, in metres.</summary>
    public double ArrivalRadiusMeters { get; init; } = 5000;
}

public sealed record RouteMapView
{
    public string AircraftKey { get; init; } = string.Empty;
    public long PlanVersion { get; init; }
    public bool PlanAvailable { get; init; }
    public IReadOnlyList<RouteMapWaypoint> Waypoints { get; init; } = Array.Empty<RouteMapWaypoint>();
    public IReadOnlyList<RouteMapLine> PlannedRoute { get; init; } = Array.Empty<RouteMapLine>();
    public IReadOnlyList<RouteMapLine> ActualTrack { get; init; } = Array.Empty<RouteMapLine>();
    public IReadOnlyList<RouteMapLine> VerifiedProgress { get; init; } = Array.Empty<RouteMapLine>();
    public RouteMapPoint? Ownship { get; init; }
    public bool OwnshipStale { get; init; }
    public FlightTrackFreshness TrackFreshness { get; init; } = FlightTrackFreshness.Missing;
    public RouteMapProgress Progress { get; init; } = new();
    public IReadOnlyList<RouteMapIssue> Issues { get; init; } = Array.Empty<RouteMapIssue>();
}
