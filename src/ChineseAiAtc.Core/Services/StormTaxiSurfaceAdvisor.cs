// Adapted from StormATC contributors (MIT, 2026).
// Upstream: 659e5deb80ebe6c1b95234db6ea5c6e89f96b0ec
// src/StormATC.Domain/Airports/TaxiSurfaceAdvisor.cs (Locate, Analyze,
// ClassifyTurn, ProjectToSegment). See THIRD_PARTY_NOTICES.md for full notice.
using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public enum StormTaxiSurfaceKind { Unknown, Ambiguous, Stand, Taxiway, ClosedTaxiway, Runway }
public enum StormTaxiTurnDirection { Straight, Left, Right }
public enum StormTaxiProgressKind { Unknown, Ambiguous, OffRoute, OnRoute }

public sealed record StormTaxiSurfacePosition(StormTaxiSurfaceKind Kind,
    string? Label = null, int? StandIndex = null, double? OffsetMeters = null)
{
    public static StormTaxiSurfacePosition Unknown { get; } = new(StormTaxiSurfaceKind.Unknown);
}

public sealed record StormTaxiRouteProgress(StormTaxiProgressKind Kind, double? OffsetMeters = null,
    double? RemainingMeters = null, double? DistanceToNextMeters = null, string? CurrentTaxiway = null,
    string? NextTaxiway = null, StormTaxiTurnDirection? NextTurn = null,
    bool NearHold = false, bool AtHold = false)
{
    public static StormTaxiRouteProgress Unknown { get; } = new(StormTaxiProgressKind.Unknown);
}

/// <summary>
/// Instrument-independent, geometry-only simulator display. The upstream nearest
/// stand/segment, route progress and turn classification work in our existing
/// local metre plane. No sign assets, clearance or aircraft movement are implied.
/// </summary>
public static class StormTaxiSurfaceAdvisor
{
    private const double StandCaptureRadiusMeters = 45;
    // Project display thresholds: deliberately do not snap to an arbitrarily
    // remote segment or choose between equally close, distinct features.
    private const double SurfaceToleranceMeters = 35, OnRouteToleranceMeters = 35,
        AmbiguityMeters = 5, SameJunctionMeters = 10;
    private readonly record struct SegmentProjection(double Fraction, double DistanceMeters);

    public static StormTaxiSurfacePosition Locate(AirportGroundMap map, AirportGroundPoint position)
    {
        if (!Finite(position)) return StormTaxiSurfacePosition.Unknown;
        // A point inside the known pavement must not be labelled as an adjacent
        // taxiway. This is only a geometric footprint, not a runway occupancy fact.
        var runway = map.Features.Where(f => f.GeometryReliable && f.Layer == AirportMapLayerKind.Runways
            && f.Shape == AirportGroundShape.Polygon && f.Points.Count == 4 && f.Points.All(Finite))
            .FirstOrDefault(f => LocalTcTaxiPreviewGraph.Touches(position, position, f.Points));
        if (runway is not null) return new(StormTaxiSurfaceKind.Runway, runway.Name, OffsetMeters: 0);

        var stands = new List<(AirportGroundFeature Feature, int Index, double Distance)>();
        foreach (var f in map.Features)
        {
            if (!f.GeometryReliable || f.Layer != AirportMapLayerKind.Stands
                || f.Shape != AirportGroundShape.Point || f.Points.Count != 1 || !Finite(f.Points[0])
                || !f.FeatureId.StartsWith("stand-", StringComparison.Ordinal)
                || !int.TryParse(f.FeatureId.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                || index is < 0 or > 65534) continue;
            var distance = Distance(position, f.Points[0]);
            if (distance <= StandCaptureRadiusMeters) stands.Add((f, index, distance));
        }
        if (stands.Count > 0)
        {
            var closest = stands.MinBy(s => s.Distance);
            if (stands.Any(s => s.Index != closest.Index && s.Distance - closest.Distance <= AmbiguityMeters))
                return new(StormTaxiSurfaceKind.Ambiguous, OffsetMeters: closest.Distance);
            return new(StormTaxiSurfaceKind.Stand, closest.Feature.Name, closest.Index, closest.Distance);
        }

        var paths = new List<(AirportGroundFeature Feature, StormTaxiSurfaceKind Kind, double Distance)>();
        foreach (var f in map.Features)
        {
            if (!f.GeometryReliable || f.Layer != AirportMapLayerKind.Taxiways
                || f.Shape != AirportGroundShape.Polyline || f.Points.Count != 2
                || !f.Points.All(Finite) || f.Points[0] == f.Points[1]
                || !f.FeatureId.StartsWith("taxipath-", StringComparison.Ordinal)) continue;
            var distance = ProjectToSegment(position, f.Points[0], f.Points[1]).DistanceMeters;
            if (distance > SurfaceToleranceMeters) continue;
            paths.Add((f, f.FeatureId.StartsWith("taxipath-closed-", StringComparison.Ordinal)
                ? StormTaxiSurfaceKind.ClosedTaxiway : StormTaxiSurfaceKind.Taxiway, distance));
        }
        if (paths.Count == 0) return StormTaxiSurfacePosition.Unknown;
        var best = paths.MinBy(p => p.Distance);
        // Same named taxiway can consist of multiple segments at a junction;
        // different names, a closed segment or distinct unnamed segments remain ambiguous.
        var nameKnown = !string.IsNullOrWhiteSpace(best.Feature.Name) && best.Feature.Name != "滑行道";
        if (paths.Any(p => p.Feature.FeatureId != best.Feature.FeatureId
            && p.Distance - best.Distance <= AmbiguityMeters
            && (!nameKnown || p.Kind != best.Kind || !string.Equals(p.Feature.Name, best.Feature.Name, StringComparison.OrdinalIgnoreCase))))
            return new(StormTaxiSurfaceKind.Ambiguous, OffsetMeters: best.Distance);
        return new(best.Kind, nameKnown ? best.Feature.Name : null, OffsetMeters: best.Distance);
    }

    /// <summary>Progress along our exact selected geometry preview, never an issued clearance.</summary>
    public static StormTaxiRouteProgress Analyze(LocalTcTaxiRoutePreview route, AirportGroundPoint position)
    {
        if (!Finite(position) || route.Points.Count is < 2 or > 20_001
            || route.Names.Count != route.Points.Count - 1 || route.PathIds.Count != route.Names.Count
            || route.Points.Any(p => !Finite(p))) return StormTaxiRouteProgress.Unknown;
        int closestIndex = -1;
        var closestProjection = new SegmentProjection(0, double.MaxValue);
        var lengths = new double[route.Names.Count];
        var cumulative = new double[route.Points.Count];
        var projections = new SegmentProjection[route.Names.Count];
        for (int i = 0; i < lengths.Length; i++)
        {
            var from = route.Points[i];
            var to = route.Points[i + 1];
            lengths[i] = Distance(from, to);
            if (lengths[i] <= 0) return StormTaxiRouteProgress.Unknown;
            cumulative[i + 1] = cumulative[i] + lengths[i];
            var projection = ProjectToSegment(position, from, to);
            projections[i] = projection;
            if (projection.DistanceMeters < closestProjection.DistanceMeters)
            {
                closestProjection = projection;
                closestIndex = i;
            }
        }
        if (closestIndex < 0) return StormTaxiRouteProgress.Unknown;
        if (closestProjection.DistanceMeters > OnRouteToleranceMeters)
            return new(StormTaxiProgressKind.OffRoute, closestProjection.DistanceMeters);
        var along = cumulative[closestIndex] + lengths[closestIndex] * closestProjection.Fraction;
        for (int i = 0; i < lengths.Length; i++)
        {
            if (i == closestIndex || projections[i].DistanceMeters - closestProjection.DistanceMeters > AmbiguityMeters) continue;
            var otherAlong = cumulative[i] + lengths[i] * projections[i].Fraction;
            if (Math.Abs(otherAlong - along) > SameJunctionMeters)
                return new(StormTaxiProgressKind.Ambiguous, closestProjection.DistanceMeters);
        }
        var remaining = lengths[closestIndex] * (1 - closestProjection.Fraction);
        for (int i = closestIndex + 1; i < lengths.Length; i++) remaining += lengths[i];
        var currentTaxiway = route.Names[closestIndex];
        int nextChangeIndex = -1;
        StormTaxiTurnDirection? nextTurn = null;
        // Upstream detects the next name change; additionally recognise real
        // geometry turns where the simulator retains the same taxiway name.
        for (int i = closestIndex + 1; i < lengths.Length; i++)
        {
            var turn = ClassifyTurn(Bearing(route.Points[i], route.Points[i + 1])
                - Bearing(route.Points[i - 1], route.Points[i]));
            if (!string.Equals(route.Names[i], currentTaxiway, StringComparison.OrdinalIgnoreCase)
                || turn != StormTaxiTurnDirection.Straight)
            {
                nextChangeIndex = i;
                nextTurn = turn;
                break;
            }
        }
        var atHold = remaining <= 20 && Distance(position, route.Points[^1]) <= 20;
        return new(StormTaxiProgressKind.OnRoute, closestProjection.DistanceMeters, remaining,
            atHold ? null : nextChangeIndex >= 0 ? Math.Max(0, cumulative[nextChangeIndex] - along) : remaining,
            currentTaxiway, atHold || nextChangeIndex < 0 ? null : route.Names[nextChangeIndex],
            atHold ? null : nextTurn, NearHold: remaining <= 150, AtHold: atHold);
    }

    private static StormTaxiTurnDirection ClassifyTurn(double deltaDegrees)
    {
        double normalized = ((deltaDegrees + 540) % 360) - 180;
        return normalized switch
        {
            < -25 => StormTaxiTurnDirection.Left,
            > 25 => StormTaxiTurnDirection.Right,
            _ => StormTaxiTurnDirection.Straight,
        };
    }

    private static SegmentProjection ProjectToSegment(AirportGroundPoint point,
        AirportGroundPoint start, AirportGroundPoint end)
    {
        double startX = start.EastMeters - point.EastMeters;
        double startY = start.NorthMeters - point.NorthMeters;
        double endX = end.EastMeters - point.EastMeters;
        double endY = end.NorthMeters - point.NorthMeters;
        double dx = endX - startX;
        double dy = endY - startY;
        double denominator = (dx * dx) + (dy * dy);
        double fraction = denominator <= double.Epsilon ? 0
            : Math.Clamp(-((startX * dx) + (startY * dy)) / denominator, 0, 1);
        double nearestX = startX + (fraction * dx);
        double nearestY = startY + (fraction * dy);
        return new(fraction, Math.Sqrt((nearestX * nearestX) + (nearestY * nearestY)));
    }

    private static double Bearing(AirportGroundPoint a, AirportGroundPoint b) =>
        (Math.Atan2(b.EastMeters-a.EastMeters,b.NorthMeters-a.NorthMeters) * 180 / Math.PI + 360) % 360;
    private static double Distance(AirportGroundPoint a, AirportGroundPoint b) =>
        Math.Sqrt(Math.Pow(a.EastMeters-b.EastMeters,2) + Math.Pow(a.NorthMeters-b.NorthMeters,2));
    private static bool Finite(AirportGroundPoint p) => double.IsFinite(p.EastMeters) && double.IsFinite(p.NorthMeters)
        && Math.Abs(p.EastMeters) <= 40_000 && Math.Abs(p.NorthMeters) <= 40_000;
}
