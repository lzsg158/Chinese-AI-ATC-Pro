using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Applies MSFS facility scan decisions to the persistent 270-airport ledger.
/// Strict automatic verification is allowed only for exact unique Chinese airport identity evidence.
/// Facility identity review and visual-scene review are independent operations.
/// </summary>
public sealed class MsfsAirportMappingDecisionService
{
    private static readonly HashSet<string> SceneStatuses = new(StringComparer.Ordinal)
    {
        "default-scenery-verified", "third-party-scenery-verified",
        "facility-only", "not-installed", "unavailable"
    };

    private readonly AirportFacilityMatchPlanner planner;

    public MsfsAirportMappingDecisionService(AirportFacilityMatchPlanner? planner = null)
    {
        this.planner = planner ?? new AirportFacilityMatchPlanner();
    }

    public MsfsAirportMappingLedger ApplyImport(
        AirportCatalog catalog,
        MsfsAirportMappingLedger ledger,
        MsfsAirportFacilityImportResult import)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(import);

        EnsureValidLedger(catalog, ledger);
        var suggestions = planner.CreateSuggestions(catalog, import);
        var suggestionsById = suggestions.ToDictionary(item => item.AirportRecordId, StringComparer.Ordinal);
        var expectedIds = catalog.AirportRecords.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        if (suggestionsById.Count != expectedIds.Count || !expectedIds.SetEquals(suggestionsById.Keys))
            throw new InvalidDataException("The planner did not return exactly one decision for every airport catalogue record.");

        var currentById = ledger.AirportMappings.ToDictionary(item => item.AirportRecordId, StringComparer.Ordinal);
        var nextEntries = new List<MsfsAirportMappingEntry>(catalog.AirportRecords.Count);

        var facilityStatus = import.HasCompleteFacilityScan
            ? "complete"
            : import.FacilityRecords.Count > 0 ? "partial" : "unavailable";
        foreach (var airport in catalog.AirportRecords)
        {
            var current = currentById[airport.Id];
            var suggestion = suggestionsById[airport.Id];
            // A legacy scan (even a complete one) must not silently replace a
            // separately source-backed scoped decision or its scene audit.
            if (current.Evidence?.AutoVerificationRule == MainlandScopedAirportMapping.Rule)
            {
                nextEntries.Add(current);
                continue;
            }
            if (!MsfsAirportMappingEvidenceDigest.IsValid(suggestion.EvidenceSha256))
                throw new InvalidDataException($"Decision for {airport.Id} has no valid source evidence digest.");

            // Reapplying identical evidence must preserve both human decisions and
            // deterministic automatic verification (including any separate scene review).
            if ((current.FacilityReview is not null || current.Evidence?.AutoVerified == true)
                && string.Equals(current.Evidence?.EvidenceSha256, suggestion.EvidenceSha256,
                    StringComparison.OrdinalIgnoreCase))
            {
                nextEntries.Add(current);
                continue;
            }

            var facilityHistory = (current.FacilityReviewHistory ?? []).ToList();
            if (current.FacilityReview is not null)
                facilityHistory.Add(current.FacilityReview);

            var sceneHistory = (current.SceneReviewHistory ?? []).ToList();
            if (current.SceneReview is not null)
                sceneHistory.Add(current.SceneReview);

            var candidates = suggestion.CandidateFacilities ?? [];
            MsfsAirportFacilityReference? selected = null;
            if (suggestion.Status == MsfsAirportMappingStatuses.SuggestedNeedsReview || suggestion.AutoVerified)
            {
                if (candidates.Count != 1)
                    throw new InvalidDataException($"A single-candidate decision for {airport.Id} must contain exactly one unique facility candidate.");
                selected = candidates[0];
                candidates = [];
            }

            if (suggestion.AutoVerified
                && (suggestion.Status != MsfsAirportMappingStatuses.VerifiedMatch
                    || suggestion.AutoVerificationRule != MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique
                    || !MsfsAirportMappingVerificationRules.RequiredChecks.All(
                        check => (suggestion.AutoVerificationChecks ?? []).Contains(check, StringComparer.Ordinal))))
                throw new InvalidDataException($"Automatic verification for {airport.Id} is missing required identity checks.");

            if (suggestion.Status == MsfsAirportMappingStatuses.VerifiedMatch && !suggestion.AutoVerified)
                throw new InvalidDataException($"Verified match for {airport.Id} has no automatic-verification audit.");

            var evidence = new MsfsAirportMappingEvidence
            {
                Source = "MSFS2024_SIMCONNECT",
                InventoryStatus = NormalizeInventoryStatus(import.InventoryStatus),
                FacilityStatus = facilityStatus,
                MatchMethod = suggestion.MatchMethod,
                HumanReviewed = false,
                AutoVerified = suggestion.AutoVerified,
                SourceScanSha256 = suggestion.SourceScanSha256,
                AutoVerificationRule = suggestion.AutoVerificationRule,
                AutoVerificationChecks = (suggestion.AutoVerificationChecks ?? []).ToList(),
                DecisionReason = suggestion.Reason,
                EvidenceSha256 = suggestion.EvidenceSha256,
                FacilityKey = selected is null ? null : MsfsAirportMappingLedgerValidator.FacilityKey(selected),
                InventoryRecordCount = import.InventoryRecords.Count,
                FacilityRecordCount = import.FacilityRecords.Count
            };

            nextEntries.Add(current with
            {
                MatchStatus = suggestion.Status,
                Facility = selected,
                CandidateFacilities = candidates.ToList(),
                FacilityVerificationStatus = suggestion.AutoVerified
                    ? MsfsAirportFacilityVerificationStatuses.Verified
                    : MsfsAirportFacilityVerificationStatuses.NotReviewed,
                FacilityReview = null,
                FacilityReviewHistory = facilityHistory,
                SceneStatus = "not-verified",
                SceneReview = null,
                SceneReviewHistory = sceneHistory,
                Geometry = selected is null ? new MsfsAirportGeometryCapability() : MsfsAirportGeometryCapability.FromFacility(selected),
                Evidence = evidence
            });
        }

        var updated = MsfsAirportMappingLedgerFactory.Recalculate(ledger with
        {
            SchemaVersion = 2,
            LedgerVersion = "0.2.0",
            AirportMappings = nextEntries
        });
        EnsureValidLedger(catalog, updated);
        return updated;
    }

    public MsfsAirportMappingLedger ReviewFacilityMatch(
        AirportCatalog catalog,
        MsfsAirportMappingLedger ledger,
        string airportRecordId,
        string decision,
        string reviewerId,
        DateTimeOffset reviewedAtUtc,
        string expectedEvidenceSha256,
        string? selectedFacilityKey = null,
        string? note = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(ledger);
        EnsureValidLedger(catalog, ledger);
        ArgumentException.ThrowIfNullOrWhiteSpace(airportRecordId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reviewerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedEvidenceSha256);

        if (reviewedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Review timestamp must be UTC (offset +00:00).", nameof(reviewedAtUtc));
        if (!MsfsAirportMappingEvidenceDigest.IsValid(expectedEvidenceSha256))
            throw new ArgumentException("A 64-character SHA-256 evidence digest is required.", nameof(expectedEvidenceSha256));

        var normalizedDecision = decision?.Trim().ToLowerInvariant();
        if (normalizedDecision is not ("approved" or "rejected"))
            throw new ArgumentException("Facility review decision must be 'approved' or 'rejected'.", nameof(decision));

        var index = ledger.AirportMappings.FindIndex(item => item.AirportRecordId == airportRecordId);
        if (index < 0)
            throw new KeyNotFoundException($"Airport record {airportRecordId} does not exist in the mapping ledger.");

        var entry = ledger.AirportMappings[index];
        var isAutomaticallyVerified = entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
            && entry.Evidence?.AutoVerified == true;
        if (entry.MatchStatus is not (MsfsAirportMappingStatuses.SuggestedNeedsReview or MsfsAirportMappingStatuses.Ambiguous)
            && !isAutomaticallyVerified)
            throw new InvalidOperationException($"Airport {airportRecordId} has no reviewable facility candidate.");

        var evidence = entry.Evidence
            ?? throw new InvalidOperationException($"Airport {airportRecordId} has no source evidence.");
        if (!string.Equals(evidence.EvidenceSha256, expectedEvidenceSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The evidence digest is stale. Re-import the current MSFS facility scan before reviewing.");

        var candidates = entry.Facility is not null
            ? new List<MsfsAirportFacilityReference> { entry.Facility }
            : (entry.CandidateFacilities ?? []).ToList();
        if (candidates.Count == 0)
            throw new InvalidOperationException("There are no facility candidates to review.");

        MsfsAirportFacilityReference? selected = null;
        if (!string.IsNullOrWhiteSpace(selectedFacilityKey))
        {
            selected = candidates.SingleOrDefault(candidate =>
                string.Equals(MsfsAirportMappingLedgerValidator.FacilityKey(candidate),
                    selectedFacilityKey.Trim(), StringComparison.OrdinalIgnoreCase));
            if (selected is null)
                throw new InvalidOperationException("The selected facility key is not one of this airport's recorded candidates.");
        }
        else if (normalizedDecision == "approved" && candidates.Count == 1)
        {
            selected = candidates[0];
        }

        if (normalizedDecision == "approved")
        {
            if (selected is null)
                throw new InvalidOperationException("An ambiguous candidate set requires an explicit selected facility key.");

            var selectedKey = MsfsAirportMappingLedgerValidator.FacilityKey(selected);
            var alreadySelected = ledger.AirportMappings.Any(other =>
                other.AirportRecordId != airportRecordId
                && other.Facility is not null
                && string.Equals(MsfsAirportMappingLedgerValidator.FacilityKey(other.Facility),
                    selectedKey, StringComparison.OrdinalIgnoreCase));
            if (alreadySelected)
                throw new InvalidOperationException($"MSFS facility {selectedKey} is already selected for another airport identity.");
        }

        var review = new MsfsAirportFacilityReview
        {
            ReviewerId = reviewerId.Trim(),
            ReviewedAtUtc = reviewedAtUtc,
            Decision = normalizedDecision!,
            EvidenceSha256 = evidence.EvidenceSha256,
            SelectedFacilityKey = selected is null ? null : MsfsAirportMappingLedgerValidator.FacilityKey(selected),
            FacilitySnapshot = selected,
            CandidateFacilitiesSnapshot = candidates,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        };

        var updatedEntry = normalizedDecision == "approved"
            ? entry with
            {
                MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch,
                Facility = selected,
                CandidateFacilities = [],
                FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.Verified,
                FacilityReview = review,
                Evidence = evidence with
                {
                    HumanReviewed = true,
                    AutoVerified = false,
                    AutoVerificationRule = string.Empty,
                    AutoVerificationChecks = [],
                    DecisionReason = "HUMAN_REVIEW_APPROVED",
                    MatchMethod = "manual-review",
                    FacilityKey = MsfsAirportMappingLedgerValidator.FacilityKey(selected!)
                },
                Geometry = MsfsAirportGeometryCapability.FromFacility(selected!)
            }
            : entry with
            {
                MatchStatus = MsfsAirportMappingStatuses.CandidateRejected,
                Geometry = new MsfsAirportGeometryCapability(),
                SceneStatus = "not-verified",
                SceneReviewHistory = entry.SceneReview is null
                    ? entry.SceneReviewHistory ?? []
                    : [.. (entry.SceneReviewHistory ?? []), entry.SceneReview],
                SceneReview = null,
                Facility = null,
                CandidateFacilities = candidates,
                FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.Rejected,
                FacilityReview = review,
                Evidence = evidence with
                {
                    HumanReviewed = true,
                    AutoVerified = false,
                    AutoVerificationRule = string.Empty,
                    AutoVerificationChecks = [],
                    FacilityKey = null,
                    DecisionReason = "HUMAN_REVIEW_REJECTED",
                    MatchMethod = "manual-review"
                }
            };

        var entries = ledger.AirportMappings.ToList();
        entries[index] = updatedEntry;
        var updated = MsfsAirportMappingLedgerFactory.Recalculate(ledger with { AirportMappings = entries });
        EnsureValidLedger(catalog, updated);
        return updated;
    }

    public MsfsAirportMappingLedger ReviewFacilityMatchFromCompleteScan(
        AirportCatalog catalog,
        MsfsAirportMappingLedger ledger,
        MsfsAirportFacilityImportResult import,
        string airportRecordId,
        string decision,
        string reviewerId,
        DateTimeOffset reviewedAtUtc,
        string selectedFacilityKey,
        string? note = null)
    {
        ArgumentNullException.ThrowIfNull(import);
        EnsureValidLedger(catalog, ledger);
        if (!import.HasCompleteFacilityScan)
            throw new InvalidOperationException("从全量扫描中人工选择设施要求完整的全球机场设施扫描。");

        var airport = catalog.AirportRecords.SingleOrDefault(record => record.Id == airportRecordId)
            ?? throw new ArgumentException($"Unknown airport record: {airportRecordId}", nameof(airportRecordId));
        var entry = ledger.AirportMappings.SingleOrDefault(item => item.AirportRecordId == airportRecordId)
            ?? throw new InvalidOperationException($"Mapping entry not found: {airportRecordId}");
        if (entry.MatchStatus != MsfsAirportMappingStatuses.NoExactNameCandidate)
            throw new InvalidOperationException("仅当机场没有精确名称候选时，才可从完整扫描中添加人工候选；已有候选请使用常规 review-facility。");

        var currentEvidenceSha256 = MsfsAirportMappingEvidenceDigest.Compute(import, airport);
        if (!string.Equals(entry.Evidence?.EvidenceSha256, currentEvidenceSha256, StringComparison.Ordinal))
            throw new InvalidOperationException("完整扫描证据与当前账本不一致；请先重新导入扫描结果，再进行人工选择。");

        var selectedMatches = import.FacilityRecords
            .Select(AirportFacilityMatchPlanner.ToReference)
            .Where(facility => string.Equals(
                MsfsAirportMappingLedgerValidator.FacilityKey(facility),
                selectedFacilityKey,
                StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (selectedMatches.Count != 1)
            throw new InvalidOperationException("所选 ICAO|REGION 在完整扫描中不存在或不唯一。");

        var selectedFacility = selectedMatches[0];
        var candidateEntry = entry with
        {
            MatchStatus = MsfsAirportMappingStatuses.Ambiguous,
            CandidateFacilities = [selectedFacility],
            Evidence = entry.Evidence! with
            {
                DecisionReason = "MANUAL_FACILITY_CANDIDATE_ADDED_FROM_COMPLETE_SCAN; REVIEW_REQUIRED",
                MatchMethod = "manual-review-candidate",
                AutoVerified = false,
                AutoVerificationRule = string.Empty,
                AutoVerificationChecks = []
            }
        };
        var candidateEntries = ledger.AirportMappings
            .Select(item => item.AirportRecordId == airportRecordId ? candidateEntry : item)
            .ToList();
        var candidateLedger = MsfsAirportMappingLedgerFactory.Recalculate(
            ledger with { AirportMappings = candidateEntries });

        var auditNote = string.IsNullOrWhiteSpace(note)
            ? "MANUAL_CANDIDATE_SELECTED_FROM_COMPLETE_SCAN"
            : $"MANUAL_CANDIDATE_SELECTED_FROM_COMPLETE_SCAN; {note}";
        return ReviewFacilityMatch(
            catalog,
            candidateLedger,
            airportRecordId,
            decision,
            reviewerId,
            reviewedAtUtc,
            currentEvidenceSha256,
            selectedFacilityKey,
            auditNote);
    }

    public MsfsAirportMappingLedger ReviewScene(
        AirportCatalog catalog,
        MsfsAirportMappingLedger ledger,
        string airportRecordId,
        string sceneStatus,
        string reviewerId,
        DateTimeOffset reviewedAtUtc,
        string evidenceReference,
        string evidenceSha256,
        string? sceneryPackageId = null,
        string? note = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(ledger);
        EnsureValidLedger(catalog, ledger);
        ArgumentException.ThrowIfNullOrWhiteSpace(airportRecordId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reviewerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(evidenceReference);
        ArgumentException.ThrowIfNullOrWhiteSpace(evidenceSha256);

        if (reviewedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Scene review timestamp must be UTC (offset +00:00).", nameof(reviewedAtUtc));
        if (!MsfsAirportMappingEvidenceDigest.IsValid(evidenceSha256))
            throw new ArgumentException("A 64-character SHA-256 scene evidence digest is required.", nameof(evidenceSha256));

        var normalizedStatus = sceneStatus?.Trim();
        if (normalizedStatus is null || !SceneStatuses.Contains(normalizedStatus))
            throw new ArgumentException("A supported scene status other than 'not-verified' is required.", nameof(sceneStatus));
        if (normalizedStatus is "default-scenery-verified" or "third-party-scenery-verified"
            && string.IsNullOrWhiteSpace(sceneryPackageId))
            throw new ArgumentException("Verified visual scenery requires an identified scenery package.", nameof(sceneryPackageId));

        var index = ledger.AirportMappings.FindIndex(item => item.AirportRecordId == airportRecordId);
        if (index < 0)
            throw new KeyNotFoundException($"Airport record {airportRecordId} does not exist in the mapping ledger.");

        var entry = ledger.AirportMappings[index];
        if (entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch
            || entry.FacilityVerificationStatus != MsfsAirportFacilityVerificationStatuses.Verified
            || entry.Facility is null)
            throw new InvalidOperationException("Visual-scene review requires a separately verified airport-facility identity.");

        var sceneReview = new MsfsAirportSceneReview
        {
            ReviewerId = reviewerId.Trim(),
            ReviewedAtUtc = reviewedAtUtc,
            SceneStatus = normalizedStatus,
            FacilityKey = MsfsAirportMappingLedgerValidator.FacilityKey(entry.Facility),
            EvidenceReference = evidenceReference.Trim(),
            EvidenceSha256 = evidenceSha256.ToUpperInvariant(),
            SceneryPackageId = string.IsNullOrWhiteSpace(sceneryPackageId) ? null : sceneryPackageId.Trim(),
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        };

        var history = (entry.SceneReviewHistory ?? []).ToList();
        if (entry.SceneReview is not null)
            history.Add(entry.SceneReview);

        var entries = ledger.AirportMappings.ToList();
        entries[index] = entry with
        {
            SceneStatus = normalizedStatus,
            SceneReview = sceneReview,
            SceneReviewHistory = history
        };

        var updated = ledger with { AirportMappings = entries };
        EnsureValidLedger(catalog, updated);
        return updated;
    }

    private static string NormalizeInventoryStatus(string? status) =>
        status is "complete" or "partial" or "unavailable" ? status : "unavailable";

    private static void EnsureValidLedger(AirportCatalog catalog, MsfsAirportMappingLedger ledger)
    {
        var issues = MsfsAirportMappingLedgerValidator.Validate(ledger, catalog);
        if (issues.Count != 0)
            throw new InvalidDataException("MSFS airport mapping ledger validation failed: " + string.Join(", ", issues));
    }
}
