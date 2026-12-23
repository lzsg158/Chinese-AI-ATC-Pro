using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AirportScenerySourceServiceTests
{
    private static readonly string Sha = new('A', 64);

    private static AirportCatalog LoadCatalog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json");
        return AirportCatalogJson.Deserialize(File.ReadAllText(path));
    }

    private static AirportScenerySourceRecord Verified(
        string id, string kind = AirportScenerySourceKinds.ThirdParty,
        string package = "pkg-1", string version = "1.0.0") => new()
    {
        AirportRecordId = id,
        SourceKind = kind,
        PackageId = package,
        PackageVersion = version,
        Availability = AirportSceneryAvailability.VerifiedAvailable,
        EvidenceReference = "scene-review-1",
        EvidenceSha256 = Sha,
        ReviewerId = "reviewer",
        ReviewedAtUtc = new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero)
    };

    [TestMethod]
    public void EmptyRecords_CoverageIsHonest270Unknown()
    {
        var catalog = LoadCatalog();
        var coverage = AirportScenerySourceService.BuildCoverage(catalog, []);
        Assert.AreEqual(270, coverage.AirportCount);
        Assert.AreEqual(0, coverage.UsableCount);
        Assert.AreEqual(270, coverage.UnknownCount);
        Assert.AreEqual(270, coverage.NotVerifiedCount);
        Assert.AreEqual(270, coverage.MissingRecordCount);
        Assert.AreEqual(0, AirportScenerySourceService.Validate(catalog, []).Count);
    }

    [TestMethod]
    public void VerifiedRecord_ValidatesAndResolvesUsable()
    {
        var catalog = LoadCatalog();
        var id = catalog.AirportRecords[0].Id;
        var records = new[] { Verified(id) };
        Assert.AreEqual(0, AirportScenerySourceService.Validate(catalog, records).Count,
            string.Join(",", AirportScenerySourceService.Validate(catalog, records)));
        var resolution = AirportScenerySourceService.Resolve(id, records);
        Assert.IsTrue(resolution.IsUsable);
        Assert.AreEqual(AirportScenerySourceKinds.ThirdParty, resolution.SourceKind);
        var coverage = AirportScenerySourceService.BuildCoverage(catalog, records);
        Assert.AreEqual(1, coverage.UsableCount);
        Assert.AreEqual(269, coverage.MissingRecordCount);
    }

    [TestMethod]
    public void UnknownOrIncompleteVerifiedClaim_DegradesToNotVerified()
    {
        var catalog = LoadCatalog();
        var id = catalog.AirportRecords[0].Id;
        var unknown = Verified(id) with { SourceKind = AirportScenerySourceKinds.Unknown };
        var issues = AirportScenerySourceService.Validate(catalog, [unknown]);
        Assert.IsTrue(issues.Any(i => i.StartsWith(
            "SCENERY_UNKNOWN_SOURCE_CANNOT_BE_VERIFIED:", StringComparison.Ordinal)));
        var resolution = AirportScenerySourceService.Resolve(id, [unknown]);
        Assert.IsFalse(resolution.IsUsable);
        Assert.AreEqual(AirportSceneryAvailability.NotVerified, resolution.Availability);

        var noEvidence = Verified(id) with { EvidenceSha256 = null, PackageVersion = null };
        Assert.IsTrue(AirportScenerySourceService.Validate(catalog, [noEvidence])
            .Any(i => i.StartsWith("SCENERY_EVIDENCE_SHA256_REQUIRED:", StringComparison.Ordinal)));
        Assert.IsFalse(AirportScenerySourceService.Resolve(id, [noEvidence]).IsUsable);
    }

    [TestMethod]
    public void ConflictingVerifiedClaims_FailClosedAsConflict()
    {
        var catalog = LoadCatalog();
        var id = catalog.AirportRecords[0].Id;
        var records = new[]
        {
            Verified(id),
            Verified(id, AirportScenerySourceKinds.Default, "default-pkg", "2.0.0")
        };
        var resolution = AirportScenerySourceService.Resolve(id, records);
        Assert.AreEqual(AirportSceneryAvailability.Conflict, resolution.Availability);
        Assert.IsFalse(resolution.IsUsable);
        var coverage = AirportScenerySourceService.BuildCoverage(catalog, records);
        Assert.AreEqual(1, coverage.ConflictCount);
        Assert.AreEqual(0, coverage.UsableCount);

        var negative = new[]
        {
            Verified(id),
            new AirportScenerySourceRecord
            {
                AirportRecordId = id,
                Availability = AirportSceneryAvailability.NotInstalled
            }
        };
        Assert.AreEqual(AirportSceneryAvailability.Conflict,
            AirportScenerySourceService.Resolve(id, negative).Availability);
    }

    [TestMethod]
    public void InvalidRecords_AreRejectedWithReasons()
    {
        var catalog = LoadCatalog();
        var records = new[]
        {
            new AirportScenerySourceRecord { AirportRecordId = "CN-APT-9999" },
            new AirportScenerySourceRecord
            {
                AirportRecordId = catalog.AirportRecords[0].Id,
                SourceKind = "pirated",
                Availability = AirportSceneryAvailability.Conflict,
                PackageVersion = "1.0 beta"
            }
        };
        var issues = AirportScenerySourceService.Validate(catalog, records);
        Assert.IsTrue(issues.Contains("SCENERY_UNKNOWN_AIRPORT_RECORD:CN-APT-9999"));
        Assert.IsTrue(issues.Any(i => i.StartsWith("SCENERY_INVALID_SOURCE_KIND:", StringComparison.Ordinal)));
        Assert.IsTrue(issues.Any(i => i.StartsWith("SCENERY_CONFLICT_NOT_AN_INPUT_STATE:", StringComparison.Ordinal)));
        Assert.IsTrue(issues.Any(i => i.StartsWith("SCENERY_INVALID_PACKAGE_VERSION:", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void NegativeStates_ResolveHonestlyNotUsable()
    {
        var catalog = LoadCatalog();
        var id = catalog.AirportRecords[0].Id;
        foreach (var state in new[]
        {
            AirportSceneryAvailability.FacilityOnly,
            AirportSceneryAvailability.NotInstalled,
            AirportSceneryAvailability.Unavailable
        })
        {
            var resolution = AirportScenerySourceService.Resolve(id,
                [new AirportScenerySourceRecord { AirportRecordId = id, Availability = state }]);
            Assert.AreEqual(state, resolution.Availability);
            Assert.IsFalse(resolution.IsUsable);
        }
    }
}
