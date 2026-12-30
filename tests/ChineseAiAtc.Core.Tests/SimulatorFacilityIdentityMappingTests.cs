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
    public void NormalizedNameCandidate_IsSurfacedForReviewNeverBound()
    {
        // Catalog name lacks 国际 while the facility carries it: expanded
        // retrieval must surface the candidate as ambiguous, not bind it and
        // not report the airport unavailable.
        var fixture = Fixture(
            [("CN-APT-0001", "阆中古城机场"), ("CN-APT-0002", "阿里普兰机场")],
            [new("ZULA", "ZU", "阆中古城国际机场")]);
        var result = Apply(fixture);
        var byId = result.Ledger.AirportMappings.ToDictionary(row => row.AirportRecordId);
        Assert.AreEqual(0, result.Ledger.VerifiedMatchCount);
        Assert.AreEqual(MsfsAirportMappingStatuses.Ambiguous, byId["CN-APT-0001"].MatchStatus);
        Assert.IsNull(byId["CN-APT-0001"].Facility);
        Assert.AreEqual(1, byId["CN-APT-0001"].CandidateFacilities.Count);
        Assert.AreEqual("ZULA", byId["CN-APT-0001"].CandidateFacilities[0].Icao);
        Assert.AreEqual(MsfsAirportMappingStatuses.Unavailable, byId["CN-APT-0002"].MatchStatus);
        var decisions = result.Decisions.ToDictionary(row => row.AirportRecordId, row => row.Status);
        Assert.AreEqual("NORMALIZED_NAME_CANDIDATE_REQUIRES_REVIEW", decisions["CN-APT-0001"]);
        var roundTripped = MsfsAirportMappingLedgerJson.Deserialize(
            MsfsAirportMappingLedgerJson.Serialize(result.Ledger));
        Assert.AreEqual(0,
            MsfsAirportMappingLedgerValidator.Validate(roundTripped, fixture.Catalog).Count);
    }

    [TestMethod]
    public void MultipleNormalizedNameCandidates_StayAmbiguousUnbound()
    {
        var fixture = Fixture(
            [("CN-APT-0001", "阆中古城机场")],
            [new("ZULA", "ZU", "阆中古城国际机场"), new("ZULB", "ZU", "阆中古城 机场")]);
        var result = Apply(fixture);
        Assert.AreEqual(0, result.Ledger.VerifiedMatchCount);
        Assert.AreEqual(1, result.Ledger.AmbiguousMatchCount);
        Assert.AreEqual("MULTIPLE_NORMALIZED_NAME_CANDIDATES", result.Decisions[0].Status);
        Assert.IsNull(result.Ledger.AirportMappings[0].Facility);
    }

    [TestMethod]
    public void ShortNameCandidate_IsSurfacedForReviewNeverBound()
    {
        // SDK carries only the city part (阆中) or only the proper-name part
        // (普兰) of a city+proper catalog name: surface for review, never
        // bind (an old-site facility can share the city name).
        var fixture = Fixture(
            [("CN-APT-0001", "阆中古城机场"), ("CN-APT-0002", "阿里普兰机场"),
             ("CN-APT-0003", "湘西边城机场")],
            [new("ZULA", "ZU", "阆中机场"), new("ZWAL", "ZW", "普兰机场")]);
        var result = Apply(fixture);
        var byId = result.Ledger.AirportMappings.ToDictionary(row => row.AirportRecordId);
        Assert.AreEqual(0, result.Ledger.VerifiedMatchCount);
        Assert.AreEqual(MsfsAirportMappingStatuses.Ambiguous, byId["CN-APT-0001"].MatchStatus);
        Assert.AreEqual("ZULA", byId["CN-APT-0001"].CandidateFacilities[0].Icao);
        Assert.AreEqual(MsfsAirportMappingStatuses.Ambiguous, byId["CN-APT-0002"].MatchStatus);
        Assert.AreEqual("ZWAL", byId["CN-APT-0002"].CandidateFacilities[0].Icao);
        Assert.AreEqual(MsfsAirportMappingStatuses.Unavailable, byId["CN-APT-0003"].MatchStatus);
        var decisions = result.Decisions.ToDictionary(row => row.AirportRecordId, row => row.Status);
        Assert.AreEqual("SHORT_NAME_CANDIDATE_REQUIRES_REVIEW", decisions["CN-APT-0001"]);
        Assert.AreEqual("SHORT_NAME_CANDIDATE_REQUIRES_REVIEW", decisions["CN-APT-0002"]);
        var roundTripped = MsfsAirportMappingLedgerJson.Deserialize(
            MsfsAirportMappingLedgerJson.Serialize(result.Ledger));
        Assert.AreEqual(0,
            MsfsAirportMappingLedgerValidator.Validate(roundTripped, fixture.Catalog).Count);
    }

    [TestMethod]
    public void MultipleShortNameCandidates_StayAmbiguousUnbound()
    {
        var fixture = Fixture(
            [("CN-APT-0001", "阆中古城机场")],
            [new("ZULA", "ZU", "阆中机场"), new("ZULB", "ZU", "古城机场")]);
        var result = Apply(fixture);
        Assert.AreEqual(0, result.Ledger.VerifiedMatchCount);
        Assert.AreEqual(1, result.Ledger.AmbiguousMatchCount);
        Assert.AreEqual("MULTIPLE_SHORT_NAME_CANDIDATES", result.Decisions[0].Status);
        Assert.IsNull(result.Ledger.AirportMappings[0].Facility);
        Assert.AreEqual(0, result.Ledger.AirportMappings[0].CandidateFacilities.Count);
    }

    [TestMethod]
    public void Pc01Batch2DataFiles_AreConsistentAndHonest()
    {
        JsonElement Load(string name)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(
                Path.Combine(AppContext.BaseDirectory, "data", name)));
            return document.RootElement.Clone();
        }
        var register = Load("pc01-remaining-99-register.json");
        var registerIds = register.GetProperty("entries").EnumerateArray()
            .Select(row => row.GetProperty("airportRecordId").GetString()!)
            .ToHashSet(StringComparer.Ordinal);

        var aliasKeys = Load("pc01-alias-search-keys.json");
        var aliasEntries = aliasKeys.GetProperty("entries").EnumerateArray().ToList();
        Assert.AreEqual(99, aliasEntries.Count);
        Assert.IsTrue(aliasEntries.All(row =>
            registerIds.Contains(row.GetProperty("airportRecordId").GetString()!)));
        Assert.IsTrue(aliasEntries.All(row =>
            row.GetProperty("searchKeys").GetArrayLength() >= 1
            && row.GetProperty("aliasStatus").GetString() == "no-curated-alias-yet"));
        StringAssert.Contains(aliasKeys.GetProperty("method").GetString()!, "不是别名证据");

        var scenery = Load("pc01-third-party-scenery.json");
        Assert.AreEqual(97, scenery.GetProperty("unknownCount").GetInt32());
        // Full 99-airport coverage: 2 verified sources + 97 explicit unknown
        // entries (unknown is not a claim that no scenery exists).
        var sceneryEntries = scenery.GetProperty("entries").EnumerateArray().ToList();
        Assert.AreEqual(99, sceneryEntries.Count);
        Assert.AreEqual(97, sceneryEntries.Count(row =>
            row.GetProperty("status").GetString() == "unknown-not-individually-verified"));
        foreach (var row in sceneryEntries)
        {
            Assert.IsTrue(registerIds.Contains(
                row.GetProperty("airportRecordId").GetString()!));
            if (row.GetProperty("status").GetString() != "unknown-not-individually-verified")
                Assert.IsFalse(string.IsNullOrWhiteSpace(row.GetProperty("sourceUrl").GetString()));
            StringAssert.Contains(row.GetProperty("licenseBoundary").GetString()!, "不打包");
        }

        var sample = Load("pc01-zhsy-sample-package.json");
        Assert.AreEqual("ZHSY",
            sample.GetProperty("airport").GetProperty("ident").GetString());
        Assert.AreEqual(2600, sample.GetProperty("referenceData")
            .GetProperty("runway").GetProperty("lengthM").GetInt32());
        Assert.AreEqual(JsonValueKind.Null,
            sample.GetProperty("referenceData").GetProperty("elevationM").ValueKind);
        StringAssert.Contains(sample.GetProperty("purpose").GetString()!, "不计入");
    }

    [TestMethod]
    public void NormalizeAirportName_OnlyFoldsWidthSpaceAndSuffix()
    {
        Assert.AreEqual("阆中古城",
            SimulatorFacilityIdentityMapping.NormalizeAirportName("阆中古城国际机场"));
        Assert.AreEqual("阆中古城",
            SimulatorFacilityIdentityMapping.NormalizeAirportName(" 阆中古城 机场 "));
        Assert.AreEqual("安阳",
            SimulatorFacilityIdentityMapping.NormalizeAirportName("安阳机场"));
        Assert.AreNotEqual(
            SimulatorFacilityIdentityMapping.NormalizeAirportName("安阳红旗渠机场"),
            SimulatorFacilityIdentityMapping.NormalizeAirportName("安阳机场"));
        Assert.AreEqual("", SimulatorFacilityIdentityMapping.NormalizeAirportName(null));
        Assert.AreEqual("", SimulatorFacilityIdentityMapping.NormalizeAirportName("机场"));
    }

    [TestMethod]
    public void Remaining99Register_Reconciles171Plus3Plus96Equals270()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data",
            "pc01-remaining-99-register.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        var counts = root.GetProperty("counts");
        Assert.AreEqual(270, counts.GetProperty("catalogTotal").GetInt32());
        Assert.AreEqual(171, counts.GetProperty("verified").GetInt32());
        Assert.AreEqual(71, counts.GetProperty("officialIdentityVerified").GetInt32());
        Assert.AreEqual(100, counts.GetProperty("simulatorIdentityVerified").GetInt32());
        Assert.AreEqual(3, counts.GetProperty("ambiguous").GetInt32());
        Assert.AreEqual(96, counts.GetProperty("unavailable").GetInt32());
        Assert.AreEqual(270, 171 + 3 + 96);
        var entries = root.GetProperty("entries").EnumerateArray().ToList();
        Assert.AreEqual(99, entries.Count);
        var ids = entries.Select(row => row.GetProperty("airportRecordId").GetString()!)
            .ToList();
        Assert.AreEqual(99, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(3, entries.Count(row =>
            row.GetProperty("ledgerStatus").GetString() == "ambiguous"));
        Assert.AreEqual(96, entries.Count(row =>
            row.GetProperty("ledgerStatus").GetString() == "unavailable"));
        foreach (var row in entries)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(
                row.GetProperty("reasonCategory").GetString()));
            Assert.IsTrue(row.GetProperty("resolutionPath").GetArrayLength() >= 1);
            Assert.IsFalse(string.IsNullOrWhiteSpace(
                row.GetProperty("requiredEvidence").GetString()));
            Assert.IsFalse(string.IsNullOrWhiteSpace(
                row.GetProperty("acceptance").GetString()));
        }
        var byId = entries.ToDictionary(
            row => row.GetProperty("airportRecordId").GetString()!);
        Assert.AreEqual("old-site-name-conflict",
            byId["CN-APT-0004"].GetProperty("reasonCategory").GetString());
        Assert.AreEqual("facility-without-runway",
            byId["CN-APT-0128"].GetProperty("reasonCategory").GetString());
        Assert.AreEqual("old-site-name-conflict",
            byId["CN-APT-0230"].GetProperty("reasonCategory").GetString());
        Assert.AreEqual("ZHEC",
            byId["CN-APT-0212"].GetProperty("knownSimulatorIdent").GetString());
        StringAssert.Contains(root.GetProperty("generatedFrom").GetString()!,
            "A2CCC7C625D40C9C50D55DE3904AB68BAD4D9343C7740F82AEB975BDAAF6FD35");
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
