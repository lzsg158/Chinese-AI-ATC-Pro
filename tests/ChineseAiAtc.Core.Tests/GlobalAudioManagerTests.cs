using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class GlobalAudioManagerTests
{
    [TestMethod]
    public void DeviceOwner_OnlyRealCallbacksReleaseSlotAndLateCompletionAfterStopIsCancelled()
    {
        var manager = new GlobalAudioManager(new GlobalAudioQueue(3));
        var device = manager.AttachDeviceOutput();
        var now = new DateTimeOffset(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);
        var startedEvents = 0;
        manager.PlaybackStarted += _ => startedEvents++;
        Assert.IsTrue(manager.Enqueue(new() { RequestId = "cabin", Text = "cabin", Role = AudioRole.CabinCrew,
            Priority = AudioPriority.Normal, OutputChannel = "cabin" }).IsEnqueued);
        Assert.IsTrue(manager.Enqueue(new() { RequestId = "routine", Text = "routine", Role = AudioRole.AtcController,
            Priority = AudioPriority.ControllerRoutine }).IsEnqueued);
        Assert.IsTrue(manager.Enqueue(new() { RequestId = "clearance", Text = "clearance", Role = AudioRole.AtcController,
            Priority = AudioPriority.High, OutputChannel = "radio" }).IsEnqueued);
        Assert.AreEqual(AudioQueueEnqueueStatus.QueueFull, manager.Enqueue(new() { RequestId = "full", Text = "full" }).Status);
        var active = device.StartNext(now);
        Assert.AreEqual("clearance", active.Request!.RequestId);
        Assert.AreEqual(0, startedEvents);
        Assert.IsFalse(manager.HasOutputStarted(active.PlaybackId!));
        Assert.AreEqual(AudioQueueEnqueueStatus.DuplicateRequestId, manager.Enqueue(active.Request).Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackAlreadyActive, device.StartNext(now).Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.DeviceManaged, manager.CompletePlayback(active.PlaybackId!).Status);
        Assert.IsTrue(device.ConfirmStarted(active.PlaybackId!));
        Assert.AreEqual(1, startedEvents);
        Assert.IsFalse(device.ConfirmStarted(active.PlaybackId!));
        Assert.AreEqual(AudioPlaybackOperationStatus.WaitingForStopConfirmation, manager.CancelPlayback(active.PlaybackId!).Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.DeviceManaged, manager.ConfirmStopped(active.PlaybackId!).Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackAlreadyActive, device.StartNext(now).Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.Cancelled, device.Finish(active.PlaybackId!, AudioPlaybackOperationStatus.Completed, now).Status);
        var routine = device.StartNext(now);
        Assert.AreEqual("routine", routine.Request!.RequestId);
        Assert.AreEqual(AudioPlaybackOperationStatus.Failed, device.Finish(routine.PlaybackId!, AudioPlaybackOperationStatus.Completed, now).Status);
        Assert.AreEqual("cabin", device.StartNext(now).Request!.RequestId);
        Assert.AreEqual(1, startedEvents);
    }

    [TestMethod]
    public void StartNext_EnforcesOneActivePlaybackAndExactCompletion()
    {
        var manager = new GlobalAudioManager();
        Assert.IsTrue(manager.Enqueue(Request("first", AudioRole.Copilot, "first")).IsEnqueued);
        Assert.IsTrue(manager.Enqueue(Request("second", AudioRole.Captain, "second")).IsEnqueued);

        var started = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        Assert.IsTrue(started.IsAccepted);
        Assert.IsNotNull(started.Request);
        Assert.IsFalse(string.IsNullOrWhiteSpace(started.PlaybackId));
        Assert.IsNotNull(manager.ActivePlayback);
        Assert.AreEqual(started.PlaybackId, manager.ActivePlayback!.PlaybackId);
        Assert.AreEqual(1, manager.PendingCount);

        var overlap = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackAlreadyActive, overlap.Status);
        Assert.IsFalse(overlap.IsAccepted);
        Assert.AreEqual(started.PlaybackId, overlap.PlaybackId);
        Assert.AreEqual(1, manager.PendingCount);

        var wrong = manager.CompletePlayback("not-the-active-id");
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackNotFound, wrong.Status);
        Assert.AreEqual(started.PlaybackId, manager.ActivePlayback!.PlaybackId);

        var completed = manager.CompletePlayback(started.PlaybackId!);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed, completed.Status);
        Assert.IsTrue(completed.IsAccepted);
        Assert.AreEqual(1, manager.PendingCount);
        Assert.IsNull(manager.ActivePlayback);

        var next = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, next.Status);
        Assert.AreEqual("second", next.Request!.RequestId);
        Assert.IsNotNull(manager.ActivePlayback);
    }

    [TestMethod]
    public void PendingRequests_ReturnsSchedulingOrderWithoutMovingQueue()
    {
        var manager = new GlobalAudioManager();
        Assert.IsTrue(manager.Enqueue(Request("first", AudioRole.Copilot, "first")).IsEnqueued);
        Assert.IsTrue(manager.Enqueue(Request("second", AudioRole.SystemAlert, "second")).IsEnqueued);

        var pending = manager.PendingRequests;
        Assert.AreEqual(2, pending.Count);
        Assert.AreEqual("first", pending[0].RequestId);
        Assert.AreEqual("second", pending[1].RequestId);
        Assert.AreEqual(2, manager.PendingCount);
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, manager.TryStartNext().Status);
        Assert.AreEqual(1, manager.PendingRequests.Count);
        Assert.AreEqual("second", manager.PendingRequests[0].RequestId);
    }

    [TestMethod]
    public void StartNext_UsesPriorityAndSkipsExpiredRequests()
    {
        var manager = new GlobalAudioManager();
        var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        manager.Enqueue(Request("routine", AudioRole.CabinCrew, "routine", AudioPriority.Routine));
        manager.Enqueue(Request(
            "expired-safety", AudioRole.SystemAlert, "expired",
            AudioPriority.SafetyCritical, now.AddSeconds(-1)));
        manager.Enqueue(Request(
            "valid-safety", AudioRole.SystemAlert, "valid safety",
            AudioPriority.SafetyCritical, now.AddMinutes(1)));

        var started = manager.TryStartNext(now);

        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        Assert.AreEqual("valid-safety", started.Request!.RequestId);
        Assert.AreEqual(1, manager.PendingCount);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed,
            manager.CompletePlayback(started.PlaybackId!).Status);
        Assert.AreEqual("routine", manager.TryStartNext(now).Request!.RequestId);
    }

    [TestMethod]
    public void FailureAndCancellationClearActiveThenAllowNextRequest()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request("a", AudioRole.Captain, "a"));
        manager.Enqueue(Request("b", AudioRole.Purser, "b"));
        manager.Enqueue(Request("c", AudioRole.SystemAlert, "c"));

        var first = manager.TryStartNext();
        var failed = manager.FailPlayback(first.PlaybackId!, "audio device lost");
        Assert.AreEqual(AudioPlaybackOperationStatus.Failed, failed.Status);
        Assert.AreEqual("audio device lost", failed.Message);
        Assert.IsNull(manager.ActivePlayback);
        Assert.IsNotNull(failed.Request);

        var second = manager.TryStartNext();
        Assert.AreEqual("b", second.Request!.RequestId);
        var cancelled = manager.CancelPlayback(second.PlaybackId!, "operator stopped");
        Assert.AreEqual(AudioPlaybackOperationStatus.Cancelled, cancelled.Status);
        Assert.AreEqual("operator stopped", cancelled.Message);
        Assert.IsNull(manager.ActivePlayback);

        var third = manager.TryStartNext();
        Assert.AreEqual("c", third.Request!.RequestId);
        var completed = manager.CompletePlayback(third.PlaybackId!);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed, completed.Status);
        Assert.IsNull(manager.ActivePlayback);
        Assert.AreEqual(0, manager.PendingCount);
        Assert.AreEqual(AudioPlaybackOperationStatus.NoPendingRequest, manager.TryStartNext().Status);
    }

    [TestMethod]
    public void InvalidOperationsDoNotChangeActiveOrPendingState()
    {
        var manager = new GlobalAudioManager();
        Assert.AreEqual(AudioPlaybackOperationStatus.NoPendingRequest, manager.TryStartNext().Status);
        Assert.ThrowsException<ArgumentException>(() => manager.CompletePlayback(" "));
        Assert.ThrowsException<ArgumentException>(() => manager.FailPlayback(" "));
        Assert.ThrowsException<ArgumentException>(() => manager.CancelPlayback(" "));

        manager.Enqueue(Request("only", AudioRole.Atis, "only"));
        var started = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackNotFound, manager.CompletePlayback("other").Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackNotFound, manager.FailPlayback("other").Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackNotFound, manager.CancelPlayback("other").Status);
        Assert.AreEqual(started.PlaybackId, manager.ActivePlayback!.PlaybackId);
        Assert.AreEqual(0, manager.PendingCount);
    }

    [TestMethod]
    public void HigherPriorityPendingRequest_RequiresStopConfirmationBeforePreemption()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request("routine", AudioRole.CabinCrew, "routine announcement"));
        var active = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, active.Status);

        var duplicate = manager.Enqueue(Request("routine", AudioRole.Captain, "duplicate active id"));
        Assert.AreEqual(AudioQueueEnqueueStatus.DuplicateRequestId, duplicate.Status);
        Assert.IsTrue(manager.Enqueue(Request(
            "safety", AudioRole.SystemAlert, "safety callout",
            AudioPriority.SafetyCritical)).IsEnqueued);

        var interruption = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.InterruptionRequired, interruption.Status);
        Assert.IsFalse(interruption.IsAccepted);
        Assert.AreEqual(active.PlaybackId, interruption.PlaybackId);
        Assert.AreEqual(active.PlaybackId, manager.ActivePlayback!.PlaybackId);
        Assert.IsTrue(manager.IsStopConfirmationPending);

        var waiting = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.WaitingForStopConfirmation, waiting.Status);
        Assert.AreEqual(active.PlaybackId, manager.ActivePlayback!.PlaybackId);

        var stopped = manager.ConfirmStopped(active.PlaybackId!);
        Assert.AreEqual(AudioPlaybackOperationStatus.Stopped, stopped.Status);
        Assert.IsTrue(stopped.IsAccepted);
        Assert.IsNull(manager.ActivePlayback);
        Assert.IsFalse(manager.IsStopConfirmationPending);
        Assert.AreEqual(1, manager.PendingCount);

        var safety = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, safety.Status);
        Assert.AreEqual("safety", safety.Request!.RequestId);
    }

    [TestMethod]
    public void ConfirmStopped_RestartPolicyRequeuesInterruptedRequestForLater()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request(
            "routine", AudioRole.CabinCrew, "routine announcement",
            interruptionPolicy: AudioInterruptionPolicy.Restart));
        var active = manager.TryStartNext();
        manager.Enqueue(Request(
            "safety", AudioRole.SystemAlert, "safety callout",
            AudioPriority.SafetyCritical));

        Assert.AreEqual(
            AudioPlaybackOperationStatus.InterruptionRequired,
            manager.TryStartNext().Status);
        var stopped = manager.ConfirmStopped(active.PlaybackId!);
        Assert.AreEqual(AudioPlaybackOperationStatus.Stopped, stopped.Status);
        StringAssert.Contains(stopped.Message, "重新排队");
        Assert.AreEqual(2, manager.PendingCount);

        var safety = manager.TryStartNext();
        Assert.AreEqual("safety", safety.Request!.RequestId);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed,
            manager.CompletePlayback(safety.PlaybackId!).Status);
        var restarted = manager.TryStartNext();
        Assert.AreEqual("routine", restarted.Request!.RequestId);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed,
            manager.CompletePlayback(restarted.PlaybackId!).Status);
    }

    [TestMethod]
    public void EqualOrLowerPriorityPendingRequests_DoNotRequestInterruption()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request("active", AudioRole.Copilot, "active", AudioPriority.Normal));
        var active = manager.TryStartNext();
        manager.Enqueue(Request("equal", AudioRole.Captain, "equal", AudioPriority.Normal));
        manager.Enqueue(Request("lower", AudioRole.CabinCrew, "lower", AudioPriority.Routine));

        var result = manager.TryStartNext();

        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackAlreadyActive, result.Status);
        Assert.IsFalse(manager.IsStopConfirmationPending);
        Assert.AreEqual(active.PlaybackId, manager.ActivePlayback!.PlaybackId);
        Assert.AreEqual(2, manager.PendingCount);
    }

    [TestMethod]
    public void ConfirmStopped_RejectsWhenNoInterruptionWasRequested()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request("active", AudioRole.Copilot, "active"));
        var active = manager.TryStartNext();

        var result = manager.ConfirmStopped(active.PlaybackId!);

        Assert.AreEqual(AudioPlaybackOperationStatus.StopNotRequested, result.Status);
        Assert.AreEqual(active.PlaybackId, manager.ActivePlayback!.PlaybackId);
        Assert.IsFalse(manager.IsStopConfirmationPending);

        manager.Enqueue(Request(
            "safety", AudioRole.SystemAlert, "safety", AudioPriority.SafetyCritical));
        Assert.AreEqual(
            AudioPlaybackOperationStatus.InterruptionRequired,
            manager.TryStartNext().Status);
        var wrong = manager.ConfirmStopped("not-the-active-id");
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackNotFound, wrong.Status);
        Assert.IsTrue(manager.IsStopConfirmationPending);
        Assert.AreEqual(active.PlaybackId, manager.ActivePlayback!.PlaybackId);
    }

    [TestMethod]
    public void PauseAndResume_RequireExactActiveIdAndPreserveSingleSlot()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request("first", AudioRole.Copilot, "first"));
        manager.Enqueue(Request("second", AudioRole.Captain, "second"));
        var active = manager.TryStartNext();

        var paused = manager.PausePlayback(active.PlaybackId!);
        Assert.AreEqual(AudioPlaybackOperationStatus.Paused, paused.Status);
        Assert.IsTrue(paused.IsAccepted);
        Assert.IsTrue(manager.IsActivePlaybackPaused);
        Assert.AreEqual(active.PlaybackId, manager.ActivePlayback!.PlaybackId);

        var blocked = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackPaused, blocked.Status);
        Assert.AreEqual(active.PlaybackId, manager.ActivePlayback!.PlaybackId);
        Assert.AreEqual(1, manager.PendingCount);
        Assert.AreEqual(AudioPlaybackOperationStatus.AlreadyPaused,
            manager.PausePlayback(active.PlaybackId!).Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackNotFound,
            manager.ResumePlayback("wrong-id").Status);

        var resumed = manager.ResumePlayback(active.PlaybackId!);
        Assert.AreEqual(AudioPlaybackOperationStatus.Resumed, resumed.Status);
        Assert.IsTrue(resumed.IsAccepted);
        Assert.IsFalse(manager.IsActivePlaybackPaused);
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackAlreadyActive,
            manager.TryStartNext().Status);
        Assert.AreEqual(0, manager.PlaybackHistory.Count);

        var completed = manager.CompletePlayback(active.PlaybackId!);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed, completed.Status);
        Assert.AreEqual(1, manager.PlaybackHistory.Count);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed,
            manager.PlaybackHistory[0].Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackNotFound,
            manager.PausePlayback(active.PlaybackId!).Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackNotFound,
            manager.ResumePlayback(active.PlaybackId!).Status);
    }

    [TestMethod]
    public void PausedPlayback_IsPreemptedOnlyAfterStopConfirmation()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request("routine", AudioRole.CabinCrew, "routine"));
        var active = manager.TryStartNext();
        manager.PausePlayback(active.PlaybackId!);
        manager.Enqueue(Request(
            "safety", AudioRole.SystemAlert, "safety", AudioPriority.SafetyCritical));

        var interruption = manager.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.InterruptionRequired, interruption.Status);

        Assert.AreEqual(
            AudioPlaybackOperationStatus.WaitingForStopConfirmation,
            manager.PausePlayback(active.PlaybackId!).Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.WaitingForStopConfirmation,
            manager.ResumePlayback(active.PlaybackId!).Status);

        var stopped = manager.ConfirmStopped(active.PlaybackId!);
        Assert.AreEqual(AudioPlaybackOperationStatus.Stopped, stopped.Status);
        Assert.IsFalse(manager.IsActivePlaybackPaused);
        Assert.AreEqual(1, manager.PlaybackHistory.Count);
        Assert.AreEqual(AudioPlaybackOperationStatus.Stopped,
            manager.PlaybackHistory[0].Status);
        Assert.AreEqual("safety", manager.TryStartNext().Request!.RequestId);
    }

    [TestMethod]
    public void PlaybackHistory_RecordsTerminalOutcomesWithTimestampsAndCanBeCleared()
    {
        var manager = new GlobalAudioManager();
        var t0 = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        manager.Enqueue(Request("completed", AudioRole.AtcController, "completed"));
        var completed = manager.TryStartNext(t0);
        manager.CompletePlayback(completed.PlaybackId!, t0.AddSeconds(1));

        manager.Enqueue(Request("failed", AudioRole.Purser, "failed"));
        var failed = manager.TryStartNext(t0.AddSeconds(2));
        manager.FailPlayback(failed.PlaybackId!, "device lost", t0.AddSeconds(3));

        manager.Enqueue(Request("cancelled", AudioRole.Captain, "cancelled"));
        var cancelled = manager.TryStartNext(t0.AddSeconds(4));
        manager.CancelPlayback(cancelled.PlaybackId!, "operator stopped", t0.AddSeconds(5));

        manager.Enqueue(Request("stopped", AudioRole.CabinCrew, "stopped"));
        var stopped = manager.TryStartNext(t0.AddSeconds(6));
        manager.Enqueue(Request(
            "safety", AudioRole.SystemAlert, "safety", AudioPriority.SafetyCritical));
        Assert.AreEqual(
            AudioPlaybackOperationStatus.InterruptionRequired,
            manager.TryStartNext(t0.AddSeconds(6)).Status);
        manager.ConfirmStopped(stopped.PlaybackId!, t0.AddSeconds(7));

        var history = manager.PlaybackHistory;
        Assert.AreEqual(4, history.Count);
        CollectionAssert.AreEqual(
            new[]
            {
                AudioPlaybackOperationStatus.Completed,
                AudioPlaybackOperationStatus.Failed,
                AudioPlaybackOperationStatus.Cancelled,
                AudioPlaybackOperationStatus.Stopped
            },
            history.Select(item => item.Status).ToArray());
        Assert.AreEqual(t0.AddSeconds(1), history[0].EndedAtUtc);
        Assert.AreEqual("device lost", history[1].Message);
        Assert.AreEqual(t0.AddSeconds(5), history[2].EndedAtUtc);
        StringAssert.Contains(history[3].Message, "丢弃");

        Assert.AreEqual(4, manager.ClearPlaybackHistory());
        Assert.AreEqual(0, manager.PlaybackHistory.Count);
    }

    [TestMethod]
    public void PlaybackHistory_IsBoundedToNewestEntries()
    {
        var manager = new GlobalAudioManager();
        var total = GlobalAudioManager.MaxPlaybackHistoryEntries + 2;
        for (var index = 0; index < total; index++)
        {
            manager.Enqueue(Request($"bounded-{index}", AudioRole.Copilot, "text"));
            var started = manager.TryStartNext();
            Assert.AreEqual(AudioPlaybackOperationStatus.Completed,
                manager.CompletePlayback(started.PlaybackId!).Status);
        }

        var history = manager.PlaybackHistory;
        Assert.AreEqual(GlobalAudioManager.MaxPlaybackHistoryEntries, history.Count);
        Assert.AreEqual("bounded-2", history[0].Request.RequestId);
        Assert.AreEqual($"bounded-{total - 1}", history[^1].Request.RequestId);
    }

    [TestMethod]
    public void Channels_PlayConcurrentlyWithoutOverlapWithinOneChannel()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request("a", AudioRole.Captain, "a", outputChannel: "A"));
        manager.Enqueue(Request("b", AudioRole.CabinCrew, "b", outputChannel: "B"));

        Assert.AreEqual(
            AudioPlaybackOperationStatus.NoPendingRequest,
            manager.TryStartNext().Status);
        var a = manager.TryStartNextForChannel("A");
        var b = manager.TryStartNextForChannel("B");
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, a.Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, b.Status);
        Assert.AreEqual(2, manager.ActivePlaybacks.Count);
        Assert.IsNull(manager.ActivePlayback);
        Assert.AreEqual(a.PlaybackId, manager.ActivePlaybackForChannel("A")!.PlaybackId);
        Assert.AreEqual(b.PlaybackId, manager.ActivePlaybackForChannel("B")!.PlaybackId);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.PlaybackAlreadyActive,
            manager.TryStartNextForChannel("A").Status);
        Assert.AreEqual(0, manager.PendingCount);

        Assert.AreEqual(
            AudioPlaybackOperationStatus.Completed,
            manager.CompletePlayback(a.PlaybackId!).Status);
        Assert.AreEqual(1, manager.ActivePlaybacks.Count);
        Assert.AreEqual(b.PlaybackId, manager.ActivePlaybackForChannel("B")!.PlaybackId);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.NoPendingRequest,
            manager.TryStartNextForChannel("A").Status);
    }

    [TestMethod]
    public void ChannelPreemption_IsScopedToTheSameChannel()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request("a-active", AudioRole.Captain, "a active", outputChannel: "A"));
        var a = manager.TryStartNextForChannel("A");
        manager.Enqueue(Request(
            "b-safety", AudioRole.SystemAlert, "b safety",
            AudioPriority.SafetyCritical, outputChannel: "B"));

        Assert.AreEqual(
            AudioPlaybackOperationStatus.PlaybackAlreadyActive,
            manager.TryStartNextForChannel("A").Status);
        Assert.IsFalse(manager.IsStopConfirmationPendingForChannel("A"));
        var b = manager.TryStartNextForChannel("B");
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, b.Status);
        Assert.AreEqual(a.PlaybackId, manager.ActivePlaybackForChannel("A")!.PlaybackId);

        manager.Enqueue(Request(
            "a-safety", AudioRole.SystemAlert, "a safety",
            AudioPriority.SafetyCritical, outputChannel: "A"));
        Assert.AreEqual(
            AudioPlaybackOperationStatus.InterruptionRequired,
            manager.TryStartNextForChannel("A").Status);
        Assert.IsTrue(manager.IsStopConfirmationPendingForChannel("A"));
        Assert.AreEqual(a.PlaybackId, manager.ActivePlaybackForChannel("A")!.PlaybackId);
        Assert.AreEqual(b.PlaybackId, manager.ActivePlaybackForChannel("B")!.PlaybackId);
    }

    [TestMethod]
    public void RestartAfterPreemption_KeepsTheOriginalChannel()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request(
            "a-routine", AudioRole.CabinCrew, "a routine",
            interruptionPolicy: AudioInterruptionPolicy.Restart,
            outputChannel: "A"));
        var active = manager.TryStartNextForChannel("A");
        manager.Enqueue(Request(
            "a-safety", AudioRole.SystemAlert, "a safety",
            AudioPriority.SafetyCritical, outputChannel: "A"));

        Assert.AreEqual(
            AudioPlaybackOperationStatus.InterruptionRequired,
            manager.TryStartNextForChannel("A").Status);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.Stopped,
            manager.ConfirmStopped(active.PlaybackId!).Status);
        Assert.AreEqual(2, manager.PendingCount);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.NoPendingRequest,
            manager.TryStartNextForChannel("B").Status);
        var safety = manager.TryStartNextForChannel("A");
        Assert.AreEqual("a-safety", safety.Request!.RequestId);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed,
            manager.CompletePlayback(safety.PlaybackId!).Status);
        var restarted = manager.TryStartNextForChannel("A");
        Assert.AreEqual("a-routine", restarted.Request!.RequestId);
        Assert.AreEqual("A", restarted.Request.OutputChannel);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed,
            manager.CompletePlayback(restarted.PlaybackId!).Status);
    }

    private static AudioRequest Request(
        string id,
        AudioRole role,
        string text,
        AudioPriority priority = AudioPriority.Routine,
        DateTimeOffset? expiresAtUtc = null,
        AudioInterruptionPolicy interruptionPolicy = AudioInterruptionPolicy.Cancel,
        string? outputChannel = null) =>
        new()
        {
            RequestId = id,
            Role = role,
            Text = text,
            Language = AtcPhraseologyLanguage.Chinese,
            Priority = priority,
            ExpiresAtUtc = expiresAtUtc,
            InterruptionPolicy = interruptionPolicy,
            OutputChannel = outputChannel
        };
}
