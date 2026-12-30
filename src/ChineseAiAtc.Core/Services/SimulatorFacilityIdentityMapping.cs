using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed record SimulatorIdentityMappingDecision(string AirportRecordId, string Icao, string Status);
public sealed record SimulatorIdentityMappingResult(
    MsfsAirportMappingLedger Ledger, IReadOnlyList<SimulatorIdentityMappingDecision> Decisions);

/// <summary>
/// Plan A simulator-facility identity verification (lin, 2026-12-30): the
/// MSFS 2024 in-simulator facility is the operational basis and the project
/// builds its own ATC identity on it. Real-world official ICAO material is
/// NOT a prerequisite for binding a project airport ID to a simulator
/// facility. This phase is strictly separate from the official-identity
/// phase (<see cref="MainlandScopedAirportMapping"/>): every entry written
/// here carries identityKind=simulator-facility-identity, never claims the
/// simulator ident is the official ICAO code, and never touches airports
/// that have an official reference (their conflicts stay official-track
/// conflicts). Binding requires exact/curated name agreement, uniqueness,
/// Region equal to the ident prefix, inventory/facility coordinate
/// agreement, a complete facility result with at least one runway, and a
/// digest-bound evidence record. Region/name conflicts and missing
/// facilities are recorded as ambiguous/unavailable, never guessed.
/// </summary>
public static class SimulatorFacilityIdentityMapping
{
    public const string Rule = "simulator-facility-identity-v1";

    private static readonly string[] Checks =
    [
        "complete-global-inventory", "world-inventory-sha256-bound",
        "exact-candidate-scope", "unique-world-icao", "complete-selected-facility-result",
        "reported-icao-matches-request", "inventory-root-result-region-key-consistent",
        "exact-inventory-facility-coordinates", "simulator-facility-identity-only",
        "exact-or-curated-alias-name", "unique-catalogue-name", "unique-facility-name",
        "no-explicit-country-conflict", "icao-region-matches-standard-ident-prefix",
        "facility-has-runway"
    ];

    private static readonly string[] ReviewedChecks =
    [
        "complete-global-inventory", "world-inventory-sha256-bound",
        "exact-candidate-scope", "unique-world-icao", "complete-selected-facility-result",
        "reported-icao-matches-request", "inventory-root-result-region-key-consistent",
        "exact-inventory-facility-coordinates", "simulator-facility-identity-only",
        "per-airport-reviewed-binding", "unique-catalogue-name", "unique-facility-name",
        "no-explicit-country-conflict", "reviewed-region-preserved-verbatim",
        "facility-has-runway"
    ];

    internal sealed record CuratedAlias(string Id, string CatalogName, string Icao, string SdkName);
    internal static IReadOnlyList<CuratedAlias> AllCuratedAliases => CuratedAliases;

    // Curated alias bindings examined offline against the 528-root export
    // (2026-12-30): catalog name and SDK name64 differ only by the
    // city/proper-name alias, candidate unique and unoccupied. These are
    // simulator-facility identities only; no official source is claimed.
    private static readonly CuratedAlias[] CuratedAliases =
    [
        new("CN-APT-0012", "蚌埠滕湖机场", "ZSBB", "蚌埠机场"),
        new("CN-APT-0071", "池州九华山机场", "ZSJH", "九华山机场"),
        new("CN-APT-0078", "白山长白山机场", "ZYBS", "长白山机场"),
        new("CN-APT-0079", "锦州锦州湾机场", "ZYJZ", "锦州机场"),
        new("CN-APT-0083", "库尔勒梨城机场", "ZWKL", "库尔勒机场"),
        new("CN-APT-0092", "绵阳南郊机场", "ZUMY", "绵阳机场"),
        new("CN-APT-0101", "景德镇罗家机场", "ZSJD", "景德镇机场"),
        new("CN-APT-0103", "阜阳机场", "ZSFY", "阜阳西关机场"),
        new("CN-APT-0108", "长治王村机场", "ZBCZ", "长治机场"),
        new("CN-APT-0111", "阿克苏红旗坡机场", "ZWAK", "阿克苏机场"),
        new("CN-APT-0129", "三沙永兴机场", "ZYON", "永兴机场"),
        new("CN-APT-0135", "赤峰玉龙机场", "ZBCF", "赤峰机场"),
        new("CN-APT-0140", "兴义万峰林机场", "ZUYI", "兴义机场"),
        new("CN-APT-0141", "南充高坪机场", "ZUNC", "南充机场"),
        new("CN-APT-0142", "日喀则和平机场", "ZURK", "Xigaze Peace Airport"),
        new("CN-APT-0145", "怀化芷江机场", "ZGCJ", "芷江机场"),
        new("CN-APT-0158", "丹东浪头机场", "ZYDD", "丹东机场"),
        new("CN-APT-0159", "伊犁伊宁国际机场", "ZWYN", "伊宁机场"),
        new("CN-APT-0161", "金昌金川机场", "ZLJC", "金川机场"),
        new("CN-APT-0164", "大理凤仪机场", "ZPDL", "大理机场"),
        new("CN-APT-0167", "永州零陵机场", "ZGLG", "零陵机场"),
        new("CN-APT-0181", "乌兰浩特义勒力特机场", "ZBUL", "乌兰浩特机场"),
        new("CN-APT-0183", "克拉玛依古海机场", "ZWKM", "克拉玛依机场"),
        new("CN-APT-0197", "荆州沙市机场", "ZHSS", "沙市机场"),
        new("CN-APT-0199", "长海大长山岛机场", "ZYCH", "长海机场"),
        new("CN-APT-0201", "哈密伊州机场", "ZWHM", "哈密机场"),
        new("CN-APT-0215", "库车龟兹机场", "ZWKC", "库车机场"),
        new("CN-APT-0216", "泸州云龙机场", "ZULZ", "泸州机场"),
        new("CN-APT-0217", "迪庆香格里拉机场", "ZPDQ", "迪庆机场"),
        new("CN-APT-0224", "漠河古莲机场", "ZYMH", "古莲机场"),
        new("CN-APT-0228", "攀枝花保安营机场", "ZUZH", "保安营机场"),
        new("CN-APT-0231", "抚远东极机场", "ZYFY", "东极机场"),
        new("CN-APT-0234", "广元盘龙机场", "ZUGU", "广元机场"),
        new("CN-APT-0238", "布尔津喀纳斯机场", "ZWKN", "喀纳斯机场"),
        new("CN-APT-0244", "甘孜康定机场", "ZUKD", "康定机场"),
        new("CN-APT-0251", "阿拉善左旗巴彦浩特机场", "ZBAY", "巴彦浩特机场"),
        new("CN-APT-0253", "石河子花园机场", "ZSHI", "石河子机场"),
        new("CN-APT-0255", "塔城千泉机场", "ZWTC", "塔城机场"),
        new("CN-APT-0258", "且末玉都机场", "ZWCM", "且末机场"),
    ];

    internal sealed record ConflictReview(string Id, string CatalogName, string Icao, string SdkName, string Reason);
    internal static IReadOnlyList<ConflictReview> AllConflictReviews => ConflictReviews;

    // Per-airport conflict reviews (plan A instruction 6): the raw SDK data
    // is preserved as an ambiguous candidate; none of these is force-bound.
    private static readonly ConflictReview[] ConflictReviews =
    [
        // Reviewed 2026-12-30 (PC-01 completion review): these facilities are
        // NOT the catalog airport or are operationally incomplete; never bind.
        // ZHAY is the old Anyang Yindu airport (36.134,114.340); Hongqiqu
        // (ZHQQ, opened 2023) is a different site (35.871,114.462).
        new("CN-APT-0004", "安阳红旗渠机场", "ZHAY", "安阳机场", "OLD_FACILITY_NAME_CONFLICT"),
        // ZHSY facility exists at the Wudangshan site but the scan reports
        // zero runways; incomplete facility, cannot bind for ATC operations.
        new("CN-APT-0128", "十堰武当山机场", "ZHSY", "Shiyan Civil Aviation", "FACILITY_WITHOUT_RUNWAY"),
        // Laishan is the replaced old Yantai airport site; Penglai is elsewhere.
        new("CN-APT-0230", "烟台蓬莱国际机场", "ZSYT", "莱山机场", "OLD_FACILITY_NAME_CONFLICT")
    ];

    internal sealed record ReviewedBinding(string Id, string CatalogName, string Icao,
        string SdkName, string ExpectedRegion, string ReviewReason);
    internal static IReadOnlyList<ReviewedBinding> AllReviewedBindings => ReviewedBindings;

    // Per-airport reviewed bindings (PC-01 completion review, 2026-12-30).
    // Region semantics evidence from the 528-root export: 521/528 roots have
    // Region equal to the ident prefix; the only exceptions are six ZU idents
    // with Region ZP (Chengdu x2, Guiyang, Chongqing, Lhasa, Xichang - all
    // southwest, ZP is the Kunming FIR area) and ZBLA with Region ZY (Hailar,
    // geographically northeast). Region is therefore a geographic/scenery
    // region, not an identity key; for these seven reviewed airports the raw
    // SDK Region is preserved verbatim and binding is simulator identity only.
    // The three stale-name entries sit at the current airport site (facility
    // coordinates match the catalog airport, not the replaced old airport):
    // ZYCC 43.998/125.688 = Longjia, ZPPP 25.105/102.942 = Changshui,
    // ZSQD 36.362/120.088 = Jiaodong. Official identity is NOT claimed for
    // any of these; official-track conflicts remain official-track conflicts.
    private static readonly ReviewedBinding[] ReviewedBindings =
    [
        new("CN-APT-0052", "呼伦贝尔海拉尔国际机场", "ZBLA", "东山机场", "ZY", "REGION_REVIEWED_GEOGRAPHIC"),
        new("CN-APT-0031", "拉萨贡嘎国际机场", "ZULS", "贡嘎机场", "ZP", "REGION_REVIEWED_GEOGRAPHIC"),
        new("CN-APT-0032", "重庆江北国际机场", "ZUCK", "江北机场", "ZP", "REGION_REVIEWED_GEOGRAPHIC"),
        new("CN-APT-0163", "西昌青山机场", "ZUXC", "青山机场", "ZP", "REGION_REVIEWED_GEOGRAPHIC"),
        new("CN-APT-0028", "贵阳龙洞堡国际机场", "ZUGY", "龙洞堡机场", "ZP", "REGION_REVIEWED_GEOGRAPHIC"),
        new("CN-APT-0029", "成都双流国际机场", "ZUUU", "双流机场", "ZP", "REGION_REVIEWED_GEOGRAPHIC"),
        new("CN-APT-0075", "成都天府国际机场", "ZUTF", "成都天府国际机场", "ZP", "REGION_REVIEWED_GEOGRAPHIC"),
        new("CN-APT-0019", "长春龙嘉国际机场", "ZYCC", "大房身机场", "ZY", "STALE_NAME_AT_CURRENT_SITE"),
        new("CN-APT-0030", "昆明长水国际机场", "ZPPP", "巫家坝机场", "ZP", "STALE_NAME_AT_CURRENT_SITE"),
        new("CN-APT-0169", "青岛胶东国际机场", "ZSQD", "流亭机场", "ZS", "STALE_NAME_AT_CURRENT_SITE")
    ];

    // Expanded-retrieval name normalisation (PC-01 remaining-99 review):
    // full/half-width folding, whitespace removal and the 国际/机场 suffix
    // difference only. A normalised-only match is a review candidate, never
    // a binding: it is recorded ambiguous with the raw facility preserved so
    // a per-airport review can promote it to the curated alias table.
    internal static string NormalizeAirportName(string? name)
    {
        var folded = (name ?? "").Normalize(System.Text.NormalizationForm.FormKC);
        var compact = new string(folded.Where(ch => !char.IsWhiteSpace(ch)).ToArray());
        if (compact.EndsWith("国际机场", StringComparison.Ordinal))
            compact = compact[..^4];
        else if (compact.EndsWith("机场", StringComparison.Ordinal))
            compact = compact[..^2];
        return compact;
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string Digest(object value) => Sha(JsonSerializer.SerializeToUtf8Bytes(value));

    private static string FacilityIssue(MsfsAirportFacilityReference facility,
        MsfsAirportInventoryRecord inventory, ReviewedBinding? reviewed = null)
    {
        if (!Regex.IsMatch(facility.Icao, @"\AZ[A-Z]{3}\z", RegexOptions.CultureInvariant))
            return "SIMULATOR_IDENT_FORMAT_CONFLICT";
        var expectedRegion = reviewed?.ExpectedRegion ?? facility.Icao[..2];
        if (facility.Region != expectedRegion
            || (inventory.Region != "" && inventory.Region != facility.Region))
            return "REGION_CONFLICT";
        if (MainlandScopedAirportMapping.HasExplicitCountryConflict(facility.Country, facility.Icao))
            return "EXPLICIT_OR_UNKNOWN_COUNTRY_CONFLICT";
        if (inventory.Latitude != facility.Latitude || inventory.Longitude != facility.Longitude
            || inventory.ElevationM != facility.ElevationM)
            return "INVENTORY_COORDINATE_CONFLICT";
        if (facility.Runways < 1)
            return "FACILITY_WITHOUT_RUNWAY";
        return "";
    }

    private static MsfsAirportMappingEvidence Evidence(
        MainlandScopedAirportMapping.CandidateScan scan, string basis, string catalogName,
        string facilityName, MsfsAirportInventoryRecord? inventory, string decisionReason,
        bool autoVerified, string? facilityKey)
    {
        var evidence = new MsfsAirportMappingEvidence
        {
            InventoryStatus = "complete", FacilityStatus = "partial",
            MatchMethod = Rule, AutoVerificationRule = autoVerified ? Rule : "",
            AutoVerified = autoVerified,
            AutoVerificationChecks = autoVerified
                ? (basis == "reviewed-conflict-binding" ? ReviewedChecks : Checks).ToList() : [],
            DecisionReason = decisionReason,
            SourceScanSha256 = Digest(new
            {
                inventorySha = scan.InventorySha256, summarySha = scan.SummarySha256
            }),
            FacilityKey = facilityKey,
            InventoryRecordCount = scan.WorldRecordCount,
            FacilityRecordCount = scan.CandidateCount,
            IdentityKind = MsfsAirportIdentityKinds.SimulatorFacilityIdentity,
            SimulatorIdentityEvidence = new MsfsSimulatorIdentityEvidence
            {
                Scope = scan.Scope,
                InventorySha256 = scan.InventorySha256,
                SummarySha256 = scan.SummarySha256,
                InventoryRegion = inventory?.Region ?? "",
                InventoryLatitude = inventory?.Latitude ?? 0,
                InventoryLongitude = inventory?.Longitude ?? 0,
                InventoryElevationM = inventory?.ElevationM ?? 0,
                MatchBasis = basis,
                CatalogName = catalogName,
                FacilityName = facilityName
            }
        };
        return evidence;
    }

    public static SimulatorIdentityMappingResult Apply(AirportCatalog catalog,
        MsfsAirportMappingLedger baseline, byte[] inventoryBytes, byte[] summaryBytes)
    {
        if (MsfsAirportMappingLedgerValidator.Validate(baseline, catalog).Count != 0)
            throw new InvalidDataException("INVALID_BASELINE_LEDGER");
        var scan = MainlandScopedAirportMapping.ParseCandidateScan(inventoryBytes, summaryBytes);
        var catalogById = catalog.AirportRecords.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var aliases = CuratedAliases.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var conflicts = ConflictReviews.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var reviewedBindings = ReviewedBindings.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var facilitiesByName = scan.FacilitiesByIcao.Values
            .GroupBy(row => row.AirportName.Trim(), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var facilitiesByNormalizedName = scan.FacilitiesByIcao.Values
            .GroupBy(row => NormalizeAirportName(row.AirportName), StringComparer.Ordinal)
            .Where(group => group.Key.Length > 0)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var catalogNameCounts = catalog.AirportRecords
            .GroupBy(row => (row.AirportName ?? "").Trim(), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var occupied = baseline.AirportMappings.Where(row => row.Facility != null)
            .Select(row => row.Facility!.Icao).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var decisions = new List<SimulatorIdentityMappingDecision>();
        var entries = new List<MsfsAirportMappingEntry>();

        foreach (var current in baseline.AirportMappings)
        {
            entries.Add(current);
            // Official-reference airports belong to the official phase, except
            // the per-airport reviewed bindings: those bind simulator identity
            // only and never claim or overwrite official identity.
            if (MainlandScopedAirportMapping.HasOfficialReference(current.AirportRecordId)
                && !reviewedBindings.ContainsKey(current.AirportRecordId))
                continue;
            var airport = catalogById[current.AirportRecordId];
            var catalogName = (airport.AirportName ?? "").Trim();
            if (current.MatchStatus is not (MsfsAirportMappingStatuses.PendingMsfsData
                    or MsfsAirportMappingStatuses.PendingIncompleteFacilityScan)
                || current.FacilityReview is not null || current.SceneReview is not null)
            {
                decisions.Add(new(current.AirportRecordId, current.Facility?.Icao ?? "",
                    "EXISTING_DECISION_PRESERVED"));
                continue;
            }

            // Resolve the candidate facility: curated alias, conflict review,
            // or exact-name unique match. Nothing else is ever guessed.
            string basis;
            MsfsAirportFacilityRecord? root = null;
            string? forcedConflict = null;
            ReviewedBinding? reviewed = null;
            if (reviewedBindings.TryGetValue(current.AirportRecordId, out var reviewedBinding))
            {
                basis = "reviewed-conflict-binding";
                reviewed = reviewedBinding;
                if (reviewedBinding.CatalogName != catalogName)
                    forcedConflict = "REVIEWED_BINDING_CATALOG_NAME_CONFLICT";
                else if (!scan.FacilitiesByIcao.TryGetValue(reviewedBinding.Icao, out root))
                    forcedConflict = "REVIEWED_BINDING_FACILITY_MISSING";
                else if (root.AirportName != reviewedBinding.SdkName)
                    forcedConflict = "SDK_NAME_CONFLICT";
            }
            else if (aliases.TryGetValue(current.AirportRecordId, out var alias))
            {
                basis = "curated-alias";
                if (alias.CatalogName != catalogName)
                    forcedConflict = "CURATED_ALIAS_CATALOG_NAME_CONFLICT";
                else if (!scan.FacilitiesByIcao.TryGetValue(alias.Icao, out root))
                    forcedConflict = "CURATED_ALIAS_FACILITY_MISSING";
                else if (root.AirportName != alias.SdkName)
                    forcedConflict = "SDK_NAME_CONFLICT";
            }
            else if (conflicts.TryGetValue(current.AirportRecordId, out var conflict))
            {
                basis = "conflict-review";
                if (conflict.CatalogName != catalogName)
                    forcedConflict = "CONFLICT_REVIEW_CATALOG_NAME_CONFLICT";
                else if (!scan.FacilitiesByIcao.TryGetValue(conflict.Icao, out root))
                    forcedConflict = "CONFLICT_FACILITY_MISSING";
                else if (root.AirportName != conflict.SdkName)
                    forcedConflict = "SDK_NAME_CONFLICT";
                else
                    forcedConflict = conflict.Reason;
            }
            else
            {
                basis = "exact-name";
                if (catalogNameCounts.GetValueOrDefault(catalogName) != 1)
                    forcedConflict = "CATALOG_NAME_NOT_UNIQUE";
                else if (facilitiesByName.TryGetValue(catalogName, out var matches))
                {
                    if (matches.Count != 1)
                        forcedConflict = "MULTIPLE_FACILITIES_SHARE_NAME";
                    else
                        root = matches[0];
                }
                else if (NormalizeAirportName(catalogName) is { Length: > 0 } normalized
                    && facilitiesByNormalizedName.TryGetValue(normalized, out var candidates))
                {
                    // Expanded retrieval found a name-variant candidate
                    // (e.g. 国际 suffix or width/space difference). Surface
                    // it for per-airport review; never bind on this basis.
                    if (candidates.Count != 1)
                        forcedConflict = "MULTIPLE_NORMALIZED_NAME_CANDIDATES";
                    else
                    {
                        root = candidates[0];
                        forcedConflict = "NORMALIZED_NAME_CANDIDATE_REQUIRES_REVIEW";
                    }
                }
                else if (NormalizeAirportName(catalogName) is { Length: >= 4 } catalogCore)
                {
                    // Short-name alias discovery (PC-01 batch 2): curated
                    // aliases show the SDK often carries only the city part
                    // (蚌埠滕湖 -> 蚌埠) or only the proper-name part
                    // (池州九华山 -> 九华山) of a city+proper catalog name.
                    // A facility whose normalised name (>=2 chars, shorter
                    // than the catalog core) is a prefix or suffix of the
                    // catalog core is surfaced for per-airport review only;
                    // it is never bound on this basis, because an old-site
                    // facility can share the city name (安阳红旗渠 vs the
                    // old 安阳 facility). Multiple candidates stay ambiguous
                    // with no candidate preserved as a guess.
                    var shortNameCandidates = facilitiesByNormalizedName
                        .Where(group => group.Key.Length >= 2
                            && group.Key.Length < catalogCore.Length
                            && (catalogCore.StartsWith(group.Key, StringComparison.Ordinal)
                                || catalogCore.EndsWith(group.Key, StringComparison.Ordinal)))
                        .SelectMany(group => group.Value)
                        .ToList();
                    if (shortNameCandidates.Count > 1)
                        forcedConflict = "MULTIPLE_SHORT_NAME_CANDIDATES";
                    else if (shortNameCandidates.Count == 1)
                    {
                        root = shortNameCandidates[0];
                        forcedConflict = "SHORT_NAME_CANDIDATE_REQUIRES_REVIEW";
                    }
                }
            }

            if (root is null && forcedConflict is null)
            {
                // No simulator facility candidate in the candidate scan:
                // record explicitly unavailable, never claim coverage.
                var unavailableEvidence = Evidence(scan, "no-candidate", catalogName, "",
                    null,
                    "No simulator facility candidate in the mainland candidate scan (exact-name, normalized-name and short-name alias retrieval all empty); airport recorded unavailable in the simulator, coverage not claimed.",
                    autoVerified: false, facilityKey: null);
                unavailableEvidence = unavailableEvidence with
                {
                    EvidenceSha256 = MainlandScopedAirportMapping.EvidenceDigest(
                        airport.Id, null, unavailableEvidence)
                };
                entries[^1] = current with
                {
                    MatchStatus = MsfsAirportMappingStatuses.Unavailable,
                    Facility = null, CandidateFacilities = [],
                    FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.NotReviewed,
                    Evidence = unavailableEvidence
                };
                decisions.Add(new(current.AirportRecordId, "", "UNAVAILABLE_NO_SIMULATOR_FACILITY"));
                continue;
            }

            var facility = root is null ? null : AirportFacilityMatchPlanner.ToReference(root);
            var inventory = root is null ? null : scan.InventoryByIcao[root.Icao];
            var issue = forcedConflict
                ?? (occupied.Contains(facility!.Icao) ? "ICAO_ALREADY_ASSIGNED"
                    : FacilityIssue(facility, inventory!, reviewed));
            if (issue == "" && facility is not null && inventory is not null)
            {
                var evidence = Evidence(scan, basis, catalogName, facility.AirportName, inventory,
                    reviewed is null
                        ? "Simulator facility identity verified from MSFS facility evidence only (plan A); not an official ICAO identity claim."
                        : $"Per-airport reviewed simulator binding ({reviewed.ReviewReason}); raw SDK Region/name preserved verbatim; not an official ICAO identity claim.",
                    autoVerified: true,
                    facilityKey: MsfsAirportMappingLedgerValidator.FacilityKey(facility));
                evidence = evidence with
                {
                    EvidenceSha256 = MainlandScopedAirportMapping.EvidenceDigest(
                        airport.Id, facility, evidence)
                };
                entries[^1] = current with
                {
                    MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch,
                    Facility = facility, CandidateFacilities = [],
                    FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.Verified,
                    Geometry = MsfsAirportGeometryCapability.FromFacility(facility),
                    Evidence = evidence
                };
                occupied.Add(facility.Icao);
                decisions.Add(new(current.AirportRecordId, facility.Icao,
                    "VERIFIED_SIMULATOR_FACILITY_IDENTITY"));
            }
            else
            {
                // Conflict: preserve the raw SDK candidate for per-airport
                // review; do not bind, do not alter Region/name/coordinates.
                var evidence = Evidence(scan, basis, catalogName,
                    facility?.AirportName ?? "", inventory,
                    $"Simulator identity conflict requires per-airport review: {issue}. Raw SDK data preserved; not bound.",
                    autoVerified: false, facilityKey: null);
                evidence = evidence with
                {
                    EvidenceSha256 = MainlandScopedAirportMapping.EvidenceDigest(
                        airport.Id, null, evidence)
                };
                entries[^1] = current with
                {
                    MatchStatus = MsfsAirportMappingStatuses.Ambiguous,
                    Facility = null,
                    CandidateFacilities = facility is null ? [] : [facility],
                    FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.NotReviewed,
                    Evidence = evidence
                };
                decisions.Add(new(current.AirportRecordId, facility?.Icao ?? "", issue));
            }
        }

        var updated = MsfsAirportMappingLedgerFactory.Recalculate(
            baseline with { AirportMappings = entries });
        return new(MsfsAirportMappingLedgerImportValidator.EnsureImportable(catalog, baseline, updated),
            decisions);
    }

    internal static bool IsValidAudit(MsfsAirportMappingEntry entry, AirportCatalog catalog)
    {
        if (entry is null || catalog?.AirportRecords is null) return false;
        var e = entry.Evidence;
        var facility = entry.Facility;
        var airport = catalog.AirportRecords.SingleOrDefault(row => row.Id == entry.AirportRecordId);
        var reviewed = ReviewedBindings.SingleOrDefault(row => row.Id == entry.AirportRecordId);
        if (airport is null
            || (MainlandScopedAirportMapping.HasOfficialReference(entry.AirportRecordId)
                && reviewed is null))
            return false;
        if (e is null || e.SimulatorIdentityEvidence is not { } p || facility is null
            || entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch || e.HumanReviewed
            || entry.FacilityReview is not null || !e.AutoVerified || e.MatchMethod != Rule
            || e.AutoVerificationRule != Rule
            || e.IdentityKind != MsfsAirportIdentityKinds.SimulatorFacilityIdentity
            || e.ScopedIdentityEvidence is not null
            || e.InventoryStatus != "complete" || e.FacilityStatus != "partial"
            || e.FacilityRecordCount <= 0 || e.InventoryRecordCount < e.FacilityRecordCount
            || p.Scope is not (MainlandScopedAirportMapping.Scope or MainlandScopedAirportMapping.ExpandedScope)
            || p.CatalogName != (airport.AirportName ?? "").Trim()
            || p.FacilityName != facility.AirportName
            || !double.IsFinite(p.InventoryLatitude) || !double.IsFinite(p.InventoryLongitude)
            || !double.IsFinite(p.InventoryElevationM)
            || !MsfsAirportMappingEvidenceDigest.IsValid(p.InventorySha256)
            || !MsfsAirportMappingEvidenceDigest.IsValid(p.SummarySha256)
            || e.SourceScanSha256 != Digest(new
            {
                inventorySha = p.InventorySha256, summarySha = p.SummarySha256
            })
            || !(e.AutoVerificationChecks ?? []).SequenceEqual(
                p.MatchBasis == "reviewed-conflict-binding" ? ReviewedChecks : Checks)
            || string.IsNullOrWhiteSpace(e.DecisionReason))
            return false;
        var nameOk = p.MatchBasis switch
        {
            "exact-name" => facility.AirportName.Trim() == p.CatalogName,
            "curated-alias" => CuratedAliases.Any(row => row.Id == entry.AirportRecordId
                && row.CatalogName == p.CatalogName && row.Icao == facility.Icao
                && row.SdkName == facility.AirportName),
            "reviewed-conflict-binding" => reviewed is not null
                && reviewed.CatalogName == p.CatalogName && reviewed.Icao == facility.Icao
                && reviewed.SdkName == facility.AirportName
                && reviewed.ExpectedRegion == facility.Region,
            _ => false
        };
        if (!nameOk) return false;
        var inventory = new MsfsAirportInventoryRecord
        {
            Icao = facility.Icao, Region = p.InventoryRegion, Latitude = p.InventoryLatitude,
            Longitude = p.InventoryLongitude, ElevationM = p.InventoryElevationM
        };
        return FacilityIssue(facility, inventory,
                p.MatchBasis == "reviewed-conflict-binding" ? reviewed : null) == ""
            && e.EvidenceSha256 == MainlandScopedAirportMapping.EvidenceDigest(airport.Id, facility, e);
    }

    // Ambiguous/unavailable simulator decisions: evidence must be digest-bound
    // and honestly labelled, and must never carry a bound facility.
    internal static bool IsValidDecisionEvidence(MsfsAirportMappingEntry entry, AirportCatalog catalog)
    {
        if (entry is null || catalog?.AirportRecords is null) return false;
        var e = entry.Evidence;
        var airport = catalog.AirportRecords.SingleOrDefault(row => row.Id == entry.AirportRecordId);
        if (airport is null || e is null || e.SimulatorIdentityEvidence is not { } p
            || entry.Facility is not null || e.AutoVerified || e.HumanReviewed
            || e.MatchMethod != Rule || e.AutoVerificationRule != ""
            || (e.AutoVerificationChecks?.Count ?? 0) != 0
            || e.IdentityKind != MsfsAirportIdentityKinds.SimulatorFacilityIdentity
            || e.ScopedIdentityEvidence is not null
            || e.FacilityKey is not null
            || p.Scope is not (MainlandScopedAirportMapping.Scope or MainlandScopedAirportMapping.ExpandedScope)
            || p.CatalogName != (airport.AirportName ?? "").Trim()
            || !MsfsAirportMappingEvidenceDigest.IsValid(p.InventorySha256)
            || !MsfsAirportMappingEvidenceDigest.IsValid(p.SummarySha256)
            || e.SourceScanSha256 != Digest(new
            {
                inventorySha = p.InventorySha256, summarySha = p.SummarySha256
            })
            || string.IsNullOrWhiteSpace(e.DecisionReason))
            return false;
        var basisOk = entry.MatchStatus switch
        {
            MsfsAirportMappingStatuses.Unavailable => p.MatchBasis == "no-candidate"
                && (entry.CandidateFacilities?.Count ?? 0) == 0,
            MsfsAirportMappingStatuses.Ambiguous => p.MatchBasis is "exact-name" or "curated-alias" or "conflict-review" or "reviewed-conflict-binding",
            _ => false
        };
        return basisOk
            && e.EvidenceSha256 == MainlandScopedAirportMapping.EvidenceDigest(airport.Id, null, e);
    }
}
