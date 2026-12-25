using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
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

    [TestMethod]
    public void AutoReadQueuesCopilotTextAndNeverConfirms()
    {
        var audio = new GlobalAudioManager();
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var workspace = new HostCopilotChecklistWorkspace(audio: audio, utcNow: () => now);

        var result = workspace.SetPhase(CopilotChecklistPhase.Taxi);

        Assert.AreEqual(CopilotChecklistActionStatus.PhaseChanged, result.Status);
        Assert.AreEqual(1, audio.PendingRequests.Count);
        var request = audio.PendingRequests[0];
        Assert.AreEqual(AudioRole.Copilot, request.Role);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, request.Language);
        Assert.AreEqual(AudioPriority.Routine, request.Priority);
        Assert.AreEqual(result.SpokenText, request.Text);
        Assert.AreEqual(now.AddSeconds(30), request.ExpiresAtUtc);
        var snapshot = workspace.Snapshot();
        Assert.AreEqual(CopilotChecklistItemStatus.ReadOut, snapshot.Items[0].Status);
        Assert.IsFalse(snapshot.Items[0].Status == CopilotChecklistItemStatus.Confirmed);
        Assert.IsFalse(snapshot.IsPhaseComplete);
    }

    [TestMethod]
    public void ConfirmingAutoReadsNextItemAndCompletesWithoutResidualRequests()
    {
        var audio = new GlobalAudioManager();
        var workspace = new HostCopilotChecklistWorkspace(audio: audio);
        workspace.SetPhase(CopilotChecklistPhase.Taxi);

        var firstConfirm = workspace.ConfirmCurrent();
        var afterFirst = workspace.Snapshot();
        Assert.AreEqual(CopilotChecklistItemStatus.Confirmed, afterFirst.Items[0].Status);
        Assert.AreEqual(CopilotChecklistItemStatus.ReadOut, afterFirst.Items[1].Status);
        Assert.AreEqual(1, audio.PendingRequests.Count);
        Assert.AreEqual(afterFirst.Items[1].Definition.Prompt, audio.PendingRequests[0].Text);
        Assert.AreEqual(CopilotChecklistActionStatus.Confirmed, firstConfirm.Status);

        while (workspace.Snapshot().Items.Any(item => item.Status != CopilotChecklistItemStatus.Confirmed))
        {
            workspace.ConfirmCurrent();
        }

        Assert.IsTrue(workspace.Snapshot().IsPhaseComplete);
        Assert.AreEqual(0, audio.PendingRequests.Count);
    }

    [TestMethod]
    public void DisabledAutoReadStillQueuesExplicitManualRead()
    {
        var audio = new GlobalAudioManager();
        var workspace = new HostCopilotChecklistWorkspace(audio: audio) { AutoReadEnabled = false };

        workspace.SetPhase(CopilotChecklistPhase.Taxi);
        Assert.AreEqual(0, audio.PendingRequests.Count);

        var read = workspace.ReadCurrent();
        Assert.AreEqual(CopilotChecklistActionStatus.Read, read.Status);
        Assert.AreEqual(1, audio.PendingRequests.Count);
        Assert.AreEqual(read.SpokenText, audio.PendingRequests[0].Text);
    }

    [TestMethod]
    public void PhaseChangeReplacesThePendingChecklistPrompt()
    {
        var audio = new GlobalAudioManager();
        var workspace = new HostCopilotChecklistWorkspace(audio: audio);
        workspace.SetPhase(CopilotChecklistPhase.Taxi);
        var firstRequestId = audio.PendingRequests[0].RequestId;

        workspace.SetPhase(CopilotChecklistPhase.Takeoff);

        Assert.AreEqual(1, audio.PendingRequests.Count);
        Assert.AreNotEqual(firstRequestId, audio.PendingRequests[0].RequestId);
        Assert.AreEqual(workspace.Snapshot().Items[0].Definition.Prompt, audio.PendingRequests[0].Text);
    }

    [TestMethod]
    public void RevalidatingForAircraftChangeClearsConfirmationsAndAppliesLinkedClass()
    {
        var workspace = new HostCopilotChecklistWorkspace();
        workspace.SetPhase(CopilotChecklistPhase.Taxi);
        workspace.ConfirmCurrent();

        var sameClass = workspace.RevalidateForAircraftChange(ChecklistAircraftClass.SinglePiston);
        Assert.AreEqual(CopilotChecklistActionStatus.Reset, sameClass.Status);
        Assert.AreEqual(ChecklistAircraftClass.SinglePiston, sameClass.Snapshot.AircraftClass);
        Assert.AreEqual(CopilotChecklistPhase.Preflight, sameClass.Snapshot.Phase);
        Assert.IsTrue(sameClass.Snapshot.Items.All(item => item.Status == CopilotChecklistItemStatus.Pending));

        var changedClass = workspace.RevalidateForAircraftChange(ChecklistAircraftClass.Jet);
        Assert.AreEqual(ChecklistAircraftClass.Jet, changedClass.Snapshot.AircraftClass);
        Assert.IsTrue(changedClass.Snapshot.Items.All(item => item.Status == CopilotChecklistItemStatus.Pending));
    }
}
