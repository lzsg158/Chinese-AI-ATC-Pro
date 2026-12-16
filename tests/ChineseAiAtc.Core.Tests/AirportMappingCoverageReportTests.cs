using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AirportMappingCoverageReportTests
{
    private static readonly DateTimeOffset ReportTime =
        new(2026, 12, 16, 2, 30, 0, TimeSpan.Zero);

    private static AirportCatalog Catalog() => new()
    {
        AirportRecords =
        [
            new AirportCatalogRecord
            {
                Id = "CN-APT-0001",
                AirportName = "机场甲",
                ProvinceOrMunicipality = "四川",
                CaacRegion = "西南地区"
            },
            new AirportCatalogRecord
            {
                Id = "CN-APT-0002",
                AirportName = "机场乙",
                ProvinceOrMunicipality = "广东",
                CaacRegion = "中南地区"
            }
        ]
    };

    private static MsfsAirportFacilityRecord Facility(
        string icao,
        string name,
        string country) => new()
    {
        Icao = icao,
        ReportedIcao = icao,
        Region = icao[..2],
        AirportName = name,
        CityState = "测试城市",
        Country = country,
        Latitude = 30.1,
        Longitude = 110.2,
        ElevationM = 80,
        Runways = 1,
        TaxiPoints = 2,
        TaxiPaths = 1,
        ParkingSpots = 1,
        TaxiNames = 1,
        Jetways = 0,
        Starts = 1,
        Approaches = 0
    };

    private static MsfsAirportFacilityImportResult Import() 
    {
        var facilities = new[]
        {
            Facility("ZBAA", "机场甲", "China"),
            Facility("ZBZZ", "机场乙", "未知国家")
        };
        return new MsfsAirportFacilityImportResult
        {
            InventoryStatus = "complete",
            InventoryReportedRows = facilities.Length,
            InventoryValidRows = facilities.Length,
            InventoryInvalidRows = 0,
            InventoryRejectedPackets = 0,
            InventoryRecords = facilities.Select((facility, index) => new MsfsAirportInventoryRecord
            {
                Icao = facility.Icao,
                Region = facility.Region,
                Latitude = facility.Latitude,
                Longitude = facility.Longitude,
                ElevationM = facility.ElevationM,
                PacketIndex = 0,
                RowIndex = index
            }).ToList(),
            FacilityRecords = facilities.ToList(),
            FacilityResults = facilities.Select(facility => new MsfsAirportFacilityResult
            {
                Icao = facility.Icao,
                Region = facility.Region,
                Status = "complete",
                Reason = "test-complete"
            }).ToList(),
            SourceSha256 = new string('A', 64)
        };
    }

    [TestMethod]
    public void CoverageReport_SummarizesAutomaticAndUnresolvedAirportMappings()
    {
        var catalog = Catalog();
        var ledger = new MsfsAirportMappingDecisionService().ApplyImport(
            catalog, MsfsAirportMappingLedgerFactory.CreateEmpty(catalog), Import());

        var builder = new AirportMappingCoverageReportBuilder();
        var report = builder.Build(catalog, ledger, ReportTime);

        Assert.AreEqual(2, report.CatalogueAirportCount);
        Assert.AreEqual(2, report.LedgerAirportCount);
        Assert.AreEqual(1, report.FacilityVerifiedCount);
        Assert.AreEqual(1, report.AutoVerifiedCount);
        Assert.AreEqual(0, report.HumanVerifiedCount);
        Assert.AreEqual(1, report.SuggestedCount);
        Assert.AreEqual(50d, report.FacilityCoveragePercent);
        Assert.AreEqual(2, report.SceneNotVerifiedCount);
        Assert.AreEqual(1, report.Geometry.Runways.RecordsPresent);
        Assert.AreEqual(1, report.UnresolvedAirports.Count);
        Assert.AreEqual("CN-APT-0002", report.UnresolvedAirports[0].AirportRecordId);
        Assert.AreEqual(2, report.ByCaacRegion.Count);
        Assert.AreEqual(2, report.ByProvinceOrMunicipality.Count);
        Assert.AreEqual(ReportTime, report.GeneratedAtUtc);
    }

    [TestMethod]
    public void CoverageReport_ExportsMarkdownAndJsonWithIndependentSceneryStatus()
    {
        var catalog = Catalog();
        var ledger = new MsfsAirportMappingDecisionService().ApplyImport(
            catalog, MsfsAirportMappingLedgerFactory.CreateEmpty(catalog), Import());
        var builder = new AirportMappingCoverageReportBuilder();
        var report = builder.Build(catalog, ledger, ReportTime);

        var markdown = builder.ToMarkdown(report);
        var json = builder.ToJson(report);
        using var document = JsonDocument.Parse(json);

        StringAssert.Contains(markdown, "# 全国机场覆盖报告");
        StringAssert.Contains(markdown, "设施身份匹配");
        StringAssert.Contains(markdown, "REGION 须与四字母 ICAO 标识的前两位一致");
        Assert.IsFalse(markdown.Contains("Region 为 CN", StringComparison.Ordinal));
        StringAssert.Contains(markdown, "| 机坪 | 0 | 0 | 0 | 1 |");
        StringAssert.Contains(markdown, "已拒绝 | 不可用 |");
        StringAssert.Contains(markdown, "视觉地景状态");
        StringAssert.Contains(markdown, "不代表机场不存在");
        Assert.AreEqual(1, document.RootElement.GetProperty("autoVerifiedCount").GetInt32());
        Assert.AreEqual(50, document.RootElement.GetProperty("facilityCoveragePercent").GetDouble());
        Assert.AreEqual(2, document.RootElement.GetProperty("sceneNotVerifiedCount").GetInt32());
    }

    [TestMethod]
    public void CoverageReport_RejectsInvalidLedgerCounters()
    {
        var catalog = Catalog();
        var ledger = MsfsAirportMappingLedgerFactory.CreateEmpty(catalog) with
        {
            VerifiedMatchCount = 1
        };

        Assert.ThrowsException<InvalidDataException>(() =>
            new AirportMappingCoverageReportBuilder().Build(catalog, ledger, ReportTime));
    }

    [TestMethod]
    public void CoverageReport_RequiresUtcGenerationTimestamp()
    {
        var catalog = Catalog();
        var ledger = MsfsAirportMappingLedgerFactory.CreateEmpty(catalog);
        var localTime = new DateTimeOffset(2026, 12, 16, 10, 30, 0, TimeSpan.FromHours(8));

        Assert.ThrowsException<ArgumentException>(() =>
            new AirportMappingCoverageReportBuilder().Build(catalog, ledger, localTime));
    }
}
