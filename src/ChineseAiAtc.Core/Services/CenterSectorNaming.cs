using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 区调席位命名：150 nm 内最长跑道机场命名（借 LocalTC facilities.py sector_center 思路独立改写）。
/// 不生成或猜测任何真实频率。
/// </summary>
public static class CenterSectorNaming
{
    public const double MaximumNamingDistanceNm = 150d;

    public static CenterSectorName? Resolve(
        double latitude,
        double longitude,
        IEnumerable<CenterNamedAirport>? airports,
        string? fallbackUnitName = null)
    {
        CenterNamedAirport? best = null;
        var bestDistance = double.MaxValue;
        if (airports is not null)
        {
            foreach (var airport in airports)
            {
                if (airport is null || string.IsNullOrWhiteSpace(airport.Icao)) continue;
                var distance = AiTrafficStateTracker.HaversineNm(latitude, longitude, airport.Latitude, airport.Longitude);
                if (distance > MaximumNamingDistanceNm) continue;
                if (best is null
                    || airport.LongestRunwayMeters > best.LongestRunwayMeters
                    || (airport.LongestRunwayMeters == best.LongestRunwayMeters && distance < bestDistance))
                {
                    best = airport;
                    bestDistance = distance;
                }
            }
        }

        if (best is not null)
        {
            var baseName = string.IsNullOrWhiteSpace(best.Name) ? best.Icao : best.Name.Trim();
            return new CenterSectorName
            {
                SuggestedName = $"{baseName} 区调",
                AirportIcao = best.Icao.Trim().ToUpperInvariant(),
                DistanceNm = Math.Round(bestDistance, 1)
            };
        }

        if (string.IsNullOrWhiteSpace(fallbackUnitName)) return null;
        return new CenterSectorName { SuggestedName = fallbackUnitName.Trim() };
    }
}
