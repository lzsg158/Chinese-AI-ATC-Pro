using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MsfsAirportMappingLedgerImportValidatorTests
{
    private static AirportCatalog LoadCatalog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json");
        return AirportCatalogJson.Deserialize(File.ReadAllText(path));
    }

    private static MsfsAirportMappingLedger Empty(AirportCatalog catalog) =>
        MsfsAirportMappingLedgerFactory.CreateEmpty(catalog);

    [TestMethod]
    public void IdenticalEmptyLedger_ImportsCleanly_AndCoverageAgrees()
    {
        var catalog = LoadCatalog();
        var current = Empty(catalog);
        var incoming = Empty(catalog);

        var issues = MsfsAirportMappingLedgerImportValidator.ValidateImport(
            catalog, current, incoming);
        Assert.AreEqual(0, issues.Count, string.Join(", ", issues));
        Assert.AreSame(incoming, MsfsAirportMappingLedgerImportValidator
            .EnsureImportable(catalog, current, incoming));

        // Coverage statistics agree with the ledger counts (270 pending, 0 verified).
        var report = new AirportMappingCoverageReportBuilder().Build(catalog, incoming);
        Assert.AreEqual(270, report.CatalogueAirportCount);
        Assert.AreEqual(incoming.VerifiedMatchCount, report.FacilityVerifiedCount);
        Assert.AreEqual(0, report.FacilityVerifiedCount);
        Assert.AreEqual(incoming.PendingMatchCount, report.PendingCount);
        Assert.AreEqual(270, report.PendingCount);
        Assert.AreEqual(270, report.SceneNotVerifiedCount);
    }

    [TestMethod]
    public void DuplicateUnknownAndMissingRecords_AreRejected()
    {
        var catalog = LoadCatalog();
        var entries = Empty(catalog).AirportMappings.ToList();
        entries[1] = entries[1] with { AirportRecordId = entries[0].AirportRecordId };
        entries[2] = entries[2] with { AirportRecordId = "CN-APT-9999" };
        var incoming = MsfsAirportMappingLedgerFactory.Recalculate(
            Empty(catalog) with { AirportMappings = entries });

        var issues = MsfsAirportMappingLedgerImportValidator.ValidateImport(
            catalog, Empty(catalog), incoming);
        Assert.IsTrue(issues.Any(issue =>
            issue.StartsWith("IMPORT_DUPLICATE_AIRPORT_RECORD:", StringComparison.Ordinal)));
        Assert.IsTrue(issues.Any(issue =>
            issue == "IMPORT_UNKNOWN_AIRPORT_RECORD:CN-APT-9999"));
        Assert.IsTrue(issues.Any(issue =>
            issue.StartsWith("IMPORT_MISSING_AIRPORT_RECORD:", StringComparison.Ordinal)));
        Assert.ThrowsException<InvalidDataException>(() =>
            MsfsAirportMappingLedgerImportValidator.EnsureImportable(
                catalog, Empty(catalog), incoming));
    }

    [TestMethod]
    public void VersionAndIdentityMismatch_AreRejected()
    {
        var catalog = LoadCatalog();
        foreach (var incoming in new[]
        {
            Empty(catalog) with { SchemaVersion = 1 },
            Empty(catalog) with { LedgerVersion = "9.9.9" },
            Empty(catalog) with { LedgerId = "other-ledger" },
            Empty(catalog) with { Simulator = "Other Simulator" },
            Empty(catalog) with { MappingPolicy = "guess-freely" }
        })
        {
            var issues = MsfsAirportMappingLedgerImportValidator.ValidateImport(
                catalog, Empty(catalog), incoming);
            Assert.IsTrue(issues.Count > 0);
            Assert.ThrowsException<InvalidDataException>(() =>
                MsfsAirportMappingLedgerImportValidator.EnsureImportable(
                    catalog, Empty(catalog), incoming));
        }
    }

    [TestMethod]
    public void InvalidStatusAndMissingEvidence_AreRejected()
    {
        var catalog = LoadCatalog();
        var entries = Empty(catalog).AirportMappings.ToList();
        entries[0] = entries[0] with { MatchStatus = "probably-fine" };
        entries[1] = entries[1] with
        {
            MatchStatus = MsfsAirportMappingStatuses.SuggestedNeedsReview,
            Evidence = null
        };
        var incoming = MsfsAirportMappingLedgerFactory.Recalculate(
            Empty(catalog) with { AirportMappings = entries });

        var issues = MsfsAirportMappingLedgerImportValidator.ValidateImport(
            catalog, Empty(catalog), incoming);
        Assert.IsTrue(issues.Any(issue => issue.Contains("INVALID_MATCH_STATUS")));
        Assert.IsTrue(issues.Any(issue => issue.Contains("MAPPING_EVIDENCE_REQUIRED")));
    }

    [TestMethod]
    public void SimBriefAirportMatchingDoesNotGuessFromPendingOrInvalidLedger()
    {
        var catalog = LoadCatalog();
        var plan = new SimBriefPlanResult
        {
            Status = SimBriefPlanStatus.Parsed, OriginIcao = "ZBAA", DestinationIcao = "ZSSS"
        };
        var pending = SimBriefAirportMatcher.Match(plan, catalog, Empty(catalog));
        Assert.IsFalse(pending.HasRequiredMatches);
        Assert.IsNull(pending.Origin.AirportRecordId);
        Assert.IsNull(pending.Destination.AirportRecordId);
        var broken = SimBriefAirportMatcher.Match(plan, catalog,
            Empty(catalog) with { VerifiedMatchCount = 270 });
        Assert.IsFalse(broken.HasRequiredMatches);
        Assert.IsFalse(SimBriefAirportMatcher.Match(plan, null, null).HasRequiredMatches);
    }

    [TestMethod]
    public void CountsThatDisagreeWithRows_AreRejected()
    {
        var catalog = LoadCatalog();
        var incoming = Empty(catalog) with { VerifiedMatchCount = 270 };

        var issues = MsfsAirportMappingLedgerImportValidator.ValidateImport(
            catalog, Empty(catalog), incoming);
        Assert.IsTrue(issues.Any(issue =>
            issue.Contains("VERIFIED_MATCH_COUNT_MISMATCH")));
    }
}
