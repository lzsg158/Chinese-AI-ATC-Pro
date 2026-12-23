using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Fail-closed conflict check before importing a mapping ledger over the
/// current one (R17.01 offline). Duplicate/unknown/missing airport records,
/// schema or version mismatch, duplicate facility selection and silent
/// downgrades of verified/reviewed rows are all rejected; nothing is
/// merged partially and no facility data is invented.
/// </summary>
public static class MsfsAirportMappingLedgerImportValidator
{
    public static IReadOnlyList<string> ValidateImport(
        AirportCatalog catalog,
        MsfsAirportMappingLedger current,
        MsfsAirportMappingLedger incoming)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(incoming);

        var issues = new List<string>();
        if (incoming.SchemaVersion != current.SchemaVersion)
            issues.Add("IMPORT_SCHEMA_VERSION_MISMATCH");
        if (incoming.LedgerId != current.LedgerId)
            issues.Add("IMPORT_LEDGER_ID_MISMATCH");
        if (incoming.LedgerVersion != current.LedgerVersion)
            issues.Add("IMPORT_LEDGER_VERSION_MISMATCH");
        if (incoming.Simulator != current.Simulator)
            issues.Add("IMPORT_SIMULATOR_MISMATCH");
        if (incoming.MappingPolicy != current.MappingPolicy)
            issues.Add("IMPORT_MAPPING_POLICY_MISMATCH");

        var catalogIds = catalog.AirportRecords
            .Select(airport => airport.Id)
            .ToHashSet(StringComparer.Ordinal);
        var incomingEntries = incoming.AirportMappings ?? [];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in incomingEntries)
        {
            if (entry is null)
            {
                issues.Add("IMPORT_NULL_ENTRY");
                continue;
            }
            if (string.IsNullOrWhiteSpace(entry.AirportRecordId))
                issues.Add("IMPORT_MISSING_AIRPORT_RECORD_ID");
            else if (!seen.Add(entry.AirportRecordId))
                issues.Add($"IMPORT_DUPLICATE_AIRPORT_RECORD:{entry.AirportRecordId}");
            else if (!catalogIds.Contains(entry.AirportRecordId))
                issues.Add($"IMPORT_UNKNOWN_AIRPORT_RECORD:{entry.AirportRecordId}");
        }
        foreach (var missing in catalogIds.Except(seen).OrderBy(id => id, StringComparer.Ordinal))
            issues.Add($"IMPORT_MISSING_AIRPORT_RECORD:{missing}");

        // Full structural validation of the incoming ledger itself.
        issues.AddRange(MsfsAirportMappingLedgerValidator.Validate(incoming, catalog)
            .Select(issue => $"IMPORT_INVALID_LEDGER:{issue}"));

        // A verified or human-reviewed row must not be silently downgraded
        // or reassigned to another facility by an import.
        var currentById = (current.AirportMappings ?? [])
            .Where(entry => entry is not null)
            .GroupBy(entry => entry.AirportRecordId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        foreach (var entry in incomingEntries.Where(entry => entry is not null))
        {
            if (!currentById.TryGetValue(entry.AirportRecordId, out var existing))
                continue;
            var existingProtected = existing.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                || existing.FacilityReview is not null
                || existing.SceneReview is not null;
            if (!existingProtected)
                continue;
            var sameFacility = (existing.Facility is null && entry.Facility is null)
                || (existing.Facility is not null && entry.Facility is not null
                    && string.Equals(
                        MsfsAirportMappingLedgerValidator.FacilityKey(existing.Facility),
                        MsfsAirportMappingLedgerValidator.FacilityKey(entry.Facility),
                        StringComparison.OrdinalIgnoreCase));
            if (entry.MatchStatus != existing.MatchStatus || !sameFacility)
                issues.Add($"IMPORT_VERIFIED_ROW_CONFLICT:{entry.AirportRecordId}");
        }

        return issues.Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>Throws when the import has any conflict; returns incoming otherwise.</summary>
    public static MsfsAirportMappingLedger EnsureImportable(
        AirportCatalog catalog,
        MsfsAirportMappingLedger current,
        MsfsAirportMappingLedger incoming)
    {
        var issues = ValidateImport(catalog, current, incoming);
        if (issues.Count != 0)
            throw new InvalidDataException(
                "MSFS mapping ledger import rejected (fail-closed): "
                + string.Join(", ", issues));
        return incoming;
    }
}
