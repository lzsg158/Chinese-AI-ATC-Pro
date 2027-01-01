using System.Text;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 区调频率解析：模拟器公布 → 项目自有频点表 → 配置缺省（125.1）→ 可选哈希生成。
/// 哈希生成只用于无真实频点的演练场景，必须显式开启，且不宣称是真实频率。
/// </summary>
public sealed class CenterFrequencyResolver
{
    public const double MinimumMHz = 118.0;
    public const double MaximumMHz = 136.975;
    public const double DefaultConfiguredFrequencyMHz = 125.1;
    private const double HashLowMHz = 132.0;
    private const double HashHighMHz = 135.975;

    private readonly IReadOnlyDictionary<string, double> _table;
    private readonly double _configuredDefault;
    private readonly bool _allowSynthetic;

    public CenterFrequencyResolver(
        IReadOnlyDictionary<string, double>? table = null,
        double configuredDefaultMHz = DefaultConfiguredFrequencyMHz,
        bool allowSyntheticHash = false)
    {
        _table = table is null
            ? new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, double>(table, StringComparer.OrdinalIgnoreCase);
        _configuredDefault = configuredDefaultMHz;
        _allowSynthetic = allowSyntheticHash;
    }

    public CenterFrequencyResolution Resolve(string? unitId, double? simulatorPublishedMHz)
    {
        if (simulatorPublishedMHz is { } published && IsValidFrequency(published))
        {
            return new CenterFrequencyResolution
            {
                FrequencyMHz = published,
                Origin = CenterFrequencyOrigin.SimulatorPublished,
                Detail = "模拟器公布频率"
            };
        }

        if (!string.IsNullOrWhiteSpace(unitId) && _table.TryGetValue(unitId.Trim(), out var fromTable) &&
            IsValidFrequency(fromTable))
        {
            return new CenterFrequencyResolution
            {
                FrequencyMHz = fromTable,
                Origin = CenterFrequencyOrigin.FrequencyTable,
                Detail = unitId
            };
        }

        if (_configuredDefault > 0 && IsValidFrequency(_configuredDefault))
        {
            return new CenterFrequencyResolution
            {
                FrequencyMHz = _configuredDefault,
                Origin = CenterFrequencyOrigin.ConfiguredDefault,
                Detail = "配置缺省频率"
            };
        }

        if (_allowSynthetic && !string.IsNullOrWhiteSpace(unitId))
        {
            return new CenterFrequencyResolution
            {
                FrequencyMHz = SyntheticFrequency(unitId),
                Origin = CenterFrequencyOrigin.SyntheticHash,
                Detail = "演练用哈希频率，非真实频点"
            };
        }

        return new CenterFrequencyResolution { Origin = CenterFrequencyOrigin.Unavailable };
    }

    public static bool IsValidFrequency(double mhz) => mhz >= MinimumMHz && mhz <= MaximumMHz;

    /// <summary>在 132.000–135.975 MHz 按 25 kHz 步进由单位名哈希生成频率。</summary>
    public static double SyntheticFrequency(string unitId)
    {
        var crc = Crc32(unitId.Trim().ToUpperInvariant());
        var steps = (int)((HashHighMHz - HashLowMHz) / 0.025) + 1;
        var index = (int)(crc % (uint)steps);
        return Math.Round(HashLowMHz + index * 0.025, 3);
    }

    private static uint Crc32(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        uint crc = 0xFFFFFFFF;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
                crc = (crc >> 1) ^ (0xEDB88320u & (uint)(-(int)(crc & 1)));
        }

        return ~crc;
    }
}
