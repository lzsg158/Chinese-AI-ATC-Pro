using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class SimulatorFacilityIdentityMappingTests
{
    private sealed record Root(string Icao, string Region, string Name, int Runways = 1);

    private static (AirportCatalog Catalog, byte[] Inventory, byte[] Summary) Fixture(
        (string Id, string Name)[] airports, Root[] roots)
    {
        var catalog = new AirportCatalog
        {
            AirportRecords = airports
                .Select(row => new AirportCatalogRecord { Id = row.Id, AirportName = row.Name })
                .ToList()
        };
        var inventoryLines = roots.Select((root, index) => JsonSerializer.Serialize(new
        {
            type = "airportInventory", source = "MSFS2024_SIMCONNECT", icao = root.Icao,
            region = "", lat = 40.0 + index, lon = 116.0, elevationM = 30.0,
            packetIndex = 0, rowIndex = index
        })).ToList();
        inventoryLines.Add(JsonSerializer.Serialize(new
        {
            type = "airportInventory", source = "MSFS2024_SIMCONNECT", icao = "K1",
            region = "", lat = 40.0, lon = 116.0, elevationM = 30.0,
            packetIndex = 0, rowIndex = roots.Length
        }));
        var terminal = JsonSerializer.Serialize(new
        {
            type = "airportInventoryResult", status = "complete", expectedPackets = 1,
            receivedPackets = 1, reportedRows = roots.Length + 1,
            validRows = roots.Length + 1, invalidRows = 0, rejectedPackets = 0
        });
        var inventory = Encoding.UTF8.GetBytes(
            string.Join("\n", inventoryLines) + "\n" + terminal + "\n");
        var summaryLines = new List<string>
        {
            terminal,
            JsonSerializer.Serialize(new
            {
                type = "airportInventoryScope", scope = MainlandScopedAirportMapping.Scope,
                worldInventorySha256 = Convert.ToHexString(SHA256.HashData(inventory)),
                worldInventoryRecordCount = roots.Length + 1,
                candidateRequestCount = roots.Length, coverageProven = false
            })
        };
        summaryLines.AddRange(roots.Select((root, index) => JsonSerializer.Serialize(new
        {
            type = "facility", kind = "airport", icao = root.Icao, reportedIcao = root.Icao,
            region = root.Region, name64 = root.Name, country = "",
            lat = 40.0 + index, lon = 116.0, elevationM = 30.0,
            runways = root.Runways, taxiPoints = 3, taxiPaths = 4, parkingSpots = 5,
            taxiNames = 1, jetways = 0, starts = 4, approaches = 0
        })));
        summaryLines.AddRange(roots.Select(root => JsonSerializer.Serialize(new
        {
            type = "facilityResult", icao = root.Icao, region = root.Region, status = "complete"
        })));
        return (catalog, inventory,
            Encoding.UTF8.GetBytes("\uFEFF" + string.Join("\n", summaryLines) + "\n"));
    }

    private static SimulatorIdentityMappingResult Apply(
        (AirportCatalog Catalog, byte[] Inventory, byte[] Summary) fixture,
        MsfsAirportMappingLedger? baseline = null) =>
        SimulatorFacilityIdentityMapping.Apply(fixture.Catalog,
            baseline ?? MsfsAirportMappingLedgerFactory.CreateEmpty(fixture.Catalog),
            fixture.Inventory, fixture.Summary);

    [TestMethod]
    public void ExactAliasConflictUnavailable_AreClassifiedWithoutGuessing()
    {
        var fixture = Fixture(
            [
                ("CN-APT-0006", "邢台褡裢机场"),       // exact name
                ("CN-APT-0004", "安阳红旗渠机场"),     // ZHAY old Yindu site: never bind
                ("CN-APT-0052", "呼伦贝尔海拉尔国际机场"), // ZBLA reviewed region binding
                ("CN-APT-0030", "昆明长水国际机场"),   // ZPPP stale name at Changshui site
                ("CN-APT-0029", "成都双流国际机场"),   // ZUUU official-track reviewed binding
                ("CN-APT-0001", "阆中古城机场"),       // no candidate
                ("CN-APT-0017", "北京首都国际机场")    // official reference: untouched
            ],
            [
                new("ZBXT", "ZB", "邢台褡裢机场"),
                new("ZHAY", "ZH", "安阳机场"),
                new("ZBLA", "ZY", "东山机场"),
                new("ZPPP", "ZP", "巫家坝机场"),
                new("ZBAA", "ZB", "北京首都机场"),
                new("ZUUU", "ZP", "双流机场")
            ]);
        var result = Apply(fixture);
        var byId = result.Ledger.AirportMappings.ToDictionary(row => row.AirportRecordId);

        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, byId["CN-APT-0006"].MatchStatus);
        Assert.AreEqual(MsfsAirportMappingStatuses.Ambiguous, byId["CN-APT-0004"].MatchStatus);
        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, byId["CN-APT-0052"].MatchStatus);
        Assert.AreEqual("ZY", byId["CN-APT-0052"].Facility!.Region);
        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, byId["CN-APT-0030"].MatchStatus);
        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, byId["CN-APT-0029"].MatchStatus);
        Assert.AreEqual("ZP", byId["CN-APT-0029"].Facility!.Region);
        Assert.AreEqual(MsfsAirportMappingStatuses.Unavailable, byId["CN-APT-0001"].MatchStatus);
        Assert.AreEqual(MsfsAirportMappingStatuses.PendingMsfsData, byId["CN-APT-0017"].MatchStatus);

        Assert.AreEqual(4, result.Ledger.SimulatorIdentityVerifiedCount);
        Assert.AreEqual(0, result.Ledger.OfficialIdentityVerifiedCount);
        Assert.AreEqual(1, result.Ledger.AmbiguousMatchCount);
        Assert.AreEqual(1, result.Ledger.UnavailableMatchCount);
        foreach (var id in new[] { "CN-APT-0006", "CN-APT-0052", "CN-APT-0030", "CN-APT-0029" })
        {
            var evidence = byId[id].Evidence!;
            Assert.AreEqual(MsfsAirportIdentityKinds.SimulatorFacilityIdentity, evidence.IdentityKind);
            Assert.IsNull(evidence.ScopedIdentityEvidence);
            Assert.IsNotNull(evidence.SimulatorIdentityEvidence);
        }
        Assert.AreEqual("exact-name",
            byId["CN-APT-0006"].Evidence!.SimulatorIdentityEvidence!.MatchBasis);
        Assert.AreEqual("reviewed-conflict-binding",
            byId["CN-APT-0052"].Evidence!.SimulatorIdentityEvidence!.MatchBasis);
        var decisions = result.Decisions.ToDictionary(row => row.AirportRecordId, row => row.Status);
        Assert.AreEqual("VERIFIED_SIMULATOR_FACILITY_IDENTITY", decisions["CN-APT-0052"]);
        Assert.AreEqual("OLD_FACILITY_NAME_CONFLICT", decisions["CN-APT-0004"]);
        Assert.AreEqual("UNAVAILABLE_NO_SIMULATOR_FACILITY", decisions["CN-APT-0001"]);
        Assert.IsFalse(decisions.ContainsKey("CN-APT-0017"));

        var roundTripped = MsfsAirportMappingLedgerJson.Deserialize(
            MsfsAirportMappingLedgerJson.Serialize(result.Ledger));
        Assert.AreEqual(0,
            MsfsAirportMappingLedgerValidator.Validate(roundTripped, fixture.Catalog).Count);
    }

    [TestMethod]
    public void ExactNameRegionMismatchOrNoRunway_StaysAmbiguous()
    {
        var fixture = Fixture(
            [("CN-APT-0006", "邢台褡裢机场"), ("CN-APT-0039", "东营胜利机场")],
            [new("ZBXT", "ZY", "邢台褡裢机场"), new("ZSDY", "ZS", "东营胜利机场", Runways: 0)]);
        var result = Apply(fixture);
        Assert.AreEqual(0, result.Ledger.VerifiedMatchCount);
        Assert.AreEqual(2, result.Ledger.AmbiguousMatchCount);
        var decisions = result.Decisions.ToDictionary(row => row.AirportRecordId, row => row.Status);
        Assert.AreEqual("REGION_CONFLICT", decisions["CN-APT-0006"]);
        Assert.AreEqual("FACILITY_WITHOUT_RUNWAY", decisions["CN-APT-0039"]);
    }

    [TestMethod]
    public void TamperedSimulatorEvidence_FailsClosed()
    {
        var fixture = Fixture(
            [("CN-APT-0006", "邢台褡裢机场")],
            [new("ZBXT", "ZB", "邢台褡裢机场")]);
        var ledger = Apply(fixture).Ledger;
        var row = ledger.AirportMappings[0];
        MsfsAirportMappingLedger WithEvidence(MsfsAirportMappingEvidence evidence) => ledger with
        {
            AirportMappings = [row with { Evidence = evidence }]
        };
        foreach (var corrupt in new[]
        {
            WithEvidence(row.Evidence! with
            {
                IdentityKind = MsfsAirportIdentityKinds.OfficialIdentity
            }),
            WithEvidence(row.Evidence! with
            {
                SimulatorIdentityEvidence = row.Evidence!.SimulatorIdentityEvidence! with
                {
                    FacilityName = "别的机场"
                }
            }),
            WithEvidence(row.Evidence! with { SimulatorIdentityEvidence = null })
        })
        {
            Assert.IsTrue(MsfsAirportMappingLedgerValidator.Validate(corrupt, fixture.Catalog)
                .Any(issue => issue.StartsWith(
                    "INVALID_SIMULATOR_IDENTITY_VERIFICATION_AUDIT", StringComparison.Ordinal)
                    || issue.StartsWith("OFFICIAL_IDENTITY_WITH_SIMULATOR_EVIDENCE",
                        StringComparison.Ordinal)));
        }
    }

    [TestMethod]
    public void ReviewedBinding_WrongRegionOrNameFailsClosed()
    {
        // Facility Region differs from the reviewed expected Region (ZP).
        var wrongRegion = Fixture(
            [("CN-APT-0029", "成都双流国际机场")],
            [new("ZUUU", "ZU", "双流机场")]);
        var result = Apply(wrongRegion);
        Assert.AreEqual(0, result.Ledger.VerifiedMatchCount);
        Assert.AreEqual("REGION_CONFLICT", result.Decisions[0].Status);

        // Tampering the bound facility Region after verification fails audit.
        var good = Fixture(
            [("CN-APT-0029", "成都双流国际机场")],
            [new("ZUUU", "ZP", "双流机场")]);
        var ledger = Apply(good).Ledger;
        Assert.AreEqual(1, ledger.SimulatorIdentityVerifiedCount);
        var row = ledger.AirportMappings[0];
        var tampered = ledger with
        {
            AirportMappings = [row with { Facility = row.Facility! with { Region = "ZU" } }]
        };
        Assert.IsTrue(MsfsAirportMappingLedgerValidator.Validate(tampered, good.Catalog)
            .Any(issue => issue.StartsWith(
                "INVALID_SIMULATOR_IDENTITY_VERIFICATION_AUDIT", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void LegacyOfficialLedger_WithoutIdentityKindStillValidates()
    {
        var fixture = Fixture(
            [("CN-APT-0017", "北京首都国际机场")],
            [new("ZBAA", "ZB", "北京首都机场")]);
        var official = MainlandScopedAirportMapping.Apply(fixture.Catalog,
            MsfsAirportMappingLedgerFactory.CreateEmpty(fixture.Catalog),
            fixture.Inventory, fixture.Summary);
        var row = official.Ledger.AirportMappings[0];
        Assert.AreEqual(MsfsAirportIdentityKinds.OfficialIdentity, row.Evidence!.IdentityKind);
        Assert.AreEqual(1, official.Ledger.OfficialIdentityVerifiedCount);

        // Simulate a pre-plan-A ledger: no identityKind field and the legacy
        // evidence digest computed without the new properties.
        var legacyEvidence = row.Evidence with
        {
            IdentityKind = "", SimulatorIdentityEvidence = null, EvidenceSha256 = ""
        };
        var legacyDigest = Convert.ToHexString(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new
            {
                id = row.AirportRecordId,
                facility = row.Facility,
                evidence = new
                {
                    legacyEvidence.Source,
                    legacyEvidence.InventoryStatus,
                    legacyEvidence.FacilityStatus,
                    legacyEvidence.MatchMethod,
                    legacyEvidence.HumanReviewed,
                    legacyEvidence.AutoVerified,
                    legacyEvidence.SourceScanSha256,
                    legacyEvidence.AutoVerificationRule,
                    legacyEvidence.AutoVerificationChecks,
                    legacyEvidence.DecisionReason,
                    EvidenceSha256 = "",
                    legacyEvidence.FacilityKey,
                    legacyEvidence.InventoryRecordCount,
                    legacyEvidence.FacilityRecordCount,
                    legacyEvidence.ScopedIdentityEvidence
                }
            })));
        var legacyLedger = official.Ledger with
        {
            OfficialIdentityVerifiedCount = 0,
            AirportMappings =
            [
                row with
                {
                    Evidence = legacyEvidence with { EvidenceSha256 = legacyDigest }
                }
            ]
        };
        var json = MsfsAirportMappingLedgerJson.Serialize(legacyLedger)
            .Replace(",\n        \"identityKind\": \"\"", "", StringComparison.Ordinal)
            .Replace("\"identityKind\": \"\",", "", StringComparison.Ordinal);
        Assert.IsFalse(json.Contains("identityKind", StringComparison.Ordinal));
        var loaded = MsfsAirportMappingLedgerJson.Deserialize(json);
        Assert.AreEqual(1, loaded.OfficialIdentityVerifiedCount);
        Assert.AreEqual(0,
            MsfsAirportMappingLedgerValidator.Validate(loaded, fixture.Catalog).Count);
    }

    [TestMethod]
    public void CuratedTables_AreUniqueAndDisjointFromOfficialReferences()
    {
        var aliases = SimulatorFacilityIdentityMapping.AllCuratedAliases;
        Assert.AreEqual(39, aliases.Count);
        Assert.AreEqual(39, aliases.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(39, aliases.Select(row => row.Icao).Distinct(StringComparer.Ordinal).Count());
        Assert.IsTrue(aliases.All(row => row.Icao.Length == 4));
        var conflicts = SimulatorFacilityIdentityMapping.AllConflictReviews;
        Assert.AreEqual(3, conflicts.Count);
        var reviewed = SimulatorFacilityIdentityMapping.AllReviewedBindings;
        Assert.AreEqual(10, reviewed.Count);
        Assert.AreEqual(10, reviewed.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(10, reviewed.Select(row => row.Icao).Distinct(StringComparer.Ordinal).Count());
        Assert.IsFalse(aliases.Select(row => row.Id)
            .Intersect(conflicts.Select(row => row.Id)).Any());
        Assert.IsFalse(aliases.Select(row => row.Id)
            .Intersect(reviewed.Select(row => row.Id)).Any());
        Assert.IsFalse(conflicts.Select(row => row.Id)
            .Intersect(reviewed.Select(row => row.Id)).Any());
        foreach (var id in aliases.Select(row => row.Id).Concat(conflicts.Select(row => row.Id)))
            Assert.IsFalse(MainlandScopedAirportMapping.HasOfficialReference(id), id);
        // Exactly the four official-track conflicts are reviewed bindings.
        Assert.AreEqual(4, reviewed.Count(row =>
            MainlandScopedAirportMapping.HasOfficialReference(row.Id)));
    }
}
