using System.Security.Cryptography;
using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public static class MsfsAirportMappingEvidenceDigest
{
    public static string Compute(MsfsAirportFacilityImportResult import)
    {
        ArgumentNullException.ThrowIfNull(import);
        if (IsValid(import.SourceSha256))
            return import.SourceSha256.ToUpperInvariant();

        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            import.InventoryStatus,
            import.InventoryReportedRows,
            import.InventoryValidRows,
            import.InventoryInvalidRows,
            import.InventoryRejectedPackets,
            Inventory = import.InventoryRecords,
            Facilities = import.FacilityRecords,
            Results = import.FacilityResults,
            Issues = import.Issues
        });
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    public static bool IsValid(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);

    public static string Compute(MsfsAirportFacilityImportResult import, AirportCatalogRecord airport)
    {
        ArgumentNullException.ThrowIfNull(import);
        return ForAirport(Compute(import), airport);
    }

    internal static string ForAirport(string sourceScanSha256, AirportCatalogRecord airport)
    {
        ArgumentNullException.ThrowIfNull(airport);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            SourceScanSha256 = sourceScanSha256,
            airport.Id,
            airport.AirportName,
            airport.ProvinceOrMunicipality,
            airport.CaacRegion,
            airport.SimulatorAirportIdent,
            VerificationRule = MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique
        });
        return Convert.ToHexString(SHA256.HashData(bytes));
    }
}

public sealed class AirportFacilityMatchPlanner
{
    private static readonly HashSet<string> KnownForeignCountryAliases = new(StringComparer.Ordinal)
    {
        "US", "USA", "UNITEDSTATES", "UNITEDSTATESOFAMERICA",
        "CA", "CAN", "CANADA", "GB", "GBR", "UNITEDKINGDOM",
        "AU", "AUS", "AUSTRALIA", "FR", "FRA", "FRANCE",
        "DE", "DEU", "GERMANY", "JP", "JPN", "JAPAN",
        "RU", "RUS", "RUSSIA", "KR", "KOR", "KOREA", "SOUTHKOREA",
        "TW", "TWN", "TAIWAN", "HK", "HKG", "HONGKONG",
        "MO", "MAC", "MACAU", "MN", "MNG", "MONGOLIA",
        "IN", "IND", "INDIA", "NP", "NPL", "NEPAL",
        "PK", "PAK", "PAKISTAN", "VN", "VNM", "VIETNAM",
        "MM", "MMR", "MYANMAR", "TH", "THA", "THAILAND",
        "LA", "LAO", "LAOS", "KZ", "KAZ", "KAZAKHSTAN",
        "KG", "KGZ", "KYRGYZSTAN", "TJ", "TJK", "TAJIKISTAN",
        "AF", "AFG", "AFGHANISTAN"
    };

    /// <summary>
    /// Requires a complete, readable, unique global facility scan. Exact names alone
    /// create candidates; automatic verification additionally requires an unambiguous
    /// Chinese country and a valid ICAO region key consistent across inventory, root
    /// and result records. The ICAO region is not a country code.
    /// </summary>
    public IReadOnlyList<AirportFacilityMatchSuggestion> CreateSuggestions(
        AirportCatalog catalog,
        MsfsAirportFacilityImportResult import)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(import);

        var sourceScanSha256 = MsfsAirportMappingEvidenceDigest.Compute(import);
        var unreadableNames = import.FacilityRecords.Any(
            facility => !AirportFacilityNameNormalizer.IsReadable(facility.AirportName));

        if (!import.HasCompleteFacilityScan)
        {
            var pendingStatus = unreadableNames
                ? MsfsAirportMappingStatuses.PendingUnreadableFacilityNames
                : MsfsAirportMappingStatuses.PendingIncompleteFacilityScan;
            var reason = unreadableNames
                ? "MSFS_LOCALIZED_NAME_BYTES_UNREADABLE"
                : "COMPLETE_UNIQUE_FACILITY_SCAN_NOT_AVAILABLE";

            return catalog.AirportRecords.Select(airport =>
                Create(airport, pendingStatus, reason,
                    MsfsAirportMappingEvidenceDigest.ForAirport(sourceScanSha256, airport), sourceScanSha256)).ToList();
        }

        var catalogByName = catalog.AirportRecords
            .GroupBy(airport => AirportFacilityNameNormalizer.Normalize(airport.AirportName ?? string.Empty),
                StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var facilitiesByName = import.FacilityRecords
            .GroupBy(facility => AirportFacilityNameNormalizer.Normalize(facility.AirportName),
                StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var suggestions = new List<AirportFacilityMatchSuggestion>(catalog.AirportRecords.Count);
        foreach (var airport in catalog.AirportRecords)
        {
            var evidenceSha256 = MsfsAirportMappingEvidenceDigest.ForAirport(sourceScanSha256, airport);
            var normalizedName = AirportFacilityNameNormalizer.Normalize(airport.AirportName ?? string.Empty);
            if (string.IsNullOrEmpty(normalizedName)
                || !catalogByName.TryGetValue(normalizedName, out var sameNameAirports)
                || sameNameAirports.Count != 1)
            {
                var catalogCandidates = facilitiesByName.TryGetValue(normalizedName, out var sameNameFacilities)
                    ? sameNameFacilities.Select(ToReference).ToList()
                    : [];
                suggestions.Add(Create(airport, MsfsAirportMappingStatuses.Ambiguous,
                    "CATALOG_NAME_NOT_UNIQUE_OR_NOT_NORMALIZABLE", evidenceSha256, sourceScanSha256, catalogCandidates));
                continue;
            }

            if (!facilitiesByName.TryGetValue(normalizedName, out var matches))
            {
                suggestions.Add(Create(airport, MsfsAirportMappingStatuses.NoExactNameCandidate,
                    "NO_EXACT_NORMALIZED_NAME_CANDIDATE_IN_COMPLETE_SCAN; DOES_NOT_PROVE_AIRPORT_ABSENT",
                    evidenceSha256, sourceScanSha256));
                continue;
            }

            var candidates = matches.Select(ToReference).ToList();
            if (candidates.Count != 1)
            {
                suggestions.Add(Create(airport, MsfsAirportMappingStatuses.Ambiguous,
                    "MULTIPLE_MSFS_FACILITIES_SHARE_NORMALIZED_NAME", evidenceSha256, sourceScanSha256, candidates));
                continue;
            }

            var match = matches[0];
            if (!string.IsNullOrWhiteSpace(airport.SimulatorAirportIdent)
                && !string.Equals(airport.SimulatorAirportIdent.Trim(), match.Icao.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            {
                suggestions.Add(Create(airport, MsfsAirportMappingStatuses.Ambiguous,
                    "CATALOGUE_SIMULATOR_IDENT_CONFLICTS_WITH_EXACT_NAME_CANDIDATE",
                    evidenceSha256, sourceScanSha256, candidates));
                continue;
            }

            if (IsKnownForeignCountry(match.Country))
            {
                suggestions.Add(Create(airport, MsfsAirportMappingStatuses.Ambiguous,
                    "EXACT_NAME_CANDIDATE_COUNTRY_CONFLICT", evidenceSha256, sourceScanSha256, candidates));
                continue;
            }

            if (IsKnownChinaCountry(match.Country) && IsValidIcaoRegionCode(match.Region, match.Icao))
            {
                var checks = MsfsAirportMappingVerificationRules.RequiredChecks.ToList();
                if (!string.IsNullOrWhiteSpace(airport.SimulatorAirportIdent))
                    checks.Add("catalogue-simulator-ident-matches");

                suggestions.Add(new AirportFacilityMatchSuggestion
                {
                    AirportRecordId = airport.Id,
                    AirportName = airport.AirportName ?? string.Empty,
                    Status = MsfsAirportMappingStatuses.VerifiedMatch,
                    Icao = match.Icao,
                    Region = match.Region,
                    FacilityName = match.AirportName,
                    Reason = "AUTO_VERIFIED_EXACT_NAME_CHINA_COUNTRY_ICAO_REGION_UNIQUE_COMPLETE_SCAN",
                    EvidenceSha256 = evidenceSha256,
                    AutoVerified = true,
                    SourceScanSha256 = sourceScanSha256,
                    MatchMethod = MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique,
                    AutoVerificationRule = MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique,
                    AutoVerificationChecks = checks,
                    CandidateFacilities = candidates
                });
                continue;
            }

            var reason = !IsKnownChinaCountry(match.Country)
                ? "EXACT_NAME_CANDIDATE_COUNTRY_NOT_CONFIRMED; REVIEW_REQUIRED"
                : "EXACT_NAME_CANDIDATE_ICAO_REGION_NOT_CONFIRMED; REVIEW_REQUIRED";

            suggestions.Add(new AirportFacilityMatchSuggestion
            {
                AirportRecordId = airport.Id,
                AirportName = airport.AirportName ?? string.Empty,
                Status = MsfsAirportMappingStatuses.SuggestedNeedsReview,
                Icao = match.Icao,
                Region = match.Region,
                FacilityName = match.AirportName,
                Reason = reason,
                EvidenceSha256 = evidenceSha256,
                SourceScanSha256 = sourceScanSha256,
                MatchMethod = "exact-normalized-name",
                CandidateFacilities = candidates
            });
        }

        return suggestions;
    }

    public static MsfsAirportFacilityReference ToReference(MsfsAirportFacilityRecord facility) => new()
    {
        Icao = facility.Icao,
        Region = facility.Region,
        AirportName = facility.AirportName,
        CityState = facility.CityState,
        Country = facility.Country,
        Latitude = facility.Latitude,
        Longitude = facility.Longitude,
        ElevationM = facility.ElevationM,
        Runways = facility.Runways,
        TaxiPoints = facility.TaxiPoints,
        TaxiPaths = facility.TaxiPaths,
        Aprons = facility.Aprons,
        ParkingSpots = facility.ParkingSpots,
        TaxiNames = facility.TaxiNames,
        Jetways = facility.Jetways,
        Starts = facility.Starts,
        Approaches = facility.Approaches
    };

    public static bool IsAutomaticIdentityMatch(
        AirportCatalogRecord airport,
        MsfsAirportFacilityReference facility)
    {
        ArgumentNullException.ThrowIfNull(airport);
        ArgumentNullException.ThrowIfNull(facility);
        var catalogName = AirportFacilityNameNormalizer.Normalize(airport.AirportName ?? string.Empty);
        var facilityName = AirportFacilityNameNormalizer.Normalize(facility.AirportName ?? string.Empty);
        return !string.IsNullOrEmpty(catalogName)
            && string.Equals(catalogName, facilityName, StringComparison.Ordinal)
            && IsKnownChinaCountry(facility.Country)
            && IsValidIcaoRegionCode(facility.Region, facility.Icao)
            && (string.IsNullOrWhiteSpace(airport.SimulatorAirportIdent)
                || string.Equals(airport.SimulatorAirportIdent.Trim(), facility.Icao.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            && !string.IsNullOrWhiteSpace(facility.Icao)
            && double.IsFinite(facility.Latitude) && facility.Latitude is >= -90 and <= 90
            && double.IsFinite(facility.Longitude) && facility.Longitude is >= -180 and <= 180;
    }

    private static bool IsValidIcaoRegionCode(string? region, string? icao)
    {
        var regionValue = (region ?? string.Empty).Trim().ToUpperInvariant();
        var identValue = (icao ?? string.Empty).Trim().ToUpperInvariant();
        return regionValue.Length == 2
            && regionValue.All(character => character is >= 'A' and <= 'Z')
            && identValue.Length == 4
            && identValue.All(character => character is >= 'A' and <= 'Z')
            && identValue.StartsWith(regionValue, StringComparison.Ordinal);
    }

    private static bool IsKnownChinaCountry(string? country)
    {
        var normalized = NormalizeCountry(country);
        return normalized is "CN" or "CHN" or "CHINA" or "PRC"
            or "PEOPLESREPUBLICOFCHINA" or "CHINAPEOPLESREPUBLIC"
            or "中国" or "中华人民共和国";
    }

    private static bool IsKnownForeignCountry(string? country) =>
        KnownForeignCountryAliases.Contains(NormalizeCountry(country));

    private static string NormalizeCountry(string? country) =>
        new((country ?? string.Empty)
            .Where(char.IsLetterOrDigit)
            .Select(char.ToUpperInvariant)
            .ToArray());

    private static AirportFacilityMatchSuggestion Create(
        AirportCatalogRecord airport,
        string status,
        string reason,
        string evidenceSha256,
        string sourceScanSha256,
        List<MsfsAirportFacilityReference>? candidates = null) =>
        new()
        {
            AirportRecordId = airport.Id,
            AirportName = airport.AirportName,
            Status = status,
            Reason = reason,
            EvidenceSha256 = evidenceSha256,
            SourceScanSha256 = sourceScanSha256,
            MatchMethod = "exact-normalized-name",
            CandidateFacilities = candidates ?? []
        };
}
