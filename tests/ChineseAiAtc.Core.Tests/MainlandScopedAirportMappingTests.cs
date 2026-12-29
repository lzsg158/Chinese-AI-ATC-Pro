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
            new() { Id = "CN-APT-0018", AirportName = "其他机场" }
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
}
