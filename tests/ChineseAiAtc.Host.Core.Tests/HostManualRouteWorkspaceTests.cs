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

    private static HostManualRouteWorkspace Loaded()
    {
        var workspace = new HostManualRouteWorkspace(DataDirectory);
        workspace.Load();
        Assert.IsFalse(workspace.HadLoadWarning, workspace.LoadStatus);
        return workspace;
    }
}
