using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AirportCatalogTests
{
    private static AirportCatalog LoadCatalog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json");
        return AirportCatalogJson.Deserialize(File.ReadAllText(path));
    }

    [TestMethod]
    public void OfficialAirportCatalogue_Contains270UniqueIdentityRecords()
    {
        var catalog = LoadCatalog();
        var result = new AirportCatalogValidator().Validate(catalog);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Issues));
        Assert.AreEqual(270, catalog.AirportRecords.Count);
        Assert.AreEqual(270, catalog.AirportRecords.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(270, catalog.AirportRecords.Select(item => item.AirportName).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(266, catalog.Baseline.ScheduledServiceAirportCount);
    }

    [TestMethod]
    public void AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence()
    {
        var catalog = LoadCatalog();
        var verified = catalog.AirportRecords.Where(item => item.CityMappingStatus == "verified").ToList();

        var expectedMappings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["北京首都国际机场"] = "北京",
            ["上海浦东国际机场"] = "上海",
            ["上海虹桥国际机场"] = "上海",
            ["广州白云国际机场"] = "广州",
            ["深圳宝安国际机场"] = "深圳",
            ["成都双流国际机场"] = "成都",
            ["成都天府国际机场"] = "成都",
            ["昆明长水国际机场"] = "昆明",
            ["杭州萧山国际机场"] = "杭州",
            ["武汉天河国际机场"] = "武汉",
            ["天津滨海国际机场"] = "天津",
            ["南京禄口国际机场"] = "南京",
            ["长沙黄花国际机场"] = "长沙",
            ["重庆江北国际机场"] = "重庆",
            ["青岛胶东国际机场"] = "青岛",
            ["海口美兰国际机场"] = "海口",
            ["三亚凤凰国际机场"] = "三亚",
            ["郑州新郑国际机场"] = "郑州",
            ["厦门高崎国际机场"] = "厦门",
            ["济南遥墙国际机场"] = "济南"
        };
        // Keep the original 20 evidence-backed mappings as regression fixtures, but do not
        // freeze the total count: the nationwide catalogue is expected to grow as new airports
        // are researched and independently verified.
        foreach (var (airportName, cityName) in expectedMappings)
            Assert.AreEqual(cityName, verified.Single(item => item.AirportName == airportName).CityName);

        Assert.IsTrue(verified.All(item => !string.IsNullOrWhiteSpace(item.CityName)));
        Assert.IsTrue(verified.All(item =>
            Uri.TryCreate(item.CityMappingSourceUrl, UriKind.Absolute, out var sourceUri)
            && sourceUri.Scheme == Uri.UriSchemeHttps),
            "Every verified city mapping must retain an HTTPS evidence URL.");
        Assert.IsTrue(catalog.AirportRecords
            .Where(item => item.CityMappingStatus == "not-verified")
            .All(item => item.CityName is null && item.CityMappingSourceUrl is null));
    }

    [TestMethod]
    public void AirportCatalogue_DoesNotInventScheduleOrSimulatorMatches()
    {
        var catalog = LoadCatalog();

        Assert.IsTrue(catalog.AirportRecords.All(item => item.ScheduledServiceStatus == "not-individually-verified"));
        Assert.IsTrue(catalog.AirportRecords.All(item => item.SimulatorAirportIdent is null));
        Assert.IsTrue(catalog.AirportRecords.All(item => item.SimulatorMatchStatus == "not-verified"));
    }

    [TestMethod]
    public void AirportCatalogue_PreservesOfficialPageProvenanceForAll27Pages()
    {
        var catalog = LoadCatalog();
        var result = new AirportCatalogValidator().Validate(catalog);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Issues));
        Assert.AreEqual(27, catalog.AirportRecords.Select(item => item.SourcePageNumber).Distinct().Count());
        Assert.IsTrue(catalog.AirportRecords.All(item => item.SourcePageNumber is >= 1 and <= 27));
    }

    [TestMethod]
    public void Validator_RejectsDuplicateAirportName()
    {
        var catalog = LoadCatalog();
        var duplicate = catalog.AirportRecords[1] with
        {
            AirportName = catalog.AirportRecords[0].AirportName
        };
        var changed = catalog with
        {
            AirportRecords = [catalog.AirportRecords[0], duplicate, .. catalog.AirportRecords.Skip(2)]
        };

        var result = new AirportCatalogValidator().Validate(changed);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "DUPLICATE_AIRPORT_NAME"));
    }

    [TestMethod]
    public void Validator_RejectsVerifiedCityWithoutSourceUrl()
    {
        var catalog = LoadCatalog();
        var changedRecord = catalog.AirportRecords[0] with
        {
            CityName = "测试城市",
            CityMappingStatus = "verified",
            CityMappingSourceUrl = null
        };
        var changed = catalog with
        {
            AirportRecords = [changedRecord, .. catalog.AirportRecords.Skip(1)]
        };

        var result = new AirportCatalogValidator().Validate(changed);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "CITY_MAPPING_SOURCE_REQUIRED"));
    }

    [TestMethod]
    public void Validator_RejectsUnverifiedSimulatorIdent()
    {
        var catalog = LoadCatalog();
        var changedRecord = catalog.AirportRecords[0] with
        {
            SimulatorAirportIdent = "ZXXX"
        };
        var changed = catalog with
        {
            AirportRecords = [changedRecord, .. catalog.AirportRecords.Skip(1)]
        };

        var result = new AirportCatalogValidator().Validate(changed);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "UNVERIFIED_SIMULATOR_IDENT"));
    }

    [TestMethod]
    public void Validator_RejectsRealFrequencyImportPolicy()
    {
        var catalog = LoadCatalog() with
        {
            FrequencyPolicy = new AirportCatalogFrequencyPolicy
            {
                Origin = "external",
                CopyRealFrequencies = true,
                ImportRealFrequencyTables = true,
                FrequencyMasterPath = "data/frequency-plan.json"
            }
        };

        var result = new AirportCatalogValidator().Validate(catalog);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "REAL_FREQUENCY_ORIGIN_FORBIDDEN"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "REAL_FREQUENCY_IMPORT_FORBIDDEN"));
    }


    [TestMethod]
    public void Validator_RejectsInvalidProvinceRegionAndAirportStatus()
    {
        var catalog = LoadCatalog();
        var changedRecord = catalog.AirportRecords[0] with
        {
            ProvinceOrMunicipality = "测试省",
            CaacRegion = "测试区",
            AirportStatus = "general-aviation"
        };
        var changed = catalog with
        {
            AirportRecords = [changedRecord, .. catalog.AirportRecords.Skip(1)]
        };

        var result = new AirportCatalogValidator().Validate(changed);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "INVALID_PROVINCE"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "INVALID_CAAC_REGION"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "INVALID_AIRPORT_STATUS"));
    }

    [TestMethod]
    public void Validator_RejectsInvalidScheduledServiceAndSimulatorStatuses()
    {
        var catalog = LoadCatalog();
        var changedRecord = catalog.AirportRecords[0] with
        {
            ScheduledServiceStatus = "unknown",
            SimulatorMatchStatus = "maybe"
        };
        var changed = catalog with
        {
            AirportRecords = [changedRecord, .. catalog.AirportRecords.Skip(1)]
        };

        var result = new AirportCatalogValidator().Validate(changed);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "INVALID_SCHEDULED_SERVICE_STATUS"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "INVALID_SIMULATOR_MATCH_STATUS"));
    }

    [TestMethod]
    public void Validator_RequiresSimulatorIdentWhenStatusIsVerifiedMatch()
    {
        var catalog = LoadCatalog();
        var changedRecord = catalog.AirportRecords[0] with
        {
            SimulatorMatchStatus = "verified-match",
            SimulatorAirportIdent = null
        };
        var changed = catalog with
        {
            AirportRecords = [changedRecord, .. catalog.AirportRecords.Skip(1)]
        };

        var result = new AirportCatalogValidator().Validate(changed);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "SIMULATOR_IDENT_REQUIRED"));
    }

    [TestMethod]
    public void Validator_AcceptsVerifiedSimulatorOnOneRecordWithoutFillingOthers()
    {
        var catalog = LoadCatalog();
        var changedRecord = catalog.AirportRecords[0] with
        {
            SimulatorMatchStatus = "verified-match",
            SimulatorAirportIdent = "TEST-IDENT"
        };
        var changed = catalog with
        {
            AirportRecords = [changedRecord, .. catalog.AirportRecords.Skip(1)]
        };

        var result = new AirportCatalogValidator().Validate(changed);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Issues));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "SIMULATOR_MATCH_PENDING"));
        Assert.IsFalse(result.Issues.Any(issue =>
            issue.Code == "UNVERIFIED_SIMULATOR_IDENT"
            && string.Equals(issue.Path, "airportRecords/0/simulatorAirportIdent", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void AirportCatalogueJson_RoundTripsAll270Records()
    {
        var original = LoadCatalog();

        var json = AirportCatalogJson.Serialize(original);
        var restored = AirportCatalogJson.Deserialize(json);

        Assert.AreEqual(original.AirportRecords.Count, restored.AirportRecords.Count);
        Assert.AreEqual(original.AirportRecords[269].AirportName, restored.AirportRecords[269].AirportName);
        Assert.AreEqual(original.AirportRecords[269].SourcePageUrl, restored.AirportRecords[269].SourcePageUrl);
    }
}
