using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class GlobalAudioQueueTests
{
    [TestMethod]
    public void Enqueue_AllVoiceRolesShareOneFifoQueue()
    {
        var queue = new GlobalAudioQueue();
        var requests = new[]
        {
            Request("atc-1", AudioRole.AtcController, "国航1234，可以滑行。"),
            Request("copilot-1", AudioRole.Copilot, "Flaps one."),
            Request("captain-1", AudioRole.Captain, "Ladies and gentlemen, welcome aboard."),
            Request("purser-1", AudioRole.Purser, "Cabin crew, prepare for departure."),
            Request("cabin-1", AudioRole.CabinCrew, "请系好安全带。"),
            Request("alert-1", AudioRole.SystemAlert, "Terrain, pull up."),
            Request("atis-1", AudioRole.Atis, "Information Alpha."),
            Request("preview-1", AudioRole.Preview, "Voice preview.")
        };

        foreach (var request in requests)
            Assert.IsTrue(queue.Enqueue(request).IsEnqueued);
        Assert.AreEqual(requests.Length, queue.Count);

        CollectionAssert.AreEqual(
            requests.Select(request => request.RequestId).ToArray(),
            queue.Snapshot().Select(request => request.RequestId).ToArray());

        for (var index = 0; index < requests.Length; index++)
        {
            Assert.IsTrue(queue.TryDequeue(out var dequeued));
            Assert.AreEqual(requests[index], dequeued);
        }

        Assert.AreEqual(0, queue.Count);
        Assert.IsFalse(queue.TryDequeue(out var empty));
        Assert.IsNull(empty);
    }

    [TestMethod]
    public void Enqueue_DuplicatePendingIdIsRejectedWithoutReplacingOriginal()
    {
        var queue = new GlobalAudioQueue();
        Assert.IsTrue(queue.Enqueue(Request("same-id", AudioRole.Captain, "first")).IsEnqueued);

        var duplicate = queue.Enqueue(Request("same-id", AudioRole.CabinCrew, "second"));

        Assert.AreEqual(AudioQueueEnqueueStatus.DuplicateRequestId, duplicate.Status);
        Assert.IsFalse(duplicate.IsEnqueued);
        Assert.AreEqual(1, queue.Count);
        Assert.AreEqual("first", queue.Snapshot()[0].Text);
        Assert.AreEqual(AudioRole.Captain, queue.Snapshot()[0].Role);

        Assert.IsTrue(queue.TryDequeue(out _));
        Assert.IsTrue(queue.Enqueue(Request("same-id", AudioRole.CabinCrew, "second")).IsEnqueued);
    }

    [TestMethod]
    public void Enqueue_RejectsInvalidRequestsWithoutMutatingQueue()
    {
        var queue = new GlobalAudioQueue();
        Assert.ThrowsException<ArgumentNullException>(() => queue.Enqueue(null));

        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidRequestId,
            queue.Enqueue(Request(" ", AudioRole.Captain, "text")).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidRequestId,
            queue.Enqueue(Request(new string('x', GlobalAudioQueue.MaxRequestIdLength + 1), AudioRole.Captain, "text")).Status);
        var maxId = queue.Enqueue(Request(
            new string('y', GlobalAudioQueue.MaxRequestIdLength), AudioRole.Captain, "max-id"));
        Assert.IsTrue(maxId.IsEnqueued);
        Assert.AreEqual(1, queue.Count);

        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidRole,
            queue.Enqueue(Request("bad-role", (AudioRole)999, "text")).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidPriority,
            queue.Enqueue(Request("bad-priority", AudioRole.Captain, "text", (AudioPriority)99)).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidExpiry,
            queue.Enqueue(Request(
                "bad-expiry",
                AudioRole.Captain,
                "text",
                expiresAtUtc: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(8)))).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidExpiry,
            queue.Enqueue(Request(
                "default-expiry",
                AudioRole.Captain,
                "text",
                expiresAtUtc: default(DateTimeOffset))).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidInterruptionPolicy,
            queue.Enqueue(Request(
                "bad-interruption",
                AudioRole.Captain,
                "text",
                interruptionPolicy: (AudioInterruptionPolicy)99)).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidOutputChannel,
            queue.Enqueue(Request(
                "bad-channel",
                AudioRole.Captain,
                "text",
                outputChannel: new string('c', GlobalAudioQueue.MaxOutputChannelLength + 1))).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidLanguage,
            queue.Enqueue(Request("bad-language", AudioRole.Captain, "text") with
            {
                Language = (AtcPhraseologyLanguage)999
            }).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidText,
            queue.Enqueue(Request("blank", AudioRole.Captain, " ")).Status);
        Assert.AreEqual(
            AudioQueueEnqueueStatus.InvalidText,
            queue.Enqueue(Request("too-long", AudioRole.Captain,
                new string('z', GlobalAudioQueue.MaxTextLength + 1))).Status);
        Assert.AreEqual(1, queue.Count);

        var maxText = new string('z', GlobalAudioQueue.MaxTextLength);
        Assert.IsTrue(queue.Enqueue(Request("max-text", AudioRole.Captain, maxText)).IsEnqueued);
        Assert.AreEqual(2, queue.Count);
    }

    [TestMethod]
    public void SnapshotAndClear_DoNotExposeOrRetainLiveQueueState()
    {
        var queue = new GlobalAudioQueue();
        queue.Enqueue(Request("a", AudioRole.Copilot, " first "));
        queue.Enqueue(Request("b", AudioRole.Purser, "second"));
        queue.Enqueue(Request("c", AudioRole.SystemAlert, "third"));

        var snapshot = queue.Snapshot();
        Assert.AreEqual(3, snapshot.Count);
        Assert.AreEqual("first", snapshot[0].Text);
        Assert.IsTrue(queue.TryDequeue(out var first));
        Assert.AreEqual("first", first!.Text);
        Assert.AreEqual(3, snapshot.Count);
        Assert.AreEqual(2, queue.Snapshot().Count);

        Assert.AreEqual(2, queue.Clear());
        Assert.AreEqual(0, queue.Count);
        Assert.IsFalse(queue.TryDequeue(out _));
        Assert.IsTrue(queue.Enqueue(Request("a", AudioRole.Copilot, "reused")).IsEnqueued);
    }

    [TestMethod]
    public void SnapshotAndDequeue_OrderByPriorityThenFifo()
    {
        var queue = new GlobalAudioQueue();
        var requests = new[]
        {
            Request("routine-1", AudioRole.CabinCrew, "routine one"),
            Request("normal-1", AudioRole.Captain, "normal one", AudioPriority.Normal),
            Request("safety-1", AudioRole.SystemAlert, "safety one", AudioPriority.SafetyCritical),
            Request("high-1", AudioRole.Copilot, "high one", AudioPriority.High),
            Request("routine-2", AudioRole.Purser, "routine two"),
            Request("safety-2", AudioRole.SystemAlert, "safety two", AudioPriority.SafetyCritical),
            Request("high-2", AudioRole.Copilot, "high two", AudioPriority.High),
            Request("normal-2", AudioRole.Captain, "normal two", AudioPriority.Normal)
        };
        foreach (var request in requests)
            Assert.IsTrue(queue.Enqueue(request).IsEnqueued);

        var expected = new[]
        {
            "safety-1", "safety-2", "high-1", "high-2",
            "normal-1", "normal-2", "routine-1", "routine-2"
        };
        CollectionAssert.AreEqual(expected, queue.Snapshot().Select(item => item.RequestId).ToArray());

        var actual = new List<string>();
        while (queue.TryDequeue(out var request))
            actual.Add(request!.RequestId);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void ExpiredRequests_AreDiscardedWithoutBlockingValidRequests()
    {
        var queue = new GlobalAudioQueue();
        var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        Assert.IsTrue(queue.Enqueue(Request(
            "expired-safety", AudioRole.SystemAlert, "stale safety",
            AudioPriority.SafetyCritical, now.AddSeconds(-1))).IsEnqueued);
        Assert.IsTrue(queue.Enqueue(Request(
            "valid-routine", AudioRole.CabinCrew, "still valid",
            AudioPriority.Routine, now.AddMinutes(1))).IsEnqueued);
        Assert.IsTrue(queue.Enqueue(Request(
            "expired-routine", AudioRole.Purser, "stale routine",
            AudioPriority.Routine, now)).IsEnqueued);
        Assert.IsTrue(queue.Enqueue(Request(
            "valid-high", AudioRole.Copilot, "valid high",
            AudioPriority.High, now.AddMinutes(1))).IsEnqueued);

        var removed = queue.PruneExpired(now);
        Assert.AreEqual(2, removed);
        Assert.AreEqual(2, queue.Count);

        Assert.IsTrue(queue.TryDequeue(out var first, now));
        Assert.AreEqual("valid-high", first!.RequestId);
        Assert.IsTrue(queue.TryDequeue(out var second, now));
        Assert.AreEqual("valid-routine", second!.RequestId);
        Assert.IsFalse(queue.TryDequeue(out var empty, now));
        Assert.IsNull(empty);
    }

    [TestMethod]
    public void TryDequeue_PrunesExpiredEntriesBeforeSelecting()
    {
        var queue = new GlobalAudioQueue();
        var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        queue.Enqueue(Request(
            "expired", AudioRole.CabinCrew, "stale",
            AudioPriority.SafetyCritical, now.AddSeconds(-1)));
        queue.Enqueue(Request(
            "valid", AudioRole.Captain, "fresh",
            AudioPriority.Routine, now.AddMinutes(1)));

        Assert.IsTrue(queue.TryDequeue(out var request, now));
        Assert.AreEqual("valid", request!.RequestId);
        Assert.AreEqual(0, queue.Count);
        Assert.IsFalse(queue.TryDequeue(out _, now));
    }

    [TestMethod]
    public void TryPeek_PrunesExpiredRequestsAndDoesNotRemoveTheNext()
    {
        var queue = new GlobalAudioQueue();
        var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        queue.Enqueue(Request(
            "expired", AudioRole.CabinCrew, "stale",
            AudioPriority.SafetyCritical, now.AddSeconds(-1)));
        queue.Enqueue(Request(
            "valid", AudioRole.Captain, "fresh",
            AudioPriority.Routine, now.AddMinutes(1)));

        Assert.IsTrue(queue.TryPeek(out var peeked, now));
        Assert.AreEqual("valid", peeked!.RequestId);
        Assert.AreEqual(1, queue.Count);
        Assert.IsTrue(queue.TryDequeue(out var dequeued, now));
        Assert.AreEqual("valid", dequeued!.RequestId);
        Assert.AreEqual(0, queue.Count);
        Assert.IsFalse(queue.TryPeek(out var empty, now));
        Assert.IsNull(empty);
    }

    [TestMethod]
    public void ChannelSelection_UsesPerChannelPriorityAndNormalizesChannel()
    {
        var queue = new GlobalAudioQueue();
        Assert.IsTrue(queue.Enqueue(Request(
            "a-routine", AudioRole.Captain, "a routine",
            outputChannel: " A ")).IsEnqueued);
        Assert.IsTrue(queue.Enqueue(Request(
            "b-routine", AudioRole.CabinCrew, "b routine",
            outputChannel: "B")).IsEnqueued);
        Assert.IsTrue(queue.Enqueue(Request(
            "a-safety", AudioRole.SystemAlert, "a safety",
            AudioPriority.SafetyCritical, outputChannel: "A")).IsEnqueued);
        Assert.IsTrue(queue.Enqueue(Request(
            "default", AudioRole.Copilot, "default")).IsEnqueued);

        Assert.IsTrue(queue.TryPeekForChannel("A", out var peeked));
        Assert.AreEqual("a-safety", peeked!.RequestId);
        Assert.AreEqual("A", peeked.OutputChannel);
        Assert.IsFalse(queue.TryPeekForChannel("missing", out _));

        Assert.IsTrue(queue.TryDequeueForChannel("B", out var b));
        Assert.AreEqual("b-routine", b!.RequestId);
        Assert.IsTrue(queue.TryDequeueForChannel("A", out var aSafety));
        Assert.AreEqual("a-safety", aSafety!.RequestId);
        Assert.IsTrue(queue.TryDequeueForChannel(null, out var defaultRequest));
        Assert.AreEqual("default", defaultRequest!.RequestId);
        Assert.IsTrue(queue.TryDequeueForChannel("A", out var aRoutine));
        Assert.AreEqual("a-routine", aRoutine!.RequestId);
        Assert.AreEqual(0, queue.Count);
        Assert.IsFalse(queue.TryDequeueForChannel("A", out _));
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
