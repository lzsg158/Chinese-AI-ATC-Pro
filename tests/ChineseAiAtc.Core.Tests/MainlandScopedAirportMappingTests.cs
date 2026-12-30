using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MainlandScopedAirportMappingTests
{
    private static readonly AirportCatalog Catalog = new()
    {
        AirportRecords =
        [
            new() { Id = "CN-APT-0017", AirportName = "北京首都国际机场" },
            new() { Id = "CN-APT-9999", AirportName = "其他机场" }
        ]
    };

    private static (byte[] Inventory, byte[] Summary) Fixture(string name = "北京首都机场",
        string region = "ZB", string country = "", double lat = 40, string inventoryRegion = "",
        string result = "complete", bool duplicateIcao = false)
    {
        string Row(string icao, string r, int index) => JsonSerializer.Serialize(new
        {
            type = "airportInventory", source = "MSFS2024_SIMCONNECT", icao, region = r,
            lat = 40, lon = 116, elevationM = 30, packetIndex = 0, rowIndex = index
        });
        var line = JsonSerializer.Serialize(new
        {
            type = "airportInventoryResult", status = "complete", expectedPackets = 1, receivedPackets = 1,
            reportedRows = 2, validRows = 2, invalidRows = 0, rejectedPackets = 0
        });
        var inventory = Encoding.UTF8.GetBytes(Row("ZBAA", inventoryRegion, 0) + "\n"
            + Row(duplicateIcao ? "ZBAA" : "K1", duplicateIcao ? "ZZ" : "", 1) + "\n" + line + "\n");
        var scope = JsonSerializer.Serialize(new
        {
            type = "airportInventoryScope", scope = MainlandScopedAirportMapping.Scope,
            worldInventorySha256 = Convert.ToHexString(SHA256.HashData(inventory)),
            worldInventoryRecordCount = 2, candidateRequestCount = 1, coverageProven = false
        });
        var root = JsonSerializer.Serialize(new
        {
            type = "facility", kind = "airport", icao = "ZBAA", reportedIcao = "ZBAA", region,
            name64 = name, country, lat, lon = 116, elevationM = 30,
            runways = 2, taxiPoints = 3, taxiPaths = 4, parkingSpots = 5,
            taxiNames = 1, jetways = 0, starts = 4, approaches = 0
        });
        var end = JsonSerializer.Serialize(new { type = "facilityResult", icao = "ZBAA", region, status = result });
        return (inventory, Encoding.UTF8.GetBytes("\uFEFF" + line + "\n" + scope + "\n" + root + "\n" + end + "\n"));
    }

    private static MainlandScopedMappingResult Apply((byte[] Inventory, byte[] Summary) fixture,
        MsfsAirportMappingLedger? ledger = null) => MainlandScopedAirportMapping.Apply(Catalog,
            ledger ?? MsfsAirportMappingLedgerFactory.CreateEmpty(Catalog), fixture.Inventory, fixture.Summary);


    private static (AirportCatalog Catalog, byte[] Inventory, byte[] Summary) FixtureFor(
        string id, string catalogName, string icao, string sdkName, string region)
    {
        var catalog = new AirportCatalog
        {
            AirportRecords = [new() { Id = id, AirportName = catalogName }]
        };
        string Row(string code, string r, int index) => JsonSerializer.Serialize(new
        {
            type = "airportInventory", source = "MSFS2024_SIMCONNECT", icao = code, region = r,
            lat = 40, lon = 116, elevationM = 30, packetIndex = 0, rowIndex = index
        });
        var line = JsonSerializer.Serialize(new
        {
            type = "airportInventoryResult", status = "complete", expectedPackets = 1, receivedPackets = 1,
            reportedRows = 2, validRows = 2, invalidRows = 0, rejectedPackets = 0
        });
        var inventory = Encoding.UTF8.GetBytes(Row(icao, "", 0) + "\n" + Row("K1", "", 1) + "\n" + line + "\n");
        var scope = JsonSerializer.Serialize(new
        {
            type = "airportInventoryScope", scope = MainlandScopedAirportMapping.Scope,
            worldInventorySha256 = Convert.ToHexString(SHA256.HashData(inventory)),
            worldInventoryRecordCount = 2, candidateRequestCount = 1, coverageProven = false
        });
        var root = JsonSerializer.Serialize(new
        {
            type = "facility", kind = "airport", icao, reportedIcao = icao, region,
            name64 = sdkName, country = "", lat = 40, lon = 116, elevationM = 30,
            runways = 2, taxiPoints = 3, taxiPaths = 4, parkingSpots = 5,
            taxiNames = 1, jetways = 0, starts = 4, approaches = 0
        });
        var end = JsonSerializer.Serialize(new { type = "facilityResult", icao, region, status = "complete" });
        return (catalog, inventory,
            Encoding.UTF8.GetBytes("\uFEFF" + line + "\n" + scope + "\n" + root + "\n" + end + "\n"));
    }

    private static MainlandScopedMappingResult ApplyFor(
        (AirportCatalog Catalog, byte[] Inventory, byte[] Summary) fixture) =>
        MainlandScopedAirportMapping.Apply(fixture.Catalog,
            MsfsAirportMappingLedgerFactory.CreateEmpty(fixture.Catalog), fixture.Inventory, fixture.Summary);

    [TestMethod]
    [DataRow("")]
    [DataRow("TT:AIRPORTSZ.ZBAA.country")]
    [DataRow("China")]
    public void SourceAndCompleteCandidate_VerifyOnlyOneAirportPreserveRawCountryAndPartialScope(string country)
    {
        var fixture = Fixture(country: country);
        var result = Apply(fixture);
        var row = result.Ledger.AirportMappings[0];
        Assert.AreEqual(1, result.Ledger.VerifiedMatchCount);
        Assert.AreEqual(1, result.Ledger.PendingMatchCount);
        Assert.AreEqual("not-verified", row.SceneStatus);
        Assert.AreEqual(country, row.Facility!.Country);
        Assert.AreEqual("ZB", row.Facility.Region);
        var evidence = row.Evidence!;
        Assert.AreEqual("", evidence.ScopedIdentityEvidence!.InventoryRegion);
        Assert.AreEqual("partial", evidence.FacilityStatus);
        Assert.IsFalse(evidence.HumanReviewed);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(
            MsfsAirportMappingLedgerJson.Deserialize(MsfsAirportMappingLedgerJson.Serialize(result.Ledger)), Catalog).Count);
        Assert.AreEqual(0, MsfsAirportMappingLedgerImportValidator.ValidateImport(Catalog,
            MsfsAirportMappingLedgerFactory.CreateEmpty(Catalog), result.Ledger).Count);
        var second = Apply(fixture, result.Ledger);
        Assert.AreEqual("EXISTING_DECISION_PRESERVED", second.Decisions.Single().Status);
        Assert.AreEqual(MsfsAirportMappingLedgerJson.Serialize(result.Ledger), MsfsAirportMappingLedgerJson.Serialize(second.Ledger));
    }

    [TestMethod]
    [DataRow("其他机场", "ZB", "", 40.0, "SDK_NAME_CONFLICT")]
    [DataRow("北京首都机场", "ZP", "", 40.0, "REGION_CONFLICT")]
    [DataRow("北京首都机场", "ZB", "Russia", 40.0, "EXPLICIT_OR_UNKNOWN_COUNTRY_CONFLICT")]
    [DataRow("北京首都机场", "ZB", "TT:AIRPORTSZ.OTHER.country", 40.0, "EXPLICIT_OR_UNKNOWN_COUNTRY_CONFLICT")]
    [DataRow("北京首都机场", "ZB", "", 40.1, "INVENTORY_COORDINATE_CONFLICT")]
    public void IdentityConflictsRemainPending(string name, string region, string country, double lat, string reason)
    {
        var result = Apply(Fixture(name, region, country, lat));
        Assert.AreEqual(0, result.Ledger.VerifiedMatchCount);
        Assert.AreEqual(reason, result.Decisions.Single().Status);
    }

    [TestMethod]
    public void ScopeHashMismatchFailsClosed()
    {
        var f = Fixture();
        Assert.ThrowsException<InvalidDataException>(() => Apply((f.Inventory.Concat(new byte[] { 10 }).ToArray(), f.Summary)));
    }

    [TestMethod]
    public void PartialOrAmbiguousEvidenceFailsClosed()
    {
        Assert.ThrowsException<InvalidDataException>(() => Apply(Fixture(result: "partial")));
        Assert.ThrowsException<InvalidDataException>(() => Apply(Fixture(duplicateIcao: true)));
        Assert.ThrowsException<InvalidDataException>(() => Apply(Fixture(region: "ZP", inventoryRegion: "ZB")));
        var f = Fixture();
        var summary = Encoding.UTF8.GetString(f.Summary);
        Assert.ThrowsException<InvalidDataException>(() => Apply((f.Inventory,
            Encoding.UTF8.GetBytes(summary[..summary.LastIndexOf("{", StringComparison.Ordinal)]))));
    }

    [TestMethod]
    public void TamperedAuditAndFacilityCannotBeImported()
    {
        var ledger = Apply(Fixture()).Ledger;
        var row = ledger.AirportMappings[0];
        var corrupt = ledger with
        {
            AirportMappings = [row with { Facility = row.Facility! with { Country = "Russia" } }, ledger.AirportMappings[1]]
        };
        Assert.IsTrue(MsfsAirportMappingLedgerValidator.Validate(corrupt, Catalog)
            .Any(issue => issue.StartsWith("INVALID_SCOPED_IDENTITY_VERIFICATION_AUDIT", StringComparison.Ordinal)));
        corrupt = ledger with
        {
            AirportMappings = [row with { Evidence = row.Evidence! with { FacilityRecordCount = 2 } }, ledger.AirportMappings[1]]
        };
        Assert.IsTrue(MsfsAirportMappingLedgerValidator.Validate(corrupt, Catalog).Count > 0);
    }

    [TestMethod]
    public void OldGlobalImportDoesNotTreatScopeAsCompleteOrOverwriteScopedDecision()
    {
        var f = Fixture();
        var summary = Encoding.UTF8.GetString(f.Summary).TrimStart('\uFEFF');
        var import = new MsfsAirportFacilityJsonlImporter().Import(
            Encoding.UTF8.GetString(f.Inventory) + summary[(summary.IndexOf('\n') + 1)..]);
        Assert.IsFalse(import.HasCompleteFacilityScan);
        var baseline = Apply(f).Ledger;
        var next = new MsfsAirportMappingDecisionService().ApplyImport(Catalog, baseline, import);
        StringAssert.Contains(MsfsAirportMappingLedgerJson.Serialize(baseline), "source-identity-scoped-facility-v1");
        Assert.AreEqual(baseline.AirportMappings[0], next.AirportMappings[0]);
    }
    [TestMethod]
    public void ReferenceTable_Has72EntriesWithPerAirportSourcesAndExcludesConflicts()
    {
        var references = MainlandScopedAirportMapping.AllReferences;
        Assert.AreEqual(72, references.Count);
        Assert.AreEqual(72, references.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(72, references.Select(row => row.Icao).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(13, references.Count(row => row.Source == MainlandScopedAirportMapping.ReferenceSource
            && row.Edition == MainlandScopedAirportMapping.ReferenceEdition));
        Assert.AreEqual(42, references.Count(row => row.Source == MainlandScopedAirportMapping.ReferenceSource2024
            && row.Edition == MainlandScopedAirportMapping.ReferenceEdition2024));
        Assert.AreEqual(17, references.Count(row => row.Source == MainlandScopedAirportMapping.ReferenceSource2021
            && row.Edition == MainlandScopedAirportMapping.ReferenceEdition2021));
        Assert.IsTrue(references.All(row => !string.IsNullOrWhiteSpace(row.Source)
            && !string.IsNullOrWhiteSpace(row.Edition)));
        // Conflict / version-mismatch / missing-root airports stay out of the table.
        foreach (var excluded in new[] { "ZBLA", "ZULS", "ZUCK", "ZUXC", "ZSYT", "ZSOF",
                     "ZPPP", "ZSQD", "ZHES", "ZSGZ", "ZUZY" })
            Assert.IsFalse(references.Any(row => row.Icao == excluded), excluded);
    }

    [TestMethod]
    [DataRow("CN-APT-0109", "包头东河国际机场", "ZBOW", "包头机场", "ZB",
        MainlandScopedAirportMapping.ReferenceSource2024, MainlandScopedAirportMapping.ReferenceEdition2024)]
    [DataRow("CN-APT-0020", "大连周水子国际机场", "ZYTL", "周水子机场", "ZY",
        MainlandScopedAirportMapping.ReferenceSource2021, MainlandScopedAirportMapping.ReferenceEdition2021)]
    [DataRow("CN-APT-0017", "北京首都国际机场", "ZBAA", "北京首都机场", "ZB",
        MainlandScopedAirportMapping.ReferenceSource, MainlandScopedAirportMapping.ReferenceEdition)]
    public void MixedSources_EachAirportVerifiesWithItsOwnSourceAndEdition(
        string id, string catalogName, string icao, string sdkName, string region,
        string expectedSource, string expectedEdition)
    {
        var fixture = FixtureFor(id, catalogName, icao, sdkName, region);
        var result = ApplyFor(fixture);
        Assert.AreEqual("VERIFIED_FACILITY_IDENTITY", result.Decisions.Single().Status);
        var provenance = result.Ledger.AirportMappings[0].Evidence!.ScopedIdentityEvidence!;
        Assert.AreEqual(expectedSource, provenance.ReferenceSource);
        Assert.AreEqual(expectedEdition, provenance.ReferenceEdition);
        // Round-trip through JSON: legacy June 2026 ledgers and per-airport
        // sources alike must keep validating (historical compatibility).
        var roundTripped = MsfsAirportMappingLedgerJson.Deserialize(
            MsfsAirportMappingLedgerJson.Serialize(result.Ledger));
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(roundTripped, fixture.Catalog).Count);
    }

    [TestMethod]
    public void TamperedOrEmptySourceOrEditionIsRejected()
    {
        var fixture = FixtureFor("CN-APT-0109", "包头东河国际机场", "ZBOW", "包头机场", "ZB");
        var ledger = ApplyFor(fixture).Ledger;
        var row = ledger.AirportMappings[0];
        MsfsAirportMappingLedger WithProvenance(MsfsScopedIdentityEvidence provenance) => ledger with
        {
            AirportMappings = [row with
            {
                Evidence = row.Evidence! with { ScopedIdentityEvidence = provenance }
            }]
        };
        var original = row.Evidence!.ScopedIdentityEvidence!;
        // Relabelling a 2024-sourced airport as June 2026 must fail.
        foreach (var corrupt in new[]
        {
            WithProvenance(original with { ReferenceSource = MainlandScopedAirportMapping.ReferenceSource }),
            WithProvenance(original with { ReferenceEdition = MainlandScopedAirportMapping.ReferenceEdition }),
            WithProvenance(original with { ReferenceSource = "" }),
            WithProvenance(original with { ReferenceEdition = "  " }),
            WithProvenance(original with { ReferenceSource = "https://example.invalid/fake.pdf" })
        })
        {
            Assert.IsTrue(MsfsAirportMappingLedgerValidator.Validate(corrupt, fixture.Catalog)
                .Any(issue => issue.StartsWith(
                    "INVALID_SCOPED_IDENTITY_VERIFICATION_AUDIT", StringComparison.Ordinal)));
        }
    }
}
