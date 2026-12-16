using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class ManualRouteDraftTests
{
    private const string From = "CN-APT-0046", To = "CN-APT-0089";

    private static AirportCatalog Catalog() => AirportCatalogJson.Deserialize(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json")));

    [TestMethod]
    public void PreservesExactOrderOccurrenceAndAirwayWithoutResolvingNavigation()
    {
        var catalog = Catalog();
        string[] route = ["Ab", "via:V1", "B", "ab", "Ab"];
        var draft = ManualRouteDraft.Preview(catalog, From, To, "Sim-Nav.1", route);
        route[0] = "MUTATED";
        Assert.AreEqual("manual", draft.Source);
        Assert.IsFalse(draft.IsResolved);
        Assert.AreEqual(From, draft.OriginAirportId);
        Assert.AreEqual(To, draft.DestinationAirportId);
        Assert.AreEqual("Sim-Nav.1", draft.ClaimedNavigationVersion);
        Assert.AreEqual(catalog.CatalogVersion, draft.CatalogVersion);
        CollectionAssert.AreEqual(new ManualWaypoint[]
        {
            new(1, "Ab", 1, null), new(2, "B", 1, "V1"),
            new(3, "ab", 1, null), new(4, "Ab", 2, null)
        }, draft.Waypoints.ToArray());
        Assert.ThrowsException<NotSupportedException>(() => ((IList<ManualWaypoint>)draft.Waypoints).Clear());
    }

    [TestMethod]
    public void InvalidEntryNeverChangesAnExistingDraft()
    {
        var catalog = Catalog();
        var prior = ManualRouteDraft.Preview(catalog, From, To, "TEST", ["X", "Y"]);
        string[][] invalid =
        [
            [], ["A"], ["A", "A"], ["A", "via:V1", "A"], ["via:T1", "B"],
            ["A", "via:T1"], ["X", "via:T1", "via:T2", "Y"], ["A", "via:", "B"],
            ["A", " B"], ["A", "B C"], ["A", "B\n"], ["A", "../a"], ["A", "B.pln"],
            ["A", ""], ["A", null!], ["A", new string('A', 65)], ["A", "via:" + new string('T', 65), "B"]
        ];
        foreach (var tokens in invalid)
            Assert.ThrowsException<ArgumentException>(() => ManualRouteDraft.Preview(catalog, From, To, "TEST", tokens));
        Assert.AreEqual(2, prior.Waypoints.Count);
        Assert.AreEqual("Y", prior.Waypoints[1].Label);
    }

    [TestMethod]
    public void OnlyExactRegisteredAirportIdsAndExplicitVersionAreAccepted()
    {
        var catalog = Catalog();
        foreach (var origin in new[] { "CN-APT-0000", "cn-apt-0046", "CN-APT-0046 ", "ZBAD", "" })
            Assert.ThrowsException<ArgumentException>(() => ManualRouteDraft.Preview(catalog, origin, To, "TEST", ["A", "B"]));
        Assert.ThrowsException<ArgumentException>(() => ManualRouteDraft.Preview(catalog, From, "CN-APT-0271", "TEST", ["A", "B"]));
        foreach (var version in new[] { "", " V1", "A B", ".", "1/2", new string('V', 65) })
            Assert.ThrowsException<ArgumentException>(() => ManualRouteDraft.Preview(catalog, From, To, version, ["A", "B"]));
        catalog.AirportRecords.RemoveAt(0);
        Assert.ThrowsException<ArgumentException>(() => ManualRouteDraft.Preview(catalog, From, To, "TEST", ["A", "B"]));
    }

    [TestMethod]
    public void DraftLimitIsCheckedOnPointsAsWellAsTokens()
    {
        var catalog = Catalog();
        var maximum = Enumerable.Range(1, 256).Select(i => $"F{i}").ToArray();
        var withAirways = maximum.SelectMany((p, i) => i == 0 ? new[] { p } : new[] { "via:T1", p }).ToArray();
        Assert.AreEqual(256, ManualRouteDraft.Preview(catalog, From, To, "TEST", withAirways).Waypoints.Count);
        Assert.ThrowsException<ArgumentException>(() => ManualRouteDraft.Preview(catalog, From, To, "TEST", [.. maximum, "F257"]));
        Assert.ThrowsException<ArgumentException>(() => ManualRouteDraft.Preview(catalog, From, To, "TEST", [.. withAirways, "F257"]));
    }
}
