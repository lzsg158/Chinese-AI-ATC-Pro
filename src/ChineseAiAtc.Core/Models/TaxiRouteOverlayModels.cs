using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Renderable taxi-route overlay for the Host ground-map window (PC-05).
/// This is an offline map-window model only: building or drawing it is
/// NOT in-game rendering and never sets
/// <see cref="TaxiGuidanceResult.ActuallyDisplayed"/>, which keeps its
/// meaning of "actually shown inside the game". The overlay is not a
/// taxi clearance and never authorises crossing a hold-short line.
/// Coordinates are metres in the same local tangent plane as
/// <see cref="AirportGroundPoint"/>; the caller must supply route nodes
/// measured from the same origin as the imported ground map, otherwise
/// the overlay would be drawn offset. The builder cannot verify the
/// origin and does not guess one.
/// </summary>
public sealed record TaxiRouteOverlay
{
    public TaxiGuidanceStatus Status { get; init; }
    public bool IsAccepted => Status == TaxiGuidanceStatus.Accepted;
    /// <summary>Route polyline points in route order, metres east/north.</summary>
    public IReadOnlyList<AirportGroundPoint> RoutePoints { get; init; } = [];
    public IReadOnlyList<TaxiRouteOverlayNode> Nodes { get; init; } = [];
    /// <summary>One green direction arrow per route segment, anchored at its start node.</summary>
    public IReadOnlyList<TaxiRouteOverlayArrow> Arrows { get; init; } = [];
    /// <summary>Hold-short / ILS hold-short / runway nodes needing a wait marker.</summary>
    public IReadOnlyList<TaxiRouteOverlayHoldMarker> HoldMarkers { get; init; } = [];
    /// <summary>HUD lines for the map window, derived verbatim from the guidance HUD text.</summary>
    public IReadOnlyList<string> HudLines { get; init; } = [];
    public string? NextNodeId { get; init; }
    public TaxiDeviationState Deviation { get; init; }
    public IReadOnlyList<AirportMapIssue> Issues { get; init; } = [];
}

public sealed record TaxiRouteOverlayNode(
    string NodeId, AirportGroundPoint Point, string? TaxiwayName, TaxiStop Stop, bool IsNextNode);

/// <summary>
/// Green arrow segment from a route node towards the following node.
/// Tip is shortened to the segment end when the segment is shorter
/// than the configured arrow length; direction is never invented.
/// </summary>
public sealed record TaxiRouteOverlayArrow(
    string FromNodeId, string ToNodeId, AirportGroundPoint From, AirportGroundPoint Tip,
    double BearingDegrees, bool IsActiveSegment);

public sealed record TaxiRouteOverlayHoldMarker(
    string NodeId, AirportGroundPoint Point, TaxiStop Stop, bool IsNextNode, string Label);

public sealed record TaxiRouteOverlayRequest
{
    public IReadOnlyList<TaxiGuidanceNode?>? RouteNodes { get; init; }
    public TaxiGuidanceResult? Guidance { get; init; }
    public TaxiRouteOverlayOptions? Options { get; init; }
}

public sealed record TaxiRouteOverlayOptions
{
    /// <summary>Green arrow length, metres. Project design value for map rendering.</summary>
    public double ArrowLengthMeters { get; init; } = 25;
    /// <summary>
    /// Maximum HUD lines. Guidance text needing more lines is rejected
    /// rather than truncated, so safety wording is never dropped.
    /// </summary>
    public int MaxHudLines { get; init; } = 4;
}
