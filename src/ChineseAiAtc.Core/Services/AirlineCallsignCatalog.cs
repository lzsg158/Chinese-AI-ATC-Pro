using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Read-only airline identity catalog. The initial ten entries cover the Chinese carriers
/// already supported by the Chinese callsign parser. ICAO and IATA designators are kept
/// separate so IATA two-letter codes are never silently used as voice callsigns.
/// </summary>
public static class AirlineCallsignCatalog
{
    private static readonly AirlineCallsign[] SeededEntries =
    [
        new("中国国际航空", "Air China", "CCA", "CA", "AIR CHINA"),
        new("中国东方航空", "China Eastern Airlines", "CES", "MU", "CHINA EASTERN"),
        new("中国南方航空", "China Southern Airlines", "CSN", "CZ", "CHINA SOUTHERN"),
        new("海南航空", "Hainan Airlines", "CHH", "HU", "HAINAN"),
        new("四川航空", "Sichuan Airlines", "CSC", "3U", "SI CHUAN"),
        new("厦门航空", "Xiamen Airlines", "CXA", "MF", "XIAMEN AIR"),
        new("深圳航空", "Shenzhen Airlines", "CSZ", "ZH", "SHENZHEN AIR"),
        new("山东航空", "Shandong Airlines", "CDG", "SC", "SHANDONG"),
        new("春秋航空", "Spring Airlines", "CQH", "9C", "AIR SPRING"),
        new("吉祥航空", "Juneyao Airlines", "DKH", "HO", "AIR JUNEYAO")
    ];

    public static IReadOnlyList<AirlineCallsign> Entries => SeededEntries;

    public static AirlineCallsign? FindByIcaoCode(string? code) =>
        FindMatch(code, entry => entry.IcaoCode, 3);

    public static AirlineCallsign? FindByIataCode(string? code) =>
        FindMatch(code, entry => entry.IataCode, 2);

    public static AirlineCallsign? FindByChineseName(string? name) =>
        FindMatch(name, entry => entry.ChineseName, null);

    public static AirlineCallsign? FindByEnglishName(string? name) =>
        FindMatch(name, entry => entry.EnglishName, null);

    public static AirlineCallsign? FindByRadioCallsign(string? callsign) =>
        FindMatch(callsign, entry => entry.RadioCallsign, null);

    private static AirlineCallsign? FindMatch(
        string? value,
        Func<AirlineCallsign, string> selector,
        int? expectedLength)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized))
            return null;

        if (expectedLength is { } length && normalized.Length != length)
            return null;

        return SeededEntries.FirstOrDefault(entry =>
            string.Equals(selector(entry), normalized, StringComparison.OrdinalIgnoreCase));
    }
}
