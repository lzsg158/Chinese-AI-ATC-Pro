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

    [TestMethod]
    public void EditShowsExactMetadataAndOrderedSlotsAndOnlyCommitsWholeReviewedDraft()
    {
        var catalog = Catalog();
        var old = ManualRouteDraft.Preview(catalog, From, To, "TEST", ["A", "B", "A", "E"]);
        var proposed = ManualRouteDraft.Preview(catalog, To, From, "TEST2", ["A", "via:V1", "C", "A"]);
        var editor = new ManualRouteDraftEditor(old);
        var baseline = editor.Current;
        var review = editor.PreviewEdit(baseline, proposed)!;
        Assert.IsTrue(review.OriginChanged && review.DestinationChanged && review.ClaimedNavigationVersionChanged);
        CollectionAssert.AreEqual(new ManualWaypointChange[]
        {
            new(2, new(2, "B", 1, null), new(2, "C", 1, "V1")),
            new(4, new(4, "E", 1, null), null)
        }, review.WaypointChanges.ToArray());
        Assert.AreSame(old, editor.Current.Draft);
        Assert.IsTrue(editor.TryCommit(review));
        Assert.AreSame(proposed, editor.Current.Draft);
        Assert.AreEqual(2L, editor.Current.Revision);
        Assert.IsFalse(editor.Current.Draft.IsResolved);

        var extended = ManualRouteDraft.Preview(catalog, To, From, "TEST2", ["A", "via:V1", "C", "A", "D"]);
        var addition = editor.PreviewEdit(editor.Current, extended)!.WaypointChanges.Single();
        Assert.AreEqual(new ManualWaypointChange(4, null, new(4, "D", 1, null)), addition);
    }

    [TestMethod]
    public void CannotRebaseStaleFormsOrReuseAReviewAfterEditingBackToSameContents()
    {
        var catalog = Catalog();
        var original = ManualRouteDraft.Preview(catalog, From, To, "TEST", ["A", "B"]);
        var revised = ManualRouteDraft.Preview(catalog, From, To, "TEST", ["A", "via:V1", "B"]);
        var editor = new ManualRouteDraftEditor(original);
        var baseline = editor.Current;
        var review = editor.PreviewEdit(baseline, revised)!;
        Assert.IsFalse(new ManualRouteDraftEditor(original).TryCommit(review));
        Assert.IsTrue(editor.TryCommit(review));
        Assert.IsNull(editor.PreviewEdit(baseline, revised));
        Assert.IsTrue(editor.TryCommit(editor.PreviewEdit(editor.Current, original)!));
        Assert.IsFalse(editor.TryCommit(review));
        Assert.AreSame(original, editor.Current.Draft);
        Assert.AreEqual(3L, editor.Current.Revision);
    }

    [TestMethod]
    public void RejectsUnchangedDraftAndOnlyOneConcurrentReviewCanWin()
    {
        var catalog = Catalog();
        var original = ManualRouteDraft.Preview(catalog, From, To, "TEST", ["A", "B"]);
        var editor = new ManualRouteDraftEditor(original);
        var baseline = editor.Current;
        var same = ManualRouteDraft.Preview(catalog, From, To, "TEST", ["A", "B"]);
        Assert.IsFalse(editor.TryCommit(editor.PreviewEdit(baseline, same)!));
        Assert.AreSame(baseline, editor.Current);
        var edits = new[] { "C", "D" }.Select(label => editor.PreviewEdit(baseline,
            ManualRouteDraft.Preview(catalog, From, To, "TEST", ["A", label]))!).ToArray();
        var commits = new bool[2];
        Parallel.For(0, edits.Length, i => commits[i] = editor.TryCommit(edits[i]));
        Assert.AreEqual(1, commits.Count(committed => committed));
        Assert.AreEqual(2L, editor.Current.Revision);
        Assert.AreSame(edits[Array.IndexOf(commits, true)].Proposed, editor.Current.Draft);
    }

    [TestMethod]
    public void RejectsAnEditFromAnotherCatalogueVersion()
    {
        var original = Catalog();
        var changed = AirportCatalogJson.Deserialize(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json"))
                .Replace($"\"catalogVersion\": \"{original.CatalogVersion}\"",
                    $"\"catalogVersion\": \"{original.CatalogVersion}-test\""));
        Assert.AreNotEqual(original.CatalogVersion, changed.CatalogVersion);
        var editor = new ManualRouteDraftEditor(ManualRouteDraft.Preview(original, From, To, "TEST", ["A", "B"]));
        var proposed = ManualRouteDraft.Preview(changed, From, To, "TEST", ["A", "C"]);
        Assert.IsNull(editor.PreviewEdit(editor.Current, proposed));
        Assert.AreEqual(1L, editor.Current.Revision);
    }
}
