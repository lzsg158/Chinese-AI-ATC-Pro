using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostManualRouteWorkspaceTests
{
    private const string From = "CN-APT-0046";
    private const string To = "CN-APT-0089";

    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    [TestMethod]
    public void LoadsCatalogAndListsAirportChoices()
    {
        var workspace = new HostManualRouteWorkspace(DataDirectory);
        workspace.Load();

        Assert.IsFalse(workspace.HadLoadWarning, workspace.LoadStatus);
        Assert.IsNotNull(workspace.Catalog);
        Assert.AreEqual(270, workspace.Airports.Count);
        Assert.IsTrue(workspace.Airports.Any(choice =>
            choice.Id == From && choice.DisplayName.Contains("·")));
        StringAssert.Contains(workspace.LoadStatus, "不激活");
    }

    [TestMethod]
    public void CreateInitialDraftKeepsUnresolvedInputAndOccurrences()
    {
        var workspace = Loaded();
        var draft = workspace.CreateInitialDraft(From, To, "SIM-NAV.1", "AB via:V1 CD AB");

        Assert.AreEqual("manual", draft.Source);
        Assert.IsFalse(draft.IsResolved);
        Assert.AreEqual(From, draft.OriginAirportId);
        Assert.AreEqual(To, draft.DestinationAirportId);
        Assert.AreEqual("SIM-NAV.1", draft.ClaimedNavigationVersion);
        Assert.AreEqual(1, workspace.CurrentRevision);
        Assert.AreEqual(3, draft.Waypoints.Count);
        Assert.AreEqual("V1", draft.Waypoints[1].Via);
        Assert.AreEqual(2, draft.Waypoints[2].Occurrence);
        Assert.AreEqual("AB", draft.Waypoints[2].Label);
        CollectionAssert.AreEqual(new[] { "AB", "via:V1", "CD", "AB" },
            HostManualRouteWorkspace.SplitTokens("AB via:V1 CD AB").ToArray());
    }

    [TestMethod]
    public void PreviewAndCommitReplaceWholeDraftAndRejectReplay()
    {
        var workspace = Loaded();
        workspace.CreateInitialDraft(From, To, "SIM-NAV.1", "A B");

        var review = workspace.PreviewEdit(To, From, "SIM-NAV.2", "A C");
        Assert.IsTrue(review.HasChanges);
        Assert.IsTrue(review.OriginChanged);
        Assert.IsTrue(review.DestinationChanged);
        Assert.IsTrue(review.ClaimedNavigationVersionChanged);
        Assert.AreEqual(1, workspace.CurrentRevision);
        Assert.AreEqual("SIM-NAV.1", workspace.CurrentDraft!.ClaimedNavigationVersion);

        Assert.IsTrue(workspace.Commit(review));
        Assert.AreEqual(2, workspace.CurrentRevision);
        Assert.AreEqual(To, workspace.CurrentDraft!.OriginAirportId);
        Assert.AreEqual("SIM-NAV.2", workspace.CurrentDraft.ClaimedNavigationVersion);

        Assert.IsFalse(workspace.Commit(review));
        Assert.AreEqual(2, workspace.CurrentRevision);
    }

    [TestMethod]
    public void InvalidPreviewAndInvalidNewDraftKeepExistingDraft()
    {
        var workspace = Loaded();
        workspace.CreateInitialDraft(From, To, "SIM-NAV.1", "A B");
        var before = workspace.CurrentDraft;

        Assert.ThrowsException<ArgumentException>(() =>
            workspace.PreviewEdit(From, To, "SIM-NAV.1", "ONLYONE"));
        Assert.AreSame(before, workspace.CurrentDraft);
        Assert.AreEqual(1, workspace.CurrentRevision);

        Assert.ThrowsException<ArgumentException>(() =>
            workspace.CreateInitialDraft(From, To, "SIM-NAV.2", "ONLYONE"));
        Assert.AreSame(before, workspace.CurrentDraft);
        Assert.AreEqual(1, workspace.CurrentRevision);
    }

    [TestMethod]
    public void PreviewRequiresAnExistingDraft()
    {
        var workspace = Loaded();

        Assert.IsFalse(workspace.HasDraft);
        Assert.ThrowsException<InvalidOperationException>(() =>
            workspace.PreviewEdit(From, To, "SIM-NAV.1", "A B"));
    }

    [TestMethod]
    public void MissingOrInvalidCatalogDoesNotAllowDrafting()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ca-atc-manual-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var workspace = new HostManualRouteWorkspace(directory);
            workspace.Load();

            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.IsNull(workspace.Catalog);
            Assert.AreEqual(0, workspace.Airports.Count);
            Assert.ThrowsException<InvalidOperationException>(() =>
                workspace.CreateInitialDraft(From, To, "SIM-NAV.1", "A B"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void WaypointEditsPreviewOnlyAndCommitInOrder()
    {
        var workspace = Loaded();
        workspace.CreateInitialDraft(From, To, "SIM-NAV.1", "A via:V1 B C");
        var baseline = workspace.CurrentDraft;

        var insert = workspace.PreviewInsertWaypoint(2, "X", "V2");
        Assert.IsNotNull(insert);
        Assert.IsTrue(insert.HasChanges);
        Assert.AreSame(baseline, workspace.CurrentDraft);
        Assert.AreEqual(1, workspace.CurrentRevision);
        Assert.AreEqual(3, workspace.CurrentDraft!.Waypoints.Count);
        var inserted = insert.Proposed.Waypoints;
        Assert.AreEqual(4, inserted.Count);
        Assert.AreEqual("A", inserted[0].Label);
        Assert.IsNull(inserted[0].Via);
        Assert.AreEqual("X", inserted[1].Label);
        Assert.AreEqual("V2", inserted[1].Via);
        Assert.AreEqual("B", inserted[2].Label);
        Assert.AreEqual("V1", inserted[2].Via);
        Assert.AreEqual("C", inserted[3].Label);
        Assert.IsTrue(workspace.Commit(insert));
        Assert.AreEqual(2, workspace.CurrentRevision);

        var replace = workspace.PreviewReplaceWaypoint(2, "Y", null);
        Assert.IsNotNull(replace);
        Assert.AreEqual("Y", replace.Proposed.Waypoints[1].Label);
        Assert.IsNull(replace.Proposed.Waypoints[1].Via);
        Assert.IsTrue(workspace.Commit(replace));

        var remove = workspace.PreviewRemoveWaypoint(1);
        Assert.IsNotNull(remove);
        var removed = remove.Proposed.Waypoints;
        Assert.AreEqual(3, removed.Count);
        Assert.AreEqual("Y", removed[0].Label);
        Assert.AreEqual("B", removed[1].Label);
        Assert.AreEqual("V1", removed[1].Via);
        Assert.IsTrue(workspace.Commit(remove));

        var move = workspace.PreviewMoveWaypoint(3, 1);
        Assert.IsNotNull(move);
        var moved = move.Proposed.Waypoints;
        Assert.AreEqual("C", moved[0].Label);
        Assert.AreEqual("Y", moved[1].Label);
        Assert.AreEqual("B", moved[2].Label);
        Assert.AreEqual("V1", moved[2].Via);
        Assert.IsTrue(workspace.Commit(move));

        var append = workspace.PreviewInsertWaypoint(4, "D", null);
        Assert.IsNotNull(append);
        Assert.AreEqual("D", append.Proposed.Waypoints[3].Label);
        Assert.IsTrue(workspace.Commit(append));
        Assert.AreEqual(6, workspace.CurrentRevision);
        Assert.AreEqual("D", workspace.CurrentDraft!.Waypoints[3].Label);
    }

    [TestMethod]
    public void InvalidWaypointEditsKeepCommittedDraft()
    {
        var workspace = Loaded();
        workspace.CreateInitialDraft(From, To, "SIM-NAV.1", "A B");
        var before = workspace.CurrentDraft;

        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewInsertWaypoint(0, "X", null));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewInsertWaypoint(4, "X", null));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewInsertWaypoint(1, "X", "V1"));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewInsertWaypoint(2, " ", null));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewInsertWaypoint(2, "BAD LABEL", null));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewRemoveWaypoint(0));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewRemoveWaypoint(3));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewRemoveWaypoint(1));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewReplaceWaypoint(3, "X", null));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewReplaceWaypoint(1, "X", "V1"));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewMoveWaypoint(0, 1));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewMoveWaypoint(1, 3));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewMoveWaypoint(1, 0));

        Assert.AreSame(before, workspace.CurrentDraft);
        Assert.AreEqual(1, workspace.CurrentRevision);

        var append = workspace.PreviewInsertWaypoint(3, "C", null);
        Assert.IsNotNull(append);
        Assert.AreEqual(3, append.Proposed.Waypoints.Count);
        var swap = workspace.PreviewMoveWaypoint(1, 2);
        Assert.IsNotNull(swap);
        Assert.AreEqual("B", swap.Proposed.Waypoints[0].Label);
        Assert.AreEqual("A", swap.Proposed.Waypoints[1].Label);
        Assert.AreSame(before, workspace.CurrentDraft);
        Assert.AreEqual(1, workspace.CurrentRevision);
    }

    [TestMethod]
    public void WaypointMoveAndRemoveRespectFirstWaypointAirwayRule()
    {
        var workspace = Loaded();
        workspace.CreateInitialDraft(From, To, "SIM-NAV.1", "A via:V1 B C");
        var before = workspace.CurrentDraft;

        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewMoveWaypoint(2, 1));
        Assert.ThrowsException<ArgumentException>(() => workspace.PreviewRemoveWaypoint(1));
        Assert.AreSame(before, workspace.CurrentDraft);

        var move = workspace.PreviewMoveWaypoint(3, 1);
        Assert.IsNotNull(move);
        Assert.AreEqual("C", move.Proposed.Waypoints[0].Label);
        Assert.AreEqual("A", move.Proposed.Waypoints[1].Label);
        Assert.AreEqual("B", move.Proposed.Waypoints[2].Label);
        Assert.AreEqual("V1", move.Proposed.Waypoints[2].Via);
        Assert.IsTrue(workspace.Commit(move));
        Assert.AreEqual(2, workspace.CurrentRevision);
    }

    [TestMethod]
    public void WaypointEditsRequireDraft()
    {
        var workspace = Loaded();

        Assert.ThrowsException<InvalidOperationException>(() =>
            workspace.PreviewInsertWaypoint(1, "A", null));
        Assert.ThrowsException<InvalidOperationException>(() =>
            workspace.PreviewReplaceWaypoint(1, "A", null));
        Assert.ThrowsException<InvalidOperationException>(() =>
            workspace.PreviewRemoveWaypoint(1));
        Assert.ThrowsException<InvalidOperationException>(() =>
            workspace.PreviewMoveWaypoint(1, 1));
    }

    private static HostManualRouteWorkspace Loaded()
    {
        var workspace = new HostManualRouteWorkspace(DataDirectory);
        workspace.Load();
        Assert.IsFalse(workspace.HadLoadWarning, workspace.LoadStatus);
        return workspace;
    }
}
