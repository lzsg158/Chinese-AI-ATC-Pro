using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Produces conservative exact-name suggestions. It never infers ICAO codes or auto-accepts a match.
/// </summary>
public sealed class AirportFacilityMatchPlanner
{
    public IReadOnlyList<AirportFacilityMatchSuggestion> CreateSuggestions(
        AirportCatalog catalog,
        MsfsAirportFacilityImportResult import)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(import);

        var inventoryKeys = import.InventoryRecords.Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var completeResultKeys = import.FacilityResults
            .Where(result => result.Status == "complete")
            .Select(result => result.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var facilitiesByName = import.FacilityRecords
            .Where(facility => inventoryKeys.Contains(facility.Key)
                && completeResultKeys.Contains(facility.Key)
                && AirportFacilityNameNormalizer.IsReadable(facility.AirportName))
            .GroupBy(facility => AirportFacilityNameNormalizer.Normalize(facility.AirportName), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var catalogByName = catalog.AirportRecords
            .GroupBy(airport => AirportFacilityNameNormalizer.Normalize(airport.AirportName), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var suggestions = new List<AirportFacilityMatchSuggestion>(catalog.AirportRecords.Count);
        foreach (var airport in catalog.AirportRecords)
        {
            var normalizedName = AirportFacilityNameNormalizer.Normalize(airport.AirportName);
            if (string.IsNullOrEmpty(normalizedName) || !catalogByName.TryGetValue(normalizedName, out var sameNameAirports)
                || sameNameAirports.Count != 1)
            {
                suggestions.Add(Create(airport, "ambiguous-catalog-name", "CATALOG_NAME_NOT_UNIQUE"));
                continue;
            }

            if (facilitiesByName.TryGetValue(normalizedName, out var matches))
            {
                var uniqueMatches = matches.GroupBy(facility => facility.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(group => group.First()).ToList();

                if (uniqueMatches.Count == 1)
                {
                    var match = uniqueMatches[0];
                    suggestions.Add(new AirportFacilityMatchSuggestion
                    {
                        AirportRecordId = airport.Id,
                        AirportName = airport.AirportName,
                        Status = "suggested-exact-name-needs-review",
                        Icao = match.Icao,
                        Region = match.Region,
                        FacilityName = match.AirportName,
                        Reason = "EXACT_NORMALIZED_NAME_MATCH_REQUIRES_HUMAN_REVIEW"
                    });
                }
                else
                {
                    suggestions.Add(Create(airport, "ambiguous-facility-name", "MULTIPLE_MSFS_FACILITIES_SHARE_NAME"));
                }

                continue;
            }

            if (import.HasCompleteFacilityScan)
                suggestions.Add(Create(airport, "no-match-complete-scan", "NO_EXACT_NAME_MATCH_IN_COMPLETE_READABLE_SCAN"));
            else if (import.FacilityRecords.Any(facility => !AirportFacilityNameNormalizer.IsReadable(facility.AirportName)))
                suggestions.Add(Create(airport, "pending-unreadable-facility-names", "MSFS_LOCALIZED_NAME_BYTES_UNREADABLE"));
            else
                suggestions.Add(Create(airport, "pending-incomplete-facility-scan", "COMPLETE_DETAIL_SCAN_NOT_AVAILABLE"));
        }

        return suggestions;
    }

    private static AirportFacilityMatchSuggestion Create(
        AirportCatalogRecord airport,
        string status,
        string reason) =>
        new()
        {
            AirportRecordId = airport.Id,
            AirportName = airport.AirportName,
            Status = status,
            Reason = reason
        };
}
