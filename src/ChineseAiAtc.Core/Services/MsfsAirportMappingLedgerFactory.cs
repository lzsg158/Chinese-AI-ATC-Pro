using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public static class MsfsAirportMappingLedgerJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static MsfsAirportMappingLedger Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("schemaVersion", out var versionElement)
            || !versionElement.TryGetInt32(out var version))
            throw new JsonException("MSFS mapping ledger has no valid schemaVersion.");

        var ledger = JsonSerializer.Deserialize<MsfsAirportMappingLedger>(json, Options)
            ?? throw new JsonException("MSFS airport mapping ledger JSON produced a null document.");

        if (version == 1)
        {
            if (ledger.AirportMappings.Any(entry =>
                    entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                    || entry.SceneStatus != "not-verified"
                    || entry.Evidence?.HumanReviewed == true))
                throw new JsonException(
                    "Schema v1 contains reviewed facility/scenery decisions without the required audit records. Re-import and re-review these rows explicitly.");

            var migrated = ledger.AirportMappings.Select(entry =>
            {
                var legacyCandidate = entry.Facility;
                var legacyNeedsReview = entry.MatchStatus != MsfsAirportMappingStatuses.PendingMsfsData
                    && entry.MatchStatus != MsfsAirportMappingStatuses.Unavailable;
                return entry with
                {
                    MatchStatus = legacyNeedsReview
                        ? MsfsAirportMappingStatuses.PendingMsfsData
                        : entry.MatchStatus,
                    Facility = null,
                    CandidateFacilities = legacyCandidate is null ? [] : [legacyCandidate],
                    FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.NotReviewed,
                    FacilityReview = null,
                    FacilityReviewHistory = [],
                    SceneStatus = "not-verified",
                    SceneReview = null,
                    SceneReviewHistory = [],
                    Evidence = entry.Evidence is null
                        ? null
                        : entry.Evidence with { HumanReviewed = false, EvidenceSha256 = string.Empty }
                };
            }).ToList();

            ledger = MsfsAirportMappingLedgerFactory.Recalculate(ledger with
            {
                SchemaVersion = 2,
                LedgerVersion = "0.2.0",
                AirportMappings = migrated
            });
        }
        else if (version != 2)
        {
            throw new JsonException($"Unsupported MSFS mapping ledger schema version: {version}.");
        }
        else
        {
            // Identity-kind counts are derived; ledgers written before the
            // official/simulator distinction omit them. Recalculate only
            // those two counts so legacy ledgers keep validating.
            var recalculated = MsfsAirportMappingLedgerFactory.Recalculate(ledger);
            ledger = ledger with
            {
                OfficialIdentityVerifiedCount = recalculated.OfficialIdentityVerifiedCount,
                SimulatorIdentityVerifiedCount = recalculated.SimulatorIdentityVerifiedCount
            };
        }

        return ledger;
    }

    public static string Serialize(MsfsAirportMappingLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        if (ledger.SchemaVersion != 2)
            throw new InvalidDataException("Only MSFS mapping ledger schema version 2 can be serialized.");
        return JsonSerializer.Serialize(ledger, Options);
    }
}

public static class MsfsAirportMappingLedgerFactory
{
    public static MsfsAirportMappingLedger CreateEmpty(AirportCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var entries = catalog.AirportRecords.Select(airport => new MsfsAirportMappingEntry
        {
            AirportRecordId = airport.Id,
            MatchStatus = MsfsAirportMappingStatuses.PendingMsfsData,
            Facility = null,
            CandidateFacilities = [],
            FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.NotReviewed,
            FacilityReview = null,
            FacilityReviewHistory = [],
            SceneStatus = "not-verified",
            SceneReview = null,
            SceneReviewHistory = [],
            Geometry = new MsfsAirportGeometryCapability(),
            Evidence = null
        }).ToList();

        return Recalculate(new MsfsAirportMappingLedger
        {
            SchemaVersion = 2,
            LedgerVersion = "0.2.0",
            AirportCount = entries.Count,
            AirportMappings = entries
        });
    }

    public static MsfsAirportMappingLedger Recalculate(MsfsAirportMappingLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        var entries = ledger.AirportMappings ?? [];
        var validEntries = entries.Where(entry => entry is not null).ToList();
        var pending = validEntries.Count(entry => entry.MatchStatus is
            MsfsAirportMappingStatuses.PendingMsfsData
            or MsfsAirportMappingStatuses.PendingIncompleteFacilityScan
            or MsfsAirportMappingStatuses.PendingUnreadableFacilityNames);
        var verified = validEntries.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch);

        return ledger with
        {
            AirportCount = entries.Count,
            VerifiedMatchCount = verified,
            PendingMatchCount = pending,
            SuggestedMatchCount = validEntries.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.SuggestedNeedsReview),
            AmbiguousMatchCount = validEntries.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.Ambiguous),
            NoExactNameCandidateCount = validEntries.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.NoExactNameCandidate),
            RejectedCandidateCount = validEntries.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.CandidateRejected),
            UnavailableMatchCount = validEntries.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.Unavailable),
            OfficialIdentityVerifiedCount = validEntries.Count(entry =>
                entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                && entry.Evidence?.AutoVerificationRule == MainlandScopedAirportMapping.Rule),
            SimulatorIdentityVerifiedCount = validEntries.Count(entry =>
                entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                && entry.Evidence?.IdentityKind == MsfsAirportIdentityKinds.SimulatorFacilityIdentity),
            Status = entries.Count > 0 && validEntries.Count == entries.Count && verified == entries.Count
                ? "complete"
                : validEntries.Any(entry => entry.MatchStatus is
                    MsfsAirportMappingStatuses.SuggestedNeedsReview
                    or MsfsAirportMappingStatuses.Ambiguous
                    or MsfsAirportMappingStatuses.NoExactNameCandidate
                    or MsfsAirportMappingStatuses.CandidateRejected
                    or MsfsAirportMappingStatuses.Unavailable)
                    ? "mapping-review-required"
                    : entries.Count > 0 && validEntries.Count == entries.Count && validEntries.All(entry =>
                        entry.MatchStatus == MsfsAirportMappingStatuses.PendingMsfsData)
                        ? "prepared-not-mapped"
                        : "mapping-in-progress"
        };
    }
}

public static class MsfsAirportMappingLedgerValidator
{
    private static readonly HashSet<string> MatchStatuses = new(StringComparer.Ordinal)
    {
        MsfsAirportMappingStatuses.PendingMsfsData,
        MsfsAirportMappingStatuses.PendingIncompleteFacilityScan,
        MsfsAirportMappingStatuses.PendingUnreadableFacilityNames,
        MsfsAirportMappingStatuses.SuggestedNeedsReview,
        MsfsAirportMappingStatuses.VerifiedMatch,
        MsfsAirportMappingStatuses.Ambiguous,
        MsfsAirportMappingStatuses.NoExactNameCandidate,
        MsfsAirportMappingStatuses.CandidateRejected,
        MsfsAirportMappingStatuses.Unavailable
    };

    private static readonly HashSet<string> SceneStatuses = new(StringComparer.Ordinal)
    {
        "not-verified", "default-scenery-verified", "third-party-scenery-verified",
        "facility-only", "not-installed", "unavailable"
    };

    private static readonly HashSet<string> GeometryStatuses = new(StringComparer.Ordinal)
    {
        "unknown", "records-present", "no-records", "partial"
    };

    private static readonly HashSet<string> FacilityVerificationStatuses = new(StringComparer.Ordinal)
    {
        MsfsAirportFacilityVerificationStatuses.NotReviewed,
        MsfsAirportFacilityVerificationStatuses.Verified,
        MsfsAirportFacilityVerificationStatuses.Rejected
    };

    public static IReadOnlyList<string> Validate(MsfsAirportMappingLedger ledger, AirportCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(catalog);

        var issues = new List<string>();
        var entries = ledger.AirportMappings ?? [];
        if (ledger.SchemaVersion != 2) issues.Add("UNSUPPORTED_SCHEMA_VERSION");
        if (ledger.LedgerId != "chinese-ai-atc-msfs-airport-mapping") issues.Add("INVALID_LEDGER_ID");
        if (ledger.LedgerVersion != "0.2.0") issues.Add("INVALID_LEDGER_VERSION");
        if (ledger.Simulator != "Microsoft Flight Simulator 2024") issues.Add("INVALID_SIMULATOR");
        if (ledger.MappingPolicy != "simulator-facility-evidence-only-no-inference") issues.Add("INVALID_MAPPING_POLICY");

        var expectedIds = catalog.AirportRecords.Select(airport => airport.Id).ToHashSet(StringComparer.Ordinal);
        var actualIds = entries.Where(entry => entry is not null).Select(entry => entry.AirportRecordId).ToList();
        if (ledger.AirportCount != catalog.AirportRecords.Count) issues.Add("AIRPORT_COUNT_MISMATCH");
        if (actualIds.Count != entries.Count
            || actualIds.Count != expectedIds.Count
            || actualIds.Distinct(StringComparer.Ordinal).Count() != actualIds.Count
            || !expectedIds.SetEquals(actualIds))
            issues.Add("AIRPORT_RECORD_COVERAGE_MISMATCH");

        var selectedFacilityOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (entry is null)
            {
                issues.Add("NULL_AIRPORT_MAPPING_ENTRY");
                continue;
            }

            if (!MatchStatuses.Contains(entry.MatchStatus))
                issues.Add($"INVALID_MATCH_STATUS:{entry.AirportRecordId}");
            if (!SceneStatuses.Contains(entry.SceneStatus))
                issues.Add($"INVALID_SCENE_STATUS:{entry.AirportRecordId}");
            if (!FacilityVerificationStatuses.Contains(entry.FacilityVerificationStatus))
                issues.Add($"INVALID_FACILITY_VERIFICATION_STATUS:{entry.AirportRecordId}");

            var candidates = entry.CandidateFacilities ?? [];
            var candidateKeys = candidates.Select(candidate => candidate is null ? string.Empty : FacilityKey(candidate)).ToList();
            if (candidateKeys.Any(string.IsNullOrWhiteSpace)
                || candidateKeys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != candidateKeys.Count)
                issues.Add($"DUPLICATE_OR_INVALID_CANDIDATE_FACILITY:{entry.AirportRecordId}");
            foreach (var candidate in candidates)
                if (!IsValidFacility(candidate))
                    issues.Add($"INVALID_CANDIDATE_FACILITY:{entry.AirportRecordId}");

            if (entry.Facility is not null)
            {
                if (!IsValidFacility(entry.Facility))
                    issues.Add($"INVALID_SELECTED_FACILITY:{entry.AirportRecordId}");
                var key = FacilityKey(entry.Facility);
                if (selectedFacilityOwners.TryGetValue(key, out var owner))
                    issues.Add($"FACILITY_SELECTED_BY_MULTIPLE_AIRPORTS:{owner}:{entry.AirportRecordId}:{key}");
                else
                    selectedFacilityOwners.Add(key, entry.AirportRecordId);
            }

            if (entry.Geometry is null
                || !GeometryStatuses.Contains(entry.Geometry.Runways)
                || !GeometryStatuses.Contains(entry.Geometry.Aprons)
                || !GeometryStatuses.Contains(entry.Geometry.TaxiwayNetwork)
                || !GeometryStatuses.Contains(entry.Geometry.Parking)
                || !GeometryStatuses.Contains(entry.Geometry.Jetways))
                issues.Add($"INVALID_GEOMETRY_STATUS:{entry.AirportRecordId}");
            else if (entry.Facility is { } facility && IsValidFacility(facility)
                && entry.Geometry != MsfsAirportGeometryCapability.FromFacility(facility))
                issues.Add($"GEOMETRY_FACILITY_MISMATCH:{entry.AirportRecordId}");
            else if (entry.Facility is null && entry.Geometry.Aprons != "unknown")
                issues.Add($"APRON_WITHOUT_FACILITY:{entry.AirportRecordId}");

            ValidateEvidence(entry, catalog, issues);
            ValidateFacilityDecision(entry, issues);
            ValidateReviewHistory(entry, issues);
            ValidateSceneDecision(entry, issues);
        }

        var recalculated = MsfsAirportMappingLedgerFactory.Recalculate(ledger);
        if (ledger.VerifiedMatchCount != recalculated.VerifiedMatchCount) issues.Add("VERIFIED_MATCH_COUNT_MISMATCH");
        if (ledger.PendingMatchCount != recalculated.PendingMatchCount) issues.Add("PENDING_MATCH_COUNT_MISMATCH");
        if (ledger.SuggestedMatchCount != recalculated.SuggestedMatchCount) issues.Add("SUGGESTED_MATCH_COUNT_MISMATCH");
        if (ledger.AmbiguousMatchCount != recalculated.AmbiguousMatchCount) issues.Add("AMBIGUOUS_MATCH_COUNT_MISMATCH");
        if (ledger.NoExactNameCandidateCount != recalculated.NoExactNameCandidateCount) issues.Add("NO_EXACT_NAME_COUNT_MISMATCH");
        if (ledger.RejectedCandidateCount != recalculated.RejectedCandidateCount) issues.Add("REJECTED_CANDIDATE_COUNT_MISMATCH");
        if (ledger.UnavailableMatchCount != recalculated.UnavailableMatchCount) issues.Add("UNAVAILABLE_MATCH_COUNT_MISMATCH");
        if (ledger.OfficialIdentityVerifiedCount != recalculated.OfficialIdentityVerifiedCount)
            issues.Add("OFFICIAL_IDENTITY_COUNT_MISMATCH");
        if (ledger.SimulatorIdentityVerifiedCount != recalculated.SimulatorIdentityVerifiedCount)
            issues.Add("SIMULATOR_IDENTITY_COUNT_MISMATCH");
        if (ledger.Status != recalculated.Status) issues.Add("LEDGER_STATUS_MISMATCH");

        return issues;
    }

    public static string FacilityKey(MsfsAirportFacilityReference facility) =>
        $"{facility.Icao.Trim().ToUpperInvariant()}|{facility.Region.Trim().ToUpperInvariant()}";

    private static bool IsValidFacility(MsfsAirportFacilityReference facility) =>
        facility is not null
        && !string.IsNullOrWhiteSpace(facility.Icao)
        && !string.IsNullOrWhiteSpace(facility.AirportName)
        && double.IsFinite(facility.Latitude) && facility.Latitude is >= -90 and <= 90
        && double.IsFinite(facility.Longitude) && facility.Longitude is >= -180 and <= 180
        && facility.Aprons is not < 0
        && double.IsFinite(facility.ElevationM)
        && new[] { facility.Runways, facility.TaxiPoints, facility.TaxiPaths, facility.ParkingSpots,
            facility.TaxiNames, facility.Jetways, facility.Starts, facility.Approaches }.All(value => value >= 0);

    private static void ValidateEvidence(
        MsfsAirportMappingEntry entry,
        AirportCatalog catalog,
        List<string> issues)
    {
        var evidenceRequired = entry.MatchStatus is
            MsfsAirportMappingStatuses.SuggestedNeedsReview
            or MsfsAirportMappingStatuses.VerifiedMatch
            or MsfsAirportMappingStatuses.Ambiguous
            or MsfsAirportMappingStatuses.NoExactNameCandidate
            or MsfsAirportMappingStatuses.CandidateRejected;

        if (evidenceRequired && entry.Evidence is null)
        {
            issues.Add($"MAPPING_EVIDENCE_REQUIRED:{entry.AirportRecordId}");
            return;
        }

        if (entry.Evidence is null)
        {
            if (entry.FacilityReview is not null || (entry.FacilityReviewHistory?.Count ?? 0) != 0)
                issues.Add($"REVIEW_WITHOUT_EVIDENCE:{entry.AirportRecordId}");
            return;
        }

        var evidence = entry.Evidence;
        if (evidence.Source != "MSFS2024_SIMCONNECT") issues.Add($"INVALID_EVIDENCE_SOURCE:{entry.AirportRecordId}");
        if (evidence.InventoryStatus is not ("complete" or "partial" or "unavailable"))
            issues.Add($"INVALID_EVIDENCE_INVENTORY_STATUS:{entry.AirportRecordId}");
        if (evidence.FacilityStatus is not ("complete" or "partial" or "unavailable"))
            issues.Add($"INVALID_EVIDENCE_FACILITY_STATUS:{entry.AirportRecordId}");
        if (evidence.MatchMethod is not ("exact-normalized-name" or "manual-review" or "manual-review-candidate"
            or MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique or MainlandScopedAirportMapping.Rule
            or SimulatorFacilityIdentityMapping.Rule))
            issues.Add($"INVALID_EVIDENCE_MATCH_METHOD:{entry.AirportRecordId}");
        if (evidence.IdentityKind is not ("" or MsfsAirportIdentityKinds.OfficialIdentity
                or MsfsAirportIdentityKinds.SimulatorFacilityIdentity))
            issues.Add($"INVALID_IDENTITY_KIND:{entry.AirportRecordId}");
        if (evidence.IdentityKind == MsfsAirportIdentityKinds.SimulatorFacilityIdentity
            && evidence.ScopedIdentityEvidence is not null)
            issues.Add($"SIMULATOR_IDENTITY_WITH_OFFICIAL_EVIDENCE:{entry.AirportRecordId}");
        if (evidence.IdentityKind == MsfsAirportIdentityKinds.OfficialIdentity
            && evidence.SimulatorIdentityEvidence is not null)
            issues.Add($"OFFICIAL_IDENTITY_WITH_SIMULATOR_EVIDENCE:{entry.AirportRecordId}");
        if (!string.IsNullOrEmpty(evidence.EvidenceSha256)
            && !MsfsAirportMappingEvidenceDigest.IsValid(evidence.EvidenceSha256))
            issues.Add($"INVALID_EVIDENCE_SHA256:{entry.AirportRecordId}");
        if (entry.MatchStatus is MsfsAirportMappingStatuses.SuggestedNeedsReview
            or MsfsAirportMappingStatuses.VerifiedMatch
            or MsfsAirportMappingStatuses.Ambiguous
            or MsfsAirportMappingStatuses.NoExactNameCandidate
            or MsfsAirportMappingStatuses.CandidateRejected)
        {
            if (!MsfsAirportMappingEvidenceDigest.IsValid(evidence.EvidenceSha256))
                issues.Add($"MAPPING_EVIDENCE_SHA256_REQUIRED:{entry.AirportRecordId}");
        }
        if (evidence.InventoryRecordCount < 0 || evidence.FacilityRecordCount < 0)
            issues.Add($"INVALID_EVIDENCE_RECORD_COUNTS:{entry.AirportRecordId}");
        if (evidence.HumanReviewed != (entry.FacilityReview is not null))
            issues.Add($"HUMAN_REVIEW_FLAG_MISMATCH:{entry.AirportRecordId}");

        if (evidence.AutoVerified && evidence.AutoVerificationRule == MainlandScopedAirportMapping.Rule)
        {
            if (!MainlandScopedAirportMapping.IsValidAudit(entry, catalog))
                issues.Add($"INVALID_SCOPED_IDENTITY_VERIFICATION_AUDIT:{entry.AirportRecordId}");
        }
        else if (evidence.AutoVerified && evidence.AutoVerificationRule == SimulatorFacilityIdentityMapping.Rule)
        {
            if (!SimulatorFacilityIdentityMapping.IsValidAudit(entry, catalog))
                issues.Add($"INVALID_SIMULATOR_IDENTITY_VERIFICATION_AUDIT:{entry.AirportRecordId}");
        }
        else if (evidence.AutoVerified)
        {
            if (entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch
                || evidence.HumanReviewed
                || evidence.ScopedIdentityEvidence is not null
                || entry.FacilityReview is not null
                || evidence.MatchMethod != MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique
                || evidence.AutoVerificationRule != MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique
                || !MsfsAirportMappingEvidenceDigest.IsValid(evidence.SourceScanSha256)
                || evidence.InventoryStatus != "complete"
                || evidence.FacilityStatus != "complete"
                || evidence.InventoryRecordCount <= 0
                || evidence.InventoryRecordCount != evidence.FacilityRecordCount
                || !catalog.AirportRecords.Any(airport =>
                    airport.Id == entry.AirportRecordId
                    && AirportFacilityNameNormalizer.Normalize(airport.AirportName ?? string.Empty)
                        == AirportFacilityNameNormalizer.Normalize(entry.Facility?.AirportName ?? string.Empty)
                    && catalog.AirportRecords.Count(other =>
                        AirportFacilityNameNormalizer.Normalize(other.AirportName ?? string.Empty)
                        == AirportFacilityNameNormalizer.Normalize(airport.AirportName ?? string.Empty)) == 1
                    && entry.Facility is not null
                    && AirportFacilityMatchPlanner.IsAutomaticIdentityMatch(airport, entry.Facility))
                || !MsfsAirportMappingVerificationRules.RequiredChecks.All(
                    check => (evidence.AutoVerificationChecks ?? []).Contains(check, StringComparer.Ordinal))
                || (evidence.AutoVerificationChecks ?? []).Distinct(StringComparer.Ordinal).Count()
                    != (evidence.AutoVerificationChecks ?? []).Count
                || string.IsNullOrWhiteSpace(evidence.DecisionReason))
                issues.Add($"INVALID_AUTOMATIC_VERIFICATION_AUDIT:{entry.AirportRecordId}");
        }
        else if (evidence.MatchMethod == SimulatorFacilityIdentityMapping.Rule)
        {
            if (!SimulatorFacilityIdentityMapping.IsValidDecisionEvidence(entry, catalog))
                issues.Add($"INVALID_SIMULATOR_IDENTITY_DECISION_EVIDENCE:{entry.AirportRecordId}");
        }
        else if (!string.IsNullOrEmpty(evidence.AutoVerificationRule)
            || (evidence.AutoVerificationChecks?.Count ?? 0) != 0
            || evidence.MatchMethod is MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique or MainlandScopedAirportMapping.Rule)
        {
            issues.Add($"UNEXPECTED_AUTOMATIC_VERIFICATION_AUDIT:{entry.AirportRecordId}");
        }

        if (entry.Facility is not null
            && !string.Equals(evidence.FacilityKey, FacilityKey(entry.Facility), StringComparison.OrdinalIgnoreCase))
            issues.Add($"EVIDENCE_FACILITY_KEY_MISMATCH:{entry.AirportRecordId}");
    }

    private static void ValidateFacilityDecision(MsfsAirportMappingEntry entry, List<string> issues)
    {
        var review = entry.FacilityReview;
        switch (entry.MatchStatus)
        {
            case MsfsAirportMappingStatuses.SuggestedNeedsReview:
                if (entry.Facility is null || (entry.CandidateFacilities?.Count ?? 0) != 0
                    || entry.FacilityVerificationStatus != MsfsAirportFacilityVerificationStatuses.NotReviewed
                    || review is not null)
                    issues.Add($"INVALID_SUGGESTED_MATCH_STATE:{entry.AirportRecordId}");
                break;

            case MsfsAirportMappingStatuses.VerifiedMatch:
            {
                var humanApproved = review is not null
                    && review.Decision == "approved"
                    && review.SelectedFacilityKey == (entry.Facility is null ? null : FacilityKey(entry.Facility))
                    && entry.Evidence is { HumanReviewed: true, AutoVerified: false };
                var automaticallyVerified = review is null
                    && entry.Evidence is
                    {
                        AutoVerified: true,
                        AutoVerificationRule: MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique or MainlandScopedAirportMapping.Rule or SimulatorFacilityIdentityMapping.Rule
                    };
                if (entry.Facility is null || (entry.CandidateFacilities?.Count ?? 0) != 0
                    || entry.FacilityVerificationStatus != MsfsAirportFacilityVerificationStatuses.Verified
                    || (!humanApproved && !automaticallyVerified))
                    issues.Add($"INVALID_VERIFIED_MATCH_STATE:{entry.AirportRecordId}");
                break;
            }

            case MsfsAirportMappingStatuses.CandidateRejected:
                if (entry.Facility is not null || (entry.CandidateFacilities?.Count ?? 0) == 0
                    || entry.FacilityVerificationStatus != MsfsAirportFacilityVerificationStatuses.Rejected
                    || review is null || review.Decision != "rejected")
                    issues.Add($"INVALID_REJECTED_MATCH_STATE:{entry.AirportRecordId}");
                break;

            case MsfsAirportMappingStatuses.Ambiguous:
                if (entry.Facility is not null
                    || entry.FacilityVerificationStatus != MsfsAirportFacilityVerificationStatuses.NotReviewed
                    || review is not null)
                    issues.Add($"INVALID_AMBIGUOUS_MATCH_STATE:{entry.AirportRecordId}");
                break;

            default:
                if (entry.Facility is not null
                    || entry.FacilityVerificationStatus != MsfsAirportFacilityVerificationStatuses.NotReviewed
                    || review is not null)
                    issues.Add($"INVALID_UNRESOLVED_MATCH_STATE:{entry.AirportRecordId}");
                break;
        }

        if (review is not null)
            ValidateFacilityReview(review, entry, issues, isHistory: false);
    }

    private static void ValidateReviewHistory(MsfsAirportMappingEntry entry, List<string> issues)
    {
        foreach (var review in entry.FacilityReviewHistory ?? [])
            ValidateFacilityReview(review, entry, issues, isHistory: true);
        foreach (var review in entry.SceneReviewHistory ?? [])
            ValidateSceneReview(review, entry, issues, isHistory: true);
    }

    private static void ValidateFacilityReview(
        MsfsAirportFacilityReview review,
        MsfsAirportMappingEntry entry,
        List<string> issues,
        bool isHistory)
    {
        var prefix = isHistory ? "INVALID_HISTORICAL_FACILITY_REVIEW" : "INVALID_FACILITY_REVIEW";
        if (review is null
            || string.IsNullOrWhiteSpace(review.ReviewerId)
            || review.ReviewedAtUtc.Offset != TimeSpan.Zero
            || review.Decision is not ("approved" or "rejected")
            || !MsfsAirportMappingEvidenceDigest.IsValid(review.EvidenceSha256))
        {
            issues.Add($"{prefix}:{entry.AirportRecordId}");
            return;
        }

        if (!isHistory && !string.Equals(review.EvidenceSha256, entry.Evidence?.EvidenceSha256,
                StringComparison.OrdinalIgnoreCase))
            issues.Add($"FACILITY_REVIEW_EVIDENCE_MISMATCH:{entry.AirportRecordId}");

        if (review.FacilitySnapshot is not null && !IsValidFacility(review.FacilitySnapshot))
            issues.Add($"INVALID_FACILITY_REVIEW_SNAPSHOT:{entry.AirportRecordId}");
        if ((review.CandidateFacilitiesSnapshot ?? []).Any(candidate => !IsValidFacility(candidate)))
            issues.Add($"INVALID_FACILITY_REVIEW_CANDIDATE_SNAPSHOT:{entry.AirportRecordId}");
    }

    private static void ValidateSceneDecision(MsfsAirportMappingEntry entry, List<string> issues)
    {
        if (entry.SceneStatus == "not-verified")
        {
            if (entry.SceneReview is not null)
                issues.Add($"SCENE_REVIEW_WITH_NOT_VERIFIED_STATUS:{entry.AirportRecordId}");
            return;
        }

        if (entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch
            || entry.FacilityVerificationStatus != MsfsAirportFacilityVerificationStatuses.Verified)
            issues.Add($"SCENE_REVIEW_REQUIRES_VERIFIED_FACILITY:{entry.AirportRecordId}");

        if (entry.SceneReview is null)
        {
            issues.Add($"SCENE_REVIEW_EVIDENCE_REQUIRED:{entry.AirportRecordId}");
            return;
        }

        ValidateSceneReview(entry.SceneReview, entry, issues, isHistory: false);
        if (entry.SceneReview.SceneStatus != entry.SceneStatus)
            issues.Add($"SCENE_STATUS_REVIEW_MISMATCH:{entry.AirportRecordId}");
        if (entry.Facility is not null && entry.SceneReview.FacilityKey != FacilityKey(entry.Facility))
            issues.Add($"SCENE_REVIEW_FACILITY_KEY_MISMATCH:{entry.AirportRecordId}");
        if (entry.SceneStatus is "default-scenery-verified" or "third-party-scenery-verified"
            && string.IsNullOrWhiteSpace(entry.SceneReview.SceneryPackageId))
            issues.Add($"SCENERY_PACKAGE_ID_REQUIRED:{entry.AirportRecordId}");
    }

    private static void ValidateSceneReview(
        MsfsAirportSceneReview review,
        MsfsAirportMappingEntry entry,
        List<string> issues,
        bool isHistory)
    {
        if (review is null
            || string.IsNullOrWhiteSpace(review.ReviewerId)
            || review.ReviewedAtUtc.Offset != TimeSpan.Zero
            || !SceneStatuses.Contains(review.SceneStatus)
            || review.SceneStatus == "not-verified"
            || string.IsNullOrWhiteSpace(review.FacilityKey)
            || string.IsNullOrWhiteSpace(review.EvidenceReference)
            || !MsfsAirportMappingEvidenceDigest.IsValid(review.EvidenceSha256))
            issues.Add($"{(isHistory ? "INVALID_HISTORICAL_SCENE_REVIEW" : "INVALID_SCENE_REVIEW")}:{entry.AirportRecordId}");
    }
}
