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
    public void AirportCatalogue_DoesNotInventCityScheduleOrSimulatorMatches()
    {
        var catalog = LoadCatalog();

        Assert.IsTrue(catalog.AirportRecords.All(item => item.CityName is null));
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
