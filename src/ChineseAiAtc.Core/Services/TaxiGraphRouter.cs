using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 滑行路线规划器。逻辑移植自 OpenFrequency 的 TaxiRouter（MIT）：
/// 加权 Dijkstra，跑道穿越惩罚 4000、热点 600、道面复杂度、转弯惩罚、大机型与低能见度附加项。
/// </summary>
public sealed class TaxiGraphRouter
{
    private const double RadiusMeters = 6371000.0;

    private sealed class NodeState
    {
        public string Id { get; set; } = string.Empty;
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public string Usage { get; set; } = "both";
        public string StandName { get; set; } = string.Empty;
        public bool Hotspot { get; set; }
        public int Degree { get; set; }
    }

    private sealed class EdgeState
    {
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public double DistanceMeters { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Kind { get; set; } = "taxiway";
        public string Direction { get; set; } = "twoway";
        public double WidthMeters { get; set; }
        public string Surface { get; set; } = string.Empty;
        public bool RunwayCrossing { get; set; }
        public IReadOnlyList<string> RunwayNames { get; set; } = Array.Empty<string>();
    }

    private readonly record struct SearchState(string Node, string Previous);
    private sealed record PathResult(double Cost, IReadOnlyList<string> Nodes, IReadOnlyList<EdgeState> Edges);

    private readonly Dictionary<string, NodeState> _nodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<(NodeState To, EdgeState Edge)>> _adjacency =
        new(StringComparer.OrdinalIgnoreCase);

    public string? AirportIcao { get; private set; }
    public int NodeCount => _nodes.Count;
    public int EdgeCount { get; private set; }

    public void LoadAirport(
        string airportIcao,
        IEnumerable<TaxiGraphNode> nodes,
        IEnumerable<TaxiGraphEdgeInput> edges)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(edges);
        _nodes.Clear();
        _adjacency.Clear();
        AirportIcao = airportIcao;
        EdgeCount = 0;

        foreach (var node in nodes)
        {
            if (string.IsNullOrWhiteSpace(node.Id)) continue;
            _nodes[node.Id] = new NodeState
            {
                Id = node.Id,
                Latitude = node.Latitude,
                Longitude = node.Longitude,
                Usage = string.IsNullOrWhiteSpace(node.Usage) ? "both" : node.Usage,
                StandName = node.StandName ?? string.Empty
            };
            _adjacency[node.Id] = new List<(NodeState, EdgeState)>();
        }

        foreach (var input in edges)
        {
            if (string.IsNullOrWhiteSpace(input.From) || string.IsNullOrWhiteSpace(input.To)) continue;
            if (!_nodes.TryGetValue(input.From, out var from) || !_nodes.TryGetValue(input.To, out var to)) continue;

            var distance = input.DistanceMeters ?? HaversineDistance(from.Latitude, from.Longitude, to.Latitude, to.Longitude);
            var runway = string.Equals(input.Kind, "runway", StringComparison.OrdinalIgnoreCase);
            var edge = new EdgeState
            {
                From = from.Id,
                To = to.Id,
                DistanceMeters = distance,
                Name = input.Name ?? string.Empty,
                Kind = input.Kind ?? "taxiway",
                Direction = input.Direction ?? "twoway",
                WidthMeters = input.WidthMeters,
                Surface = input.Surface ?? string.Empty,
                RunwayCrossing = runway,
                RunwayNames = runway ? ParseRunwayNames(input.Name) : Array.Empty<string>()
            };

            switch ((input.Direction ?? "twoway").Trim().ToLowerInvariant())
            {
                case "forward":
                case "oneway":
                    AddAdjacency(from, to, edge);
                    break;
                case "backward":
                    AddAdjacency(to, from, edge);
                    break;
                default:
                    AddAdjacency(from, to, edge);
                    AddAdjacency(to, from, edge);
                    break;
            }
            EdgeCount++;
        }

        foreach (var pair in _adjacency)
        {
            var node = _nodes[pair.Key];
            node.Degree = pair.Value.Count;
            node.Hotspot = pair.Value.Count >= 4 || pair.Value.Any(item => item.Edge.RunwayCrossing);
        }
    }

    public string? FindNearestNode(double latitude, double longitude, string? usage = null)
    {
        if (_nodes.Count == 0) return null;
        string? bestId = null;
        var bestDistance = double.MaxValue;
        foreach (var node in _nodes.Values)
        {
            if (!string.IsNullOrWhiteSpace(usage) && !string.Equals(node.Usage, usage, StringComparison.OrdinalIgnoreCase))
                continue;
            var distance = HaversineDistance(latitude, longitude, node.Latitude, node.Longitude);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestId = node.Id;
            }
        }
        return bestId;
    }

    public IReadOnlyList<string> FindRunwayEntryNodes(IReadOnlyList<string>? preferredRunways = null)
    {
        var wanted = (preferredRunways ?? Array.Empty<string>())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim().ToUpperInvariant())
            .ToList();
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var list in _adjacency.Values)
        {
            foreach (var (_, edge) in list)
            {
                if (!edge.RunwayCrossing) continue;
                if (wanted.Count > 0 && edge.RunwayNames.Count > 0)
                {
                    var matches = wanted.Any(runway => edge.RunwayNames.Any(name =>
                        name.Equals(runway, StringComparison.OrdinalIgnoreCase)
                        || name.Contains(runway, StringComparison.OrdinalIgnoreCase)));
                    if (!matches) continue;
                }
                if (seen.Add(edge.From)) result.Add(edge.From);
                if (seen.Add(edge.To)) result.Add(edge.To);
            }
        }
        return result;
    }

    public TaxiRouteResult? SuggestRoute(TaxiRouteQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (_nodes.Count == 0) return null;
        if (!string.IsNullOrWhiteSpace(query.AirportIcao)
            && AirportIcao is not null
            && !string.Equals(query.AirportIcao, AirportIcao, StringComparison.OrdinalIgnoreCase))
            return null;

        var start = FindNearestNode(query.Latitude, query.Longitude);
        if (start is null) return null;
        var endCandidates = FindRunwayEntryNodes(query.PreferredRunways);
        if (endCandidates.Count == 0) return null;

        TaxiRouteResult? best = null;
        foreach (var end in endCandidates)
        {
            var path = FindPath(start, end, query.AircraftSize, query.LowVisibility);
            if (path is null) continue;
            var candidate = BuildResult(start, end, path!);
            if (best is null || candidate.Cost < best.Cost) best = candidate;
        }
        return best;
    }

    public string RunwayForNode(string nodeId)
    {
        if (!_adjacency.TryGetValue(nodeId, out var list)) return string.Empty;
        var names = new List<string>();
        foreach (var (_, edge) in list)
        {
            if (!edge.RunwayCrossing) continue;
            foreach (var name in edge.RunwayNames)
            {
                if (!string.IsNullOrWhiteSpace(name) && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
                    names.Add(name);
            }
        }
        return string.Join(" / ", names);
    }

    private void AddAdjacency(NodeState from, NodeState to, EdgeState edge)
    {
        if (!_adjacency.TryGetValue(from.Id, out var list))
        {
            list = new List<(NodeState, EdgeState)>();
            _adjacency[from.Id] = list;
        }
        list.Add((to, edge));
    }

    private PathResult? FindPath(string start, string end, string aircraftSize, bool lowVisibility)
    {
        var queue = new PriorityQueue<SearchState, double>();
        var best = new Dictionary<SearchState, double>();
        var parent = new Dictionary<SearchState, (SearchState Previous, EdgeState Edge)>();
        var initial = new SearchState(start, string.Empty);
        best[initial] = 0d;
        queue.Enqueue(initial, 0d);

        while (queue.TryDequeue(out var state, out var cost))
        {
            if (best.TryGetValue(state, out var known) && cost > known + 1e-9) continue;
            if (string.Equals(state.Node, end, StringComparison.OrdinalIgnoreCase))
            {
                var nodes = new List<string>();
                var edges = new List<EdgeState>();
                var cursor = state;
                while (true)
                {
                    nodes.Add(cursor.Node);
                    if (!parent.TryGetValue(cursor, out var link)) break;
                    edges.Add(link.Edge);
                    cursor = link.Previous;
                }
                nodes.Reverse();
                edges.Reverse();
                return new PathResult(cost, nodes, edges);
            }

            if (!_adjacency.TryGetValue(state.Node, out var adjacency)) continue;
            foreach (var (nextNode, edge) in adjacency)
            {
                if (state.Previous.Length > 0
                    && string.Equals(nextNode.Id, state.Previous, StringComparison.OrdinalIgnoreCase))
                    continue;
                var stepCost = EdgeCost(state.Previous, state.Node, nextNode.Id, edge, aircraftSize, lowVisibility);
                var nextState = new SearchState(nextNode.Id, state.Node);
                var nextCost = cost + stepCost;
                if (best.TryGetValue(nextState, out var existing) && nextCost >= existing) continue;
                best[nextState] = nextCost;
                parent[nextState] = (state, edge);
                queue.Enqueue(nextState, nextCost);
            }
        }
        return null;
    }

    private double EdgeCost(
        string previousId,
        string currentId,
        string neighborId,
        EdgeState edge,
        string aircraftSize,
        bool lowVisibility)
    {
        var current = _nodes[currentId];
        var baseCost = edge.DistanceMeters;
        var runwayPenalty = edge.RunwayCrossing ? 4000d : 0d;
        var hotspotPenalty = current.Hotspot ? 600d : 0d;
        var complexityPenalty = Math.Max(0, current.Degree - 2) * 45d;
        var turnPenalty = TurnPenalty(previousId, currentId, neighborId);

        var kind = (edge.Kind ?? string.Empty).ToLowerInvariant();
        var size = (aircraftSize ?? "medium").ToLowerInvariant();
        var largeAircraftPenalty = 0d;
        if (size is "heavy" or "large")
        {
            if (kind is "taxiway_link" or "apron_link") largeAircraftPenalty += 150d;
            if (turnPenalty > 160d) largeAircraftPenalty += 250d;
            if (edge.WidthMeters > 0d && edge.WidthMeters < 18d) largeAircraftPenalty += 300d;
        }
        if ((edge.Name ?? string.Empty).Contains("hotspot", StringComparison.OrdinalIgnoreCase))
            hotspotPenalty += 300d;

        var lowVisibilityPenalty = 0d;
        if (lowVisibility)
        {
            lowVisibilityPenalty += complexityPenalty * 0.8;
            lowVisibilityPenalty += hotspotPenalty * 0.5;
            if (turnPenalty > 0d) lowVisibilityPenalty += 100d;
        }

        return baseCost + runwayPenalty + hotspotPenalty + complexityPenalty + turnPenalty
               + largeAircraftPenalty + lowVisibilityPenalty;
    }

    private double TurnPenalty(string previousId, string currentId, string neighborId)
    {
        if (string.IsNullOrEmpty(previousId)) return 0d;
        if (!_nodes.TryGetValue(previousId, out var p1)
            || !_nodes.TryGetValue(currentId, out var p2)
            || !_nodes.TryGetValue(neighborId, out var p3))
            return 0d;
        var bearing1 = Bearing(p1.Latitude, p1.Longitude, p2.Latitude, p2.Longitude);
        var bearing2 = Bearing(p2.Latitude, p2.Longitude, p3.Latitude, p3.Longitude);
        var raw = bearing2 - bearing1 + 180d;
        var modulo = ((raw % 360d) + 360d) % 360d;
        var delta = Math.Abs(modulo - 180d);
        return delta * 4d;
    }

    private TaxiRouteResult BuildResult(string startId, string endId, PathResult path)
    {
        var taxiways = new List<string>();
        var runwayCrossings = 0;
        var distance = 0d;
        foreach (var edge in path.Edges)
        {
            if (edge.RunwayCrossing) runwayCrossings++;
            if (!string.IsNullOrWhiteSpace(edge.Name)
                && !edge.RunwayCrossing
                && !taxiways.Contains(edge.Name, StringComparer.OrdinalIgnoreCase))
                taxiways.Add(edge.Name);
            distance += edge.DistanceMeters;
        }
        return new TaxiRouteResult
        {
            AirportIcao = AirportIcao ?? string.Empty,
            StartNode = startId,
            EndNode = endId,
            TargetRunway = RunwayForNode(endId),
            Path = path.Nodes,
            Taxiways = taxiways,
            Cost = Math.Round(path.Cost, 1),
            DistanceMeters = Math.Round(distance, 1),
            RunwayCrossings = runwayCrossings
        };
    }

    private static IReadOnlyList<string> ParseRunwayNames(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Array.Empty<string>();
        var cleaned = name.Replace("runway", string.Empty, StringComparison.OrdinalIgnoreCase);
        return cleaned.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(item => item.Trim().ToUpperInvariant())
            .Where(item => item.Length > 0)
            .Distinct()
            .ToList();
    }

    private static double HaversineDistance(double lat1, double lon1, double lat2, double lon2)
    {
        var phi1 = lat1 * Math.PI / 180d;
        var phi2 = lat2 * Math.PI / 180d;
        var dPhi = (lat2 - lat1) * Math.PI / 180d;
        var dLambda = (lon2 - lon1) * Math.PI / 180d;
        var a = Math.Sin(dPhi / 2) * Math.Sin(dPhi / 2)
                + Math.Cos(phi1) * Math.Cos(phi2) * Math.Sin(dLambda / 2) * Math.Sin(dLambda / 2);
        return 2 * RadiusMeters * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double Bearing(double lat1, double lon1, double lat2, double lon2)
    {
        var phi1 = lat1 * Math.PI / 180d;
        var phi2 = lat2 * Math.PI / 180d;
        var dLambda = (lon2 - lon1) * Math.PI / 180d;
        var x = Math.Sin(dLambda) * Math.Cos(phi2);
        var y = Math.Cos(phi1) * Math.Sin(phi2)
                - Math.Sin(phi1) * Math.Cos(phi2) * Math.Cos(dLambda);
        return (Math.Atan2(x, y) * 180d / Math.PI + 360d) % 360d;
    }
}
