using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Visualization-only solid meshes from the validated 2D projected feature set.
/// No facility dimensions/default elevations, no terrain, no navigation authority.
/// All tops share the reference display plane; operator thickness extends below it.
/// </summary>
public static class AirportGround3DBuilder
{
    public const string OperatorDimensionSource = "操作员输入（仅显示尺寸，非设施实测）";
    public const double MinDimensionMeters = 0.05;
    public const double MaxWidthMeters = 500;
    public const double MaxThicknessMeters = 50;
    // A busy simulator airport can exceed the offline JSON import's 2,000
    // feature cap (PC-04 observed over 6,000 taxi paths). The live native
    // parser is independently bounded; mesh/work budgets below still apply.
    public const int MaxLiveFeatures = 15_000;
    public const int MaxMeshVertices = 250_000;
    public const int MaxMeshTriangles = 400_000;
    public const int MaxTriangulationChecks = 10_000_000;
    private const double Epsilon = 0.000001;

    public static AirportGround3DScene Build(AirportGroundMap? map, AirportGround3DParameters parameters,
        IReadOnlyDictionary<string, double>? liveWidthsMeters = null)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (map is null || !map.Features.Any(f => f.GeometryReliable))
            return Empty("NO_RELIABLE_GEOMETRY", "没有可靠的 2D 底图几何，3D 不可用。");

        var maxFeatures = liveWidthsMeters is null ? AirportGroundMapJson.MaxFeatures : MaxLiveFeatures;
        if (map.Features.Count > maxFeatures
            || map.Features.Sum(f => (long)(f.Points?.Count ?? 0)) > AirportGroundMapJson.MaxTotalVertices)
            return Empty("MESH_LIMIT", "3D 输入要素或原始坐标数量超限，保留 2D。");
        if (!ValidDimension(parameters.RunwayWidthMeters, MaxWidthMeters)
            || !ValidDimension(parameters.TaxiwayWidthMeters, MaxWidthMeters)
            || !ValidDimension(parameters.StandPointSideMeters, MaxWidthMeters)
            || !ValidDimension(parameters.VisualThicknessMeters, MaxThicknessMeters))
            return Empty("DIMENSIONS_INVALID", "3D 显示尺寸非法；请重新输入范围内的有限数值。");
        if (parameters.VisualThicknessMeters is not { } thickness)
            return Empty("THICKNESS_REQUIRED", "尚未输入 3D 显示厚度；未生成任何立体设施。");

        var meshes = new List<AirportGround3DMesh>();
        var issues = new List<AirportMapIssue>();
        var budget = new WorkBudget();
        foreach (var feature in map.Features)
        {
            if (!feature.GeometryReliable)
            {
                issues.Add(new("GEOMETRY_UNRELIABLE", $"{feature.FeatureId} 几何不可靠，3D 已排除。"));
                continue;
            }

            // Both strict offline JSON and validated live native geometry feed this builder.
            // Also reject out-of-contract direct inputs before building any mesh.
            if (!ValidFeature(feature, liveWidthsMeters is not null))
            {
                issues.Add(new("GEOMETRY_INVALID", $"{feature.FeatureId} 的 3D 几何输入无效，已排除。"));
                continue;
            }

            double? width = feature.Shape == AirportGroundShape.Polygon ? null : feature.Layer switch
            {
                AirportMapLayerKind.Runways => parameters.RunwayWidthMeters,
                AirportMapLayerKind.Taxiways => parameters.TaxiwayWidthMeters,
                AirportMapLayerKind.Stands when feature.Shape == AirportGroundShape.Point => parameters.StandPointSideMeters,
                _ => null
            };
            var dimensionSource = OperatorDimensionSource;
            if (liveWidthsMeters is not null)
            {
                // Native facility widths are per feature, never inferred from another taxiway.
                // A stand's diameter is visualized as a square, not a surveyed footprint.
                if (feature.Shape == AirportGroundShape.Polygon)
                    dimensionSource = "模拟器设施边界；厚度仅为显示效果";
                else if (width is null && liveWidthsMeters.TryGetValue(feature.FeatureId, out var declared)
                    && ValidDimension(declared, MaxWidthMeters))
                {
                    width = declared;
                    dimensionSource = "模拟器设施尺寸；机位为直径方形标记，厚度仅为显示效果";
                }
            }
            if ((feature.Shape is AirportGroundShape.Polyline or AirportGroundShape.Point) && width is null)
            {
                issues.Add(new("WIDTH_REQUIRED", $"{feature.FeatureId}（{feature.Name}）没有可用的带宽/机位显示边长，3D 未绘制。"));
                continue;
            }

            var builder = new MeshBuilder(thickness, budget);
            bool built;
            switch (feature.Shape)
            {
                case AirportGroundShape.Polyline:
                    built = BuildStrip(feature.Points, width!.Value, builder);
                    break;
                case AirportGroundShape.Point:
                    var p = feature.Points[0];
                    var half = width!.Value / 2;
                    // A centered display block, not a surveyed stand boundary/orientation.
                    built = builder.AddPrism([
                        new(p.EastMeters - half, p.NorthMeters - half),
                        new(p.EastMeters + half, p.NorthMeters - half),
                        new(p.EastMeters + half, p.NorthMeters + half),
                        new(p.EastMeters - half, p.NorthMeters + half)]);
                    break;
                case AirportGroundShape.Polygon:
                    built = builder.AddPrism(feature.Points);
                    break;
                default:
                    built = false;
                    break;
            }

            // Never return a partially truncated geometry scene on resource/work exhaustion.
            if (budget.Exhausted)
                return Empty("MESH_LIMIT", "3D 顶点、三角形或几何构建工作量超限，保留 2D。");
            if (!built || builder.Indices.Count == 0)
            {
                issues.Add(new("MESH_INVALID", $"{feature.FeatureId} 无法安全构建立体网格，3D 已排除。"));
                continue;
            }
            meshes.Add(new(feature.FeatureId, feature.Layer, feature.Name, feature.Source,
                feature.ObservedAtUtc, width, thickness, dimensionSource,
                builder.Vertices.AsReadOnly(), builder.Indices.AsReadOnly()));
        }

        if (meshes.Count == 0)
            issues.Add(new("NO_3D_GEOMETRY", "没有可安全构建的 3D 网格，保留 2D。"));
        return new(meshes.AsReadOnly(), issues.AsReadOnly());
    }

    public static bool ValidDimension(double? value, double maximum) =>
        value is null || double.IsFinite(value.Value) && value.Value >= MinDimensionMeters && value.Value <= maximum;

    private static AirportGround3DScene Empty(string code, string reason) =>
        new(Array.Empty<AirportGround3DMesh>(), Array.AsReadOnly(new[] { new AirportMapIssue(code, reason) }));

    private static bool ValidFeature(AirportGroundFeature feature, bool liveGeometry)
    {
        if (string.IsNullOrWhiteSpace(feature.FeatureId) || string.IsNullOrWhiteSpace(feature.Name)
            || string.IsNullOrWhiteSpace(feature.Source) || feature.ObservedAtUtc == default
            || feature.ObservedAtUtc.Offset != TimeSpan.Zero
            || feature.Points is null || feature.Points.Count > AirportGroundMapJson.MaxVerticesPerFeature
            || feature.Points.Any(p => !InFrame(p)))
            return false;
        return feature.Layer switch
        {
            AirportMapLayerKind.Runways =>
                feature.Shape == AirportGroundShape.Polyline && feature.Points.Count >= 2
                || liveGeometry && feature.Shape == AirportGroundShape.Polygon && feature.Points.Count >= 3,
            AirportMapLayerKind.Taxiways =>
                feature.Shape == AirportGroundShape.Polyline && feature.Points.Count >= 2,
            AirportMapLayerKind.Aprons =>
                feature.Shape == AirportGroundShape.Polygon && feature.Points.Count >= 3,
            AirportMapLayerKind.Stands =>
                feature.Shape == AirportGroundShape.Point && feature.Points.Count == 1
                || feature.Shape == AirportGroundShape.Polygon && feature.Points.Count >= 3
                    && feature.Points.Max(p => p.EastMeters) - feature.Points.Min(p => p.EastMeters) <= AirportGroundMapJson.MaxStandSpanMeters
                    && feature.Points.Max(p => p.NorthMeters) - feature.Points.Min(p => p.NorthMeters) <= AirportGroundMapJson.MaxStandSpanMeters,
            _ => false
        };
    }

    private static bool InFrame(AirportGroundPoint p)
    {
        const double limit = AirportGroundMapProjection.MaxDistanceMeters;
        return double.IsFinite(p.EastMeters) && double.IsFinite(p.NorthMeters)
            && p.EastMeters * p.EastMeters + p.NorthMeters * p.NorthMeters <= limit * limit;
    }

    private static bool BuildStrip(IReadOnlyList<AirportGroundPoint> points, double width, MeshBuilder builder)
    {
        AirportGroundPoint? previousNormal = null;
        for (var i = 0; i < points.Count - 1; i++)
        {
            var a = points[i];
            var b = points[i + 1];
            var dx = b.EastMeters - a.EastMeters;
            var dy = b.NorthMeters - a.NorthMeters;
            var length = Math.Sqrt(dx * dx + dy * dy);
            if (length <= Epsilon)
                return false;
            var normal = new AirportGroundPoint(-dy / length * width / 2, dx / length * width / 2);
            if (!builder.AddPrism([Offset(a, normal, -1), Offset(b, normal, -1),
                Offset(b, normal, 1), Offset(a, normal, 1)]))
                return false;

            // Beveled outside corner between the adjacent width-defined segments.
            // Segment overlap/joins are illustrative, not a surveyed pavement union.
            if (previousNormal is { } previous)
            {
                var turn = previous.EastMeters * normal.NorthMeters - previous.NorthMeters * normal.EastMeters;
                if (Math.Abs(turn) > Epsilon)
                {
                    var outer = turn > 0 ? -1 : 1;
                    if (!builder.AddPrism([a, Offset(a, previous, outer), Offset(a, normal, outer)]))
                        return false;
                }
            }
            previousNormal = normal;
        }
        return true;
    }

    private static AirportGroundPoint Offset(AirportGroundPoint p, AirportGroundPoint d, int sign) =>
        new(p.EastMeters + sign * d.EastMeters, p.NorthMeters + sign * d.NorthMeters);

    private static double Cross(AirportGroundPoint a, AirportGroundPoint b, AirportGroundPoint c) =>
        (b.EastMeters - a.EastMeters) * (c.NorthMeters - a.NorthMeters)
        - (b.NorthMeters - a.NorthMeters) * (c.EastMeters - a.EastMeters);

    private static bool Between(AirportGroundPoint a, AirportGroundPoint p, AirportGroundPoint b) =>
        p.EastMeters >= Math.Min(a.EastMeters, b.EastMeters) - Epsilon
        && p.EastMeters <= Math.Max(a.EastMeters, b.EastMeters) + Epsilon
        && p.NorthMeters >= Math.Min(a.NorthMeters, b.NorthMeters) - Epsilon
        && p.NorthMeters <= Math.Max(a.NorthMeters, b.NorthMeters) + Epsilon;

    private static bool Same(AirportGroundPoint a, AirportGroundPoint b) =>
        Math.Abs(a.EastMeters - b.EastMeters) <= Epsilon && Math.Abs(a.NorthMeters - b.NorthMeters) <= Epsilon;

    private static bool Intersects(AirportGroundPoint a, AirportGroundPoint b, AirportGroundPoint c, AirportGroundPoint d)
    {
        var x = Cross(a, b, c);
        var y = Cross(a, b, d);
        var z = Cross(c, d, a);
        var w = Cross(c, d, b);
        return Math.Abs(x) <= Epsilon && Between(a, c, b)
            || Math.Abs(y) <= Epsilon && Between(a, d, b)
            || Math.Abs(z) <= Epsilon && Between(c, a, d)
            || Math.Abs(w) <= Epsilon && Between(c, b, d)
            || ((x > Epsilon && y < -Epsilon || x < -Epsilon && y > Epsilon)
                && (z > Epsilon && w < -Epsilon || z < -Epsilon && w > Epsilon));
    }

    private sealed class WorkBudget
    {
        private int _vertices;
        private int _triangles;
        private int _checks;
        public bool Exhausted { get; private set; }

        public bool Add(int vertices, int triangles)
        {
            _vertices += vertices;
            _triangles += triangles;
            return !(Exhausted |= _vertices > MaxMeshVertices || _triangles > MaxMeshTriangles);
        }

        public bool Check() => !(Exhausted |= ++_checks > MaxTriangulationChecks);
    }

    private sealed class MeshBuilder(double thickness, WorkBudget budget)
    {
        public List<AirportGround3DPoint> Vertices { get; } = [];
        public List<int> Indices { get; } = [];

        public bool AddPrism(IReadOnlyList<AirportGroundPoint> input)
        {
            var ring = input.ToList();
            // Expanded width is allowed only inside the same bounded local frame.
            if (ring.Count < 3 || ring.Any(p => !InFrame(p)))
                return false;
            // Ensure direct malformed polygon inputs cannot turn into solids.
            for (var i = 0; i < ring.Count; i++)
            {
                var next = (i + 1) % ring.Count;
                for (var j = i + 1; j < ring.Count; j++)
                {
                    if (!budget.Check() || Same(ring[i], ring[j]))
                        return false;
                    var end = (j + 1) % ring.Count;
                    if (j != next && end != i && Intersects(ring[i], ring[next], ring[j], ring[end]))
                        return false;
                }
            }
            // Remove strictly intermediate collinear points without changing the footprint.
            for (var changed = true; changed && ring.Count >= 3;)
            {
                changed = false;
                for (var i = 0; i < ring.Count; i++)
                {
                    var a = ring[(i + ring.Count - 1) % ring.Count];
                    var b = ring[i];
                    var c = ring[(i + 1) % ring.Count];
                    if (Math.Abs(Cross(a, b, c)) > Epsilon)
                        continue;
                    if (!Between(a, b, c))
                        return false;
                    ring.RemoveAt(i);
                    changed = true;
                    break;
                }
            }
            if (ring.Count < 3)
                return false;

            // Translate area calculation to avoid cancellation far from the projection origin.
            double area = 0;
            for (var i = 1; i + 1 < ring.Count; i++)
                area += Cross(ring[0], ring[i], ring[i + 1]);
            if (Math.Abs(area) <= Epsilon)
                return false;
            if (area < 0)
                ring.Reverse();

            var n = ring.Count;
            if (!budget.Add(2 * n, 4 * n - 4))
                return false;

            // Ear clipping supports simple concave polygons in either input winding.
            var remaining = Enumerable.Range(0, n).ToList();
            var top = new List<int>();
            while (remaining.Count > 3)
            {
                var found = false;
                for (var i = 0; i < remaining.Count; i++)
                {
                    var a = remaining[(i + remaining.Count - 1) % remaining.Count];
                    var b = remaining[i];
                    var c = remaining[(i + 1) % remaining.Count];
                    if (!budget.Check())
                        return false;
                    if (Cross(ring[a], ring[b], ring[c]) <= Epsilon)
                        continue;
                    var contains = false;
                    foreach (var p in remaining)
                    {
                        if (p == a || p == b || p == c)
                            continue;
                        if (!budget.Check())
                            return false;
                        if (Cross(ring[a], ring[b], ring[p]) >= -Epsilon
                            && Cross(ring[b], ring[c], ring[p]) >= -Epsilon
                            && Cross(ring[c], ring[a], ring[p]) >= -Epsilon)
                        {
                            contains = true;
                            break;
                        }
                    }
                    if (contains)
                        continue;
                    top.AddRange([a, b, c]);
                    remaining.RemoveAt(i);
                    found = true;
                    break;
                }
                if (!found)
                    return false;
            }
            if (Cross(ring[remaining[0]], ring[remaining[1]], ring[remaining[2]]) <= Epsilon)
                return false;
            top.AddRange(remaining);

            var start = Vertices.Count;
            Vertices.AddRange(ring.Select(p => new AirportGround3DPoint(p.EastMeters, p.NorthMeters, 0)));
            Vertices.AddRange(ring.Select(p => new AirportGround3DPoint(p.EastMeters, p.NorthMeters, -thickness)));
            for (var i = 0; i < top.Count; i += 3)
            {
                var a = start + top[i];
                var b = start + top[i + 1];
                var c = start + top[i + 2];
                Indices.AddRange([a, b, c, c + n, b + n, a + n]);
            }
            for (var i = 0; i < n; i++)
            {
                var a = start + i;
                var b = start + (i + 1) % n;
                // Outward winding on side faces; top winding is CCW (+up).
                Indices.AddRange([a, a + n, b + n, a, b + n, b]);
            }
            return true;
        }
    }
}
