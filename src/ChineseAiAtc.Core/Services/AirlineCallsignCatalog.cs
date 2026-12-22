using System.Text.RegularExpressions;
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
        new("中国国际航空", "国航", "国航", "Air China", "CCA", "CA", "AIR CHINA"),
        new("中国东方航空", "东航", "东方", "China Eastern Airlines", "CES", "MU", "CHINA EASTERN"),
        new("中国南方航空", "南航", "南方", "China Southern Airlines", "CSN", "CZ", "CHINA SOUTHERN"),
        new("海南航空", "海航", "海南", "Hainan Airlines", "CHH", "HU", "HAINAN"),
        new("四川航空", "川航", "四川", "Sichuan Airlines", "CSC", "3U", "SI CHUAN"),
        new("厦门航空", "厦航", "白鹭", "Xiamen Airlines", "CXA", "MF", "XIAMEN AIR"),
        new("深圳航空", "深航", "深圳", "Shenzhen Airlines", "CSZ", "ZH", "SHENZHEN AIR"),
        new("山东航空", "山航", "山东", "Shandong Airlines", "CDG", "SC", "SHANDONG"),
        new("春秋航空", "春秋", "春秋", "Spring Airlines", "CQH", "9C", "AIR SPRING"),
        new("吉祥航空", "吉祥", "吉航", "Juneyao Airlines", "DKH", "HO", "AIR JUNEYAO")
    ];

    private static readonly Regex CallsignTailRegex = new(
        @"^(?<prefix>.+?)(?<number>\d{1,4}[A-Z]?)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Dictionary<string, AirlineCallsign> PrefixIndex = BuildPrefixIndex();

    public static IReadOnlyList<AirlineCallsign> Entries => SeededEntries;

    /// <summary>
    /// Splits a recognized ICAO/Chinese/English-radio callsign into its airline and the
    /// exact flight-number suffix. Two-letter IATA prefixes are intentionally not accepted.
    /// Leading zeros and an optional trailing letter are preserved.
    /// </summary>
    public static bool TryResolveCallsign(
        string? callsign,
        out AirlineCallsign? airline,
        out string flightNumber)
    {
        airline = null;
        flightNumber = string.Empty;
        if (string.IsNullOrWhiteSpace(callsign))
            return false;

        var match = CallsignTailRegex.Match(callsign.Trim());
        if (!match.Success)
            return false;

        var prefix = Compact(match.Groups["prefix"].Value);
        if (!PrefixIndex.TryGetValue(prefix, out var entry))
            return false;

        airline = entry;
        flightNumber = match.Groups["number"].Value.ToUpperInvariant();
        return true;
    }

    /// <summary>
    /// Returns a canonical "ICAO + flight number" key for a recognized callsign alias.
    /// This is a matching key only; it does not convert the displayed callsign.
    /// </summary>
    public static bool TryNormalizeCallsign(string? callsign, out string canonicalCallsign)
    {
        canonicalCallsign = string.Empty;
        if (!TryResolveCallsign(callsign, out var airline, out var flightNumber)
            || airline is null)
            return false;

        canonicalCallsign = airline.IcaoCode + flightNumber;
        return true;
    }

    public static AirlineCallsign? FindByIcaoCode(string? code) =>
        FindMatch(code, entry => entry.IcaoCode, 3);

    public static AirlineCallsign? FindByIataCode(string? code) =>
        FindMatch(code, entry => entry.IataCode, 2);

    public static AirlineCallsign? FindByChineseName(string? name) =>
        FindMatch(name, entry => entry.ChineseName, null);

    public static AirlineCallsign? FindByChineseAlias(string? alias)
    {
        var normalized = alias?.Trim();
        if (string.IsNullOrEmpty(normalized))
            return null;

        return SeededEntries.FirstOrDefault(entry =>
            string.Equals(entry.ChineseName, normalized, StringComparison.Ordinal)
            || string.Equals(entry.ChineseShortName, normalized, StringComparison.Ordinal)
            || string.Equals(entry.ChineseRadioCallsign, normalized, StringComparison.Ordinal));
    }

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

    private static Dictionary<string, AirlineCallsign> BuildPrefixIndex()
    {
        var index = new Dictionary<string, AirlineCallsign>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in SeededEntries)
        {
            index[entry.IcaoCode] = entry;
            index[entry.ChineseName] = entry;
            index[entry.ChineseShortName] = entry;
            index[entry.ChineseRadioCallsign] = entry;
            index[Compact(entry.RadioCallsign)] = entry;
        }

        return index;
    }

    private static string Compact(string value) =>
        Regex.Replace(value, @"\s+", string.Empty).ToUpperInvariant();
}
