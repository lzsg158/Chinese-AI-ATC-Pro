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
}

public sealed class AirportFacilityMatchPlanner
{
    /// <summary>
    /// Creates conservative exact-normalized-name candidates. A complete, readable,
    /// unique facility scan is required before any positive or negative decision.
    /// A no-exact-name result never means that the airport is absent from MSFS.
    /// </summary>
    public IReadOnlyList<AirportFacilityMatchSuggestion> CreateSuggestions(
        AirportCatalog catalog,
        MsfsAirportFacilityImportResult import)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(import);

        var evidenceSha256 = MsfsAirportMappingEvidenceDigest.Compute(import);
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
                Create(airport, pendingStatus, reason, evidenceSha256)).ToList();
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
            var normalizedName = AirportFacilityNameNormalizer.Normalize(airport.AirportName ?? string.Empty);
            if (string.IsNullOrEmpty(normalizedName)
                || !catalogByName.TryGetValue(normalizedName, out var sameNameAirports)
                || sameNameAirports.Count != 1)
            {
                var catalogCandidates = facilitiesByName.TryGetValue(normalizedName, out var sameNameFacilities)
                    ? sameNameFacilities.Select(ToReference).ToList()
                    : [];
                suggestions.Add(Create(airport, MsfsAirportMappingStatuses.Ambiguous,
                    "CATALOG_NAME_NOT_UNIQUE_OR_NOT_NORMALIZABLE", evidenceSha256, catalogCandidates));
                continue;
            }

            if (facilitiesByName.TryGetValue(normalizedName, out var matches))
            {
                var candidates = matches.Select(ToReference).ToList();
                if (candidates.Count == 1)
                {
                    var match = matches[0];
                    suggestions.Add(new AirportFacilityMatchSuggestion
                    {
                        AirportRecordId = airport.Id,
                        AirportName = airport.AirportName ?? string.Empty,
                        Status = MsfsAirportMappingStatuses.SuggestedNeedsReview,
                        Icao = match.Icao,
                        Region = match.Region,
                        FacilityName = match.AirportName,
                        Reason = "EXACT_NORMALIZED_NAME_MATCH_REQUIRES_HUMAN_REVIEW",
                        EvidenceSha256 = evidenceSha256,
                        CandidateFacilities = candidates
                    });
                }
                else
                {
                    suggestions.Add(Create(airport, MsfsAirportMappingStatuses.Ambiguous,
                        "MULTIPLE_MSFS_FACILITIES_SHARE_NORMALIZED_NAME", evidenceSha256, candidates));
                }

                continue;
            }

            suggestions.Add(Create(airport, MsfsAirportMappingStatuses.NoExactNameCandidate,
                "NO_EXACT_NORMALIZED_NAME_CANDIDATE_IN_COMPLETE_SCAN; DOES_NOT_PROVE_AIRPORT_ABSENT",
                evidenceSha256));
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
        ParkingSpots = facility.ParkingSpots,
        TaxiNames = facility.TaxiNames,
        Jetways = facility.Jetways,
        Starts = facility.Starts,
        Approaches = facility.Approaches
    };

    private static AirportFacilityMatchSuggestion Create(
        AirportCatalogRecord airport,
        string status,
        string reason,
        string evidenceSha256,
        List<MsfsAirportFacilityReference>? candidates = null) =>
        new()
        {
            AirportRecordId = airport.Id,
            AirportName = airport.AirportName,
            Status = status,
            Reason = reason,
            EvidenceSha256 = evidenceSha256,
            CandidateFacilities = candidates ?? []
        };
}
