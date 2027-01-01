using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 机位/滑行道位置与滑行路线进度分析。逻辑移植自 StormATC 的 TaxiSurfaceAdvisor（MIT），
/// 适配本插件的 TaxiGraphNode / TaxiGraphEdgeInput / TaxiRouteResult。
/// </summary>
public static class TaxiSurfaceAdvisor
{
    private const double StandCaptureRadiusMeters = 45d;
    private const double OnRouteToleranceMeters = 80d;
    private const double DestinationToleranceMeters = 20d;
    private const double HoldShortApproachMeters = 150d;
    private const double EarthRadiusMeters = 6371000d;

    public static TaxiSurfacePosition Locate(
        IReadOnlyList<TaxiGraphNode> nodes,
        IReadOnlyList<TaxiGraphEdgeInput> edges,
        double latitude,
        double longitude)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(edges);
        var nodeMap = BuildNodeMap(nodes);

        TaxiGraphNode? closestStand = null;
        double standDistance = double.MaxValue;
        foreach (var node in nodeMap.Values)
        {
            if (!IsStand(node)) continue;
            double distance = Haversine(latitude, longitude, node.Latitude, node.Longitude);
            if (distance < standDistance)
            {
                standDistance = distance;
                closestStand = node;
            }
        }

        if (closestStand is not null && standDistance <= StandCaptureRadiusMeters)
        {
            return new TaxiSurfacePosition
            {
                Found = true,
                StandName = closestStand.StandName,
                NearestNodeName = closestStand.Id,
                OffsetMeters = standDistance
            };
        }

        TaxiGraphEdgeInput? closestEdge = null;
        double edgeDistance = double.MaxValue;
        double edgeFraction = 0d;
        foreach (var edge in edges)
        {
            if (edge is null) continue;
            if (!nodeMap.TryGetValue(edge.From, out var from) || !nodeMap.TryGetValue(edge.To, out var to))
                continue;
            var projection = ProjectToSegment(latitude, longitude, from, to);
            if (projection.DistanceMeters < edgeDistance)
            {
                edgeDistance = projection.DistanceMeters;
                edgeFraction = projection.Fraction;
                closestEdge = edge;
            }
        }

        if (closestEdge is null)
        {
            TaxiGraphNode? nearest = null;
            double nearestDistance = double.MaxValue;
            foreach (var node in nodeMap.Values)
            {
                double distance = Haversine(latitude, longitude, node.Latitude, node.Longitude);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = node;
                }
            }
            return nearest is null
                ? TaxiSurfacePosition.NotFound
                : new TaxiSurfacePosition
                {
                    Found = true,
                    StandName = nearest.StandName,
                    NearestNodeName = nearest.Id,
                    OffsetMeters = nearestDistance
                };
        }

        string nearestNode = edgeFraction < 0.5d ? closestEdge.From : closestEdge.To;
        return new TaxiSurfacePosition
        {
            Found = true,
            TaxiwayName = closestEdge.Name,
            NearestNodeName = nearestNode,
            OffsetMeters = edgeDistance
        };
    }

    public static TaxiRouteProgress Analyze(
        IReadOnlyList<TaxiGraphNode> nodes,
        IReadOnlyList<TaxiGraphEdgeInput> edges,
        TaxiRouteResult? route,
        double latitude,
        double longitude)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(edges);
        if (route is null || route.Path.Count == 0)
        {
            return TaxiRouteProgress.NotFound with
            {
                SurfacePosition = Locate(nodes, edges, latitude, longitude)
            };
        }

        var surface = Locate(nodes, edges, latitude, longitude);
        if (route.Path.Count == 1)
        {
            return new TaxiRouteProgress
            {
                Found = true,
                IsOnRoute = true,
                IsAtDestination = true,
                SurfacePosition = surface,
                RemainingDistanceMeters = 0,
                DistanceToNextInstructionMeters = 0
            };
        }

        var nodeMap = BuildNodeMap(nodes);
        var routeEdges = BuildRouteEdges(route, nodeMap, edges);
        if (routeEdges.Count == 0 || routeEdges.Count != route.Path.Count - 1)
        {
            return TaxiRouteProgress.NotFound with { SurfacePosition = surface };
        }

        int closestIndex = -1;
        SegmentProjection closestProjection = default;
        double closestDistance = double.MaxValue;
        for (int i = 0; i < routeEdges.Count; i++)
        {
            var from = routeEdges[i].From;
            var to = routeEdges[i].To;
            var projection = ProjectToSegment(latitude, longitude, from, to);
            if (projection.DistanceMeters < closestDistance)
            {
                closestDistance = projection.DistanceMeters;
                closestIndex = i;
                closestProjection = projection;
            }
        }

        if (closestIndex < 0)
            return TaxiRouteProgress.NotFound with { SurfacePosition = surface };

        var currentEdge = routeEdges[closestIndex].Edge;
        double remaining = routeEdges[closestIndex].Length * (1 - closestProjection.Fraction);
        for (int i = closestIndex + 1; i < routeEdges.Count; i++) remaining += routeEdges[i].Length;

        int nextChangeIndex = -1;
        for (int i = closestIndex + 1; i < routeEdges.Count; i++)
        {
            if (!string.Equals(routeEdges[i].Edge.Name, currentEdge.Name, StringComparison.OrdinalIgnoreCase))
            {
                nextChangeIndex = i;
                break;
            }
        }

        double distanceToInstruction = remaining;
        string? nextTaxiway = null;
        TaxiTurnDirection? nextTurn = null;
        IReadOnlyList<TaxiwaySignCue> signCues = Array.Empty<TaxiwaySignCue>();

        if (nextChangeIndex >= 0)
        {
            distanceToInstruction = routeEdges[closestIndex].Length * (1 - closestProjection.Fraction);
            for (int i = closestIndex + 1; i < nextChangeIndex; i++)
                distanceToInstruction += routeEdges[i].Length;

            nextTaxiway = routeEdges[nextChangeIndex].Edge.Name;
            if (nextChangeIndex > 0 && nextChangeIndex + 1 <= routeEdges.Count)
            {
                string beforeId = routeEdges[nextChangeIndex - 1].From.Id;
                string junctionId = routeEdges[nextChangeIndex].From.Id;
                string afterId = routeEdges[nextChangeIndex].To.Id;
                if (nodeMap.TryGetValue(beforeId, out var before)
                    && nodeMap.TryGetValue(junctionId, out var junction)
                    && nodeMap.TryGetValue(afterId, out var after))
                {
                    double inboundBearing = Bearing(before, junction);
                    double outboundBearing = Bearing(junction, after);
                    nextTurn = ClassifyTurn(outboundBearing - inboundBearing);
                    signCues = BuildJunctionSignCues(nodeMap, edges, junctionId, beforeId, nextTaxiway, inboundBearing);
                }
            }
        }

        string destinationId = route.Path[^1];
        nodeMap.TryGetValue(destinationId, out var destination);
        bool atDestination = remaining <= DestinationToleranceMeters;
        bool approachingHoldShort = destination is not null && IsHoldingPoint(destination)
                                     && remaining <= HoldShortApproachMeters;

        return new TaxiRouteProgress
        {
            Found = true,
            IsOnRoute = closestProjection.DistanceMeters <= OnRouteToleranceMeters,
            IsAtDestination = atDestination,
            IsApproachingHoldShort = approachingHoldShort,
            SurfacePosition = surface with
            {
                TaxiwayName = currentEdge.Name,
                OffsetMeters = closestProjection.DistanceMeters
            },
            CurrentTaxiway = currentEdge.Name,
            NextTaxiway = nextTaxiway,
            NextTurn = nextTurn,
            DistanceToNextInstructionMeters = distanceToInstruction,
            RemainingDistanceMeters = remaining,
            JunctionSignCues = signCues
        };
    }

    private sealed record RouteEdge(TaxiGraphEdgeInput Edge, TaxiGraphNode From, TaxiGraphNode To, double Length);

    private static List<RouteEdge> BuildRouteEdges(
        TaxiRouteResult route,
        Dictionary<string, TaxiGraphNode> nodes,
        IReadOnlyList<TaxiGraphEdgeInput> edges)
    {
        var result = new List<RouteEdge>();
        for (int i = 0; i < route.Path.Count - 1; i++)
        {
            string a = route.Path[i];
            string b = route.Path[i + 1];
            if (!nodes.TryGetValue(a, out var from) || !nodes.TryGetValue(b, out var to)) continue;
            TaxiGraphEdgeInput? match = edges.FirstOrDefault(edge =>
                edge is not null
                && ((string.Equals(edge.From, a, StringComparison.OrdinalIgnoreCase)
                     && string.Equals(edge.To, b, StringComparison.OrdinalIgnoreCase))
                    || (string.Equals(edge.From, b, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(edge.To, a, StringComparison.OrdinalIgnoreCase))));
            if (match is null) continue;
            double length = match.DistanceMeters ?? Haversine(from.Latitude, from.Longitude, to.Latitude, to.Longitude);
            result.Add(new RouteEdge(match, from, to, length));
        }
        return result;
    }

    private static IReadOnlyList<TaxiwaySignCue> BuildJunctionSignCues(
        Dictionary<string, TaxiGraphNode> nodes,
        IReadOnlyList<TaxiGraphEdgeInput> edges,
        string junctionId,
        string inboundId,
        string clearedTaxiway,
        double inboundBearing)
    {
        var cues = new List<TaxiwaySignCue>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var edge in edges)
        {
            if (edge is null || string.IsNullOrWhiteSpace(edge.Name)) continue;
            string? outboundId = null;
            if (string.Equals(edge.From, junctionId, StringComparison.OrdinalIgnoreCase)) outboundId = edge.To;
            else if (string.Equals(edge.To, junctionId, StringComparison.OrdinalIgnoreCase)) outboundId = edge.From;
            else continue;
            if (string.Equals(outboundId, inboundId, StringComparison.OrdinalIgnoreCase)) continue;
            string key = edge.Name + "|" + outboundId;
            if (!seen.Add(key)) continue;
            if (!nodes.TryGetValue(junctionId, out var junction) || !nodes.TryGetValue(outboundId!, out var outbound)) continue;
            double outboundBearing = Bearing(junction, outbound);
            cues.Add(new TaxiwaySignCue
            {
                TaxiwayName = edge.Name,
                Direction = ClassifyTurn(outboundBearing - inboundBearing),
                IsClearedRoute = string.Equals(edge.Name, clearedTaxiway, StringComparison.OrdinalIgnoreCase)
            });
        }
        return cues;
    }

    private static Dictionary<string, TaxiGraphNode> BuildNodeMap(IReadOnlyList<TaxiGraphNode> nodes)
    {
        var map = new Dictionary<string, TaxiGraphNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in nodes)
        {
            if (node is null || string.IsNullOrWhiteSpace(node.Id)) continue;
            map[node.Id] = node;
        }
        return map;
    }

    private static bool IsStand(TaxiGraphNode node) =>
        !string.IsNullOrWhiteSpace(node.StandName)
        || node.Usage.Equals("stand", StringComparison.OrdinalIgnoreCase)
        || node.Usage.Equals("gate", StringComparison.OrdinalIgnoreCase)
        || node.Usage.Equals("parking", StringComparison.OrdinalIgnoreCase);

    private static bool IsHoldingPoint(TaxiGraphNode node) =>
        node.Usage.Equals("hold", StringComparison.OrdinalIgnoreCase)
        || node.Usage.Equals("holding", StringComparison.OrdinalIgnoreCase)
        || node.Usage.Equals("holdingpoint", StringComparison.OrdinalIgnoreCase)
        || node.Id.Contains("等待", StringComparison.Ordinal)
        || node.Id.Contains("hold", StringComparison.OrdinalIgnoreCase);

    private static TaxiTurnDirection ClassifyTurn(double deltaDegrees)
    {
        double delta = ((deltaDegrees % 360d) + 360d) % 360d;
        if (delta <= 25d || delta >= 335d) return TaxiTurnDirection.Straight;
        return delta < 180d ? TaxiTurnDirection.Right : TaxiTurnDirection.Left;
    }

    private readonly record struct SegmentProjection(double DistanceMeters, double Fraction);

    private static SegmentProjection ProjectToSegment(
        double latitude,
        double longitude,
        TaxiGraphNode from,
        TaxiGraphNode to)
    {
        // 以 from 为原点的局部平面近似（米）。
        double latRad = from.Latitude * Math.PI / 180d;
        double metersPerDegLat = 111320d;
        double metersPerDegLon = 111320d * Math.Cos(latRad);

        double ax = 0d, ay = 0d;
        double bx = (to.Longitude - from.Longitude) * metersPerDegLon;
        double by = (to.Latitude - from.Latitude) * metersPerDegLat;
        double px = (longitude - from.Longitude) * metersPerDegLon;
        double py = (latitude - from.Latitude) * metersPerDegLat;

        double dx = bx - ax, dy = by - ay;
        double lengthSquared = dx * dx + dy * dy;
        double fraction = lengthSquared <= 1e-9
            ? 0d
            : Math.Clamp(((px - ax) * dx + (py - ay) * dy) / lengthSquared, 0d, 1d);
        double cx = ax + fraction * dx;
        double cy = ay + fraction * dy;
        double distance = Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
        return new SegmentProjection(distance, fraction);
    }

    private static double Bearing(TaxiGraphNode from, TaxiGraphNode to)
    {
        double lat1 = from.Latitude * Math.PI / 180d;
        double lat2 = to.Latitude * Math.PI / 180d;
        double dLon = (to.Longitude - from.Longitude) * Math.PI / 180d;
        double y = Math.Sin(dLon) * Math.Cos(lat2);
        double x = Math.Cos(lat1) * Math.Sin(lat2) - Math.Sin(lat1) * Math.Cos(lat2) * Math.Cos(dLon);
        double bearing = Math.Atan2(y, x) * 180d / Math.PI;
        return (bearing + 360d) % 360d;
    }

    private static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = (lat2 - lat1) * Math.PI / 180d;
        double dLon = (lon2 - lon1) * Math.PI / 180d;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                   + Math.Cos(lat1 * Math.PI / 180d) * Math.Cos(lat2 * Math.PI / 180d)
                   * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusMeters * c;
    }
}
