using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MsfsAirportMappingTests
{
    private static AirportCatalog LoadCatalog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json");
        return AirportCatalogJson.Deserialize(File.ReadAllText(path));
    }

    [TestMethod]
    public void EmptyMappingLedger_CoversAll270AirportCandidatesWithoutInventingMatches()
    {
        var catalog = LoadCatalog();
        var ledger = MsfsAirportMappingLedgerFactory.CreateEmpty(catalog);

        Assert.AreEqual(270, ledger.AirportCount);
        Assert.AreEqual(0, ledger.VerifiedMatchCount);
        Assert.AreEqual(270, ledger.PendingMatchCount);
        Assert.AreEqual(270, ledger.AirportMappings.Count);
        Assert.IsTrue(ledger.AirportMappings.All(entry => entry.Geometry.Aprons == "unknown"));
        Assert.IsTrue(ledger.AirportMappings.All(entry =>
            entry.MatchStatus == "pending-msfs-data"
            && entry.Facility is null
            && entry.SceneStatus == "not-verified"
            && entry.Evidence is null));
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(ledger, catalog).Count);
    }

    [TestMethod]
    public void RepositoryMappingLedger_DeserializesAndCoversAll270Candidates()
    {
        var catalog = LoadCatalog();
        var path = Path.Combine(AppContext.BaseDirectory, "data", "msfs-airport-mapping.json");
        var ledger = MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(path));

        var issues = MsfsAirportMappingLedgerValidator.Validate(ledger, catalog);
        Assert.AreEqual(0, issues.Count, string.Join(", ", issues));
        var expectedIds = Enumerable.Range(1, 270).Select(index => $"CN-APT-{index:D4}").ToArray();
        CollectionAssert.AreEquivalent(expectedIds, catalog.AirportRecords.Select(record => record.Id).ToArray());
        CollectionAssert.AreEquivalent(expectedIds, ledger.AirportMappings.Select(row => row.AirportRecordId).ToArray());

        var report = new AirportMappingCoverageReportBuilder().Build(catalog, ledger);
        Assert.AreEqual(expectedIds.Length, report.CatalogueAirportCount);
        Assert.AreEqual(expectedIds.Length, report.LedgerAirportCount);
        Assert.AreEqual(ledger.VerifiedMatchCount, report.FacilityVerifiedCount);
        Assert.AreEqual(ledger.PendingMatchCount, report.PendingCount);
        var aprons = report.Geometry.Aprons;
        Assert.AreEqual(report.FacilityVerifiedCount,
            aprons.RecordsPresent + aprons.Partial + aprons.NoRecords + aprons.Unknown);
    }

    [TestMethod]
    [DataRow("", "unknown")]
    [DataRow(",\"aprons\":null", "unknown")]
    [DataRow(",\"aprons\":0", "no-records")]
    [DataRow(",\"aprons\":2", "records-present")]
    public void ApronCount_TravelsFromScanToReportIndependentlyOfParking(string field, string expected)
    {
        var jsonl = Jsonl("测试机场", "complete").Replace("测试国家", "China")
            .Replace("\"jetways\":0", "\"jetways\":0" + field);
        var catalog = SingleAirportCatalog("测试机场");
        var scan = new MsfsAirportFacilityJsonlImporter().Import(jsonl);
        Assert.IsTrue(scan.HasCompleteFacilityScan);
        var ledger = new MsfsAirportMappingDecisionService().ApplyImport(
            catalog, MsfsAirportMappingLedgerFactory.CreateEmpty(catalog), scan);
        var restored = MsfsAirportMappingLedgerJson.Deserialize(MsfsAirportMappingLedgerJson.Serialize(ledger));
        var row = restored.AirportMappings.Single();
        Assert.AreEqual(MsfsAirportMappingStatuses.VerifiedMatch, row.MatchStatus);
        Assert.AreEqual(expected, row.Geometry.Aprons);
        Assert.AreEqual("records-present", row.Geometry.Parking);
        var builder = new AirportMappingCoverageReportBuilder();
        var report = builder.Build(catalog, restored);
        Assert.AreEqual(expected == "unknown" ? 1 : 0, report.Geometry.Aprons.Unknown);
        Assert.AreEqual(expected == "no-records" ? 1 : 0, report.Geometry.Aprons.NoRecords);
        Assert.AreEqual(expected == "records-present" ? 1 : 0, report.Geometry.Aprons.RecordsPresent);
        StringAssert.Contains(builder.ToMarkdown(report), "| 机坪 |");
        StringAssert.Contains(builder.ToJson(report), "\"aprons\"");
    }

    [TestMethod]
    [DataRow("-1")]
    [DataRow("1.5")]
    [DataRow("\"3\"")]
    [DataRow("2147483648")]
    public void InvalidApronCount_PreventsAutomaticMatch(string value)
    {
        var scan = new MsfsAirportFacilityJsonlImporter().Import(Jsonl("测试机场", "complete")
            .Replace("\"jetways\":0", "\"jetways\":0,\"aprons\":" + value));
        Assert.IsFalse(scan.HasCompleteFacilityScan);
        CollectionAssert.Contains(scan.Issues, "INVALID_AIRPORT_FACILITY_ROOT");
    }

    [TestMethod]
    public void Import_BatchResolvesMissingRegionsWithoutRelyingOnInputOrder()
    {
        const int size = 3000;
        var lines = new List<string>();
        for (var i = 0; i < size; i++)
        {
            var rows = Jsonl("测试机场", "complete").Replace("ZBAA", $"SIM{i:D5}")
                .Split('\n', StringSplitOptions.TrimEntries);
            lines.Add(rows[0].Replace("\"region\":\"ZB\"", "\"region\":\"\"")
                .Replace("\"rowIndex\":0", $"\"rowIndex\":{i}"));
            lines.Add(rows[2].Replace("\"parkingSpots\":1", $"\"parkingSpots\":{i}"));
            lines.Add(rows[3].Replace("\"region\":\"ZB\"", "\"region\":\"\""));
        }
        lines.Reverse();
        lines.Add(Jsonl("测试机场", "complete").Split('\n')[1]
            .Replace("\"reportedRows\":1", $"\"reportedRows\":{size}")
            .Replace("\"validRows\":1", $"\"validRows\":{size}"));
        var scan = new MsfsAirportFacilityJsonlImporter().Import(string.Join("\n", lines));
        Assert.IsTrue(scan.HasCompleteFacilityScan, string.Join(", ", scan.Issues.Take(5)));
        Assert.AreEqual(size, scan.FacilityRecords.Count);
        Assert.IsTrue(scan.FacilityRecords.All(f => f.Region == "ZB" && f.Icao == $"SIM{f.ParkingSpots:D5}"));
        Assert.IsTrue(scan.InventoryRecords.All(item => item.Region == "ZB"));
        Assert.IsTrue(scan.FacilityResults.All(item => item.Region == "ZB"));
    }

    [TestMethod]
    public void Import_DuplicateRootsAndMalformedLinesCannotProduceCompleteScan()
    {
        var jsonl = Jsonl("测试机场", "complete");
        var scan = new MsfsAirportFacilityJsonlImporter().Import(jsonl + "\n" + jsonl.Split('\n')[2] + "\nnull");
        Assert.IsFalse(scan.HasCompleteFacilityScan);
        Assert.AreEqual(0, scan.FacilityRecords.Count);
        CollectionAssert.Contains(scan.Issues, "DUPLICATE_AIRPORT_FACILITY_ROOT");
        CollectionAssert.Contains(scan.Issues, "INVALID_JSON_LINE");
    }

    [TestMethod]
    public void JsonlImporter_RecognizesEscapedChineseNameAndCountryWithStrictIdentityChecks()
    {
        var text = Jsonl(@"\u6D4B\u8BD5\u673A\u573A", "complete")
            .Replace("测试国家", @"\u4E2D\u56FD");
        var catalog = SingleAirportCatalog("测试机场");
        var scan = new MsfsAirportFacilityJsonlImporter().Import(text);
        Assert.AreEqual("测试机场", scan.FacilityRecords.Single().AirportName);
        var match = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, scan).Single();
        Assert.IsTrue(match.AutoVerified);
        var bad = new MsfsAirportFacilityJsonlImporter().Import(text.Replace(@"\u6D4B", @"\uFFFD"));
        Assert.IsFalse(bad.HasCompleteFacilityScan);
        var pending = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, bad).Single();
        Assert.IsFalse(pending.AutoVerified);
        Assert.AreEqual(MsfsAirportMappingStatuses.PendingUnreadableFacilityNames, pending.Status);
    }

    [TestMethod]
    public void JsonlImporter_RequiresCompleteFacilityResultAndRetainsRegion()
    {
        var result = new MsfsAirportFacilityJsonlImporter().Import(Jsonl("测试机场", "complete"));

        Assert.AreEqual("complete", result.InventoryStatus);
        Assert.AreEqual(1, result.InventoryRecords.Count);
        Assert.AreEqual(1, result.FacilityRecords.Count);
        Assert.AreEqual("ZB", result.FacilityRecords[0].Region);
        Assert.IsTrue(result.HasCompleteFacilityScan);
        Assert.AreEqual(0, result.Issues.Count);
    }

    [TestMethod]
    public void JsonlImporter_CandidateScopeNeverProvesGlobalCompletion()
    {
        var jsonl = Jsonl("测试机场", "complete") + "\n"
            + """{"type":"airportInventoryScope","scope":"mainland-icao-prefix-candidates-v1","coverageProven":false}""";
        var result = new MsfsAirportFacilityJsonlImporter().Import(jsonl);
        Assert.IsFalse(result.HasCompleteFacilityScan);
        Assert.AreEqual(1, result.FacilityRecords.Count);
        CollectionAssert.Contains(result.Issues, "SCOPED_CANDIDATE_SCAN_NOT_GLOBAL");
    }

    [TestMethod]
    public void JsonlImporter_ResolvesMissingInventoryRegionFromUniqueFacilityIdentity()
    {
        var jsonl = Jsonl("测试机场", "complete")
            .Replace("\"icao\":\"ZBAA\",\"region\":\"ZB\",\"lat\":30.1",
                "\"icao\":\"ZBAA\",\"region\":\"\",\"lat\":30.1");
        var result = new MsfsAirportFacilityJsonlImporter().Import(jsonl);

        Assert.IsTrue(result.HasCompleteFacilityScan);
        Assert.AreEqual("ZB", result.InventoryRecords.Single().Region);
        Assert.AreEqual("ZB", result.FacilityRecords.Single().Region);
        Assert.AreEqual("ZB", result.FacilityResults.Single().Region);
    }

    [TestMethod]
    public void JsonlImporter_AllowsAnEmptyRegionWhenAllUniqueFacilityRecordsOmitIt()
    {
        var jsonl = Jsonl("测试机场", "complete").Replace("\"region\":\"ZB\"", "\"region\":\"\"");
        var result = new MsfsAirportFacilityJsonlImporter().Import(jsonl);

        Assert.IsTrue(result.HasCompleteFacilityScan);
        Assert.AreEqual(string.Empty, result.InventoryRecords.Single().Region);
        Assert.AreEqual(string.Empty, result.FacilityRecords.Single().Region);
        Assert.AreEqual(string.Empty, result.FacilityResults.Single().Region);
    }

    [TestMethod]
    public void JsonlImporter_DoesNotTrustPartialFacilityRows()
    {
        var result = new MsfsAirportFacilityJsonlImporter().Import(Jsonl("测试机场", "partial"));

        Assert.AreEqual(0, result.FacilityRecords.Count);
        Assert.IsFalse(result.HasCompleteFacilityScan);
    }

    [TestMethod]
    public void MatchPlanner_ProducesReviewableExactNameSuggestionButNeverAutoAccepts()
    {
        var catalog = SingleAirportCatalog("测试机场");
        var import = CompleteImport("ZBAA", "ZB", "测试机场");

        var suggestion = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, import).Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.SuggestedNeedsReview, suggestion.Status);
        Assert.AreEqual("ZBAA", suggestion.Icao);
        Assert.AreEqual("ZB", suggestion.Region);
    }

    [TestMethod]
    public void MatchPlanner_RefusesToDeclareNoMatchFromPartialGlobalCoverage()
    {
        var catalog = SingleAirportCatalog("目标机场");
        var import = CompleteImport("ZBAA", "ZB", "其他机场") with { InventoryStatus = "partial" };

        var suggestion = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, import).Single();

        Assert.AreEqual("pending-incomplete-facility-scan", suggestion.Status);
    }

    [TestMethod]
    public void MatchPlanner_DoesNotUseUnreadableLocalizedFacilityNameAsEvidence()
    {
        var catalog = SingleAirportCatalog("目标机场");
        var import = CompleteImport("ZBAA", "ZB", "??????") with
        {
            FacilityRecords = [CompleteImport("ZBAA", "ZB", "??????").FacilityRecords[0] with { AirportName = "??????" }]
        };

        var suggestion = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, import).Single();

        Assert.AreEqual("pending-unreadable-facility-names", suggestion.Status);
        Assert.IsNull(suggestion.Icao);
    }

    [TestMethod]
    public void MatchPlanner_ReportsAmbiguousFacilityNamesInsteadOfChoosingOne()
    {
        var catalog = SingleAirportCatalog("测试机场");
        var firstImport = CompleteImport("ZBAA", "ZB", "测试机场");
        var first = firstImport.FacilityRecords[0];
        var second = first with { Icao = "ZBZZ", ReportedIcao = "ZBZZ", Region = "ZB" };
        var secondInventory = firstImport.InventoryRecords[0] with { Icao = "ZBZZ", Region = "ZB", RowIndex = 1 };
        var secondResult = firstImport.FacilityResults[0] with { Icao = "ZBZZ", Region = "ZB" };
        var import = firstImport with
        {
            InventoryReportedRows = 2,
            InventoryValidRows = 2,
            InventoryRecords = [firstImport.InventoryRecords[0], secondInventory],
            FacilityRecords = [first, second],
            FacilityResults = [firstImport.FacilityResults[0], secondResult]
        };

        var suggestion = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, import).Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.Ambiguous, suggestion.Status);
        Assert.IsNull(suggestion.Icao);
    }

    [TestMethod]
    public void MatchPlanner_DeclaresNoMatchOnlyAfterEveryInventoryFacilityHasReadableCompleteDetails()
    {
        var catalog = SingleAirportCatalog("目标机场");
        var import = CompleteImport("ZBAA", "ZB", "其他机场");

        var suggestion = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, import).Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.NoExactNameCandidate, suggestion.Status);
    }

    private static AirportCatalog SingleAirportCatalog(string name) => new()
    {
        AirportRecords = [new AirportCatalogRecord { Id = "CN-APT-0001", AirportName = name }]
    };

    private static MsfsAirportFacilityImportResult CompleteImport(string icao, string region, string airportName)
    {
        var inventory = new MsfsAirportInventoryRecord
        {
            Icao = icao, Region = region, Latitude = 30.1, Longitude = 110.2,
            ElevationM = 80, PacketIndex = 0, RowIndex = 0
        };
        var facility = new MsfsAirportFacilityRecord
        {
            Icao = icao, ReportedIcao = icao, Region = region, AirportName = airportName,
            CityState = "测试省", Country = "测试国家", Latitude = 30.1, Longitude = 110.2,
            ElevationM = 80, Runways = 1, TaxiPoints = 2, TaxiPaths = 1, ParkingSpots = 1
        };
        var result = new MsfsAirportFacilityResult
        {
            Icao = icao, Region = region, Status = "complete", Reason = "sdk_end"
        };
        return new MsfsAirportFacilityImportResult
        {
            InventoryStatus = "complete",
            InventoryReportedRows = 1,
            InventoryValidRows = 1,
            InventoryInvalidRows = 0,
            InventoryRejectedPackets = 0,
            InventoryRecords = [inventory],
            FacilityRecords = [facility],
            FacilityResults = [result]
        };
    }

    private static string Jsonl(string name, string facilityStatus) => $$"""
        {"type":"airportInventory","source":"MSFS2024_SIMCONNECT","icao":"ZBAA","region":"ZB","lat":30.1,"lon":110.2,"elevationM":80,"packetIndex":0,"rowIndex":0}
        {"type":"airportInventoryResult","status":"complete","reason":"all_sdk_packets_received","reportedRows":1,"validRows":1,"invalidRows":0,"rejectedPackets":0}
        {"type":"facility","icao":"ZBAA","kind":"airport","index":0,"lat":30.1,"lon":110.2,"elevationM":80,"reportedIcao":"ZBAA","name64":"{{name}}","region":"ZB","cityState":"测试省","country":"测试国家","closed":0,"runways":1,"taxiPoints":2,"taxiPaths":1,"parkingSpots":1,"taxiNames":0,"jetways":0,"starts":1,"approaches":0}
        {"type":"facilityResult","icao":"ZBAA","region":"ZB","status":"{{facilityStatus}}","reason":"sdk_end"}
        """;
}