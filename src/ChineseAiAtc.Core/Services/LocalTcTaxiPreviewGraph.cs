using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed record LocalTcTaxiPreviewNode(TaxiNodeId Id, TaxiStop Stop, AirportGroundPoint Point, string Label);
public sealed record LocalTcTaxiPreviewLink(int Id, TaxiNodeId From, TaxiNodeId To, string? Name, bool UnnamedLane);
public sealed record LocalTcTaxiRoutePreview(string Airport, TaxiNodeId Origin, TaxiNodeId Destination,
    IReadOnlyList<int> PathIds, IReadOnlyList<AirportGroundPoint> Points, IReadOnlyList<string> Names,
    double LengthMeters)
{
    public bool IsArrival => Destination.Kind == TaxiNodeKind.Stand;
}

/// <summary>
/// Geometry-only preview from one simulator facility response. This is not a
/// ReviewedTaxiGraph: missing direction, aircraft performance, traffic and
/// permissions cannot be inferred from scenery topology. No clearance consumer.
/// Search adapted from LocalTC taxi_route.py (4524c4493dd02745eb5ec9721b21d8f532bb8af5),
/// TaxiGraph.shortest_path, sayable and _root, under AGPL-3.0-or-later.
/// </summary>
public sealed class LocalTcTaxiPreviewGraph
{
    // Source cost parameters, in metres of equivalent path cost.
    private const double TurnAroundMeters = 1500, SharpTurnDegrees = 120, StartFreeMeters = 100,
        TurnMeasureMeters = 3, NameChangeMeters = 150, UnnamedPenalty = 3;
    private static readonly Regex Designator = new(@"^[A-Z]{1,3}[0-9]{0,3}[A-Z]?$",
        RegexOptions.CultureInvariant);
    private static readonly Regex Numbered = new(@"^([A-Z]{1,2})([0-9]{1,3}[A-Z]?)?$",
        RegexOptions.CultureInvariant);
    private static readonly Regex LinkName = new(@"^LINK([0-9]{1,3}[A-Z]?)$",
        RegexOptions.CultureInvariant);
    private sealed record Edge(TaxiNodeId To, int Id, double Length, string Name, string ActualName, double Cost);
    private readonly record struct State(TaxiNodeId Node, TaxiNodeId? Previous);
    private readonly Dictionary<TaxiNodeId, LocalTcTaxiPreviewNode> _nodes;
    private readonly Dictionary<TaxiNodeId, List<Edge>> _edges;
    public string Airport { get; }
    public IReadOnlyList<LocalTcTaxiPreviewNode> Stands { get; }
    public IReadOnlyList<LocalTcTaxiPreviewNode> Holds { get; }

    private LocalTcTaxiPreviewGraph(string airport, Dictionary<TaxiNodeId, LocalTcTaxiPreviewNode> nodes,
        Dictionary<TaxiNodeId, List<Edge>> edges)
    {
        Airport = airport;
        _nodes = nodes;
        _edges = edges;
        Stands = Array.AsReadOnly(nodes.Values.Where(n => n.Id.Kind == TaxiNodeKind.Stand && edges[n.Id].Count > 0)
            .OrderBy(n => n.Id.Index).ToArray());
        Holds = Array.AsReadOnly(nodes.Values.Where(n => IsHold(n.Stop) && edges[n.Id].Count > 0)
            .OrderBy(n => n.Id.Index).ToArray());
    }

    // The input is already filtered to observed taxi/path/parking rows by
    // the Host's native parser. Never reconnect scenery islands or invent links.
    public static LocalTcTaxiPreviewGraph? Create(AirportGroundMap map,
        IReadOnlyList<LocalTcTaxiPreviewNode> nodes, IReadOnlyList<LocalTcTaxiPreviewLink> links)
    {
        if (nodes.Count is < 2 or > 40_000 || links.Count is < 1 or > 20_000) return null;
        var runways = map.Features.Where(f => f.Layer == AirportMapLayerKind.Runways).ToArray();
        if (runways.Length is < 1 or > 128 || runways.Any(r => r.Shape != AirportGroundShape.Polygon
            || !r.GeometryReliable || r.Points.Count != 4 || r.Points.Any(p => !Finite(p)))) return null;
        var byId = new Dictionary<TaxiNodeId, LocalTcTaxiPreviewNode>();
        foreach (var n in nodes)
            if (n.Id.Kind is not (TaxiNodeKind.Point or TaxiNodeKind.Stand) || n.Id.Index is < 0 or > 65534
                || !Finite(n.Point) || (n.Stop != TaxiStop.Normal && !IsHold(n.Stop))
                || (n.Id.Kind == TaxiNodeKind.Stand && n.Stop != TaxiStop.Normal)
                || !byId.TryAdd(n.Id, n)) return null;
        var edges = byId.Keys.ToDictionary(id => id, _ => new List<Edge>());
        var ids = new HashSet<int>();
        foreach (var link in links.OrderBy(e => e.Id))
        {
            if (link.Id < 0 || !ids.Add(link.Id) || link.From.Kind != TaxiNodeKind.Point
                || link.From == link.To || !byId.TryGetValue(link.From, out var a)
                || !byId.TryGetValue(link.To, out var b)) return null;
            var length = Distance(a.Point, b.Point);
            if (length <= 0 || runways.Any(r => Touches(a.Point, b.Point, r.Points))) continue;
            var name = Sayable(link.Name);
            var cost = length * (link.UnnamedLane ? UnnamedPenalty : 1.0);
            // Upstream treats observed paths as undirected. This is expressly
            // only a preview; never represent this as a verified direction.
            edges[a.Id].Add(new(b.Id, link.Id, length, name, link.Name ?? "", cost));
            edges[b.Id].Add(new(a.Id, link.Id, length, name, link.Name ?? "", cost));
        }
        var graph = new LocalTcTaxiPreviewGraph(map.AirportRecordId, byId, edges);
        return graph.Stands.Count > 0 && graph.Holds.Count > 0 ? graph : null;
    }

    public LocalTcTaxiRoutePreview? Plan(TaxiNodeId origin, TaxiNodeId destination)
    {
        if (!_nodes.TryGetValue(origin, out var start) || start.Id.Kind != TaxiNodeKind.Stand
            || !_nodes.TryGetValue(destination, out var end) || !IsHold(end.Stop)) return null;
        return Search(start, new HashSet<TaxiNodeId> { destination }, null);
    }

    // Adapted from WilcoATC taxi.py plan_arrival: start on the observed layout,
    // try reachable free stands. Reuse the existing LocalTC search, never join
    // disconnected paths or cross a runway. Snap only onto an actual open edge.
    public LocalTcTaxiRoutePreview? PlanArrival(AirportGroundPoint position,
        IReadOnlySet<TaxiNodeId> eligibleStands)
    {
        if (!Finite(position) || eligibleStands.Count == 0) return null;
        var destinations = Stands.Where(s => eligibleStands.Contains(s.Id))
            .Select(s => s.Id).ToHashSet();
        if (destinations.Count == 0) return null;
        var candidates = new List<(TaxiNodeId From, Edge Edge, AirportGroundPoint Projection, double Offset)>();
        foreach (var (from, edges) in _edges)
        {
            if (from.Kind != TaxiNodeKind.Point) continue;
            var a = _nodes[from].Point;
            foreach (var edge in edges)
            {
                if (edge.To.Kind != TaxiNodeKind.Point || from.Index >= edge.To.Index) continue;
                var b = _nodes[edge.To].Point;
                var dx = b.EastMeters - a.EastMeters;
                var dy = b.NorthMeters - a.NorthMeters;
                var u = Math.Clamp(((position.EastMeters - a.EastMeters) * dx
                    + (position.NorthMeters - a.NorthMeters) * dy) / (dx * dx + dy * dy), 0, 1);
                var projected = new AirportGroundPoint(a.EastMeters + dx * u, a.NorthMeters + dy * u);
                var offset = Distance(position, projected);
                if (offset <= 35) candidates.Add((from, edge, projected, offset));
            }
        }
        if (candidates.Count == 0) return null;
        var best = candidates.MinBy(c => c.Offset);
        var close = candidates.Where(c => c.Offset - best.Offset <= 5).ToArray();
        if (close.Length > 1)
        {
            // Multiple nearby edges are safe to correlate only at a shared
            // actual node, not where parallel or disconnected paths overlap.
            var junctions = new[] { best.From, best.Edge.To }.Where(id =>
                _nodes[id].Stop == TaxiStop.Normal && Distance(best.Projection, _nodes[id].Point) <= 1
                && close.All(c => (c.From == id || c.Edge.To == id)
                    && Distance(c.Projection, _nodes[id].Point) <= 1)).ToArray();
            return junctions.Length == 1 ? Search(_nodes[junctions[0]], destinations, null) : null;
        }
        var routes = new List<LocalTcTaxiRoutePreview>();
        foreach (var endpoint in new[] { best.From, best.Edge.To })
        {
            var node = _nodes[endpoint];
            if (node.Stop != TaxiStop.Normal) continue;
            var partial = Distance(best.Projection, node.Point);
            var route = Search(node, destinations, partial <= 0.001 ? null : best.Edge.Id);
            if (route is null) continue;
            if (partial > 0.001)
                route = route with
                {
                    Points = Array.AsReadOnly(route.Points.Prepend(best.Projection).ToArray()),
                    PathIds = Array.AsReadOnly(route.PathIds.Prepend(best.Edge.Id).ToArray()),
                    Names = Array.AsReadOnly(route.Names.Prepend(best.Edge.ActualName).ToArray()),
                    LengthMeters = route.LengthMeters + partial
                };
            routes.Add(route);
        }
        return routes.OrderBy(r => r.LengthMeters).ThenBy(r => r.Destination.Index).FirstOrDefault();
    }

    private LocalTcTaxiRoutePreview? Search(LocalTcTaxiPreviewNode start,
        HashSet<TaxiNodeId> destinations, int? excludedEdge)
    {
        var origin = start.Id;
        var first = new State(origin, null);
        var dist = new Dictionary<State, double> { [first] = 0 };
        var prev = new Dictionary<State, (State State, Edge Edge)>();
        var came = new Dictionary<State, double?> { [first] = null };
        var on = new Dictionary<State, string> { [first] = "" };
        var queue = new PriorityQueue<State, (double Cost, int Order)>();
        queue.Enqueue(first, (0, 0));
        var counter = 0;
        while (queue.TryDequeue(out var state, out var priority))
        {
            if (priority.Cost > dist[state]) continue;
            var node = state.Node;
            if (destinations.Contains(node))
            {
                var path = new List<(TaxiNodeId Node, Edge Edge)>();
                for (var step = state; prev.TryGetValue(step, out var item); step = item.State)
                    path.Add((step.Node, item.Edge));
                path.Reverse();
                if (path.Count == 0 || path.Select(s => s.Node).Append(origin).Distinct().Count() != path.Count + 1)
                    return null;
                return new(Airport, origin, node,
                    Array.AsReadOnly(path.Select(s => s.Edge.Id).ToArray()),
                    Array.AsReadOnly(path.Select(s => _nodes[s.Node].Point).Prepend(start.Point).ToArray()),
                    Array.AsReadOnly(path.Select(s => s.Edge.ActualName).ToArray()),
                    path.Sum(s => s.Edge.Length));
            }
            var facing = came[state];
            foreach (var edge in _edges[node])
            {
                if (edge.Id == excludedEdge || edge.To == state.Previous || edge.To == origin
                    || (!destinations.Contains(edge.To) && (_nodes[edge.To].Stop != TaxiStop.Normal
                    || edge.To.Kind == TaxiNodeKind.Stand))) continue;
                var a = _nodes[node].Point;
                var b = _nodes[edge.To].Point;
                var cost = priority.Cost + edge.Cost;
                var shortEdge = edge.Length < TurnMeasureMeters;
                var bearing = shortEdge ? facing : (Math.Atan2(b.EastMeters - a.EastMeters,
                    b.NorthMeters - a.NorthMeters) * 180 / Math.PI + 360) % 360;
                if (facing.HasValue && bearing.HasValue && !shortEdge
                    && Distance(a, start.Point) >= StartFreeMeters
                    && Math.Abs((bearing.Value - facing.Value + 540) % 360 - 180) > SharpTurnDegrees)
                    cost += TurnAroundMeters;
                var name = on[state];
                var root = Root(edge.Name);
                if (root.Length > 0 && root != name)
                {
                    if (name.Length > 0) cost += NameChangeMeters;
                    name = root;
                }
                var next = new State(edge.To, node);
                if (dist.TryGetValue(next, out var old) && cost >= old) continue;
                dist[next] = cost;
                prev[next] = (state, edge);
                came[next] = bearing;
                on[next] = name;
                queue.Enqueue(next, (cost, ++counter));
            }
        }
        return null;
    }

    private static string Sayable(string? raw)
    {
        var name = Regex.Replace((raw ?? "").ToUpperInvariant().Replace("-", "").Replace(" ", ""), "^TWY\\s*", "");
        var link = LinkName.Match(name);
        return link.Success ? $"LINK {link.Groups[1].Value}" : Designator.IsMatch(name) ? name : "";
    }

    private static string Root(string name)
    {
        var match = Numbered.Match(name);
        return match.Success ? match.Groups[1].Value : name;
    }
    private static bool IsHold(TaxiStop stop) => stop is TaxiStop.HoldShort or TaxiStop.IlsHoldShort;
    private static bool Finite(AirportGroundPoint p) => double.IsFinite(p.EastMeters) && double.IsFinite(p.NorthMeters)
        && Math.Abs(p.EastMeters) <= 40_000 && Math.Abs(p.NorthMeters) <= 40_000;
    private static double Distance(AirportGroundPoint a, AirportGroundPoint b) =>
        Math.Sqrt(Math.Pow(a.EastMeters - b.EastMeters, 2) + Math.Pow(a.NorthMeters - b.NorthMeters, 2));
    private static double Cross(AirportGroundPoint a, AirportGroundPoint b, AirportGroundPoint p) =>
        (b.EastMeters - a.EastMeters) * (p.NorthMeters - a.NorthMeters)
        - (b.NorthMeters - a.NorthMeters) * (p.EastMeters - a.EastMeters);

    // Unlike upstream's sampled crossing report, never allow a preview edge
    // touching the known runway footprint (including a narrow diagonal crossing).
    internal static bool Touches(AirportGroundPoint a, AirportGroundPoint b, IReadOnlyList<AirportGroundPoint> box)
    {
        const double epsilon = 1e-7;
        bool Inside(AirportGroundPoint p)
        {
            bool positive = false, negative = false;
            for (int i = 0; i < 4; i++)
            {
                var cross = Cross(box[i], box[(i + 1) % 4], p);
                positive |= cross > epsilon;
                negative |= cross < -epsilon;
            }
            return !(positive && negative);
        }
        if (Inside(a) || Inside(b)) return true;
        for (int i = 0; i < 4; i++)
        {
            var c = box[i]; var d = box[(i + 1) % 4];
            if (Math.Max(a.EastMeters, b.EastMeters) < Math.Min(c.EastMeters, d.EastMeters)
                || Math.Max(c.EastMeters, d.EastMeters) < Math.Min(a.EastMeters, b.EastMeters)
                || Math.Max(a.NorthMeters, b.NorthMeters) < Math.Min(c.NorthMeters, d.NorthMeters)
                || Math.Max(c.NorthMeters, d.NorthMeters) < Math.Min(a.NorthMeters, b.NorthMeters)) continue;
            var ac = Cross(a, b, c); var ad = Cross(a, b, d);
            var ca = Cross(c, d, a); var cb = Cross(c, d, b);
            if ((ac <= epsilon && ad >= -epsilon || ad <= epsilon && ac >= -epsilon)
                && (ca <= epsilon && cb >= -epsilon || cb <= epsilon && ca >= -epsilon)) return true;
        }
        return false;
    }
}
