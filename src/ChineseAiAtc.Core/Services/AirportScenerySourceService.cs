using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Offline scenery source/availability rules (R17.02). Unknown sources are
/// never presented as available, conflicting verified claims fail closed
/// as conflict, and coverage counts missing records as unknown. No
/// scenery data is invented; real availability needs simulator evidence.
/// </summary>
public static class AirportScenerySourceService
{
    private static readonly HashSet<string> Kinds = new(StringComparer.Ordinal)
    {
        AirportScenerySourceKinds.Default,
        AirportScenerySourceKinds.ThirdParty,
        AirportScenerySourceKinds.Unknown
    };

    private static readonly HashSet<string> Availabilities = new(StringComparer.Ordinal)
    {
        AirportSceneryAvailability.VerifiedAvailable,
        AirportSceneryAvailability.FacilityOnly,
        AirportSceneryAvailability.NotInstalled,
        AirportSceneryAvailability.Unavailable,
        AirportSceneryAvailability.NotVerified,
        AirportSceneryAvailability.Conflict
    };

    public static IReadOnlyList<string> Validate(
        AirportCatalog catalog,
        IReadOnlyList<AirportScenerySourceRecord> records)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(records);

        var catalogIds = catalog.AirportRecords
            .Select(airport => airport.Id)
            .ToHashSet(StringComparer.Ordinal);
        var issues = new List<string>();
        foreach (var record in records)
        {
            if (record is null)
            {
                issues.Add("SCENERY_NULL_RECORD");
                continue;
            }
            var id = record.AirportRecordId;
            if (string.IsNullOrWhiteSpace(id))
                issues.Add("SCENERY_MISSING_AIRPORT_RECORD_ID");
            else if (!catalogIds.Contains(id))
                issues.Add($"SCENERY_UNKNOWN_AIRPORT_RECORD:{id}");
            if (!Kinds.Contains(record.SourceKind))
                issues.Add($"SCENERY_INVALID_SOURCE_KIND:{id}");
            if (!Availabilities.Contains(record.Availability))
                issues.Add($"SCENERY_INVALID_AVAILABILITY:{id}");
            if (record.Availability == AirportSceneryAvailability.Conflict)
                issues.Add($"SCENERY_CONFLICT_NOT_AN_INPUT_STATE:{id}");
            if (record.PackageVersion is not null
                && (string.IsNullOrWhiteSpace(record.PackageVersion)
                    || record.PackageVersion.Any(char.IsWhiteSpace)))
                issues.Add($"SCENERY_INVALID_PACKAGE_VERSION:{id}");
            if (record.ReviewedAtUtc is { } reviewed && reviewed.Offset != TimeSpan.Zero)
                issues.Add($"SCENERY_REVIEW_TIME_NOT_UTC:{id}");

            if (record.Availability != AirportSceneryAvailability.VerifiedAvailable)
                continue;
            // Verified-available demands a known source and full evidence.
            if (record.SourceKind == AirportScenerySourceKinds.Unknown)
                issues.Add($"SCENERY_UNKNOWN_SOURCE_CANNOT_BE_VERIFIED:{id}");
            if (string.IsNullOrWhiteSpace(record.PackageId))
                issues.Add($"SCENERY_PACKAGE_ID_REQUIRED:{id}");
            if (string.IsNullOrWhiteSpace(record.PackageVersion))
                issues.Add($"SCENERY_PACKAGE_VERSION_REQUIRED:{id}");
            if (string.IsNullOrWhiteSpace(record.EvidenceReference))
                issues.Add($"SCENERY_EVIDENCE_REFERENCE_REQUIRED:{id}");
            if (!MsfsAirportMappingEvidenceDigest.IsValid(record.EvidenceSha256 ?? string.Empty))
                issues.Add($"SCENERY_EVIDENCE_SHA256_REQUIRED:{id}");
            if (string.IsNullOrWhiteSpace(record.ReviewerId))
                issues.Add($"SCENERY_REVIEWER_REQUIRED:{id}");
            if (record.ReviewedAtUtc is null)
                issues.Add($"SCENERY_REVIEW_TIME_REQUIRED:{id}");
        }
        return issues.Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>Resolve all records for one airport, fail-closed on conflict.</summary>
    public static AirportSceneryResolution Resolve(
        string airportRecordId,
        IReadOnlyList<AirportScenerySourceRecord> records)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(airportRecordId);
        ArgumentNullException.ThrowIfNull(records);

        var mine = records
            .Where(record => record is not null
                && string.Equals(record.AirportRecordId, airportRecordId, StringComparison.Ordinal))
            .ToList();
        if (mine.Count == 0)
            return new(airportRecordId, AirportScenerySourceKinds.Unknown,
                AirportSceneryAvailability.NotVerified, false, null, null,
                ["没有地景来源记录，按未知处理，不冒充可用。"]);

        var verified = mine
            .Where(record => record.Availability == AirportSceneryAvailability.VerifiedAvailable
                && record.SourceKind != AirportScenerySourceKinds.Unknown
                && !string.IsNullOrWhiteSpace(record.PackageId)
                && !string.IsNullOrWhiteSpace(record.PackageVersion)
                && !string.IsNullOrWhiteSpace(record.EvidenceReference)
                && MsfsAirportMappingEvidenceDigest.IsValid(record.EvidenceSha256 ?? string.Empty))
            .ToList();
        var claimedVerified = mine.Any(record =>
            record.Availability == AirportSceneryAvailability.VerifiedAvailable);
        if (claimedVerified && verified.Count == 0)
            return new(airportRecordId, AirportScenerySourceKinds.Unknown,
                AirportSceneryAvailability.NotVerified, false, null, null,
                ["声称已核验但证据不完整，降级为未核验。"]);

        if (verified.Count > 0)
        {
            var identities = verified
                .Select(record => $"{record.SourceKind}|{record.PackageId!.Trim()}|{record.PackageVersion!.Trim()}")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var negative = mine.Any(record => record.Availability is
                AirportSceneryAvailability.NotInstalled or AirportSceneryAvailability.Unavailable);
            if (identities.Count > 1 || negative)
                return new(airportRecordId, AirportScenerySourceKinds.Unknown,
                    AirportSceneryAvailability.Conflict, false, null, null,
                    ["地景来源记录互相冲突，按冲突标注，不可用，待人工复核。"]);
            var chosen = verified[0];
            return new(airportRecordId, chosen.SourceKind,
                AirportSceneryAvailability.VerifiedAvailable, true,
                chosen.PackageId!.Trim(), chosen.PackageVersion!.Trim(),
                ["地景来源已核验且无冲突。"]);
        }

        // No verified claim: report the most specific honest state.
        if (mine.Any(r => r.Availability == AirportSceneryAvailability.FacilityOnly))
            return new(airportRecordId, AirportScenerySourceKinds.Unknown,
                AirportSceneryAvailability.FacilityOnly, false, null, null,
                ["仅设施数据可用，地景未核验。"]);
        if (mine.Any(r => r.Availability == AirportSceneryAvailability.NotInstalled))
            return new(airportRecordId, AirportScenerySourceKinds.Unknown,
                AirportSceneryAvailability.NotInstalled, false, null, null,
                ["地景未安装。"]);
        if (mine.Any(r => r.Availability == AirportSceneryAvailability.Unavailable))
            return new(airportRecordId, AirportScenerySourceKinds.Unknown,
                AirportSceneryAvailability.Unavailable, false, null, null,
                ["地景不可用。"]);
        return new(airportRecordId, AirportScenerySourceKinds.Unknown,
            AirportSceneryAvailability.NotVerified, false, null, null,
            ["地景来源未核验。"]);
    }

    /// <summary>Distribution over the whole catalogue; missing records stay unknown.</summary>
    public static AirportSceneryCoverage BuildCoverage(
        AirportCatalog catalog,
        IReadOnlyList<AirportScenerySourceRecord> records)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(records);

        var resolutions = catalog.AirportRecords
            .Select(airport => Resolve(airport.Id, records))
            .ToList();
        var recordedIds = records
            .Where(record => record is not null)
            .Select(record => record.AirportRecordId)
            .ToHashSet(StringComparer.Ordinal);
        return new AirportSceneryCoverage(
            AirportCount: resolutions.Count,
            UsableCount: resolutions.Count(r => r.IsUsable),
            DefaultCount: resolutions.Count(r => r.SourceKind == AirportScenerySourceKinds.Default),
            ThirdPartyCount: resolutions.Count(r => r.SourceKind == AirportScenerySourceKinds.ThirdParty),
            UnknownCount: resolutions.Count(r => r.SourceKind == AirportScenerySourceKinds.Unknown),
            VerifiedAvailableCount: resolutions.Count(r =>
                r.Availability == AirportSceneryAvailability.VerifiedAvailable),
            FacilityOnlyCount: resolutions.Count(r =>
                r.Availability == AirportSceneryAvailability.FacilityOnly),
            NotInstalledCount: resolutions.Count(r =>
                r.Availability == AirportSceneryAvailability.NotInstalled),
            UnavailableCount: resolutions.Count(r =>
                r.Availability == AirportSceneryAvailability.Unavailable),
            NotVerifiedCount: resolutions.Count(r =>
                r.Availability == AirportSceneryAvailability.NotVerified),
            ConflictCount: resolutions.Count(r =>
                r.Availability == AirportSceneryAvailability.Conflict),
            MissingRecordCount: catalog.AirportRecords.Count(a => !recordedIds.Contains(a.Id)));
    }
}
