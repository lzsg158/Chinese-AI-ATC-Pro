using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class GlobalAudioManagerTests
{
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

    private static AudioRequest Request(
        string id,
        AudioRole role,
        string text,
        AudioPriority priority = AudioPriority.Routine,
        DateTimeOffset? expiresAtUtc = null) =>
        new()
        {
            RequestId = id,
            Role = role,
            Text = text,
            Language = AtcPhraseologyLanguage.Chinese,
            Priority = priority,
            ExpiresAtUtc = expiresAtUtc
        };
}
