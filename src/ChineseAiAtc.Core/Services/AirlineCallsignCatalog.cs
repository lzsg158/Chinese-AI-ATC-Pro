using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Read-only airline identity catalog for Chinese public-transport carriers. ICAO, IATA and
/// voiced telephony designators are stored separately so IATA two-letter codes are never
/// silently used as voice callsigns. Chinese and English radio callsigns were cross-checked
/// against CAAC public notices, FAA JO 7340.2P and public airline lists; final authorized
/// verification and the pronunciation of every callsign remain pending.
/// </summary>
public static class AirlineCallsignCatalog
{
    private const string SourceLabel =
        "CAAC public notices / FAA JO 7340.2P / zh.wikipedia 中国大陆航空公司列表 (cross-checked 2026-12-25)";

    private static AirlineCallsign Entry(
        string chineseName,
        string chineseShortName,
        string chineseRadioCallsign,
        string englishName,
        string icaoCode,
        string iataCode,
        string radioCallsign,
        string[]? radioAliases = null) =>
        new(chineseName, chineseShortName, chineseRadioCallsign, englishName, icaoCode, iataCode, radioCallsign)
        {
            RadioAliases = radioAliases ?? Array.Empty<string>(),
            Source = SourceLabel
        };

    private static readonly AirlineCallsign[] SeededEntries =
    [
        Entry("中国国际航空", "国航", "国航", "Air China", "CCA", "CA", "AIR CHINA"),
        Entry("中国东方航空", "东航", "东方", "China Eastern Airlines", "CES", "MU", "CHINA EASTERN"),
        Entry("中国南方航空", "南航", "南方", "China Southern Airlines", "CSN", "CZ", "CHINA SOUTHERN"),
        Entry("海南航空", "海航", "海南", "Hainan Airlines", "CHH", "HU", "HAINAN"),
        Entry("四川航空", "川航", "四川", "Sichuan Airlines", "CSC", "3U", "SI CHUAN"),
        Entry("厦门航空", "厦航", "白鹭", "Xiamen Airlines", "CXA", "MF", "XIAMEN AIR"),
        Entry("深圳航空", "深航", "深圳", "Shenzhen Airlines", "CSZ", "ZH", "SHENZHEN AIR"),
        Entry("山东航空", "山航", "山东", "Shandong Airlines", "CDG", "SC", "SHANDONG"),
        Entry("春秋航空", "春秋", "春秋", "Spring Airlines", "CQH", "9C", "AIR SPRING"),
        Entry("吉祥航空", "吉祥", "吉航", "Juneyao Airlines", "DKH", "HO", "AIR JUNEYAO"),
        Entry("上海航空", "", "上航", "Shanghai Airlines", "CSH", "FM", "SHANGHAI AIR"),
        Entry("奥凯航空", "", "奥凯", "Okay Airways", "OKA", "BK", "OKAYJET"),
        Entry("中国联合航空", "", "联航", "China United Airlines", "CUA", "KN", "LIANHANG", ["CHINA UNITED"]),
        Entry("祥鹏航空", "", "祥鹏", "Lucky Air", "LKE", "8L", "LUCKY AIR"),
        Entry("华夏航空", "", "华夏", "China Express Airlines", "HXA", "G5", "CHINA EXPRESS"),
        Entry("西部航空", "", "西部", "West Air (China)", "CHB", "PN", "WEST CHINA"),
        Entry("重庆航空", "", "重庆", "Chongqing Airlines", "CQN", "OQ", "CHONG QING", ["CHONGQING"]),
        Entry("大新华航空", "", "大新华", "Grand China Air", "GDC", "CN", "GRAND CHINA"),
        Entry("昆明航空", "", "昆航", "Kunming Airlines", "KNA", "KY", "KUNMING AIR"),
        Entry("天津航空", "", "渤海", "Tianjin Airlines", "GCR", "GS", "BOHAI", ["BO HAI"]),
        Entry("成都航空", "", "锦绣", "Chengdu Airlines", "UEA", "EU", "UNITED EAGLE"),
        Entry("首都航空", "", "神鹿", "Beijing Capital Airlines", "CBJ", "JD", "CAPITAL JET"),
        Entry("河北航空", "", "河北", "Hebei Airlines", "HBH", "NS", "HEBEI AIR"),
        Entry("西藏航空", "", "西藏", "Tibet Airlines", "TBA", "TV", "TIBET"),
        Entry("长龙航空", "", "华龙", "Loong Air", "CDC", "GJ", "LOONG AIR"),
        Entry("东海航空", "", "东海", "Donghai Airlines", "EPA", "DZ", "DONGHAI AIR"),
        Entry("青岛航空", "", "胶澳", "Qingdao Airlines", "QDA", "QW", "SKY LEGEND"),
        Entry("苏南瑞丽航空", "", "森地", "Ruili Airlines", "RLH", "DR", "SENDI"),
        Entry("乌鲁木齐航空", "", "楼兰", "Urumqi Air", "CUH", "UQ", "LOULAN", ["LOU LAN"]),
        Entry("福州航空", "", "涌泉", "Fuzhou Airlines", "FZA", "FU", "STRAIT AIR"),
        Entry("九元航空", "", "如意", "9 Air", "JYH", "AQ", "TRANS JADE"),
        Entry("北部湾航空", "", "浪花", "GX Airlines", "CBG", "GX", "GREEN CITY", ["SPRAY"]),
        Entry("金鹏航空", "", "扬子江", "Suparna Airlines", "YZR", "Y8", "YANGTZE RIVER"),
        Entry("多彩贵州航空", "", "黔兴", "Colorful Guizhou Airlines", "CGZ", "GY", "COLORFUL"),
        Entry("江西航空", "", "仙鹤", "Jiangxi Air", "CJX", "RY", "AIR CRANE"),
        Entry("长安航空", "", "旭日", "Air Changan", "CGN", "9H", "CHANG AN"),
        Entry("桂林航空", "", "超越", "Air Guilin", "CGH", "GT", "WELKIN"),
        Entry("龙江航空", "", "雪雕", "Longjiang Airlines", "SNG", "LT", "SNOW EAGLE"),
        Entry("天骄航空", "", "牧歌", "Genghis Khan Airlines", "NMG", "9D", "TIANJIAO AIR"),
        Entry("湖南航空", "", "乐程", "Air Travel", "OTC", "A6", "AIR TRAVEL"),
        Entry("大连航空", "", "响箭", "Dalian Airlines", "CCD", "CA", "XIANGJIAN"),
        Entry("北京航空", "", "京华", "Beijing Airlines", "BJN", "CA", "AIR JINGHUA"),
        Entry("中国国际货运航空", "", "凤凰", "Air China Cargo", "CAO", "CA", "AIRCHINA FREIGHT"),
        Entry("中原龙浩航空", "", "木棉", "Air Central", "LHA", "GI", "AIR CANTON"),
        Entry("中州航空", "", "牡丹", "Central Airlines", "HLF", "I9", "HOMELAND"),
        Entry("中国货运航空", "", "货航", "China Cargo Airlines", "CKK", "CK", "CARGO KING"),
        Entry("中航货运航空", "", "远望", "AVIC Cargo", "CCO", "ZY", "AVIC CARGO"),
        Entry("中国邮政航空", "", "邮政", "China Postal Airlines", "CYZ", "CF", "CHINA POST"),
        Entry("中国南方航空货运", "", "开拓", "China Southern Airlines Cargo", "CSG", "CZ", "SOUTHERN CARGO"),
        Entry("顺丰航空", "", "顺丰", "SF Airlines", "CSS", "O3", "SHUN FENG", ["SHUNFENG"]),
        Entry("京东货运航空", "", "展翅", "Jiangsu Jingdong Cargo Airlines", "JDL", "JG", "JINGDONG"),
        Entry("天津货运航空", "", "劝业", "Tianjin Air Cargo", "CTJ", "HT", "TIANJIN CARGO"),
        Entry("西北国际货运航空", "", "隋唐", "North-Western Cargo International Airlines", "CNW", "CO", "TANG"),
        Entry("圆通航空", "", "速派", "YTO Cargo Airlines", "HYT", "YG", "QUICK AIR")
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

    /// <summary>
    /// Returns the first entry carrying the IATA code. Several Chinese carriers share one
    /// IATA code (for example CA and CZ), so callers needing conflict detection must use
    /// <see cref="FindAllByIataCode"/> and treat more than one result as requiring review.
    /// IATA codes are never accepted as voice callsigns.
    /// </summary>
    public static AirlineCallsign? FindByIataCode(string? code) =>
        FindAllByIataCode(code).FirstOrDefault();

    /// <summary>
    /// Returns every entry carrying the exact IATA code, preserving catalog order. Two or
    /// more results mean the IATA code alone cannot identify one carrier.
    /// </summary>
    public static IReadOnlyList<AirlineCallsign> FindAllByIataCode(string? code)
    {
        var normalized = code?.Trim();
        if (string.IsNullOrEmpty(normalized) || normalized.Length != 2)
            return Array.Empty<AirlineCallsign>();

        return SeededEntries
            .Where(entry => string.Equals(entry.IataCode, normalized, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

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

    public static AirlineCallsign? FindByRadioCallsign(string? callsign)
    {
        var normalized = callsign?.Trim();
        if (string.IsNullOrEmpty(normalized))
            return null;

        return SeededEntries.FirstOrDefault(entry =>
            string.Equals(entry.RadioCallsign, normalized, StringComparison.OrdinalIgnoreCase)
            || entry.RadioAliases.Any(alias =>
                string.Equals(alias, normalized, StringComparison.OrdinalIgnoreCase)));
    }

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
            if (!string.IsNullOrWhiteSpace(entry.ChineseShortName))
                index[entry.ChineseShortName] = entry;
            index[entry.ChineseRadioCallsign] = entry;
            index[Compact(entry.RadioCallsign)] = entry;
            foreach (var alias in entry.RadioAliases)
            {
                if (!string.IsNullOrWhiteSpace(alias))
                    index[Compact(alias)] = entry;
            }
        }

        return index;
    }

    private static string Compact(string value) =>
        Regex.Replace(value, @"\s+", string.Empty).ToUpperInvariant();
}
