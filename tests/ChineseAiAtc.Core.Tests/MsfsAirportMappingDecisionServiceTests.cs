using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MsfsAirportMappingDecisionServiceTests
{
    private static readonly DateTimeOffset ReviewTime =
        new(2026, 12, 16, 1, 2, 3, TimeSpan.Zero);

    private static AirportCatalog Catalog(params string[] names) => new()
    {
        AirportRecords = names.Select((name, index) => new AirportCatalogRecord
        {
            Id = $"CN-APT-{index + 1:0000}",
            AirportName = name
        }).ToList()
    };

    private static MsfsAirportFacilityRecord Facility(string icao, string region, string name) => new()
    {
        Icao = icao, ReportedIcao = icao, Region = region, AirportName = name,
        CityState = "测试城市", Country = "测试国家", Latitude = 30.1, Longitude = 110.2,
        ElevationM = 80, Runways = 1, TaxiPoints = 2, TaxiPaths = 1,
        ParkingSpots = 1, TaxiNames = 1, Jetways = 0, Starts = 1, Approaches = 0
    };

    private static MsfsAirportFacilityImportResult Import(
        IEnumerable<MsfsAirportFacilityRecord> sourceFacilities,
        string digest = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")
    {
        var facilities = sourceFacilities.ToList();
        return new MsfsAirportFacilityImportResult
        {
            InventoryStatus = "complete",
            InventoryReportedRows = facilities.Count,
            InventoryValidRows = facilities.Count,
            InventoryInvalidRows = 0,
            InventoryRejectedPackets = 0,
            InventoryRecords = facilities.Select((facility, index) => new MsfsAirportInventoryRecord
            {
                Icao = facility.Icao, Region = facility.Region,
                Latitude = facility.Latitude, Longitude = facility.Longitude,
                ElevationM = facility.ElevationM, PacketIndex = 0, RowIndex = index
            }).ToList(),
            FacilityRecords = facilities,
            FacilityResults = facilities.Select(facility => new MsfsAirportFacilityResult
            {
                Icao = facility.Icao, Region = facility.Region,
                Status = "complete", Reason = "test-complete"
            }).ToList(),
            Issues = [],
            SourceSha256 = digest
        };
    }

    private static MsfsAirportMappingLedger EmptyLedger(AirportCatalog catalog) =>
        MsfsAirportMappingLedgerFactory.CreateEmpty(catalog);

    private static MsfsAirportMappingLedger Apply(
        AirportCatalog catalog,
        MsfsAirportFacilityImportResult import) =>
        new MsfsAirportMappingDecisionService().ApplyImport(catalog, EmptyLedger(catalog), import);

    private static string EvidenceHash(MsfsAirportMappingEntry entry) =>
        entry.Evidence?.EvidenceSha256 ?? throw new InvalidOperationException("Expected mapping evidence.");


    [TestMethod]
    public void ApplyImport_AutoVerifiesOnlyUniqueExactChineseIdentityWithCompleteIcaoRegionEvidence()
    {
        var catalog = Catalog("测试机场");
        var import = Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "China" }]);

        var ledger = Apply(catalog, import);
        var entry = ledger.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, entry.MatchStatus);
        Assert.AreEqual(MsfsAirportFacilityVerificationStatuses.Verified, entry.FacilityVerificationStatus);
        Assert.AreEqual("ZBAA", entry.Facility?.Icao);
        Assert.IsNull(entry.FacilityReview);
        Assert.IsTrue(entry.Evidence?.AutoVerified == true);
        Assert.IsFalse(entry.Evidence?.HumanReviewed == true);
        Assert.AreEqual(MsfsAirportMappingVerificationRules.ExactNameChinaCountryIcaoRegionUnique,
            entry.Evidence?.AutoVerificationRule);
        Assert.IsTrue(MsfsAirportMappingEvidenceDigest.IsValid(entry.Evidence?.SourceScanSha256));
        CollectionAssert.IsSubsetOf(
            MsfsAirportMappingVerificationRules.RequiredChecks.ToList(),
            entry.Evidence?.AutoVerificationChecks.ToList());
        Assert.AreEqual(1, ledger.VerifiedMatchCount);
        Assert.AreEqual(0, ledger.SuggestedMatchCount);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(ledger, catalog).Count);
    }

    [TestMethod]
    public void ApplyImport_DoesNotAutoVerifyWhenCountryIsUnknown()
    {
        var catalog = Catalog("测试机场");
        var import = Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "测试国家" }]);

        var ledger = Apply(catalog, import);
        var entry = ledger.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.SuggestedNeedsReview, entry.MatchStatus);
        Assert.IsFalse(entry.Evidence?.AutoVerified == true);
        Assert.IsTrue(entry.Evidence?.DecisionReason.Contains("COUNTRY_NOT_CONFIRMED", StringComparison.Ordinal) == true);
    }

    [TestMethod]
    public void ApplyImport_FlagsKnownForeignCountryAsIdentityConflict()
    {
        var catalog = Catalog("测试机场");
        var import = Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "United States" }]);

        var entry = Apply(catalog, import).AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.Ambiguous, entry.MatchStatus);
        Assert.IsNull(entry.Facility);
        Assert.AreEqual(1, entry.CandidateFacilities.Count);
        Assert.IsFalse(entry.Evidence?.AutoVerified == true);
        Assert.AreEqual("EXACT_NAME_CANDIDATE_COUNTRY_CONFLICT", entry.Evidence?.DecisionReason);
    }

    [TestMethod]
    public void ApplyImport_UsesIcaoRegionCodeInsteadOfCountryCode()
    {
        var catalog = Catalog("测试机场");
        var import = Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "China" }]);

        var entry = Apply(catalog, import).AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, entry.MatchStatus);
        Assert.AreEqual("ZB", entry.Facility?.Region);
        Assert.IsTrue(entry.Evidence?.AutoVerified == true);
    }

    [TestMethod]
    public void ApplyImport_DoesNotAutoVerifyWhenCatalogueSimulatorIdentConflicts()
    {
        var catalog = Catalog("测试机场") with
        {
            AirportRecords = [new AirportCatalogRecord
            {
                Id = "CN-APT-0001",
                AirportName = "测试机场",
                SimulatorAirportIdent = "ZOTHER"
            }]
        };
        var import = Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "China" }]);

        var entry = Apply(catalog, import).AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.Ambiguous, entry.MatchStatus);
        Assert.IsNull(entry.Facility);
        Assert.AreEqual("CATALOGUE_SIMULATOR_IDENT_CONFLICTS_WITH_EXACT_NAME_CANDIDATE",
            entry.Evidence?.DecisionReason);
    }

    [TestMethod]
    public void ApplyImport_RequiresIcaoRegionWhenCountryIsChina()
    {
        var catalog = Catalog("测试机场");
        var import = Import([Facility("ZBAA", "", "测试机场") with { Country = "China" }]);

        var entry = Apply(catalog, import).AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.SuggestedNeedsReview, entry.MatchStatus);
        Assert.IsFalse(entry.Evidence?.AutoVerified == true);
        Assert.AreEqual("EXACT_NAME_CANDIDATE_ICAO_REGION_NOT_CONFIRMED; REVIEW_REQUIRED",
            entry.Evidence?.DecisionReason);
    }


    [TestMethod]
    public void ApplyImport_DoesNotAutoVerifyWhenIcaoRegionCodeIsMalformed()
    {
        var catalog = Catalog("测试机场");
        var import = Import([Facility("ZBAA", "Z?", "测试机场") with { Country = "China" }]);

        var entry = Apply(catalog, import).AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.SuggestedNeedsReview, entry.MatchStatus);
        Assert.IsFalse(entry.Evidence?.AutoVerified == true);
        Assert.AreEqual("EXACT_NAME_CANDIDATE_ICAO_REGION_NOT_CONFIRMED; REVIEW_REQUIRED",
            entry.Evidence?.DecisionReason);
    }


    [TestMethod]
    public void ApplyImport_DoesNotTreatCountryCodeAsIcaoRegion()
    {
        var catalog = Catalog("测试机场");
        var import = Import([Facility("ZBAA", "CN", "测试机场") with { Country = "China" }]);

        var entry = Apply(catalog, import).AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.SuggestedNeedsReview, entry.MatchStatus);
        Assert.IsFalse(entry.Evidence?.AutoVerified == true);
        Assert.AreEqual("EXACT_NAME_CANDIDATE_ICAO_REGION_NOT_CONFIRMED; REVIEW_REQUIRED",
            entry.Evidence?.DecisionReason);
    }

    [TestMethod]
    public void ReapplyingIdenticalEvidencePreservesAutomaticVerification()
    {
        var catalog = Catalog("测试机场");
        var service = new MsfsAirportMappingDecisionService();
        var import = Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "China" }]);
        var ledger = service.ApplyImport(catalog, EmptyLedger(catalog), import);

        var reapplied = service.ApplyImport(catalog, ledger, import);
        var entry = reapplied.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, entry.MatchStatus);
        Assert.IsTrue(entry.Evidence?.AutoVerified == true);
        Assert.IsNull(entry.FacilityReview);
        Assert.AreEqual(0, entry.FacilityReviewHistory.Count);
    }

    [TestMethod]
    public void RejectingVerifiedFacility_ArchivesSceneAndClearsCurrentCapabilities()
    {
        var catalog = Catalog("测试机场");
        var service = new MsfsAirportMappingDecisionService();
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "China", Aprons = 2 }]));
        var entry = ledger.AirportMappings.Single();
        var withScene = service.ReviewScene(catalog, ledger, entry.AirportRecordId,
            "default-scenery-verified", "scene-reviewer", ReviewTime,
            "evidence://scene/test", new string('D', 64), "test-package");
        var rejected = service.ReviewFacilityMatch(catalog, withScene, entry.AirportRecordId,
            "rejected", "reviewer", ReviewTime.AddMinutes(1), EvidenceHash(entry));
        var row = rejected.AirportMappings.Single();
        Assert.AreEqual(new MsfsAirportGeometryCapability(), row.Geometry);
        Assert.IsNull(row.Evidence?.FacilityKey);
        Assert.AreEqual("not-verified", row.SceneStatus);
        Assert.IsNull(row.SceneReview);
        Assert.AreEqual("test-package", row.SceneReviewHistory.Single().SceneryPackageId);
        Assert.AreEqual(2, row.FacilityReview!.CandidateFacilitiesSnapshot.Single().Aprons!.Value);
        var report = new AirportMappingCoverageReportBuilder().Build(catalog, rejected);
        Assert.AreEqual(0, report.Geometry.Aprons.RecordsPresent);
        Assert.AreEqual(0, report.VisualSceneryVerifiedCount);
        Assert.AreEqual(1, report.RejectedCount);
    }

    [TestMethod]
    public void ManualApproval_PreservesIndependentApronCount()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场") with { Aprons = 2, ParkingSpots = 0 }]));
        var entry = ledger.AirportMappings.Single();
        Assert.AreEqual(0, new AirportMappingCoverageReportBuilder().Build(catalog, ledger).Geometry.Aprons.RecordsPresent);
        var approved = new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
            catalog, ledger, entry.AirportRecordId, "approved", "reviewer", ReviewTime, EvidenceHash(entry));
        var row = approved.AirportMappings.Single();
        Assert.AreEqual("records-present", row.Geometry.Aprons);
        Assert.AreEqual("no-records", row.Geometry.Parking);
        Assert.AreEqual(2, row.FacilityReview!.FacilitySnapshot!.Aprons!.Value);
    }

    [TestMethod]
    public void LedgerValidator_RejectsUnsupportedGeometryClaims()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "China" }]));
        var entry = ledger.AirportMappings.Single();
        foreach (var geometry in new[] {
            entry.Geometry with { Aprons = "records-present" },
            entry.Geometry with { Parking = "no-records" },
            entry.Geometry with { Jetways = "records-present" },
            entry.Geometry with { TaxiwayNetwork = "partial" },
            entry.Geometry with { Runways = "unknown" }
        })
        {
            var altered = ledger with { AirportMappings = [entry with { Geometry = geometry }] };
            Assert.ThrowsException<InvalidDataException>(() => new AirportMappingCoverageReportBuilder().Build(catalog, altered));
        }
    }

    [TestMethod]
    public void FacilityReview_CanOverrideAnAutomaticMatchWithAnAuditedRejection()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "China" }]));
        var entry = ledger.AirportMappings.Single();

        var rejected = new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
            catalog, ledger, entry.AirportRecordId, "rejected", "reviewer-override", ReviewTime,
            EvidenceHash(entry), note: "确认该设施并非目录中的机场");
        var result = rejected.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.CandidateRejected, result.MatchStatus);
        Assert.IsFalse(result.Evidence?.AutoVerified == true);
        Assert.IsTrue(result.Evidence?.HumanReviewed == true);
        Assert.AreEqual("reviewer-override", result.FacilityReview?.ReviewerId);
        Assert.AreEqual(1, rejected.RejectedCandidateCount);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(rejected, catalog).Count);
    }


    [TestMethod]
    public void ApplyImport_RecordsCatalogueSimulatorIdentAsAnAdditionalAutomaticCheck()
    {
        var catalog = Catalog("测试机场") with
        {
            AirportRecords = [new AirportCatalogRecord
            {
                Id = "CN-APT-0001",
                AirportName = "测试机场",
                SimulatorAirportIdent = "ZBAA"
            }]
        };
        var import = Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "China" }]);

        var entry = Apply(catalog, import).AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, entry.MatchStatus);
        CollectionAssert.Contains(entry.Evidence!.AutoVerificationChecks,
            "catalogue-simulator-ident-matches");
    }

    [TestMethod]
    public void LedgerValidator_RejectsAutomaticMatchWhenSelectedIdentityEvidenceIsAltered()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场") with { Country = "China" }]));
        var entries = ledger.AirportMappings.ToList();
        entries[0] = entries[0] with
        {
            Facility = entries[0].Facility! with { Country = "United States" }
        };
        var tampered = MsfsAirportMappingLedgerFactory.Recalculate(ledger with { AirportMappings = entries });

        var issues = MsfsAirportMappingLedgerValidator.Validate(tampered, catalog);

        Assert.IsTrue(issues.Any(issue => issue.StartsWith(
            "INVALID_AUTOMATIC_VERIFICATION_AUDIT", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ApplyImport_PersistsExactNameSuggestionAndRecalculatesCoverage()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场")]));
        var entry = ledger.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.SuggestedNeedsReview, entry.MatchStatus);
        Assert.AreEqual("ZBAA", entry.Facility?.Icao);
        Assert.AreEqual(MsfsAirportFacilityVerificationStatuses.NotReviewed, entry.FacilityVerificationStatus);
        Assert.AreEqual("not-verified", entry.SceneStatus);
        Assert.IsNull(entry.SceneReview);
        Assert.IsTrue(MsfsAirportMappingEvidenceDigest.IsValid(EvidenceHash(entry)));
        Assert.AreEqual(1, ledger.SuggestedMatchCount);
        Assert.AreEqual(0, ledger.VerifiedMatchCount);
        Assert.AreEqual("mapping-review-required", ledger.Status);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(ledger, catalog).Count);
    }

    [TestMethod]
    public void ApplyImport_IncompleteScanLeavesAirportPendingAndNeverCreatesNegativeMatch()
    {
        var catalog = Catalog("测试机场");
        var import = Import([Facility("ZBAA", "ZB", "另一个机场")]) with { InventoryStatus = "partial" };
        var ledger = Apply(catalog, import);

        Assert.AreEqual(MsfsAirportMappingStatuses.PendingIncompleteFacilityScan, ledger.AirportMappings.Single().MatchStatus);
        Assert.AreEqual(0, ledger.NoExactNameCandidateCount);
        Assert.AreEqual(1, ledger.PendingMatchCount);
        Assert.AreEqual("mapping-in-progress", ledger.Status);
    }

    [TestMethod]
    public void ApplyImport_UnreadableFacilityNameBlocksAllNameBasedDecisions()
    {
        var ledger = Apply(Catalog("测试机场"), Import([Facility("ZBAA", "ZB", "??????")]));
        Assert.AreEqual(MsfsAirportMappingStatuses.PendingUnreadableFacilityNames, ledger.AirportMappings.Single().MatchStatus);
        Assert.AreEqual(0, ledger.SuggestedMatchCount);
        Assert.AreEqual(0, ledger.NoExactNameCandidateCount);
    }

    [TestMethod]
    public void ApplyImport_AmbiguousFacilitiesAreStoredAsCandidatesWithoutSelectingOne()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([
            Facility("ZAAA", "ZB", "测试机场"), Facility("ZBBB", "ZB", "测试机场")
        ]));
        var entry = ledger.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.Ambiguous, entry.MatchStatus);
        Assert.IsNull(entry.Facility);
        Assert.AreEqual(2, entry.CandidateFacilities.Count);
        Assert.AreEqual(1, ledger.AmbiguousMatchCount);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(ledger, catalog).Count);
    }

    [TestMethod]
    public void ApplyImport_NoExactNameCandidateDoesNotClaimAirportIsAbsentFromMsfs()
    {
        var catalog = Catalog("目标机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "其他机场")]));
        var entry = ledger.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.NoExactNameCandidate, entry.MatchStatus);
        Assert.IsTrue(MsfsAirportMappingEvidenceDigest.IsValid(EvidenceHash(entry)));
        Assert.AreEqual(1, ledger.NoExactNameCandidateCount);
        Assert.AreEqual("mapping-review-required", ledger.Status);
    }


    [TestMethod]
    public void FacilityReview_CanManuallyMapNoExactNameAirportFromCompleteScan()
    {
        var catalog = Catalog("目标机场");
        var import = Import([Facility("ZBAA", "ZB", "Beijing Capital International") with { Country = "China" }]);
        var ledger = Apply(catalog, import);
        Assert.AreEqual(MsfsAirportMappingStatuses.NoExactNameCandidate, ledger.AirportMappings.Single().MatchStatus);

        var reviewed = new MsfsAirportMappingDecisionService().ReviewFacilityMatchFromCompleteScan(
            catalog, ledger, import, "CN-APT-0001", "approved", "reviewer-1",
            ReviewTime, "ZBAA|ZB", "通过外部机场包/模拟器画面人工确认");

        var entry = reviewed.AirportMappings.Single();
        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, entry.MatchStatus);
        Assert.AreEqual(MsfsAirportFacilityVerificationStatuses.Verified, entry.FacilityVerificationStatus);
        Assert.AreEqual("ZBAA", entry.Facility?.Icao);
        Assert.AreEqual("manual-review", entry.Evidence?.MatchMethod);
        Assert.IsTrue(entry.Evidence?.HumanReviewed == true);
        Assert.IsFalse(entry.Evidence?.AutoVerified == true);
        Assert.AreEqual("not-verified", entry.SceneStatus);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(reviewed, catalog).Count);
    }

    [TestMethod]
    public void FacilityReview_ManualMappingFromCompleteScanRejectsChangedEvidence()
    {
        var catalog = Catalog("目标机场");
        var import = Import([Facility("ZBAA", "ZB", "Beijing Capital International") with { Country = "China" }]);
        var ledger = Apply(catalog, import);
        var changedImport = Import(
            [Facility("ZBAA", "ZB", "Beijing Capital International") with { Country = "China", Longitude = 111.3 }],
            "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB");

        Assert.ThrowsException<InvalidOperationException>(() =>
            new MsfsAirportMappingDecisionService().ReviewFacilityMatchFromCompleteScan(
                catalog, ledger, changedImport, "CN-APT-0001", "approved", "reviewer-1",
                ReviewTime, "ZBAA|ZB", "stale scan must fail"));
    }

    [TestMethod]
    public void ApplyImport_DuplicateFacilityKeysInvalidateTheScanInsteadOfBeingDeduplicated()
    {
        var catalog = Catalog("测试机场");
        var duplicate = Facility("ZBAA", "ZB", "测试机场");
        var import = Import([duplicate, duplicate]);
        Assert.IsFalse(import.HasCompleteFacilityScan);

        var ledger = Apply(catalog, import);
        Assert.AreEqual(MsfsAirportMappingStatuses.PendingIncompleteFacilityScan, ledger.AirportMappings.Single().MatchStatus);
        Assert.AreEqual(0, ledger.SuggestedMatchCount);
    }

    [TestMethod]
    public void FacilityReview_ApprovalRequiresReviewerAndKeepsSceneUnverified()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场")]));
        var entry = ledger.AirportMappings.Single();

        var reviewed = new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
            catalog, ledger, entry.AirportRecordId, "approved", "reviewer-01", ReviewTime, EvidenceHash(entry));
        var result = reviewed.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, result.MatchStatus);
        Assert.AreEqual(MsfsAirportFacilityVerificationStatuses.Verified, result.FacilityVerificationStatus);
        Assert.AreEqual("reviewer-01", result.FacilityReview?.ReviewerId);
        Assert.AreEqual(ReviewTime, result.FacilityReview?.ReviewedAtUtc);
        Assert.AreEqual("approved", result.FacilityReview?.Decision);
        Assert.IsTrue(result.Evidence?.HumanReviewed == true);
        Assert.AreEqual("not-verified", result.SceneStatus);
        Assert.IsNull(result.SceneReview);
        Assert.AreEqual(1, reviewed.VerifiedMatchCount);
        Assert.AreEqual(0, reviewed.PendingMatchCount);
        Assert.AreEqual("complete", reviewed.Status);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(reviewed, catalog).Count);
    }

    [TestMethod]
    public void FacilityReview_RejectionIsAuditedAndDoesNotStoreRejectedFacilityAsSelected()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场")]));
        var entry = ledger.AirportMappings.Single();

        var reviewed = new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
            catalog, ledger, entry.AirportRecordId, "rejected", "reviewer-02", ReviewTime,
            EvidenceHash(entry), note: "名称不能证明是同一机场");
        var result = reviewed.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.CandidateRejected, result.MatchStatus);
        Assert.AreEqual(MsfsAirportFacilityVerificationStatuses.Rejected, result.FacilityVerificationStatus);
        Assert.IsNull(result.Facility);
        Assert.AreEqual(1, result.CandidateFacilities.Count);
        Assert.AreEqual("rejected", result.FacilityReview?.Decision);
        Assert.AreEqual("reviewer-02", result.FacilityReview?.ReviewerId);
        Assert.IsTrue(result.Evidence?.HumanReviewed == true);
        Assert.AreEqual(1, reviewed.RejectedCandidateCount);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(reviewed, catalog).Count);
    }

    [TestMethod]
    public void FacilityReview_RejectsStaleEvidenceDigest()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场")]));
        var entry = ledger.AirportMappings.Single();

        Assert.ThrowsException<InvalidOperationException>(() =>
            new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
                catalog, ledger, entry.AirportRecordId, "approved", "reviewer", ReviewTime, new string('B', 64)));
    }

    [TestMethod]
    public void FacilityReview_AmbiguousCandidateRequiresExplicitFacilitySelection()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([
            Facility("ZAAA", "ZB", "测试机场"), Facility("ZBBB", "ZB", "测试机场")
        ]));
        var entry = ledger.AirportMappings.Single();

        Assert.ThrowsException<InvalidOperationException>(() =>
            new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
                catalog, ledger, entry.AirportRecordId, "approved", "reviewer", ReviewTime, EvidenceHash(entry)));

        var selected = entry.CandidateFacilities.Single(item => item.Icao == "ZBBB");
        var reviewed = new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
            catalog, ledger, entry.AirportRecordId, "approved", "reviewer", ReviewTime,
            EvidenceHash(entry), MsfsAirportMappingLedgerValidator.FacilityKey(selected));
        Assert.AreEqual("ZBBB", reviewed.AirportMappings.Single().Facility?.Icao);
    }

    [TestMethod]
    public void FacilityReview_RejectsNonUtcReviewTimestamp()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场")]));
        var entry = ledger.AirportMappings.Single();
        var localOffset = new DateTimeOffset(2026, 12, 16, 9, 2, 3, TimeSpan.FromHours(8));

        Assert.ThrowsException<ArgumentException>(() =>
            new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
                catalog, ledger, entry.AirportRecordId, "approved", "reviewer", localOffset, EvidenceHash(entry)));
    }

    [TestMethod]
    public void SceneReview_CannotRunBeforeFacilityIdentityIsVerified()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场")]));

        Assert.ThrowsException<InvalidOperationException>(() =>
            new MsfsAirportMappingDecisionService().ReviewScene(
                catalog, ledger, "CN-APT-0001", "default-scenery-verified", "reviewer",
                ReviewTime, "evidence://scene/1", new string('C', 64), "default-package"));
    }

    [TestMethod]
    public void SceneReview_RequiresPackageIdentityForVerifiedVisualScenery()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场")]));
        var entry = ledger.AirportMappings.Single();
        ledger = new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
            catalog, ledger, entry.AirportRecordId, "approved", "facility-reviewer", ReviewTime, EvidenceHash(entry));

        Assert.ThrowsException<ArgumentException>(() =>
            new MsfsAirportMappingDecisionService().ReviewScene(
                catalog, ledger, entry.AirportRecordId, "default-scenery-verified", "scene-reviewer",
                ReviewTime, "evidence://scene/1", new string('C', 64)));
    }

    [TestMethod]
    public void SceneReview_IsIndependentFromFacilityReviewAndHasItsOwnEvidence()
    {
        var catalog = Catalog("测试机场");
        var ledger = Apply(catalog, Import([Facility("ZBAA", "ZB", "测试机场")]));
        var entry = ledger.AirportMappings.Single();
        ledger = new MsfsAirportMappingDecisionService().ReviewFacilityMatch(
            catalog, ledger, entry.AirportRecordId, "approved", "facility-reviewer", ReviewTime, EvidenceHash(entry));

        var sceneReviewed = new MsfsAirportMappingDecisionService().ReviewScene(
            catalog, ledger, entry.AirportRecordId, "third-party-scenery-verified", "scene-reviewer",
            ReviewTime, "evidence://scenery/screenshot-001", new string('C', 64), "community-airport-package-1");
        var result = sceneReviewed.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, result.MatchStatus);
        Assert.AreEqual(MsfsAirportFacilityVerificationStatuses.Verified, result.FacilityVerificationStatus);
        Assert.AreEqual("third-party-scenery-verified", result.SceneStatus);
        Assert.AreEqual("scene-reviewer", result.SceneReview?.ReviewerId);
        Assert.AreEqual("community-airport-package-1", result.SceneReview?.SceneryPackageId);
        Assert.AreEqual(EvidenceHash(entry), result.FacilityReview?.EvidenceSha256);
        Assert.AreEqual(new string('C', 64), result.SceneReview?.EvidenceSha256);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(sceneReviewed, catalog).Count);
    }

    [TestMethod]
    public void ReimportWithChangedEvidencePreservesAuditHistoryAndResetsBothVerificationLayers()
    {
        var catalog = Catalog("测试机场");
        var service = new MsfsAirportMappingDecisionService();
        var ledger = service.ApplyImport(catalog, EmptyLedger(catalog),
            Import([Facility("ZBAA", "ZB", "测试机场")], new string('A', 64)));
        var entry = ledger.AirportMappings.Single();
        ledger = service.ReviewFacilityMatch(catalog, ledger, entry.AirportRecordId,
            "approved", "facility-reviewer", ReviewTime, EvidenceHash(entry));
        ledger = service.ReviewScene(catalog, ledger, entry.AirportRecordId,
            "default-scenery-verified", "scene-reviewer", ReviewTime,
            "evidence://scene/old", new string('D', 64), "default-airport-package");

        var refreshed = service.ApplyImport(catalog, ledger,
            Import([Facility("ZBAA", "ZB", "测试机场")], new string('B', 64)));
        var result = refreshed.AirportMappings.Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.SuggestedNeedsReview, result.MatchStatus);
        Assert.AreEqual("not-verified", result.SceneStatus);
        Assert.IsNull(result.SceneReview);
        Assert.IsNull(result.FacilityReview);
        Assert.AreEqual(1, result.FacilityReviewHistory.Count);
        Assert.AreEqual(1, result.SceneReviewHistory.Count);
        Assert.AreEqual("facility-reviewer", result.FacilityReviewHistory[0].ReviewerId);
        Assert.AreEqual("scene-reviewer", result.SceneReviewHistory[0].ReviewerId);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(refreshed, catalog).Count);
    }

    [TestMethod]
    public void ReapplyingIdenticalEvidenceDoesNotEraseHumanReview()
    {
        var catalog = Catalog("测试机场");
        var service = new MsfsAirportMappingDecisionService();
        var import = Import([Facility("ZBAA", "ZB", "测试机场")]);
        var ledger = service.ApplyImport(catalog, EmptyLedger(catalog), import);
        var entry = ledger.AirportMappings.Single();
        ledger = service.ReviewFacilityMatch(catalog, ledger, entry.AirportRecordId,
            "approved", "reviewer", ReviewTime, EvidenceHash(entry));

        var reapplied = service.ApplyImport(catalog, ledger, import);
        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, reapplied.AirportMappings.Single().MatchStatus);
        Assert.AreEqual("reviewer", reapplied.AirportMappings.Single().FacilityReview?.ReviewerId);
        Assert.AreEqual(0, reapplied.AirportMappings.Single().FacilityReviewHistory.Count);
    }

    [TestMethod]
    public void LedgerValidatorRejectsOneFacilitySelectedForTwoAirportIdentities()
    {
        var catalog = Catalog("机场甲", "机场乙");
        var ledger = Apply(catalog, Import([
            Facility("ZAAA", "ZB", "机场甲"), Facility("ZBBB", "ZB", "机场乙")
        ]));
        var entries = ledger.AirportMappings.ToList();
        entries[1] = entries[1] with { Facility = entries[0].Facility };
        var invalid = MsfsAirportMappingLedgerFactory.Recalculate(ledger with { AirportMappings = entries });

        var issues = MsfsAirportMappingLedgerValidator.Validate(invalid, catalog);
        Assert.IsTrue(issues.Any(issue => issue.StartsWith("FACILITY_SELECTED_BY_MULTIPLE_AIRPORTS", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void LedgerJson_MigratesUnreviewedSchemaOneWithoutInventingReviewEvidence()
    {
        var legacy = new MsfsAirportMappingLedger
        {
            SchemaVersion = 1,
            LedgerVersion = "0.1.0",
            AirportCount = 1,
            VerifiedMatchCount = 0,
            PendingMatchCount = 1,
            AirportMappings =
            [
                new MsfsAirportMappingEntry
                {
                    AirportRecordId = "CN-APT-0001",
                    MatchStatus = MsfsAirportMappingStatuses.PendingMsfsData
                }
            ]
        };
        var json = JsonSerializer.Serialize(legacy, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        var migrated = MsfsAirportMappingLedgerJson.Deserialize(json);
        Assert.AreEqual(2, migrated.SchemaVersion);
        Assert.AreEqual("0.2.0", migrated.LedgerVersion);
        Assert.AreEqual(1, migrated.PendingMatchCount);
        Assert.AreEqual(0, migrated.VerifiedMatchCount);
    }

    [TestMethod]
    public void LedgerJson_RefusesLegacyVerifiedRowsWithoutReviewerAudit()
    {
        var legacy = new MsfsAirportMappingLedger
        {
            SchemaVersion = 1,
            LedgerVersion = "0.1.0",
            AirportMappings =
            [
                new MsfsAirportMappingEntry
                {
                    AirportRecordId = "CN-APT-0001",
                    MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch,
                    Facility = new MsfsAirportFacilityReference
                    {
                        Icao = "ZBAA", Region = "ZB", AirportName = "测试机场"
                    },
                    Evidence = new MsfsAirportMappingEvidence { HumanReviewed = true }
                }
            ]
        };
        var json = JsonSerializer.Serialize(legacy, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        Assert.ThrowsException<JsonException>(() => MsfsAirportMappingLedgerJson.Deserialize(json));
    }
}
