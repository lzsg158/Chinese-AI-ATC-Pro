using System.Globalization;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public readonly record struct HostTerrainPoint(double Latitude, double Longitude);
public sealed record HostTerrainSample(HostTerrainPoint Point, double ElevationMetersAmsl);

/// <summary>Point observations only. Never a verified corridor safety floor,
/// obstacle inventory, procedure approval or descent clearance input.</summary>
public sealed record HostDescentTerrainResult(string? PlanSha256, IReadOnlyList<HostTerrainSample> Samples, string Message)
{
    public bool Available => Samples.Count > 0;
    public double? MaximumObservedFeetAmsl => Available ? Samples.Max(s => s.ElevationMetersAmsl) / 0.3048 : null;
}

public sealed class HostLiveDescentTerrainReader(HostPc01BridgeFacilitySource.BridgeRunner runner)
{
    private const double EarthNm = 3440.065;
    private const double Rad = Math.PI / 180;
    private const int BatchSize = 20;

    // Sample the OFP estimate at fixed distances around TOD, never extrapolate.
    // Three lanes at each station are deliberately sparse and not obstacle assurance.
    public static IReadOnlyList<HostTerrainPoint> PlanPoints(ActiveFlightPlan plan)
    {
        if (HostReviewedDescentCorridorSource.ComputePlanSha256(plan) is null
            || plan.Plan.Issues.Any(i => i.Code.StartsWith("SIMBRIEF_NAVLOG_", StringComparison.Ordinal))) return [];
        var fixes = plan.Plan.Navlog;
        var points = fixes.Select(f => new HostTerrainPoint(f.LatitudeDegrees!.Value, f.LongitudeDegrees!.Value)).ToArray();
        var tod = Array.FindIndex(fixes.ToArray(), f => string.Equals(f.Identifier, "TOD", StringComparison.OrdinalIgnoreCase));
        if (tod <= 0 || tod >= points.Length - 1) return [];
        var cumulative = new double[points.Length];
        for (var i = 1; i < points.Length; i++)
        {
            var length = Distance(points[i - 1], points[i]);
            if (length > Math.PI * EarthNm - 1) return [];
            cumulative[i] = cumulative[i - 1] + length;
        }
        // Require the complete 30 NM diagnostic span; do not silently shorten it.
        var start = cumulative[tod] - 5;
        var end = cumulative[tod] + 25;
        if (start < 0 || end > cumulative[^1]) return [];
        var samples = new List<HostTerrainPoint>();
        for (var station = 0; station <= 6; station++)
        {
            var distance = start + station * 5;
            var leg = 1;
            while (leg < points.Length && (cumulative[leg] < distance
                || cumulative[leg] - cumulative[leg - 1] < 0.001)) leg++;
            if (leg >= points.Length) return [];
            var center = Destination(points[leg - 1], Bearing(points[leg - 1], points[leg]),
                distance - cumulative[leg - 1]);
            var bearing = Distance(center, points[leg]) > 0.001
                ? Bearing(center, points[leg]) : Bearing(points[leg], points[leg - 1]) + Math.PI;
            samples.Add(center);
            samples.Add(Destination(center, bearing - Math.PI / 2, 5));
            samples.Add(Destination(center, bearing + Math.PI / 2, 5));
        }
        return samples.All(p => double.IsFinite(p.Latitude) && p.Latitude is > -89.9 and < 89.9
            && double.IsFinite(p.Longitude) && p.Longitude is >= -180 and <= 180)
            ? samples.AsReadOnly() : [];
    }

    /// <summary>One read-only point at the current ownship location. This
    /// checks whether the game provider actually responds, not corridor safety.</summary>
    public async Task<bool> ProbeAsync(string bridgePath, HostTerrainPoint point, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(point.Latitude) || point.Latitude is < -90 or > 90
            || !double.IsFinite(point.Longitude) || point.Longitude is < -180 or > 180) return false;
        try
        {
            var id = Guid.NewGuid().ToString("N");
            var args = new[] { "--terrain-samples", id,
                FormattableString.Invariant($"{point.Latitude:F7},{point.Longitude:F7}") };
            var lines = await runner(bridgePath, args, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return ParseBatch(lines, id, 1) is not null;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return false; }
    }

    public async Task<HostDescentTerrainResult> ReadAsync(string bridgePath, ActiveFlightPlan plan,
        CancellationToken token)
    {
        var hash = HostReviewedDescentCorridorSource.ComputePlanSha256(plan);
        HostDescentTerrainResult Failed(string detail) => new(hash, [], "下降地形取样不可用：" + detail + "；未生成下降许可。");
        var points = PlanPoints(plan);
        if (hash is null || points.Count == 0) return Failed("计划 TOD 附近的几何不足");
        var result = new List<HostTerrainSample>();
        try
        {
            foreach (var batch in points.Chunk(BatchSize))
            {
                token.ThrowIfCancellationRequested();
                var id = Guid.NewGuid().ToString("N");
                var args = new List<string> { "--terrain-samples", id };
                args.AddRange(batch.Select(p => FormattableString.Invariant($"{p.Latitude:F7},{p.Longitude:F7}")));
                var lines = await runner(bridgePath, args, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (ParseBatch(lines, id, batch.Length) is not { } elevations)
                    return Failed("游戏地形响应缺失、重复或格式不匹配");
                for (var i = 0; i < batch.Length; i++) result.Add(new(batch[i], elevations[i]));
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return Failed("未连接到游戏地形适配器或查询失败"); }
        if (hash != HostReviewedDescentCorridorSource.ComputePlanSha256(plan))
            return Failed("飞行计划已变化");
        var max = result.Max(s => s.ElevationMetersAmsl) / 0.3048;
        return new(hash, result.AsReadOnly(), $"下降地形：MSFS 2024 返回 {result.Count} 个点，"
            + $"最高观测点 {max.ToString("0", CultureInfo.InvariantCulture)} ft AMSL。"
            + "仅为 TOD 前5/后25海里离散地形取样，不代表连续地形、障碍物或航段安全高度，不构成下降许可。");
    }

    private static double[]? ParseBatch(IReadOnlyList<string> lines, string requestId, int count)
    {
        if (lines.Count != 2 || lines.Any(s => s.Length > 4096)) return null;
        try
        {
            using var connection = JsonDocument.Parse(lines[0]);
            using var message = JsonDocument.Parse(lines[1]);
            var c = connection.RootElement;
            var m = message.RootElement;
            static bool Exact(JsonElement element, int fields) => element.ValueKind == JsonValueKind.Object
                && element.EnumerateObject().Count() == fields
                && element.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() == fields;
            static bool Is(JsonElement element, string key, string value) => element.TryGetProperty(key, out var v)
                && v.ValueKind == JsonValueKind.String && v.GetString() == value;
            if (!Exact(c, 2) || !Is(c, "type", "connection") || !Is(c, "status", "connected")
                || !Exact(m, 5) || !Is(m, "type", "terrainSamples")
                || !Is(m, "source", "MSFS2024_COHERENT_PROFILE_CUT") || !Is(m, "requestId", requestId)
                || !Is(m, "unit", "metersAMSL") || !m.TryGetProperty("elevations", out var values)
                || values.ValueKind != JsonValueKind.Array || values.GetArrayLength() != count) return null;
            var result = new List<double>();
            foreach (var element in values.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out var v)
                    || !double.IsFinite(v) || v is < -12000 or > 12000) return null;
                result.Add(v);
            }
            return result.ToArray();
        }
        catch (JsonException) { return null; }
    }

    private static double Distance(HostTerrainPoint a, HostTerrainPoint b)
    {
        var latitude = (b.Latitude - a.Latitude) * Rad;
        var longitude = Math.IEEERemainder(b.Longitude - a.Longitude, 360) * Rad;
        var h = Math.Pow(Math.Sin(latitude / 2), 2) + Math.Cos(a.Latitude * Rad)
            * Math.Cos(b.Latitude * Rad) * Math.Pow(Math.Sin(longitude / 2), 2);
        return 2 * EarthNm * Math.Asin(Math.Sqrt(Math.Clamp(h, 0, 1)));
    }
    private static double Bearing(HostTerrainPoint a, HostTerrainPoint b)
    {
        var dlon = Math.IEEERemainder(b.Longitude - a.Longitude, 360) * Rad;
        return Math.Atan2(Math.Sin(dlon) * Math.Cos(b.Latitude * Rad), Math.Cos(a.Latitude * Rad)
            * Math.Sin(b.Latitude * Rad) - Math.Sin(a.Latitude * Rad) * Math.Cos(b.Latitude * Rad) * Math.Cos(dlon));
    }
    private static HostTerrainPoint Destination(HostTerrainPoint a, double bearing, double nm)
    {
        var lat = a.Latitude * Rad;
        var d = nm / EarthNm;
        var next = Math.Asin(Math.Clamp(Math.Sin(lat) * Math.Cos(d) + Math.Cos(lat) * Math.Sin(d) * Math.Cos(bearing), -1, 1));
        var lon = a.Longitude * Rad + Math.Atan2(Math.Sin(bearing) * Math.Sin(d) * Math.Cos(lat),
            Math.Cos(d) - Math.Sin(lat) * Math.Sin(next));
        // Bind the actual queried coordinates (wire has seven decimal places).
        return new(Math.Round(next / Rad, 7), Math.Round(Math.IEEERemainder(lon / Rad, 360), 7));
    }
}
