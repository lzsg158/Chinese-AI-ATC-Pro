using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAirportMappingLedgerStoreTests
{
    [TestMethod]
    public void LoadActive_UsesBundledLedgerWhenUserLedgerIsMissing()
    {
        var catalog = Catalog();
        var bundled = MsfsAirportMappingLedgerFactory.CreateEmpty(catalog);
        var missing = Path.Combine(Path.GetTempPath(), "atc-no-ledger-" + Guid.NewGuid().ToString("N") + ".json");

        var ledger = HostAirportMappingLedgerStore.LoadActive(
            catalog, bundled, out var source, missing);

        Assert.AreSame(bundled, ledger);
        StringAssert.Contains(source, "内置映射账本");
    }

    [TestMethod]
    public void LoadActive_LoadsValidUserLedger()
    {
        var catalog = Catalog();
        var bundled = MsfsAirportMappingLedgerFactory.CreateEmpty(catalog);
        var path = Path.Combine(Path.GetTempPath(), "atc-ledger-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, MsfsAirportMappingLedgerJson.Serialize(bundled));

            var ledger = HostAirportMappingLedgerStore.LoadActive(
                catalog, bundled, out var source, path);

            Assert.AreNotSame(bundled, ledger);
            Assert.AreEqual(bundled.AirportMappings.Count, ledger.AirportMappings.Count);
            Assert.AreEqual(0, ledger.VerifiedMatchCount);
            StringAssert.Contains(source, path);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public void LoadActive_ReportsAndIgnoresInvalidUserLedger()
    {
        var catalog = Catalog();
        var bundled = MsfsAirportMappingLedgerFactory.CreateEmpty(catalog);
        var path = Path.Combine(Path.GetTempPath(), "atc-bad-ledger-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, "{\"schemaVersion\":2}");

            var ledger = HostAirportMappingLedgerStore.LoadActive(
                catalog, bundled, out var source, path);

            Assert.AreSame(bundled, ledger);
            StringAssert.Contains(source, "用户映射账本不可用");
            StringAssert.Contains(source, "不会据此猜测机场");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static AirportCatalog Catalog() =>
        new()
        {
            CatalogId = "test",
            AirportRecords =
            [
                new AirportCatalogRecord { Id = "CN-APT-0001", AirportName = "测试机场" }
            ]
        };
}
