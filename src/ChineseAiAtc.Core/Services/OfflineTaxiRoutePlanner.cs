namespace ChineseAiAtc.Core.Services;

// R05.05: independent reviewed, directed simulation input. These are NOT
// SimConnect enums. Never infer a node's namespace from a raw START/END.
public enum TaxiNodeKind { Unknown, Point, Stand }
public enum TaxiStop { Unknown, Normal, HoldShort, IlsHoldShort, Runway }
public enum TaxiUse { Unknown, Aircraft, Runway, NonAircraft, Closed }
public readonly record struct TaxiNodeId(TaxiNodeKind Kind, int Index);
public sealed record TaxiNode(TaxiNodeId Id, TaxiStop Stop, int EastMm, int NorthMm);
public sealed record TaxiBounds(int MinEastMm, int MaxEastMm, int MinNorthMm, int MaxNorthMm);
public sealed record TaxiLink(int Id, TaxiNodeId From, TaxiNodeId To, long LengthMm, TaxiUse Use,
    bool? DirectionAllowed, bool? ClearOfTraffic, bool? Permitted, bool? ClearOfRunway);
public sealed record TaxiReviewKey(LiveAirportEvidence Airport, ulong Generation, uint RequestId,
    Guid ReviewRevision);

/// <summary>
/// Immutable offline simulation snapshot. The caller supplies separately
/// reviewed topology, hold boundaries, status, direction and permitted use.
/// Change ReviewRevision on any input change, including revoked permission.
/// This is not an importer, clearance, or authority to move an aircraft.
/// </summary>
public sealed class ReviewedTaxiGraph
{
    public TaxiReviewKey Key { get; }
    public DateTimeOffset ValidFrom { get; }
    public DateTimeOffset Expires { get; }
    internal IReadOnlyDictionary<TaxiNodeId, TaxiNode> Nodes { get; }
    internal IReadOnlyDictionary<int, TaxiLink> Links { get; }

    private ReviewedTaxiGraph(TaxiReviewKey key, DateTimeOffset from, DateTimeOffset until,
        Dictionary<TaxiNodeId, TaxiNode> nodes, Dictionary<int, TaxiLink> links)
    {
        Key = key;
        ValidFrom = from;
        Expires = until;
        Nodes = nodes.AsReadOnly();
        Links = links.AsReadOnly();
    }

    public static ReviewedTaxiGraph? Create(TaxiReviewKey key, DateTimeOffset from, DateTimeOffset until,
        TaxiBounds bounds, IReadOnlyList<TaxiNode> nodes, IReadOnlyList<TaxiLink> links)
    {
        static bool Digest(string? value) => value is { Length: 64 } && value.All(char.IsAsciiHexDigit);
        if (key?.Airport is not { } source || key.ReviewRevision == Guid.Empty || key.Generation == 0
            || key.RequestId == 0 || source.ProcessInstance == Guid.Empty
            || string.IsNullOrWhiteSpace(source.AirportRecordId) || string.IsNullOrWhiteSpace(source.SceneryPackageId)
            || !Digest(source.SourceScanSha256) || !Digest(source.SceneEvidenceSha256)
            || !Digest(source.FacilityEvidenceSha256) || from == default || until <= from
            || bounds == null || bounds.MinEastMm >= bounds.MaxEastMm || bounds.MinNorthMm >= bounds.MaxNorthMm
            || nodes is not { Count: >= 2 and <= 100_000 } || links is not { Count: >= 1 and <= 100_000 })
            return null;

        var byNode = new Dictionary<TaxiNodeId, TaxiNode>();
        foreach (var node in nodes)
        {
            if (node == null || node.Id.Kind is not (TaxiNodeKind.Point or TaxiNodeKind.Stand)
                || node.Id.Index is < 0 or > 65534 || !Enum.IsDefined(node.Stop) || node.Stop == TaxiStop.Unknown
                || (node.Id.Kind == TaxiNodeKind.Stand && node.Stop != TaxiStop.Normal)
                || node.EastMm < bounds.MinEastMm || node.EastMm > bounds.MaxEastMm
                || node.NorthMm < bounds.MinNorthMm || node.NorthMm > bounds.MaxNorthMm
                || !byNode.TryAdd(node.Id, node)) return null;
        }
        var byLink = new Dictionary<int, TaxiLink>();
        var directedPairs = new HashSet<(TaxiNodeId, TaxiNodeId)>();
        foreach (var link in links)
        {
            if (link == null || link.Id < 0 || link.From == link.To || link.LengthMm <= 0
                || link.LengthMm > long.MaxValue / nodes.Count || !Enum.IsDefined(link.Use)
                || link.Use == TaxiUse.Unknown || link.DirectionAllowed == null || link.Permitted == null
                || link.ClearOfTraffic == null || link.ClearOfRunway == null
                || !byNode.TryGetValue(link.From, out var start) || !byNode.TryGetValue(link.To, out var end)
                || !byLink.TryAdd(link.Id, link) || !directedPairs.Add((link.From, link.To))) return null;
            // A path cannot be shorter than the straight line between its endpoints.
            var x = (Int128)start.EastMm - end.EastMm;
            var y = (Int128)start.NorthMm - end.NorthMm;
            if ((x == 0 && y == 0) || x*x + y*y > (Int128)link.LengthMm * link.LengthMm) return null;
        }
        return new(key, from, until, byNode, byLink);
    }
}

public sealed record OfflineTaxiRoute(TaxiReviewKey Key, TaxiNodeId Origin, TaxiNodeId Destination,
    IReadOnlyList<int> LinkIds, long LengthMm, TaxiStop EndStop);

/// <summary>
/// Plans only to an explicitly requested reachable endpoint. No implicit
/// clearance, no concatenation across holds and no runway traversal.
/// A null result means no usable proposal, not a partial path or approval.
/// </summary>
public static class OfflineTaxiRoutePlanner
{
    private static bool Usable(ReviewedTaxiGraph graph, TaxiReviewKey current, DateTimeOffset now,
        TaxiNodeId origin, TaxiNodeId destination) =>
        graph != null && graph.Key == current && now >= graph.ValidFrom && now < graph.Expires
        && origin != destination && graph.Nodes.TryGetValue(origin, out var start)
        && start.Stop == TaxiStop.Normal && graph.Nodes.TryGetValue(destination, out var end)
        && end.Stop != TaxiStop.Runway;

    private static bool Allowed(ReviewedTaxiGraph graph, TaxiLink link, TaxiNodeId origin, TaxiNodeId end) =>
        link.Use == TaxiUse.Aircraft && link.DirectionAllowed == true && link.ClearOfTraffic == true
        && link.Permitted == true && link.ClearOfRunway == true
        && graph.Nodes[link.From].Stop == TaxiStop.Normal
        && (link.From == origin || link.From.Kind == TaxiNodeKind.Point)
        && (link.To == end || (link.To.Kind == TaxiNodeKind.Point && graph.Nodes[link.To].Stop == TaxiStop.Normal))
        && graph.Nodes[link.To].Stop != TaxiStop.Runway;

    public static OfflineTaxiRoute? Plan(ReviewedTaxiGraph graph, TaxiReviewKey current,
        DateTimeOffset now, TaxiNodeId origin, TaxiNodeId destination)
    {
        if (!Usable(graph, current, now, origin, destination)) return null;
        var outgoing = graph.Links.Values.Where(e => Allowed(graph, e, origin, destination))
            .OrderBy(e => e.Id).ToLookup(e => e.From);
        var distances = new Dictionary<TaxiNodeId, long> { [origin] = 0 };
        var via = new Dictionary<TaxiNodeId, TaxiLink>();
        var queue = new PriorityQueue<TaxiNodeId, (long Distance, int LastLink)>();
        queue.Enqueue(origin, (0, -1));
        while (queue.TryDequeue(out var node, out var priority))
        {
            if (distances[node] != priority.Distance) continue;
            if (node == destination)
            {
                var ids = new List<int>();
                for (var n = destination; n != origin; n = via[n].From) ids.Add(via[n].Id);
                ids.Reverse();
                return Validate(graph, current, now, origin, destination, ids);
            }
            foreach (var link in outgoing[node])
            {
                var cost = priority.Distance + link.LengthMm;
                if (distances.TryGetValue(link.To, out var old) && old <= cost) continue;
                distances[link.To] = cost;
                via[link.To] = link;
                queue.Enqueue(link.To, (cost, link.Id));
            }
        }
        return null;
    }

    // Re-check the intended endpoints and every directed edge. Never trust
    // an earlier route's recorded length or terminal status.
    public static OfflineTaxiRoute? Validate(ReviewedTaxiGraph graph, TaxiReviewKey current,
        DateTimeOffset now, TaxiNodeId origin, TaxiNodeId destination, IReadOnlyList<int> linkIds)
    {
        if (!Usable(graph, current, now, origin, destination)
            || linkIds is not { Count: > 0 } || linkIds.Count >= graph.Nodes.Count) return null;
        var path = new List<int>(linkIds.Count);
        var visited = new HashSet<TaxiNodeId> { origin };
        var node = origin;
        long length = 0;
        foreach (var id in linkIds)
        {
            if (!graph.Links.TryGetValue(id, out var link) || link.From != node
                || !Allowed(graph, link, origin, destination) || !visited.Add(link.To)) return null;
            node = link.To;
            length += link.LengthMm;
            path.Add(id);
        }
        return node == destination
            ? new(current, origin, destination, path.AsReadOnly(), length, graph.Nodes[node].Stop)
            : null;
    }
}
