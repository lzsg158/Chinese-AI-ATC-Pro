namespace ChineseAiAtc.Core.Models;

public static class MsfsAirportMappingStatuses
{
    public const string PendingMsfsData = "pending-msfs-data";
    public const string PendingIncompleteFacilityScan = "pending-incomplete-facility-scan";
    public const string PendingUnreadableFacilityNames = "pending-unreadable-facility-names";
    public const string SuggestedNeedsReview = "suggested-needs-review";
    public const string VerifiedMatch = "verified-match";
    public const string Ambiguous = "ambiguous";
    public const string NoExactNameCandidate = "no-exact-name-candidate";
    public const string CandidateRejected = "candidate-rejected";
    public const string Unavailable = "unavailable";
}

public static class MsfsAirportFacilityVerificationStatuses
{
    public const string NotReviewed = "not-reviewed";
    public const string Verified = "verified";
    public const string Rejected = "rejected";
}

public static class MsfsAirportMappingVerificationRules
{
    public const string ExactNameChinaCountryIcaoRegionUnique = "exact-name-china-country-icao-region-unique-v2";

    public static readonly IReadOnlyList<string> RequiredChecks = Array.AsReadOnly(new[]
    {
        "complete-global-inventory",
        "unique-icao-region-keys",
        "complete-facility-results",
        "reported-icao-matches-request",
        "exact-normalized-name",
        "unique-catalogue-name",
        "unique-facility-name",
        "country-confirmed-china",
        "valid-icao-region-code",
        "icao-region-matches-standard-ident-prefix",
        "inventory-root-result-region-key-consistent",
        "valid-facility-coordinates"
    });
}

/// <summary>
/// Identity basis of a verified binding (plan A, 2026-12-30). Official identity
/// is backed by a curated real-world official source; simulator facility
/// identity is backed only by MSFS 2024 facility evidence and never claims
/// the simulator ident is the real-world official ICAO code. Empty means a
/// legacy entry written before the distinction existed.
/// </summary>
public static class MsfsAirportIdentityKinds
{
    public const string OfficialIdentity = "official-identity";
    public const string SimulatorFacilityIdentity = "simulator-facility-identity";
}

public sealed record MsfsAirportMappingLedger
{
    public int SchemaVersion { get; init; } = 2;
    public string LedgerId { get; init; } = "chinese-ai-atc-msfs-airport-mapping";
    public string LedgerVersion { get; init; } = "0.2.0";
    public string Simulator { get; init; } = "Microsoft Flight Simulator 2024";
    public string MappingPolicy { get; init; } = "simulator-facility-evidence-only-no-inference";
    public string Status { get; init; } = "prepared-not-mapped";
    public int AirportCount { get; init; }
    public int VerifiedMatchCount { get; init; }
    public int PendingMatchCount { get; init; }
    public int SuggestedMatchCount { get; init; }
    public int AmbiguousMatchCount { get; init; }
    public int NoExactNameCandidateCount { get; init; }
    public int RejectedCandidateCount { get; init; }
    public int UnavailableMatchCount { get; init; }
    // Derived identity-kind split of VerifiedMatchCount. Optional in older
    // ledgers; recalculated on load so pre-plan-A ledgers keep validating.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int OfficialIdentityVerifiedCount { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int SimulatorIdentityVerifiedCount { get; init; }
    public List<MsfsAirportMappingEntry> AirportMappings { get; init; } = [];
}

public sealed record MsfsAirportMappingEntry
{
    public string AirportRecordId { get; init; } = string.Empty;
    public string MatchStatus { get; init; } = MsfsAirportMappingStatuses.PendingMsfsData;
    public MsfsAirportFacilityReference? Facility { get; init; }
    public List<MsfsAirportFacilityReference> CandidateFacilities { get; init; } = [];
    public string FacilityVerificationStatus { get; init; } = MsfsAirportFacilityVerificationStatuses.NotReviewed;
    public MsfsAirportFacilityReview? FacilityReview { get; init; }
    public List<MsfsAirportFacilityReview> FacilityReviewHistory { get; init; } = [];
    public string SceneStatus { get; init; } = "not-verified";
    public MsfsAirportSceneReview? SceneReview { get; init; }
    public List<MsfsAirportSceneReview> SceneReviewHistory { get; init; } = [];
    public MsfsAirportGeometryCapability Geometry { get; init; } = new();
    public MsfsAirportMappingEvidence? Evidence { get; init; }
}

public sealed record MsfsAirportFacilityReference
{
    public string Icao { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string AirportName { get; init; } = string.Empty;
    public string CityState { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double ElevationM { get; init; }
    public int Runways { get; init; }
    public int TaxiPoints { get; init; }
    public int TaxiPaths { get; init; }
    // Omitted by older scans and by sources without apron geometry counts.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Aprons { get; init; }
    public int ParkingSpots { get; init; }
    public int TaxiNames { get; init; }
    public int Jetways { get; init; }
    public int Starts { get; init; }
    public int Approaches { get; init; }
}

public sealed record MsfsAirportGeometryCapability
{
    public string Runways { get; init; } = "unknown";
    public string TaxiwayNetwork { get; init; } = "unknown";
    public string Aprons { get; init; } = "unknown";
    public string Parking { get; init; } = "unknown";
    public string Jetways { get; init; } = "unknown";

    public static MsfsAirportGeometryCapability FromFacility(MsfsAirportFacilityReference facility) => new()
    {
        Runways = facility.Runways > 0 ? "records-present" : "no-records",
        TaxiwayNetwork = facility.TaxiPoints > 0 && facility.TaxiPaths > 0
            ? "records-present"
            : facility.TaxiPoints > 0 || facility.TaxiPaths > 0 ? "partial" : "no-records",
        Aprons = facility.Aprons switch
        {
            null => "unknown",
            0 => "no-records",
            > 0 => "records-present",
            _ => throw new InvalidDataException("Negative apron count.")
        },
        Parking = facility.ParkingSpots > 0 ? "records-present" : "no-records",
        Jetways = facility.Jetways > 0 ? "records-present" : "no-records"
    };
}

public sealed record MsfsAirportMappingEvidence
{
    public string Source { get; init; } = "MSFS2024_SIMCONNECT";
    public string InventoryStatus { get; init; } = "complete";
    public string FacilityStatus { get; init; } = "complete";
    public string MatchMethod { get; init; } = "exact-normalized-name";
    public bool HumanReviewed { get; init; }
    public bool AutoVerified { get; init; }
    public string SourceScanSha256 { get; init; } = string.Empty;
    public string AutoVerificationRule { get; init; } = string.Empty;
    public List<string> AutoVerificationChecks { get; init; } = [];
    public string DecisionReason { get; init; } = string.Empty;
    public string EvidenceSha256 { get; init; } = string.Empty;
    public string? FacilityKey { get; init; }
    public int InventoryRecordCount { get; init; }
    public int FacilityRecordCount { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MsfsScopedIdentityEvidence? ScopedIdentityEvidence { get; init; }
    // MsfsAirportIdentityKinds value; empty only on legacy entries.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public string IdentityKind { get; init; } = string.Empty;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MsfsSimulatorIdentityEvidence? SimulatorIdentityEvidence { get; init; }
}

/// <summary>
/// Simulator-facility identity evidence (plan A). Carries no official source:
/// the binding rests on the MSFS facility scan alone, bound to the raw scan
/// hashes and the inventory coordinates of the bound facility.
/// </summary>
public sealed record MsfsSimulatorIdentityEvidence
{
    public string Scope { get; init; } = string.Empty;
    public string InventorySha256 { get; init; } = string.Empty;
    public string SummarySha256 { get; init; } = string.Empty;
    public string InventoryRegion { get; init; } = string.Empty;
    public double InventoryLatitude { get; init; }
    public double InventoryLongitude { get; init; }
    public double InventoryElevationM { get; init; }
    // exact-name | curated-alias | conflict-review | no-candidate
    public string MatchBasis { get; init; } = string.Empty;
    public string CatalogName { get; init; } = string.Empty;
    public string FacilityName { get; init; } = string.Empty;
}

public sealed record MsfsScopedIdentityEvidence
{
    public string ReferenceSource { get; init; } = string.Empty;
    public string ReferenceEdition { get; init; } = string.Empty;
    public string Scope { get; init; } = string.Empty;
    public string InventorySha256 { get; init; } = string.Empty;
    public string SummarySha256 { get; init; } = string.Empty;
    public string InventoryRegion { get; init; } = string.Empty;
    public double InventoryLatitude { get; init; }
    public double InventoryLongitude { get; init; }
    public double InventoryElevationM { get; init; }
}

public sealed record MsfsAirportFacilityReview
{
    public string ReviewerId { get; init; } = string.Empty;
    public DateTimeOffset ReviewedAtUtc { get; init; }
    public string Decision { get; init; } = string.Empty;
    public string EvidenceSha256 { get; init; } = string.Empty;
    public string? SelectedFacilityKey { get; init; }
    public MsfsAirportFacilityReference? FacilitySnapshot { get; init; }
    public List<MsfsAirportFacilityReference> CandidateFacilitiesSnapshot { get; init; } = [];
    public string? Note { get; init; }
}

public sealed record MsfsAirportSceneReview
{
    public string ReviewerId { get; init; } = string.Empty;
    public DateTimeOffset ReviewedAtUtc { get; init; }
    public string SceneStatus { get; init; } = string.Empty;
    public string FacilityKey { get; init; } = string.Empty;
    public string EvidenceReference { get; init; } = string.Empty;
    public string EvidenceSha256 { get; init; } = string.Empty;
    public string? SceneryPackageId { get; init; }
    public string? Note { get; init; }
}

public sealed record MsfsAirportInventoryRecord
{
    public string Icao { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double ElevationM { get; init; }
    public int PacketIndex { get; init; }
    public int RowIndex { get; init; }
    public string Key => $"{Icao.Trim().ToUpperInvariant()}|{Region.Trim().ToUpperInvariant()}";
}

public sealed record MsfsAirportFacilityRecord
{
    public string Icao { get; init; } = string.Empty;
    public string ReportedIcao { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string AirportName { get; init; } = string.Empty;
    public string CityState { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double ElevationM { get; init; }
    public int Runways { get; init; }
    public int TaxiPoints { get; init; }
    public int TaxiPaths { get; init; }
    // Omitted by older scans and by sources without apron geometry counts.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Aprons { get; init; }
    public int ParkingSpots { get; init; }
    public int TaxiNames { get; init; }
    public int Jetways { get; init; }
    public int Starts { get; init; }
    public int Approaches { get; init; }
    public string Key => $"{Icao.Trim().ToUpperInvariant()}|{Region.Trim().ToUpperInvariant()}";
}

public sealed record MsfsAirportFacilityResult
{
    public string Icao { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public string Key => $"{Icao.Trim().ToUpperInvariant()}|{Region.Trim().ToUpperInvariant()}";
}

public sealed record MsfsAirportFacilityImportResult
{
    public string InventoryStatus { get; init; } = "missing";
    public int? InventoryReportedRows { get; init; }
    public int? InventoryValidRows { get; init; }
    public int? InventoryInvalidRows { get; init; }
    public int? InventoryRejectedPackets { get; init; }
    public List<MsfsAirportInventoryRecord> InventoryRecords { get; init; } = [];
    public List<MsfsAirportFacilityRecord> FacilityRecords { get; init; } = [];
    public List<MsfsAirportFacilityResult> FacilityResults { get; init; } = [];
    public List<string> Issues { get; init; } = [];
    public string SourceSha256 { get; init; } = string.Empty;

    public bool HasCompleteFacilityScan
    {
        get
        {
            if (Issues.Count != 0
                || !string.Equals(InventoryStatus, "complete", StringComparison.Ordinal)
                || InventoryRecords.Count == 0
                || InventoryReportedRows != InventoryRecords.Count
                || InventoryValidRows != InventoryRecords.Count
                || InventoryInvalidRows != 0
                || InventoryRejectedPackets != 0
                || InventoryRecords.Any(row => string.IsNullOrWhiteSpace(row.Icao)))
                return false;

            var inventoryKeys = InventoryRecords.Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (inventoryKeys.Count != InventoryRecords.Count) return false;

            var resultKeys = FacilityResults.Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (resultKeys.Count != FacilityResults.Count || !inventoryKeys.SetEquals(resultKeys)) return false;
            if (FacilityResults.Any(row => !string.Equals(row.Status, "complete", StringComparison.Ordinal))) return false;

            var facilityKeys = FacilityRecords.Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (facilityKeys.Count != FacilityRecords.Count || !inventoryKeys.SetEquals(facilityKeys)) return false;

            return FacilityRecords.All(row => !string.IsNullOrWhiteSpace(row.Icao)
                && row.Aprons is not < 0
                && string.Equals(row.Icao, row.ReportedIcao, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(row.AirportName)
                && !row.AirportName.Contains('?') && !row.AirportName.Contains('\uFFFD')
                && double.IsFinite(row.Latitude) && row.Latitude is >= -90 and <= 90
                && double.IsFinite(row.Longitude) && row.Longitude is >= -180 and <= 180);
        }
    }
}

public sealed record AirportFacilityMatchSuggestion
{
    public string AirportRecordId { get; init; } = string.Empty;
    public string AirportName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? Icao { get; init; }
    public string? Region { get; init; }
    public string? FacilityName { get; init; }
    public string Reason { get; init; } = string.Empty;
    public string EvidenceSha256 { get; init; } = string.Empty;
    public bool AutoVerified { get; init; }
    public string SourceScanSha256 { get; init; } = string.Empty;
    public string MatchMethod { get; init; } = "exact-normalized-name";
    public string AutoVerificationRule { get; init; } = string.Empty;
    public List<string> AutoVerificationChecks { get; init; } = [];
    public List<MsfsAirportFacilityReference> CandidateFacilities { get; init; } = [];
}
