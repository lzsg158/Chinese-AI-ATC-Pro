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
    public const string ReferenceSource = "https://www.icao.int/sites/default/files/APAC/APAC-ANP/APAC-ANP-Volume-I_Updated_June-2026.pdf";
    public const string ReferenceEdition = "ICAO APAC ANP Volume I, June 2026, AOP I-1 China";
    private sealed record Reference(string Id, string Name, string Icao, string SdkName);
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
        new("CN-APT-0019", "长春龙嘉国际机场", "ZYCC", "龙嘉机场")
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

    private static string IdentityIssue(Reference reference, AirportCatalogRecord airport,
        MsfsAirportFacilityReference facility, MsfsAirportInventoryRecord inventory)
    {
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

    public static MainlandScopedMappingResult Apply(AirportCatalog catalog, MsfsAirportMappingLedger baseline,
        byte[] inventoryBytes, byte[] summaryBytes)
    {
        Require(MsfsAirportMappingLedgerValidator.Validate(baseline, catalog).Count == 0, "INVALID_BASELINE_LEDGER");
        var inventoryText = Decode(inventoryBytes, 128 * 1024 * 1024);
        var summaryText = Decode(summaryBytes, 16 * 1024 * 1024);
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

        var selected = raw.InventoryRecords.Where(Candidate).ToList();
        var allByIcao = raw.InventoryRecords.ToLookup(row => row.Icao, StringComparer.Ordinal);
        Require(selected.Count > 0 && selected.All(row => allByIcao[row.Icao].Count() == 1), "CANDIDATE_ICAO_NOT_GLOBALLY_UNIQUE");
        var roots = new HashSet<string>(StringComparer.Ordinal);
        var results = new HashSet<string>(StringComparer.Ordinal);
        var selectedByIcao = selected.ToDictionary(row => row.Icao, StringComparer.Ordinal);
        var summaryTerminal = false;
        var scopeSeen = false;
        var combined = new StringBuilder(inventoryText).AppendLine();
        foreach (var line in Lines(summaryText))
        {
            using var doc = JsonDocument.Parse(line);
            var item = doc.RootElement;
            UniqueProperties(item);
            switch (Str(item, "type"))
            {
                case "airportInventoryResult":
                    Require(!summaryTerminal && line == terminal, "SUMMARY_WORLD_TERMINAL_MISMATCH");
                    summaryTerminal = true;
                    continue;
                case "airportInventoryScope":
                    Require(!scopeSeen && Str(item, "scope") == Scope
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
                    var region = Str(item, "region");
                    Require(Code(region, @"\A[A-Z0-9]{2}\z")
                        && selectedByIcao.TryGetValue(icao, out var row)
                        && (row.Region == "" || row.Region == region), "CANDIDATE_REGION_OR_IDENTITY_CONFLICT");
                    var key = icao + "|" + region;
                    if (Str(item, "type") == "facility")
                        Require(Str(item, "kind") == "airport" && Str(item, "reportedIcao") == icao
                            && roots.Add(key), "INVALID_OR_DUPLICATE_CANDIDATE_ROOT");
                    else
                        Require(Str(item, "status") == "complete" && results.Add(key), "INCOMPLETE_OR_DUPLICATE_CANDIDATE_RESULT");
                    break;
                default: throw new InvalidDataException("UNEXPECTED_SUMMARY_RECORD");
            }
            combined.AppendLine(line);
        }
        Require(summaryTerminal && scopeSeen && roots.Count == selected.Count && roots.SetEquals(results),
            "CANDIDATE_SCOPE_INCOMPLETE");
        var import = importer.Import(combined.ToString());
        Require(import.Issues.SequenceEqual(new[] { "SCOPED_CANDIDATE_SCAN_NOT_GLOBAL" })
            && !import.HasCompleteFacilityScan && import.FacilityRecords.Count == selected.Count,
            "INVALID_SCOPED_FACILITY_EVIDENCE");
        var facilities = import.FacilityRecords.ToDictionary(row => row.Icao, StringComparer.Ordinal);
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
                        ReferenceSource = ReferenceSource, ReferenceEdition = ReferenceEdition,
                        Scope = Scope, InventorySha256 = inventorySha, SummarySha256 = summarySha,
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
                        InventoryRecordCount = raw.InventoryRecords.Count, FacilityRecordCount = selected.Count,
                        ScopedIdentityEvidence = provenance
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

    private static string EvidenceDigest(string id, MsfsAirportFacilityReference facility, MsfsAirportMappingEvidence evidence) =>
        Digest(new { id, facility, evidence = evidence with { EvidenceSha256 = "" } });

    internal static bool IsValidAudit(MsfsAirportMappingEntry entry, AirportCatalog catalog)
    {
        var e = entry.Evidence;
        var facility = entry.Facility;
        if (e is null || e.ScopedIdentityEvidence is not { } p || facility is null
            || entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch || e.HumanReviewed
            || entry.FacilityReview is not null || !e.AutoVerified || e.MatchMethod != Rule
            || e.AutoVerificationRule != Rule || e.InventoryStatus != "complete" || e.FacilityStatus != "partial"
            || e.FacilityRecordCount <= 0 || e.InventoryRecordCount < e.FacilityRecordCount
            || p.ReferenceSource != ReferenceSource || p.ReferenceEdition != ReferenceEdition || p.Scope != Scope
            || !MsfsAirportMappingEvidenceDigest.IsValid(p.InventorySha256)
            || !MsfsAirportMappingEvidenceDigest.IsValid(p.SummarySha256)
            || e.SourceScanSha256 != Digest(new { inventorySha = p.InventorySha256, summarySha = p.SummarySha256 })
            || !(e.AutoVerificationChecks ?? []).SequenceEqual(Checks) || string.IsNullOrWhiteSpace(e.DecisionReason))
            return false;
        var reference = References.SingleOrDefault(row => row.Id == entry.AirportRecordId);
        var airport = catalog.AirportRecords.SingleOrDefault(row => row.Id == entry.AirportRecordId);
        if (reference is null || airport is null) return false;
        var inventory = new MsfsAirportInventoryRecord
        {
            Icao = facility.Icao, Region = p.InventoryRegion, Latitude = p.InventoryLatitude,
            Longitude = p.InventoryLongitude, ElevationM = p.InventoryElevationM
        };
        return IdentityIssue(reference, airport, facility, inventory) == ""
            && e.EvidenceSha256 == EvidenceDigest(airport.Id, facility, e);
    }
}
