using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 区调扇区数据校验（自研，对应《ATC_CENTER_CN_DESIGN.md》M1）：
/// ID 唯一、rings 至少 3 点、floorM &lt; ceilingM、频率在项目自有频段且 25 kHz 步进。
/// </summary>
public static class CenterAirspaceValidator
{
    public const double MinimumFrequencyMHz = 118.0;
    public const double MaximumFrequencyMHz = 137.0;

    public static IReadOnlyList<CenterAirspaceValidationFinding> Validate(IEnumerable<CenterSector> sectors)
    {
        ArgumentNullException.ThrowIfNull(sectors);
        var findings = new List<CenterAirspaceValidationFinding>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sector in sectors)
        {
            if (sector is null) continue;
            if (string.IsNullOrWhiteSpace(sector.Id))
            {
                findings.Add(new CenterAirspaceValidationFinding
                {
                    Code = "CENTER_ID_EMPTY",
                    Message = "扇区缺少 Id。"
                });
                continue;
            }

            if (!seenIds.Add(sector.Id))
            {
                findings.Add(new CenterAirspaceValidationFinding
                {
                    Code = "CENTER_ID_DUPLICATE",
                    Message = $"扇区 Id 重复：{sector.Id}",
                    SectorId = sector.Id
                });
            }

            if (sector.FloorM >= sector.CeilingM)
            {
                findings.Add(new CenterAirspaceValidationFinding
                {
                    Code = "CENTER_BAND_INVALID",
                    Message = $"扇区 {sector.Id} 高度带无效：floorM ({sector.FloorM}) 必须小于 ceilingM ({sector.CeilingM})。",
                    SectorId = sector.Id
                });
            }

            if (sector.Rings.Count == 0 || sector.Rings.Any(ring => ring is null || TrueDistinct(ring) < 3))
            {
                findings.Add(new CenterAirspaceValidationFinding
                {
                    Code = "CENTER_RING_INVALID",
                    Message = $"扇区 {sector.Id} 的 rings 至少需要 3 个不同点。",
                    SectorId = sector.Id
                });
            }

            double frequency = sector.FrequencyMHz;
            if (frequency < MinimumFrequencyMHz || frequency > MaximumFrequencyMHz
                || Math.Abs((Math.Round(frequency * 1000d) % 25d)) > 0.01)
            {
                findings.Add(new CenterAirspaceValidationFinding
                {
                    Code = "CENTER_FREQUENCY_INVALID",
                    Message = $"扇区 {sector.Id} 频率 {frequency:0.000} 不在 {MinimumFrequencyMHz:0.000}-{MaximumFrequencyMHz:0.000} MHz 或不符合 25 kHz 步进。",
                    SectorId = sector.Id
                });
            }
        }

        return findings;
    }

    private static int TrueDistinct(IReadOnlyList<CenterGeoPoint> ring)
    {
        var set = new HashSet<(double, double)>();
        foreach (var p in ring) set.Add((Math.Round(p.Latitude, 7), Math.Round(p.Longitude, 7)));
        return set.Count;
    }
}
