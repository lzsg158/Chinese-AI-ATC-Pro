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

    private static AudioRequest Request(string id, AudioRole role, string text) =>
        new()
        {
            RequestId = id,
            Role = role,
            Text = text,
            Language = AtcPhraseologyLanguage.Chinese
        };
}
