using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostCopilotChecklistWorkspaceTests
{
    [TestMethod]
    public void ReadingAndManualConfirmationShareOneStateWithoutAutoConfirm()
    {
        var workspace = new HostCopilotChecklistWorkspace();
        var initial = workspace.Snapshot();
        Assert.AreEqual(CopilotChecklistItemStatus.Pending, initial.Items[0].Status);
        Assert.IsFalse(initial.IsPhaseComplete);

        var read = workspace.ReadCurrent();
        Assert.AreEqual(CopilotChecklistActionStatus.Read, read.Status);
        Assert.IsFalse(string.IsNullOrWhiteSpace(read.SpokenText));
        Assert.AreEqual(CopilotChecklistItemStatus.ReadOut, read.Snapshot.Items[0].Status);
        Assert.IsFalse(read.Snapshot.IsPhaseComplete);

        var confirm = workspace.ConfirmCurrent();
        Assert.AreEqual(CopilotChecklistActionStatus.Confirmed, confirm.Status);
        Assert.AreEqual(CopilotChecklistItemStatus.Confirmed, confirm.Snapshot.Items[0].Status);
        Assert.AreEqual(CopilotChecklistItemStatus.Pending, confirm.Snapshot.Items[1].Status);
        Assert.IsTrue(confirm.Snapshot.Items[1].IsCurrent);
    }

    [TestMethod]
    public void ClassSwitchClearsConfirmationsAndReturnsToPreflight()
    {
        var workspace = new HostCopilotChecklistWorkspace();
        workspace.ConfirmCurrent();
        Assert.IsTrue(workspace.Snapshot().Items[0].Status == CopilotChecklistItemStatus.Confirmed);

        var switched = workspace.SetAircraftClass(ChecklistAircraftClass.Jet);
        Assert.AreEqual(CopilotChecklistActionStatus.Reset, switched.Status);
        Assert.AreEqual(ChecklistAircraftClass.Jet, switched.Snapshot.AircraftClass);
        Assert.AreEqual(CopilotChecklistPhase.Preflight, switched.Snapshot.Phase);
        Assert.IsTrue(switched.Snapshot.Items.All(item => item.Status == CopilotChecklistItemStatus.Pending));
        Assert.AreEqual(0, switched.Snapshot.Items.Count(item => item.Status == CopilotChecklistItemStatus.Confirmed));
    }

    [TestMethod]
    public void LandingReminderPersistsUntilLandingItemsConfirmedAndGoAroundResetsApproach()
    {
        var workspace = new HostCopilotChecklistWorkspace();
        workspace.SetPhase(CopilotChecklistPhase.Approach);
        var approach = workspace.Snapshot();
        Assert.IsNotNull(approach.LandingConfigurationReminder);
        Assert.IsTrue(approach.Items.Any(item => item.Definition.IsLandingConfiguration));

        foreach (var item in approach.Items.Where(item => item.Definition.IsLandingConfiguration).ToArray())
        {
            workspace.ConfirmCurrent();
        }

        var afterLandingItems = workspace.Snapshot();
        Assert.IsNull(afterLandingItems.LandingConfigurationReminder);

        workspace.SetPhase(CopilotChecklistPhase.Landing);
        workspace.ConfirmCurrent();
        var goAround = workspace.ReportGoAround();
        Assert.AreEqual(CopilotChecklistActionStatus.Reset, goAround.Status);
        Assert.AreEqual(CopilotChecklistPhase.Approach, goAround.Snapshot.Phase);
        Assert.IsNotNull(goAround.Snapshot.LandingConfigurationReminder);
        Assert.IsTrue(goAround.Snapshot.Items.All(item => item.Status == CopilotChecklistItemStatus.Pending));
    }

    [TestMethod]
    public void InvalidPhaseIsRejectedWithoutChangingCurrentState()
    {
        var workspace = new HostCopilotChecklistWorkspace();
        var saved = workspace.Snapshot();
        var rejected = workspace.SetPhase((CopilotChecklistPhase)999);
        Assert.AreEqual(CopilotChecklistActionStatus.Rejected, rejected.Status);
        Assert.AreEqual(saved.Phase, rejected.Snapshot.Phase);
    }
}
