using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>FIR 目录：按代码查找与按点定位（bbox + 射线法）。数据须由调用方提供，不内置官方边界。</summary>
public sealed class FirCatalog
{
    private readonly IReadOnlyList<FirInfo> _firs;

    public FirCatalog(IEnumerable<FirInfo> firs)
    {
        _firs = firs?.Where(item => item.Polygon.Count >= 3).ToArray() ?? Array.Empty<FirInfo>();
    }

    public IReadOnlyList<FirInfo> Firs => _firs;

    public FirInfo? FindByCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        return _firs.FirstOrDefault(item =>
            string.Equals(item.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public FirInfo? Locate(double latitude, double longitude) =>
        _firs.FirstOrDefault(item => CenterSectorLocator.ContainsPoint(item.Polygon, latitude, longitude));
}
