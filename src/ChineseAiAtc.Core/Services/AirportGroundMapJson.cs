using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Strict versioned offline map import. A declaration of reliability is not independent verification of MSFS scenery.</summary>
public static class AirportGroundMapJson
{
    public const int MaxInputBytes = 2 * 1024 * 1024;
    public const int MaxFeatures = 2000;
    public const int MaxVerticesPerFeature = 256;
    public const int MaxTotalVertices = 50_000;
    public const double MaxStandSpanMeters = 500;
    private const double Epsilon = 0.000001;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 12
    };

    public static AirportGroundMapImportResult Parse(string? json, DateTimeOffset evaluationTimeUtc)
    {
        if (evaluationTimeUtc == default || evaluationTimeUtc.Offset != TimeSpan.Zero)
            return Reject("TIME_INVALID", "评估时间必须为 UTC。");
        if (string.IsNullOrWhiteSpace(json))
            return Reject("MAP_JSON_EMPTY", "地面图 JSON 为空。");

        try
        {
            if (json.Length > MaxInputBytes || StrictUtf8.GetByteCount(json) > MaxInputBytes)
                return Reject("MAP_FILE_LIMIT", "地面图文件超过 2 MiB。");
            if (json[0] == '\uFEFF')
                json = json[1..];
            using var parsed = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 12 });
            RejectDuplicateProperties(parsed.RootElement);
            var document = parsed.RootElement.Deserialize<MapDocument>(Options);
            if (document is null || document.Version != 1 || !ValidText(document.AirportRecordId, 100)
                || !TryCoordinate(document.Reference, out var reference))
                return Reject("MAP_HEADER_INVALID", "需要 version=1、机场记录 ID 和有效 WGS84 投影原点。");

            var features = document.Features ?? [];
            if (features.Count > MaxFeatures)
                return Reject("FEATURE_LIMIT", "地面图要素数量超限。");
            var accepted = new List<AirportGroundFeature>();
            var issues = new List<AirportMapIssue>();
            var counts = new Dictionary<AirportMapLayerKind, int>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var totalVertices = 0;
            foreach (var feature in features)
            {
                if (feature is null || !ValidText(feature.FeatureId, 100)
                    || !ValidText(feature.Name, 100) || !ValidText(feature.Source, 300)
                    || !ids.Add(feature.FeatureId!)
                    || !TryEnum(feature.Layer, out AirportMapLayerKind layer)
                    || layer == AirportMapLayerKind.Unknown
                    || !TryEnum(feature.Shape, out AirportGroundShape shape)
                    || !AllowedShape(layer, shape)
                    || !TryObservedTime(feature.ObservedAtUtc, evaluationTimeUtc, out var observed))
                    return Reject("FEATURE_INVALID", "地面图要素标识、名称、图层、形状或来源/UTC 观测时间缺失或无效。");

                counts[layer] = counts.GetValueOrDefault(layer) + 1;
                var vertices = feature.Coordinates ?? [];
                totalVertices += vertices.Count;
                if (vertices.Count > MaxVerticesPerFeature || totalVertices > MaxTotalVertices)
                    return Reject("VERTEX_LIMIT", "地面图坐标数量超限。");

                // Even untrusted geometries are checked for malformed coordinates/topology.
                var points = new List<AirportGroundPoint>(vertices.Count);
                foreach (var vertex in vertices)
                {
                    if (!TryCoordinate(vertex, out var geo)
                        || !AirportGroundMapProjection.TryProject(reference, geo, out var point))
                        return Reject("COORDINATE_INVALID", $"要素 {feature.FeatureId} 坐标非法或超出原点 20 km 范围。");
                    points.Add(point);
                }

                if (points.Count != 0 && !ValidGeometry(layer, shape, points))
                    return Reject("GEOMETRY_INVALID", $"要素 {feature.FeatureId} 几何结构无效。");

                if (feature.GeometryReliable != true || points.Count == 0)
                {
                    issues.Add(new("GEOMETRY_MISSING_OR_UNRELIABLE",
                        $"要素 {feature.FeatureId}（{feature.Name}）无可靠几何，未绘制；来源：{feature.Source}，UTC：{observed:O}。"));
                    continue;
                }
                accepted.Add(new(feature.FeatureId!, layer, feature.Name!, shape,
                    feature.Source!, observed, true, points.AsReadOnly()));
            }

            var layers = Enum.GetValues<AirportMapLayerKind>().Where(l => l != AirportMapLayerKind.Unknown)
                .Select(l => new AirportGroundLayerState(l, counts.GetValueOrDefault(l),
                    accepted.Count(f => f.Layer == l))).ToArray();
            foreach (var layer in layers.Where(l => l.PlottableCount == 0))
                issues.Add(new("LAYER_MISSING", $"{layer.Layer} 图层无可靠几何；不代表实际设施不存在。"));
            var readOnlyIssues = issues.AsReadOnly();
            var map = new AirportGroundMap(document.AirportRecordId!, reference!,
                accepted.AsReadOnly(), Array.AsReadOnly(layers), readOnlyIssues);
            return new(map, readOnlyIssues);
        }
        catch (Exception error) when (error is JsonException or EncoderFallbackException or InvalidOperationException
            or NotSupportedException)
        {
            return Reject("MAP_JSON_INVALID", $"地面图 JSON 无效：{error.Message}");
        }
    }

    private static AirportGroundMapImportResult Reject(string code, string message) =>
        new(null, Array.AsReadOnly(new[] { new AirportMapIssue(code, message) }));

    private static bool ValidText(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength
        && value == value.Trim() && !value.Any(char.IsControl);

    private static bool TryEnum<T>(string? value, out T result) where T : struct, Enum =>
        Enum.TryParse(value, false, out result) && Enum.IsDefined(result) && result.ToString() == value;

    private static bool TryCoordinate(CoordinateDocument? doc, out AirportGroundGeoPoint? coordinate)
    {
        coordinate = doc is { LatitudeDegrees: { } lat, LongitudeDegrees: { } lon } ? new(lat, lon) : null;
        return AirportGroundMapProjection.IsValid(coordinate);
    }

    private static bool TryObservedTime(JsonElement value, DateTimeOffset now, out DateTimeOffset observed)
    {
        observed = default;
        return value.ValueKind == JsonValueKind.String && value.GetString() is { } text
            && (text.EndsWith("Z", StringComparison.Ordinal) || text.EndsWith("+00:00", StringComparison.Ordinal))
            && value.TryGetDateTimeOffset(out observed) && observed != default
            && observed.Offset == TimeSpan.Zero && observed <= now;
    }

    private static bool AllowedShape(AirportMapLayerKind layer, AirportGroundShape shape) => layer switch
    {
        AirportMapLayerKind.Runways or AirportMapLayerKind.Taxiways => shape == AirportGroundShape.Polyline,
        AirportMapLayerKind.Aprons => shape == AirportGroundShape.Polygon,
        AirportMapLayerKind.Stands => shape is AirportGroundShape.Point or AirportGroundShape.Polygon,
        _ => false
    };

    private static bool ValidGeometry(AirportMapLayerKind layer, AirportGroundShape shape,
        IReadOnlyList<AirportGroundPoint> points)
    {
        if (shape == AirportGroundShape.Point)
            return points.Count == 1;
        if (points.Count < (shape == AirportGroundShape.Polygon ? 3 : 2))
            return false;
        for (var i = 1; i < points.Count; i++)
            if (SamePoint(points[i - 1], points[i]))
                return false;
        if (shape == AirportGroundShape.Polyline)
            return true;

        // Rings are supplied without a repeated closing vertex; closure is implicit.
        // Reject coincident vertices, zero area, crossing/touching non-adjacent edges.
        // All calculations are bounded in the local metric plane.
        double twiceArea = 0;
        for (var i = 0; i < points.Count; i++)
        {
            var next = (i + 1) % points.Count;
            var a = points[i];
            var b = points[next];
            twiceArea += a.EastMeters * b.NorthMeters - b.EastMeters * a.NorthMeters;
            for (var j = i + 1; j < points.Count; j++)
            {
                if (SamePoint(a, points[j]))
                    return false;
                var following = (j + 1) % points.Count;
                if (j == next || following == i)
                    continue;
                if (Intersects(a, b, points[j], points[following]))
                    return false;
            }
            // Also reject adjacent edges that reverse and overlap.
            var c = points[(i + 2) % points.Count];
            if (Math.Abs(Cross(a, b, c)) <= Epsilon && (OnSegment(a, b, c) || OnSegment(b, c, a)))
                return false;
        }

        if (Math.Abs(twiceArea) <= Epsilon)
            return false;
        return layer != AirportMapLayerKind.Stands
            || (points.Max(p => p.EastMeters) - points.Min(p => p.EastMeters) <= MaxStandSpanMeters
                && points.Max(p => p.NorthMeters) - points.Min(p => p.NorthMeters) <= MaxStandSpanMeters);
    }

    private static bool SamePoint(AirportGroundPoint a, AirportGroundPoint b) =>
        Math.Abs(a.EastMeters - b.EastMeters) <= Epsilon && Math.Abs(a.NorthMeters - b.NorthMeters) <= Epsilon;

    private static double Cross(AirportGroundPoint a, AirportGroundPoint b, AirportGroundPoint c) =>
        (b.EastMeters - a.EastMeters) * (c.NorthMeters - a.NorthMeters)
        - (b.NorthMeters - a.NorthMeters) * (c.EastMeters - a.EastMeters);

    private static bool OnSegment(AirportGroundPoint a, AirportGroundPoint b, AirportGroundPoint p) =>
        p.EastMeters >= Math.Min(a.EastMeters, b.EastMeters) - Epsilon
        && p.EastMeters <= Math.Max(a.EastMeters, b.EastMeters) + Epsilon
        && p.NorthMeters >= Math.Min(a.NorthMeters, b.NorthMeters) - Epsilon
        && p.NorthMeters <= Math.Max(a.NorthMeters, b.NorthMeters) + Epsilon;

    private static bool Intersects(AirportGroundPoint a, AirportGroundPoint b, AirportGroundPoint c, AirportGroundPoint d)
    {
        var abC = Cross(a, b, c);
        var abD = Cross(a, b, d);
        var cdA = Cross(c, d, a);
        var cdB = Cross(c, d, b);
        if (Math.Abs(abC) <= Epsilon && OnSegment(a, b, c)
            || Math.Abs(abD) <= Epsilon && OnSegment(a, b, d)
            || Math.Abs(cdA) <= Epsilon && OnSegment(c, d, a)
            || Math.Abs(cdB) <= Epsilon && OnSegment(c, d, b))
            return true;
        return ((abC > Epsilon && abD < -Epsilon) || (abC < -Epsilon && abD > Epsilon))
            && ((cdA > Epsilon && cdB < -Epsilon) || (cdA < -Epsilon && cdB > Epsilon));
    }

    private static void RejectDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new JsonException($"属性重复：{property.Name}");
                RejectDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var child in element.EnumerateArray())
                RejectDuplicateProperties(child);
    }

    private sealed record MapDocument
    {
        public int? Version { get; init; }
        public string? AirportRecordId { get; init; }
        public CoordinateDocument? Reference { get; init; }
        public List<FeatureDocument?>? Features { get; init; }
    }

    private sealed record CoordinateDocument
    {
        public double? LatitudeDegrees { get; init; }
        public double? LongitudeDegrees { get; init; }
    }

    private sealed record FeatureDocument
    {
        public string? FeatureId { get; init; }
        public string? Layer { get; init; }
        public string? Name { get; init; }
        public string? Shape { get; init; }
        public string? Source { get; init; }
        public JsonElement ObservedAtUtc { get; init; }
        public bool? GeometryReliable { get; init; }
        public List<CoordinateDocument?>? Coordinates { get; init; }
    }
}
