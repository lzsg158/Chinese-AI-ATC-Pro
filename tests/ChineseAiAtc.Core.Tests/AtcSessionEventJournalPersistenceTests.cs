using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcSessionEventJournalPersistenceTests
{
    [TestMethod]
    public void FileStore_RoundTripsEventsAndListsTheSession()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var session = new AtcSession(eventJournalSink: store);
            session.SetActiveStation(AtcStation.Ground);
            session.ProcessPilotMessage("CCA1234，地面，申请滑行。");

            Assert.AreEqual(AtcSessionEventJournalPersistenceStatus.Healthy,
                session.EventJournalPersistenceStatus);
            Assert.IsNull(session.EventJournalPersistenceErrorCode);

            var reopened = new AtcSessionEventJournalFileStore(directory);
            var restored = reopened.ReadSession(session.SessionId);
            CollectionAssert.AreEqual(session.EventJournal.ToArray(), restored.ToArray());

            var summaries = reopened.ListSessions();
            Assert.AreEqual(1, summaries.Count);
            Assert.AreEqual(session.SessionId, summaries[0].SessionId);
            Assert.AreEqual((long)restored.Count, summaries[0].EventCount);
            Assert.AreEqual(restored[^1].Timestamp, summaries[0].LastEventAt);
            Assert.IsTrue(summaries[0].FileSizeBytes > 0);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void FileStore_RejectsDuplicateAndOutOfOrderSequenceNumbers()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var sessionId = Guid.NewGuid().ToString("N");
            var first = CreateEvent(sessionId, 1);
            Assert.IsTrue(store.TryAppend(first, out _));

            Assert.IsFalse(store.TryAppend(first, out var duplicateError));
            Assert.AreEqual("SEQUENCE_MISMATCH", duplicateError);

            Assert.IsFalse(store.TryAppend(CreateEvent(sessionId, 3), out var gapError));
            Assert.AreEqual("SEQUENCE_MISMATCH", gapError);

            Assert.IsTrue(store.TryAppend(CreateEvent(sessionId, 2), out _));
            Assert.AreEqual(2, store.ReadSession(sessionId).Count);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void FileStore_RejectsDuplicateEventIdsAndBackwardTimestamps()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var sessionId = Guid.NewGuid().ToString("N");
            var first = CreateEvent(sessionId, 1);
            Assert.IsTrue(store.TryAppend(first, out _));

            var duplicateId = CreateEvent(sessionId, 2) with
            {
                EventId = first.EventId,
                Timestamp = first.Timestamp.AddSeconds(1)
            };
            Assert.IsFalse(store.TryAppend(duplicateId, out var duplicateError));
            Assert.AreEqual("DUPLICATE_EVENT_ID", duplicateError);

            var backward = CreateEvent(sessionId, 2) with
            {
                Timestamp = first.Timestamp.AddTicks(-1)
            };
            Assert.IsFalse(store.TryAppend(backward, out var timestampError));
            Assert.AreEqual("TIMESTAMP_ORDER", timestampError);

            var second = CreateEvent(sessionId, 2) with
            {
                Timestamp = first.Timestamp.AddSeconds(2)
            };
            Assert.IsTrue(store.TryAppend(second, out _));
            Assert.AreEqual(2, store.ReadSession(sessionId).Count);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void FileStore_RejectsCorruptOrTruncatedHistoryInsteadOfReturningPartialEvents()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var sessionId = Guid.NewGuid().ToString("N");
            Assert.IsTrue(store.TryAppend(CreateEvent(sessionId, 1), out _));
            File.AppendAllText(Path.Combine(directory, sessionId + ".jsonl"), "{broken}\n");

            Assert.ThrowsException<InvalidDataException>(() => store.ReadSession(sessionId));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void FileStore_RejectsInvalidIdentityAndOversizedEvents()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var invalid = CreateEvent("../outside", 1);
            Assert.IsFalse(store.TryAppend(invalid, out var identityError));
            Assert.AreEqual("INVALID_EVENT", identityError);

            var oversized = CreateEvent(Guid.NewGuid().ToString("N"), 1) with
            {
                Text = new string('X', AtcSessionEventJournalFileStore.MaxEventBytes + 100)
            };
            Assert.IsFalse(store.TryAppend(oversized, out var sizeError));
            Assert.AreEqual("EVENT_TOO_LARGE", sizeError);
            Assert.IsFalse(Directory.Exists(directory));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void PersistenceFailure_DegradesHistoryOnlyAndDoesNotInterruptAtc()
    {
        var sink = new FailingSink();
        var session = new AtcSession(eventJournalSink: sink);

        session.SetActiveStation(AtcStation.Ground);
        var response = session.ProcessPilotMessage("CCA1234，地面，申请滑行。");

        Assert.IsNotNull(response);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.IsTrue(session.History.Count > 0);
        Assert.IsTrue(session.EventJournal.Count >= 3);
        Assert.AreEqual(AtcSessionEventJournalPersistenceStatus.Degraded,
            session.EventJournalPersistenceStatus);
        Assert.AreEqual("STORAGE_IO", session.EventJournalPersistenceErrorCode);
        Assert.AreEqual(1, sink.AppendCalls);
    }

    [TestMethod]
    public void SessionWithoutPersistenceSink_RemainsExplicitlyInMemoryOnly()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);

        Assert.AreEqual(AtcSessionEventJournalPersistenceStatus.NotConfigured,
            session.EventJournalPersistenceStatus);
        Assert.AreEqual(1, session.EventJournal.Count);
    }

    private static AtcSessionEvent CreateEvent(string sessionId, long sequence) => new()
    {
        SessionId = sessionId,
        Sequence = sequence,
        Timestamp = DateTimeOffset.UtcNow.AddMilliseconds(sequence),
        Type = AtcSessionEventType.PilotMessageReceived,
        Text = $"test-{sequence}"
    };

    private static string NewDirectory() =>
        Path.Combine(Path.GetTempPath(), "ChineseAiAtcJournalTests", Guid.NewGuid().ToString("N"));

    private static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }

    private sealed class FailingSink : IAtcSessionEventJournalSink
    {
        public int AppendCalls { get; private set; }

        public bool TryAppend(AtcSessionEvent item, out string errorCode)
        {
            AppendCalls++;
            errorCode = "STORAGE_IO";
            return false;
        }
    }
}
