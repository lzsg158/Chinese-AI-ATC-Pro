using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 区调扇区几何判定。改写自 LocalTC atc_core/airspace（AGPL，仅借鉴算法，不复制源码）
/// 与 WilcoATC atc/enroute.py 的思路：bbox 预筛 + 射线法点在多边形内 + 高度带过滤 + 重叠取面积最小。
/// </summary>
public sealed class CenterSectorLocator
{
    private sealed record Prepared(
        CenterSector Sector,
        double MinLat,
        double MaxLat,
        double MinLon,
        double MaxLon,
        double Area);

    private readonly List<Prepared> _sectors = new();

    public CenterSectorLocator(IEnumerable<CenterSector> sectors)
    {
        ArgumentNullException.ThrowIfNull(sectors);
        foreach (var sector in sectors)
        {
            if (sector is null || sector.Rings.Count == 0) continue;
            double minLat = double.MaxValue, maxLat = double.MinValue;
            double minLon = double.MaxValue, maxLon = double.MinValue;
            double area = 0;
            foreach (var ring in sector.Rings)
            {
                if (ring is null || ring.Count == 0) continue;
                foreach (var point in ring)
                {
                    minLat = Math.Min(minLat, point.Latitude);
                    maxLat = Math.Max(maxLat, point.Latitude);
                    minLon = Math.Min(minLon, point.Longitude);
                    maxLon = Math.Max(maxLon, point.Longitude);
                }
                area += Math.Abs(SignedArea(ring));
            }
            if (minLat > maxLat) continue;
            _sectors.Add(new Prepared(sector, minLat, maxLat, minLon, maxLon, area));
        }
    }

    public IReadOnlyList<CenterSector> Sectors => _sectors.Select(item => item.Sector).ToArray();

    public int Count => _sectors.Count;

    /// <summary>
    /// 按位置与高度判定所在区调扇区。无命中返回 null，由上层按路由段链降级。
    /// 高度带为 [floorM, ceilingM)。
    /// </summary>
    public CenterSector? Locate(double latitude, double longitude, double altitudeMetres)
    {
        Prepared? best = null;
        foreach (var prepared in _sectors)
        {
            var sector = prepared.Sector;
            if (altitudeMetres < sector.FloorM || altitudeMetres >= sector.CeilingM) continue;
            if (latitude < prepared.MinLat || latitude > prepared.MaxLat) continue;
            if (longitude < prepared.MinLon || longitude > prepared.MaxLon) continue;
            if (!sector.Rings.Any(ring => ContainsPoint(ring, latitude, longitude))) continue;

            if (best is null)
            {
                best = prepared;
                continue;
            }

            if (prepared.Area < best.Area - 1e-12)
            {
                best = prepared;
            }
            else if (Math.Abs(prepared.Area - best.Area) <= 1e-12)
            {
                double distanceToCurrent = MinDistanceToHandoff(best.Sector, latitude, longitude);
                double distanceToCandidate = MinDistanceToHandoff(sector, latitude, longitude);
                if (distanceToCandidate < distanceToCurrent)
                {
                    best = prepared;
                }
            }
        }

        return best?.Sector;
    }

    /// <summary>射线法判断点是否在环内（经度 x、纬度 y）。</summary>
    public static bool ContainsPoint(IReadOnlyList<CenterGeoPoint> ring, double latitude, double longitude)
    {
        if (ring is null || ring.Count < 3) return false;
        bool inside = false;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            double xi = ring[i].Longitude;
            double yi = ring[i].Latitude;
            double xj = ring[j].Longitude;
            double yj = ring[j].Latitude;
            bool crosses = (yi > latitude) != (yj > latitude);
            if (!crosses) continue;
            double xIntersection = (xj - xi) * (latitude - yi) / (yj - yi) + xi;
            if (longitude < xIntersection) inside = !inside;
        }
        return inside;
    }

    private static double SignedArea(IReadOnlyList<CenterGeoPoint> ring)
    {
        if (ring.Count < 3) return 0;
        double sum = 0;
        for (int i = 0; i < ring.Count; i++)
        {
            var a = ring[i];
            var b = ring[(i + 1) % ring.Count];
            sum += (a.Longitude * b.Latitude) - (b.Longitude * a.Latitude);
        }
        return sum / 2d;
    }

    private static double MinDistanceToHandoff(CenterSector sector, double latitude, double longitude)
    {
        if (sector.HandoffPoints.Count == 0) return double.MaxValue;
        double min = double.MaxValue;
        foreach (var point in sector.HandoffPoints)
        {
            min = Math.Min(min, PlanarDistanceDegrees(latitude, longitude, point.Latitude, point.Longitude));
        }
        return min;
    }

    private static double PlanarDistanceDegrees(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = lat2 - lat1;
        double dLon = (lon2 - lon1) * Math.Cos(((lat1 + lat2) / 2d) * Math.PI / 180d);
        return Math.Sqrt((dLat * dLat) + (dLon * dLon));
    }
}
