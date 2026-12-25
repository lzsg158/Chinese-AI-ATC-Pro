using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAudioPlaybackWorkspaceTests
{
    [TestMethod]
    public void ControlsDriveSharedManagerAndExposeActivePendingAndHistory()
    {
        var manager = new GlobalAudioManager();
        var workspace = new HostAudioPlaybackWorkspace(manager);
        Assert.IsTrue(workspace.EnqueueDemo(AudioRole.Preview, "第一段").IsEnqueued);
        Assert.IsTrue(workspace.EnqueueDemo(AudioRole.Purser, "第二段").IsEnqueued);

        var queued = workspace.Snapshot();
        Assert.AreEqual(2, queued.PendingRequests.Count);
        Assert.AreEqual(0, queued.ActivePlaybacks.Count);

        var started = workspace.StartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        Assert.IsNotNull(started.PlaybackId);
        var active = workspace.Snapshot();
        Assert.AreEqual(1, active.ActivePlaybacks.Count);
        Assert.AreEqual(1, active.PendingRequests.Count);
        Assert.AreEqual("第二段", active.PendingRequests[0].Text);

        Assert.AreEqual(
            AudioPlaybackOperationStatus.Paused,
            workspace.Pause(started.PlaybackId!).Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.Resumed,
            workspace.Resume(started.PlaybackId!).Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.Completed,
            workspace.Complete(started.PlaybackId!).Status);

        var completed = workspace.Snapshot();
        Assert.AreEqual(0, completed.ActivePlaybacks.Count);
        Assert.AreEqual(1, completed.History.Count);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed, completed.History[0].Status);
        Assert.AreEqual("第一段", completed.History[0].Request.Text);

        Assert.AreEqual(1, workspace.ClearHistory());
        Assert.AreEqual(0, workspace.Snapshot().History.Count);
    }

    [TestMethod]
    public void FailCancelAndPendingRemovalAreExplicitAndExact()
    {
        var manager = new GlobalAudioManager();
        var workspace = new HostAudioPlaybackWorkspace(manager);
        Assert.IsTrue(workspace.EnqueueDemo(AudioRole.Preview, "失败演示").IsEnqueued);
        Assert.IsTrue(workspace.EnqueueDemo(AudioRole.Preview, "取消演示").IsEnqueued);

        var started = workspace.StartNext();
        Assert.AreEqual(
            AudioPlaybackOperationStatus.Failed,
            workspace.Fail(started.PlaybackId!, "模拟输出失败").Status);
        Assert.AreEqual(1, workspace.Snapshot().History.Count);
        Assert.AreEqual(AudioPlaybackOperationStatus.Failed, workspace.Snapshot().History[0].Status);

        var next = workspace.StartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Cancelled, workspace.Cancel(next.PlaybackId!).Status);
        Assert.AreEqual(2, workspace.Snapshot().History.Count);

        Assert.IsTrue(workspace.EnqueueDemo(AudioRole.Preview, "待移除").IsEnqueued);
        var pending = workspace.Snapshot().PendingRequests.Last();
        Assert.IsTrue(workspace.RemovePending(pending.RequestId));
        Assert.AreEqual(0, workspace.Snapshot().PendingRequests.Count);
    }

    [TestMethod]
    public void PauseResumeRequireExactActivePlaybackIdAndPendingListIsReadOnlyCopy()
    {
        var manager = new GlobalAudioManager();
        var workspace = new HostAudioPlaybackWorkspace(manager);
        Assert.IsTrue(workspace.EnqueueDemo(AudioRole.Preview, "活动演示").IsEnqueued);
        var started = workspace.StartNext();

        Assert.AreEqual(
            AudioPlaybackOperationStatus.PlaybackNotFound,
            workspace.Pause("not-active").Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.PlaybackNotFound,
            workspace.Resume("not-active").Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.Paused,
            workspace.Pause(started.PlaybackId!).Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.AlreadyPaused,
            workspace.Pause(started.PlaybackId!).Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.Resumed,
            workspace.Resume(started.PlaybackId!).Status);
    }

    [TestMethod]
    public void ConfirmStoppedAppliesInterruptionPolicyAndRequiresExactPlayback()
    {
        var manager = new GlobalAudioManager();
        var workspace = new HostAudioPlaybackWorkspace(manager);
        Assert.IsTrue(workspace.EnqueueDemo(
            AudioRole.Purser,
            "普通广播",
            AudioPriority.Routine,
            interruptionPolicy: AudioInterruptionPolicy.Restart).IsEnqueued);
        var first = workspace.StartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, first.Status);

        Assert.IsTrue(workspace.EnqueueDemo(
            AudioRole.SystemAlert,
            "安全提示",
            AudioPriority.High).IsEnqueued);
        var preempt = workspace.StartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.InterruptionRequired, preempt.Status);
        Assert.IsTrue(workspace.Snapshot().IsStopConfirmationPending);

        Assert.AreEqual(
            AudioPlaybackOperationStatus.PlaybackNotFound,
            workspace.ConfirmStopped("not-active").Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.Stopped,
            workspace.ConfirmStopped(first.PlaybackId!).Status);
        Assert.IsFalse(workspace.Snapshot().IsStopConfirmationPending);
        Assert.IsTrue(workspace.Snapshot().PendingRequests.Any(r => r.Text == "普通广播"));

        var high = workspace.StartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, high.Status);
        Assert.AreEqual("安全提示", high.Request!.Text);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed, workspace.Complete(high.PlaybackId!).Status);
        var restarted = workspace.StartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, restarted.Status);
        Assert.AreEqual("普通广播", restarted.Request!.Text);
    }

    [TestMethod]
    public void ExpiredConsoleRequestIsDiscardedAndNonDefaultChannelPreemptionIsVisible()
    {
        var manager = new GlobalAudioManager();
        var workspace = new HostAudioPlaybackWorkspace(manager);
        Assert.IsTrue(workspace.EnqueueDemo(
            AudioRole.Preview,
            "过期广播",
            expiresAtUtc: DateTimeOffset.UtcNow.AddSeconds(-1)).IsEnqueued);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.NoPendingRequest,
            workspace.StartNext().Status);

        Assert.IsTrue(workspace.EnqueueDemo(
            AudioRole.CabinCrew,
            "通道广播",
            AudioPriority.Normal,
            "COM1").IsEnqueued);
        var channel = workspace.StartNext("COM1");
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, channel.Status);
        Assert.IsTrue(workspace.EnqueueDemo(
            AudioRole.SystemAlert,
            "通道安全提示",
            AudioPriority.High,
            "COM1").IsEnqueued);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.InterruptionRequired,
            workspace.StartNext("COM1").Status);
        Assert.IsTrue(workspace.Snapshot().IsStopConfirmationPending);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.Cancelled,
            workspace.Cancel(channel.PlaybackId!).Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.Started,
            workspace.StartNext("COM1").Status);
    }

    [TestMethod]
    public void ControllerReplyJoinsSharedQueueAsAtcTextWithoutClaimingPlayback()
    {
        var manager = new GlobalAudioManager();
        var workspace = new HostAudioPlaybackWorkspace(manager);
        var routing = new AtcPilotMessageRoutingResult
        {
            Status = AtcPilotMessageRoutingStatus.Processed,
            AircraftKey = "a320",
            Callsign = "CCA123",
            Response = new AtcResponse
            {
                Callsign = "CCA123",
                Text = "CCA123，滑行道A，跑道36L，可以起飞。",
                Language = AtcPhraseologyLanguage.Chinese
            }
        };

        var queued = workspace.EnqueueControllerReply(routing);

        Assert.IsTrue(queued.IsEnqueued);
        Assert.AreEqual(1, workspace.Snapshot().PendingRequests.Count);
        var request = workspace.Snapshot().PendingRequests[0];
        Assert.AreEqual(AudioRole.AtcController, request.Role);
        Assert.AreEqual(AudioPriority.High, request.Priority);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, request.Language);
        Assert.AreEqual(routing.Response.Text, request.Text);
        Assert.IsNull(request.ExpiresAtUtc);
        Assert.AreEqual(0, workspace.Snapshot().ActivePlaybacks.Count);

        Assert.IsTrue(workspace.EnqueueDemo(AudioRole.CabinCrew, "客舱广播").IsEnqueued);
        Assert.AreEqual(2, workspace.Snapshot().PendingRequests.Count);
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, workspace.StartNext().Status);
        Assert.AreEqual(AudioRole.AtcController, workspace.Snapshot().ActivePlaybacks[0].Request.Role);
    }

    [TestMethod]
    public void ControllerReplyRejectsResultsThatWereNotProcessedOrHaveNoUsableLanguage()
    {
        var manager = new GlobalAudioManager();
        var workspace = new HostAudioPlaybackWorkspace(manager);

        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidText,
            workspace.EnqueueControllerReply(null).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidText,
            workspace.EnqueueControllerReply(new AtcPilotMessageRoutingResult
            {
                Status = AtcPilotMessageRoutingStatus.AircraftNotFound
            }).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidText,
            workspace.EnqueueControllerReply(new AtcPilotMessageRoutingResult
            {
                Status = AtcPilotMessageRoutingStatus.Processed,
                Response = new AtcResponse { Text = "   " }
            }).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidLanguage,
            workspace.EnqueueControllerReply(new AtcPilotMessageRoutingResult
            {
                Status = AtcPilotMessageRoutingStatus.Processed,
                Response = new AtcResponse
                {
                    Text = "CCA123, cleared.",
                    Language = (AtcPhraseologyLanguage)99
                }
            }).Status);
        Assert.AreEqual(0, workspace.Snapshot().PendingRequests.Count);
    }
}

