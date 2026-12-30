using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed record MainlandScopedMappingDecision(string AirportRecordId, string Icao, string Status);
public sealed record MainlandScopedMappingResult(MsfsAirportMappingLedger Ledger, IReadOnlyList<MainlandScopedMappingDecision> Decisions);

/// <summary>
/// Separate, source-backed identity rule for mainland candidate scans. Never treats a
/// candidate scan as worldwide facility coverage or substitutes external geometry.
/// </summary>
public static class MainlandScopedAirportMapping
{
    public const string Rule = "source-identity-scoped-facility-v1";
    public const string Scope = "mainland-icao-prefix-candidates-v1";
    // Expanded candidate scope v2 (PC-01 one-click rescan): every Z-prefixed
    // ident/region (not only the ten mainland prefixes) plus every facility
    // inside the China geographic bounding box regardless of ident prefix, so
    // renamed, aliased and non-standard-ident facilities surface for review
    // instead of being silently missed. Candidate selection only; binding
    // still requires the same identity evidence as v1.
    public const string ExpandedScope = "china-expanded-candidates-v2";
    public const string ReferenceSource = "https://www.icao.int/sites/default/files/APAC/APAC-ANP/APAC-ANP-Volume-I_Updated_June-2026.pdf";
    public const string ReferenceEdition = "ICAO APAC ANP Volume I, June 2026, AOP I-1 China";
    public const string ReferenceSource2024 = "https://www.icao.int/sites/default/files/APAC/Meetings/2025/2025%20Workshop%20on%20Transposition%20of%20Annex%2014%20SARPs/1-Report/Appendix-A-D-to-the-Report.pdf";
    public const string ReferenceEdition2024 = "ICAO APAC \"Aerodromes to be listed in Asia Pacific Air Navigation Plan\" Updated 25 June 2024 (Appendix A-D to the Report), China rows";
    public const string ReferenceSource2021 = "http://ats.atmb.net.cn/UploadFiles/20210219130921165.pdf";
    public const string ReferenceEdition2021 = "ICAO APAC ANP Volume I, Part II (AOP), Amendment Nos. APAC-I 20/38, 40 and 42 (December 2020), Table AOP I-1 China";
    // CAAC AIP CHINA AD 1.3 aerodrome index (international aerodromes only),
    // read from a public mirror of the CAAC-published PDF.
    public const string ReferenceSourceCaacAd13 = "https://cdck-file-uploads-europe1.s3.dualstack.eu-west-1.amazonaws.com/flex013/uploads/navigraph1/original/3X/7/a/7ad4da026dac1bb5e74c0a9463ccc5ed88320d89.pdf";
    public const string ReferenceEditionCaacAd13 = "CAAC AIP CHINA AD 1.3 aerodrome index, 2025-9-1 edition, EFF2510011600 (public mirror)";
    // Each reference carries its own official source/edition; legacy entries default
    // to the June 2026 source so previously generated ledgers keep validating.
    internal sealed record Reference(string Id, string Name, string Icao, string SdkName,
        string Source = ReferenceSource, string Edition = ReferenceEdition);
    internal static IReadOnlyList<Reference> AllReferences => References;
    internal static bool HasOfficialReference(string airportRecordId) =>
        References.Any(row => row.Id == airportRecordId);
    internal static bool HasExplicitCountryConflict(string country, string icao) =>
        !(country is "" or "China" or "中国" or "中华人民共和国" or "People's Republic of China" or "CN" or "CHN" or "PRC")
        && country != $"TT:AIRPORTSZ.{icao}.country";
    // Fixed references, not user-supplied overrides. Only identity/name/ICAO from
    // AOP I-1; the exact local aliases were examined against the PC-01 SDK evidence.
    private static readonly Reference[] References =
    [
        new("CN-APT-0017", "北京首都国际机场", "ZBAA", "北京首都机场"),
        new("CN-APT-0046", "北京大兴国际机场", "ZBAD", "北京大兴国际机场"),
        new("CN-APT-0033", "广州白云国际机场", "ZGGG", "白云机场"),
        new("CN-APT-0035", "长沙黄花国际机场", "ZGHA", "黄花机场"),
        new("CN-APT-0074", "上海虹桥国际机场", "ZSSS", "虹桥机场"),
        new("CN-APT-0044", "上海浦东国际机场", "ZSPD", "浦东机场"),
        new("CN-APT-0065", "深圳宝安国际机场", "ZGSZ", "宝安机场"),
        new("CN-APT-0042", "杭州萧山国际机场", "ZSHC", "杭州萧山国际机场"),
        new("CN-APT-0060", "三亚凤凰国际机场", "ZJSY", "凤凰国际机场"),
        new("CN-APT-0029", "成都双流国际机场", "ZUUU", "双流机场"),
        new("CN-APT-0075", "成都天府国际机场", "ZUTF", "成都天府国际机场"),
        new("CN-APT-0028", "贵阳龙洞堡国际机场", "ZUGY", "龙洞堡机场"),
        new("CN-APT-0019", "长春龙嘉国际机场", "ZYCC", "龙嘉机场"),
        new("CN-APT-0109", "包头东河国际机场", "ZBOW", "包头机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0098", "北海福成机场", "ZGBH", "北海机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0043", "常州奔牛国际机场", "ZSCG", "常州奔牛国际机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0057", "敦煌莫高国际机场", "ZLDH", "敦煌机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0047", "海口美兰国际机场", "ZJHK", "美兰机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0160", "和田昆冈机场", "ZWTN", "霍坦机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0073", "淮安涟水国际机场", "ZSSH", "涟水机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0150", "黄山屯溪国际机场", "ZSTX", "屯溪机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0077", "佳木斯松江国际机场", "ZYJM", "佳木斯机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0116", "揭阳潮汕国际机场", "ZGOW", "揭阳潮汕国际机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0084", "连云港花果山国际机场", "ZSLG", "连云港花果山机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0063", "丽江三义国际机场", "ZPLJ", "三义机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0148", "临沂启阳国际机场", "ZSLY", "沭埠岭机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0068", "洛阳北郊机场", "ZHLY", "洛阳机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0117", "德宏芒市国际机场", "ZPMS", "德宏芒市国际机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0214", "满洲里西郊机场", "ZBMZ", "西郊机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0049", "牡丹江海浪国际机场", "ZYMD", "海浪机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0147", "南昌昌北国际机场", "ZSCN", "昌北机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0152", "南通兴东国际机场", "ZSNT", "兴东机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0072", "宁波栎社国际机场", "ZSNB", "栎社机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0080", "鄂尔多斯伊金霍洛国际机场", "ZBDS", "伊金霍洛机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0105", "琼海博鳌国际机场", "ZJQH", "琼海博鳌国际机场 ", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0133", "齐齐哈尔三家子机场", "ZYQQ", "齐齐哈尔三家子机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0102", "泉州晋江国际机场", "ZSQZ", "晋江机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0023", "石家庄正定国际机场", "ZBSJ", "正定机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0207", "威海大水泊国际机场", "ZSWH", "大水泊机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0151", "温州龙湾国际机场", "ZSWZ", "龙湾机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0172", "无锡硕放机场", "ZSWX", "硕放机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0170", "武夷山机场", "ZSWY", "南平武夷山机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0024", "西宁曹家堡国际机场", "ZLXN", "曹家堡机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0095", "西双版纳嘎洒国际机场", "ZPJH", "嘎洒机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0192", "徐州观音国际机场", "ZSXZ", "观音机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0208", "盐城南洋国际机场", "ZSYN", "南阳机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0050", "延吉朝阳川国际机场", "ZYYJ", "延吉机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0219", "扬州泰州国际机场", "ZSYA", "台州机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0067", "宜昌三峡国际机场", "ZHYC", "宜昌三峡机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0025", "银川河东国际机场", "ZLIC", "河东机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0171", "义乌机场", "ZSYW", "义乌机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0143", "湛江吴川国际机场", "ZGZJ", "湛江机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0048", "张家界荷花机场", "ZGDY", "张家界和华国际机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0037", "郑州新郑国际机场", "ZHCC", "新郑机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0191", "舟山普陀山国际机场", "ZSZS", "舟山机场", ReferenceSource2024, ReferenceEdition2024),
        new("CN-APT-0020", "大连周水子国际机场", "ZYTL", "周水子机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0040", "福州长乐国际机场", "ZSFZ", "长乐机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0066", "桂林两江国际机场", "ZGKL", "两江机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0018", "哈尔滨太平国际机场", "ZYHB", "太平机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0021", "呼和浩特白塔国际机场", "ZBHH", "白塔机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0089", "济南遥墙国际机场", "ZSJN", "遥墙机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0093", "喀什徕宁国际机场", "ZWSH", "喀什机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0026", "兰州中川国际机场", "ZLLL", "中川机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0125", "南京禄口国际机场", "ZSNJ", "禄口机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0034", "南宁吴圩国际机场", "ZGNN", "南宁吴圩国际机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0051", "沈阳桃仙国际机场", "ZYTX", "桃仙机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0022", "太原武宿国际机场", "ZBYN", "武宿机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0016", "天津滨海国际机场", "ZBTJ", "滨海机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0062", "乌鲁木齐天山国际机场", "ZWWW", "地窝堡机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0036", "武汉天河国际机场", "ZHHH", "天河机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0149", "厦门高崎国际机场", "ZSAM", "高崎机场", ReferenceSource2021, ReferenceEdition2021),
        new("CN-APT-0027", "西安咸阳国际机场", "ZLXY", "咸阳机场", ReferenceSource2021, ReferenceEdition2021),
        // CAAC AD 1.3 official ICAO; exact SDK root names examined against the
        // 528-root export (unique root, Region equals ICAO prefix). ZHEC has no
        // SDK root yet and stays in the uncovered-candidates register.
        new("CN-APT-0081", "大同云冈国际机场", "ZBDT", "云冈机场", ReferenceSourceCaacAd13, ReferenceEditionCaacAd13),
        new("CN-APT-0242", "二连浩特赛乌素国际机场", "ZBER", "二连浩特赛乌苏国际机场", ReferenceSourceCaacAd13, ReferenceEditionCaacAd13),
        new("CN-APT-0053", "运城盐湖国际机场", "ZBYC", "运城关公机场", ReferenceSourceCaacAd13, ReferenceEditionCaacAd13)
    ];
    private static readonly HashSet<string> Prefixes = new(StringComparer.Ordinal)
    { "ZB", "ZG", "ZH", "ZJ", "ZL", "ZP", "ZS", "ZU", "ZW", "ZY" };
    private static readonly string[] Checks =
    [
        "complete-global-inventory", "world-inventory-sha256-bound",
        "exact-candidate-scope", "unique-world-icao", "complete-selected-facility-result",
        "reported-icao-matches-request", "inventory-root-result-region-key-consistent",
        "exact-inventory-facility-coordinates", "curated-official-identity-reference",
        "approved-sdk-name", "no-explicit-country-conflict", "icao-region-matches-standard-ident-prefix"
    ];

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string Digest(object value) => Sha(JsonSerializer.SerializeToUtf8Bytes(value));
    private static string Decode(byte[] bytes, int limit)
    {
        Require(bytes.Length > 0 && bytes.Length <= limit, "SCAN_FILE_SIZE_INVALID");
        return new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
    }
    private static IEnumerable<string> Lines(string text) =>
        text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidDataException(reason);
    }
    private static string Str(JsonElement item, string name) =>
        item.GetProperty(name).GetString() ?? throw new InvalidDataException($"NULL_SCAN_PROPERTY:{name}");
    private static int Int(JsonElement item, string name) => item.GetProperty(name).GetInt32();
    private static void UniqueProperties(JsonElement item)
    {
        Require(item.ValueKind == JsonValueKind.Object
            && item.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count()
                == item.EnumerateObject().Count(), "INVALID_OR_DUPLICATE_SCAN_PROPERTY");
    }
    private static bool Code(string value, string regex) => Regex.IsMatch(value, regex, RegexOptions.CultureInvariant);
    private static bool Candidate(MsfsAirportInventoryRecord row) =>
        (row.Icao.Length >= 2 && Prefixes.Contains(row.Icao[..2])) || Prefixes.Contains(row.Region);

    internal static bool ExpandedCandidate(MsfsAirportInventoryRecord row) =>
        row.Icao.StartsWith('Z') || row.Region.StartsWith('Z')
        || (row.Latitude is >= 15 and <= 55 && row.Longitude is >= 70 and <= 140
            && double.IsFinite(row.Latitude) && double.IsFinite(row.Longitude));

    private static string IdentityIssue(Reference reference, AirportCatalogRecord airport,
        MsfsAirportFacilityReference facility, MsfsAirportInventoryRecord inventory)
    {
        if (string.IsNullOrWhiteSpace(reference.Source) || string.IsNullOrWhiteSpace(reference.Edition))
            return "SOURCE_REFERENCE_INCOMPLETE";
        if (airport.Id != reference.Id || airport.AirportName != reference.Name
            || facility.Icao != reference.Icao || inventory.Icao != reference.Icao)
            return "SOURCE_IDENTITY_CONFLICT";
        if (facility.Region != reference.Icao[..2]
            || (inventory.Region != "" && inventory.Region != facility.Region))
            return "REGION_CONFLICT";
        if (facility.AirportName != reference.SdkName && facility.AirportName != reference.Name)
            return "SDK_NAME_CONFLICT";
        if (!(facility.Country is "" or "China" or "中国" or "中华人民共和国" or "People's Republic of China" or "CN" or "CHN" or "PRC")
            && facility.Country != $"TT:AIRPORTSZ.{reference.Icao}.country")
            return "EXPLICIT_OR_UNKNOWN_COUNTRY_CONFLICT";
        if (inventory.Latitude != facility.Latitude || inventory.Longitude != facility.Longitude
            || inventory.ElevationM != facility.ElevationM)
            return "INVENTORY_COORDINATE_CONFLICT";
        return "";
    }

    internal sealed record CandidateScan(
        string Scope,
        string InventorySha256, string SummarySha256, int WorldRecordCount, int CandidateCount,
        IReadOnlyDictionary<string, MsfsAirportFacilityRecord> FacilitiesByIcao,
        IReadOnlyDictionary<string, MsfsAirportInventoryRecord> InventoryByIcao);

    // Shared strict scan parsing for the official-identity phase and the
    // simulator-facility-identity phase (plan A): both bind only against the
    // same complete world inventory + mainland candidate facility evidence.
    internal static CandidateScan ParseCandidateScan(byte[] inventoryBytes, byte[] summaryBytes)
    {
        var inventoryText = Decode(inventoryBytes, 128 * 1024 * 1024);
        // Expanded-scope summaries carry ~11k candidate facilities and
        // exceed the old 64 MB cap (2026-12-30 evidence: 131 MB); the cap
        // stays fail-closed but sized for the expanded scope.
        var summaryText = Decode(summaryBytes, 512 * 1024 * 1024);
        var inventorySha = Sha(inventoryBytes);
        var summarySha = Sha(summaryBytes);
        var importer = new MsfsAirportFacilityJsonlImporter();
        var raw = importer.Import(inventoryText);
        Require(raw.Issues.Count == 0 && raw.InventoryStatus == "complete"
            && raw.InventoryReportedRows == raw.InventoryRecords.Count
            && raw.InventoryValidRows == raw.InventoryRecords.Count
            && raw.InventoryInvalidRows == 0 && raw.InventoryRejectedPackets == 0
            && raw.InventoryRecords.Count > 0, "WORLD_INVENTORY_INCOMPLETE");
        var terminal = "";
        var packets = 0;
        var connected = false;
        foreach (var line in Lines(inventoryText))
        {
            using var doc = JsonDocument.Parse(line);
            var item = doc.RootElement;
            UniqueProperties(item);
            Require(terminal.Length == 0, "RECORD_AFTER_WORLD_TERMINAL");
            switch (Str(item, "type"))
            {
                case "connection":
                    Require(!connected && Str(item, "status") == "connected", "INVALID_CONNECTION");
                    connected = true;
                    break;
                case "airportInventory":
                    // Require original canonical codes, without trimming or coercion.
                    Require(Code(Str(item, "icao"), @"\A[A-Z0-9]{1,8}\z")
                        && Code(Str(item, "region"), @"\A[A-Z0-9]{0,2}\z"), "INVALID_WORLD_IDENTITY");
                    break;
                case "airportInventoryResult":
                    packets = Int(item, "expectedPackets");
                    Require(packets > 0 && packets == Int(item, "receivedPackets"), "WORLD_PACKETS_INCOMPLETE");
                    terminal = line;
                    break;
                default: throw new InvalidDataException("UNEXPECTED_WORLD_RECORD");
            }
        }
        Require(terminal.Length > 0 && raw.InventoryRecords.All(row => row.PacketIndex >= 0
            && row.PacketIndex < packets && row.RowIndex >= 0)
            && raw.InventoryRecords.Select(row => row.PacketIndex).Distinct().Count() == packets
            && raw.InventoryRecords.Select(row => (row.PacketIndex, row.RowIndex)).Distinct().Count() == raw.InventoryRecords.Count,
            "WORLD_PACKET_ROW_CONFLICT");

        var declaredScope = "";
        foreach (var line in Lines(summaryText))
        {
            using var doc = JsonDocument.Parse(line);
            if (Str(doc.RootElement, "type") == "airportInventoryScope")
            {
                Require(declaredScope.Length == 0, "SUMMARY_SCOPE_DUPLICATED");
                declaredScope = Str(doc.RootElement, "scope");
            }
        }
        Require(declaredScope is Scope or ExpandedScope, "SUMMARY_SCOPE_UNKNOWN");
        var allByIcao = raw.InventoryRecords.ToLookup(row => row.Icao, StringComparer.Ordinal);
        // Expanded scope may surface foreign facilities inside the bounding
        // box whose ident is duplicated worldwide; those rows are excluded
        // from selection (never bound) instead of failing the whole scan.
        // The scanner script applies the identical rule.
        var selected = raw.InventoryRecords
            .Where(row => declaredScope == ExpandedScope ? ExpandedCandidate(row) : Candidate(row))
            .Where(row => declaredScope != ExpandedScope || allByIcao[row.Icao].Count() == 1)
            .ToList();
        Require(selected.Count > 0 && selected.All(row => allByIcao[row.Icao].Count() == 1), "CANDIDATE_ICAO_NOT_GLOBALLY_UNIQUE");
        var roots = new HashSet<string>(StringComparer.Ordinal);
        var results = new HashSet<string>(StringComparer.Ordinal);
        var selectedByIcao = selected.ToDictionary(row => row.Icao, StringComparer.Ordinal);
        var summaryTerminal = false;
        var scopeSeen = false;
        var summaryInventoryRows = 0;
        var inventoryByPacketRow = raw.InventoryRecords
            .ToDictionary(row => (row.PacketIndex, row.RowIndex));
        var combined = new StringBuilder(inventoryText).AppendLine();
        foreach (var line in Lines(summaryText))
        {
            using var doc = JsonDocument.Parse(line);
            var item = doc.RootElement;
            UniqueProperties(item);
            switch (Str(item, "type"))
            {
                case "connection":
                    // Expanded one-click summaries embed the inventory stream
                    // and one connection record per Bridge batch. Validate
                    // and skip; never re-import them as facility evidence.
                    Require(Str(item, "status") == "connected", "INVALID_CONNECTION");
                    continue;
                case "airportInventory":
                    Require(!summaryTerminal
                        && inventoryByPacketRow.TryGetValue(
                            (Int(item, "packetIndex"), Int(item, "rowIndex")), out var invRow)
                        && invRow.Icao == Str(item, "icao")
                        && invRow.Region == Str(item, "region")
                        && invRow.Latitude == item.GetProperty("lat").GetDouble()
                        && invRow.Longitude == item.GetProperty("lon").GetDouble()
                        && invRow.ElevationM == item.GetProperty("elevationM").GetDouble(),
                        "SUMMARY_INVENTORY_MISMATCH");
                    summaryInventoryRows++;
                    continue;
                case "airportInventoryResult":
                    Require(!summaryTerminal && line == terminal, "SUMMARY_WORLD_TERMINAL_MISMATCH");
                    summaryTerminal = true;
                    continue;
                case "airportInventoryScope":
                    Require(!scopeSeen && Str(item, "scope") == declaredScope
                        && Str(item, "worldInventorySha256").Equals(inventorySha, StringComparison.OrdinalIgnoreCase)
                        && Int(item, "worldInventoryRecordCount") == raw.InventoryRecords.Count
                        && Int(item, "candidateRequestCount") == selected.Count
                        && item.GetProperty("coverageProven").ValueKind == JsonValueKind.False,
                        "SUMMARY_SCOPE_OR_HASH_MISMATCH");
                    scopeSeen = true;
                    break;
                case "facility":
                case "facilityResult":
                    var icao = Str(item, "icao");
                    if (Str(item, "type") == "facility" && Str(item, "kind") != "airport")
                    {
                        // Child facility rows (runway/taxi/parking/...) carry
                        // no region; the parent ident must be a selected
                        // candidate. Root counts carry the totals, so skip
                        // re-import.
                        Require(selectedByIcao.ContainsKey(icao)
                            && Str(item, "kind") is "runway" or "taxiPoint" or "taxiPath"
                            or "taxiName" or "parking" or "start" or "approach" or "jetway",
                            "UNKNOWN_FACILITY_KIND");
                        continue;
                    }
                    var region = Str(item, "region");
                    Require(Code(region, @"\A[A-Z0-9]{2}\z")
                        && selectedByIcao.TryGetValue(icao, out var row)
                        && (row.Region == "" || row.Region == region), "CANDIDATE_REGION_OR_IDENTITY_CONFLICT");
                    var key = icao + "|" + region;
                    if (Str(item, "type") == "facility")
                        Require(Str(item, "reportedIcao") == icao
                            && roots.Add(key), "INVALID_OR_DUPLICATE_CANDIDATE_ROOT");
                    else
                        Require(Str(item, "status") == "complete" && results.Add(key), "INCOMPLETE_OR_DUPLICATE_CANDIDATE_RESULT");
                    break;
                default: throw new InvalidDataException("UNEXPECTED_SUMMARY_RECORD");
            }
            combined.AppendLine(line);
        }
        Require(summaryTerminal && scopeSeen
            && (summaryInventoryRows == 0 || summaryInventoryRows == raw.InventoryRecords.Count)
            && roots.Count == selected.Count && roots.SetEquals(results),
            "CANDIDATE_SCOPE_INCOMPLETE");
        var import = importer.Import(combined.ToString());
        Require(import.Issues.SequenceEqual(new[] { "SCOPED_CANDIDATE_SCAN_NOT_GLOBAL" })
            && !import.HasCompleteFacilityScan && import.FacilityRecords.Count == selected.Count,
            "INVALID_SCOPED_FACILITY_EVIDENCE");
        var facilities = import.FacilityRecords.ToDictionary(row => row.Icao, StringComparer.Ordinal);
        return new CandidateScan(declaredScope, inventorySha, summarySha, raw.InventoryRecords.Count,
            selected.Count, facilities, selectedByIcao);
    }

    public static MainlandScopedMappingResult Apply(AirportCatalog catalog, MsfsAirportMappingLedger baseline,
        byte[] inventoryBytes, byte[] summaryBytes)
    {
        Require(MsfsAirportMappingLedgerValidator.Validate(baseline, catalog).Count == 0, "INVALID_BASELINE_LEDGER");
        var scan = ParseCandidateScan(inventoryBytes, summaryBytes);
        var inventorySha = scan.InventorySha256;
        var summarySha = scan.SummarySha256;
        var facilities = scan.FacilitiesByIcao;
        var selectedByIcao = scan.InventoryByIcao;
        var references = References.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var catalogById = catalog.AirportRecords.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var occupied = baseline.AirportMappings.Where(row => row.Facility != null)
            .Select(row => row.Facility!.Icao).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var decisions = new List<MainlandScopedMappingDecision>();
        var entries = new List<MsfsAirportMappingEntry>();
        foreach (var current in baseline.AirportMappings)
        {
            entries.Add(current);
            if (!references.TryGetValue(current.AirportRecordId, out var reference)) continue;
            string status;
            if (current.MatchStatus is not (MsfsAirportMappingStatuses.PendingMsfsData
                or MsfsAirportMappingStatuses.PendingIncompleteFacilityScan)
                || current.FacilityReview is not null || current.SceneReview is not null)
                status = "EXISTING_DECISION_PRESERVED";
            else if (!facilities.TryGetValue(reference.Icao, out var root))
                status = "NOT_IN_CANDIDATE_SCAN";
            else if (occupied.Contains(reference.Icao))
                status = "ICAO_ALREADY_ASSIGNED";
            else
            {
                var facility = AirportFacilityMatchPlanner.ToReference(root);
                var inventory = selectedByIcao[reference.Icao];
                var airport = catalogById[current.AirportRecordId];
                status = IdentityIssue(reference, airport, facility, inventory);
                if (status == "")
                {
                    var provenance = new MsfsScopedIdentityEvidence
                    {
                        ReferenceSource = reference.Source, ReferenceEdition = reference.Edition,
                        Scope = scan.Scope, InventorySha256 = inventorySha, SummarySha256 = summarySha,
                        InventoryRegion = inventory.Region, InventoryLatitude = inventory.Latitude,
                        InventoryLongitude = inventory.Longitude, InventoryElevationM = inventory.ElevationM
                    };
                    var evidence = new MsfsAirportMappingEvidence
                    {
                        InventoryStatus = "complete", FacilityStatus = "partial",
                        MatchMethod = Rule, AutoVerificationRule = Rule, AutoVerified = true,
                        AutoVerificationChecks = Checks.ToList(),
                        DecisionReason = "Official identity and unique, complete SDK candidate facility agree; world facility coverage not proven.",
                        SourceScanSha256 = Digest(new { inventorySha, summarySha }),
                        FacilityKey = MsfsAirportMappingLedgerValidator.FacilityKey(facility),
                        InventoryRecordCount = scan.WorldRecordCount, FacilityRecordCount = scan.CandidateCount,
                        ScopedIdentityEvidence = provenance,
                        IdentityKind = MsfsAirportIdentityKinds.OfficialIdentity
                    };
                    evidence = evidence with { EvidenceSha256 = EvidenceDigest(airport.Id, facility, evidence) };
                    entries[^1] = current with
                    {
                        MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch, Facility = facility,
                        CandidateFacilities = [], FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.Verified,
                        Geometry = MsfsAirportGeometryCapability.FromFacility(facility), Evidence = evidence
                    };
                    occupied.Add(reference.Icao);
                    status = "VERIFIED_FACILITY_IDENTITY";
                }
            }
            decisions.Add(new(current.AirportRecordId, reference.Icao, status));
        }
        var updated = MsfsAirportMappingLedgerFactory.Recalculate(baseline with { AirportMappings = entries });
        return new(MsfsAirportMappingLedgerImportValidator.EnsureImportable(catalog, baseline, updated), decisions);
    }

    internal static string EvidenceDigest(string id, MsfsAirportFacilityReference? facility, MsfsAirportMappingEvidence evidence) =>
        Digest(new { id, facility, evidence = evidence with { EvidenceSha256 = "" } });

    // Ledgers written before the official/simulator identity distinction have
    // no identityKind/simulatorIdentityEvidence fields, so their evidence
    // digest was computed without them. Accept that legacy digest only for
    // official-identity (scoped rule) entries; simulator entries must carry
    // the current digest covering the new fields.
    internal static bool IsEvidenceDigestValid(string id, MsfsAirportFacilityReference? facility,
        MsfsAirportMappingEvidence evidence)
    {
        if (evidence.EvidenceSha256 == EvidenceDigest(id, facility, evidence)) return true;
        if (evidence.IdentityKind is not ("" or MsfsAirportIdentityKinds.OfficialIdentity)
            || evidence.SimulatorIdentityEvidence is not null)
            return false;
        var legacy = evidence with
        {
            IdentityKind = "", SimulatorIdentityEvidence = null
        };
        return evidence.EvidenceSha256 == LegacyEvidenceDigest(id, facility, legacy);
    }

    private static string LegacyEvidenceDigest(string id, MsfsAirportFacilityReference? facility,
        MsfsAirportMappingEvidence evidence) =>
        // Anonymous projection in the pre-distinction property order, so the
        // serialized bytes match what older ledgers digested.
        Digest(new
        {
            id,
            facility,
            evidence = new
            {
                evidence.Source,
                evidence.InventoryStatus,
                evidence.FacilityStatus,
                evidence.MatchMethod,
                evidence.HumanReviewed,
                evidence.AutoVerified,
                evidence.SourceScanSha256,
                evidence.AutoVerificationRule,
                evidence.AutoVerificationChecks,
                evidence.DecisionReason,
                EvidenceSha256 = "",
                evidence.FacilityKey,
                evidence.InventoryRecordCount,
                evidence.FacilityRecordCount,
                evidence.ScopedIdentityEvidence
            }
        });

    internal static bool IsValidAudit(MsfsAirportMappingEntry entry, AirportCatalog catalog)
    {
        if (entry is null || catalog?.AirportRecords is null) return false;
        var e = entry.Evidence;
        var facility = entry.Facility;
        // Source/edition are validated against this airport's own reference, not a
        // global constant: legacy June 2026 entries and newer per-airport sources
        // each must match exactly. Empty or tampered values fail closed (the
        // evidence digest also covers these fields).
        var reference = References.SingleOrDefault(row => row.Id == entry.AirportRecordId);
        var airport = catalog.AirportRecords.SingleOrDefault(row => row.Id == entry.AirportRecordId);
        if (reference is null || airport is null
            || string.IsNullOrWhiteSpace(reference.Source)
            || string.IsNullOrWhiteSpace(reference.Edition))
            return false;
        if (e is null || e.ScopedIdentityEvidence is not { } p || facility is null
            || entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch || e.HumanReviewed
            || entry.FacilityReview is not null || !e.AutoVerified || e.MatchMethod != Rule
            || e.AutoVerificationRule != Rule || e.InventoryStatus != "complete" || e.FacilityStatus != "partial"
            || e.FacilityRecordCount <= 0 || e.InventoryRecordCount < e.FacilityRecordCount
            || string.IsNullOrWhiteSpace(p.ReferenceSource)
            || string.IsNullOrWhiteSpace(p.ReferenceEdition)
            || p.ReferenceSource != reference.Source || p.ReferenceEdition != reference.Edition
            || p.Scope is not (Scope or ExpandedScope)
            || !double.IsFinite(p.InventoryLatitude) || !double.IsFinite(p.InventoryLongitude)
            || !double.IsFinite(p.InventoryElevationM)
            || !MsfsAirportMappingEvidenceDigest.IsValid(p.InventorySha256)
            || !MsfsAirportMappingEvidenceDigest.IsValid(p.SummarySha256)
            || e.SourceScanSha256 != Digest(new { inventorySha = p.InventorySha256, summarySha = p.SummarySha256 })
            || !(e.AutoVerificationChecks ?? []).SequenceEqual(Checks) || string.IsNullOrWhiteSpace(e.DecisionReason))
            return false;
        var inventory = new MsfsAirportInventoryRecord
        {
            Icao = facility.Icao, Region = p.InventoryRegion, Latitude = p.InventoryLatitude,
            Longitude = p.InventoryLongitude, ElevationM = p.InventoryElevationM
        };
        return IdentityIssue(reference, airport, facility, inventory) == ""
            && IsEvidenceDigestValid(airport.Id, facility, e);
    }
}
