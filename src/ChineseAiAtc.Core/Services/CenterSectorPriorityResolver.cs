using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 多来源区调扇区选择：按来源优先级逐层定位，先命中的层胜出。
/// 同一层内沿用 <see cref="CenterSectorLocator"/> 的规则（重叠取面积最小）。
/// </summary>
public static class CenterSectorPriorityResolver
{
    public static CenterSectorSourceMatch? Resolve(
        double latitude,
        double longitude,
        double altitudeMetres,
        IEnumerable<CenterSectorSourceLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        foreach (var layer in layers
                     .Where(item => item.Sectors.Count > 0)
                     .OrderByDescending(item => (int)item.Source))
        {
            var locator = new CenterSectorLocator(layer.Sectors);
            var sector = locator.Locate(latitude, longitude, altitudeMetres);
            if (sector is not null)
            {
                return new CenterSectorSourceMatch
                {
                    Sector = sector,
                    Source = layer.Source,
                    Label = layer.Label
                };
            }
        }

        return null;
    }
}
