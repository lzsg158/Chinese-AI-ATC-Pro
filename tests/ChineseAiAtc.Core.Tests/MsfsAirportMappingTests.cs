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

        Assert.AreEqual(270, ledger.AirportMappings.Count);
        Assert.AreEqual(270, ledger.PendingMatchCount);
        Assert.AreEqual(0, ledger.VerifiedMatchCount);
        Assert.AreEqual(0, MsfsAirportMappingLedgerValidator.Validate(ledger, catalog).Count);
    }

    [TestMethod]
    public void JsonlImporter_RequiresCompleteFacilityResultAndRetainsRegion()
    {
        var result = new MsfsAirportFacilityJsonlImporter().Import(Jsonl("测试机场", "complete"));

        Assert.AreEqual("complete", result.InventoryStatus);
        Assert.AreEqual(1, result.InventoryRecords.Count);
        Assert.AreEqual(1, result.FacilityRecords.Count);
        Assert.AreEqual("CN", result.FacilityRecords[0].Region);
        Assert.IsTrue(result.HasCompleteFacilityScan);
        Assert.AreEqual(0, result.Issues.Count);
    }

    [TestMethod]
    public void JsonlImporter_ResolvesMissingInventoryRegionFromUniqueFacilityIdentity()
    {
        var jsonl = Jsonl("测试机场", "complete")
            .Replace("\"icao\":\"ZTEST\",\"region\":\"CN\",\"lat\":30.1",
                "\"icao\":\"ZTEST\",\"region\":\"\",\"lat\":30.1");
        var result = new MsfsAirportFacilityJsonlImporter().Import(jsonl);

        Assert.IsTrue(result.HasCompleteFacilityScan);
        Assert.AreEqual("CN", result.InventoryRecords.Single().Region);
        Assert.AreEqual("CN", result.FacilityRecords.Single().Region);
        Assert.AreEqual("CN", result.FacilityResults.Single().Region);
    }

    [TestMethod]
    public void JsonlImporter_AllowsAnEmptyRegionWhenAllUniqueFacilityRecordsOmitIt()
    {
        var jsonl = Jsonl("测试机场", "complete").Replace("\"region\":\"CN\"", "\"region\":\"\"");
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
        var import = CompleteImport("ZTEST", "CN", "测试机场");

        var suggestion = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, import).Single();

        Assert.AreEqual(MsfsAirportMappingStatuses.SuggestedNeedsReview, suggestion.Status);
        Assert.AreEqual("ZTEST", suggestion.Icao);
        Assert.AreEqual("CN", suggestion.Region);
    }

    [TestMethod]
    public void MatchPlanner_RefusesToDeclareNoMatchFromPartialGlobalCoverage()
    {
        var catalog = SingleAirportCatalog("目标机场");
        var import = CompleteImport("ZTEST", "CN", "其他机场") with { InventoryStatus = "partial" };

        var suggestion = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, import).Single();

        Assert.AreEqual("pending-incomplete-facility-scan", suggestion.Status);
    }

    [TestMethod]
    public void MatchPlanner_DoesNotUseUnreadableLocalizedFacilityNameAsEvidence()
    {
        var catalog = SingleAirportCatalog("目标机场");
        var import = CompleteImport("ZTEST", "CN", "??????") with
        {
            FacilityRecords = [CompleteImport("ZTEST", "CN", "??????").FacilityRecords[0] with { AirportName = "??????" }]
        };

        var suggestion = new AirportFacilityMatchPlanner().CreateSuggestions(catalog, import).Single();

        Assert.AreEqual("pending-unreadable-facility-names", suggestion.Status);
        Assert.IsNull(suggestion.Icao);
    }

    [TestMethod]
    public void MatchPlanner_ReportsAmbiguousFacilityNamesInsteadOfChoosingOne()
    {
        var catalog = SingleAirportCatalog("测试机场");
        var firstImport = CompleteImport("ZAAA", "CN", "测试机场");
        var first = firstImport.FacilityRecords[0];
        var second = first with { Icao = "ZBBB", ReportedIcao = "ZBBB", Region = "ZZ" };
        var secondInventory = firstImport.InventoryRecords[0] with { Icao = "ZBBB", Region = "ZZ", RowIndex = 1 };
        var secondResult = firstImport.FacilityResults[0] with { Icao = "ZBBB", Region = "ZZ" };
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
        var import = CompleteImport("ZTEST", "CN", "其他机场");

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
        {"type":"airportInventory","source":"MSFS2024_SIMCONNECT","icao":"ZTEST","region":"CN","lat":30.1,"lon":110.2,"elevationM":80,"packetIndex":0,"rowIndex":0}
        {"type":"airportInventoryResult","status":"complete","reason":"all_sdk_packets_received","reportedRows":1,"validRows":1,"invalidRows":0,"rejectedPackets":0}
        {"type":"facility","icao":"ZTEST","kind":"airport","index":0,"lat":30.1,"lon":110.2,"elevationM":80,"reportedIcao":"ZTEST","name64":"{{name}}","region":"CN","cityState":"测试省","country":"测试国家","closed":0,"runways":1,"taxiPoints":2,"taxiPaths":1,"parkingSpots":1,"taxiNames":0,"jetways":0,"starts":1,"approaches":0}
        {"type":"facilityResult","icao":"ZTEST","region":"CN","status":"{{facilityStatus}}","reason":"sdk_end"}
        """;
}