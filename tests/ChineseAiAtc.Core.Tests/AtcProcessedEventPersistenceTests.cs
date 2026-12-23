using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcProcessedEventPersistenceTests
{
    [TestMethod]
    public void FileStore_RoundTripsRecordWithoutPersistingMessageText()
    {
        var directory = NewDirectory();
        try
        {
            var path = Path.Combine(directory, "processed-events.jsonl");
            var manager = new AtcSessionManager(new AtcProcessedEventJournalFileStore(path));
            var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
            manager.RegisterSession("aircraft-a", session);

            const string message = "CCA1234，申请滑行。";
            var result = manager.ProcessPilotMessage("aircraft-a", message, "event-1");

            Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
            Assert.AreEqual(AtcProcessedEventPersistenceStatus.Healthy,
                manager.ProcessedEventPersistenceStatus);
            Assert.IsNull(manager.ProcessedEventPersistenceErrorCode);

            var store = new AtcProcessedEventJournalFileStore(path);
            Assert.IsTrue(store.TryLoad(out var records, out var errorCode));
            Assert.AreEqual(string.Empty, errorCode);
            Assert.AreEqual(1, records.Count);
            Assert.AreEqual("event-1", records[0].EventId);
            Assert.AreEqual(session.SessionId, records[0].SessionId);
            Assert.AreEqual(MessageHash(message), records[0].MessageHash);

            var persistedText = File.ReadAllText(path);
            Assert.IsFalse(persistedText.Contains(message, StringComparison.Ordinal));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void Manager_RejectsPreviouslyStoredEventIdAsConflictForNewSession()
    {
        var directory = NewDirectory();
        try
        {
            var path = Path.Combine(directory, "processed-events.jsonl");
            var firstManager = new AtcSessionManager(new AtcProcessedEventJournalFileStore(path));
            firstManager.RegisterSession("aircraft-a",
                new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" }));
            const string message = "CCA1234，申请滑行。";
            Assert.AreEqual(
                AtcPilotMessageRoutingStatus.Processed,
                firstManager.ProcessPilotMessage("aircraft-a", message, "event-1").Status);

            var secondManager = new AtcSessionManager(new AtcProcessedEventJournalFileStore(path));
            secondManager.RegisterSession("aircraft-a",
                new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" }));

            var conflict = secondManager.ProcessPilotMessage("aircraft-a", message, "event-1");

            Assert.AreEqual(AtcPilotMessageRoutingStatus.EventConflict, conflict.Status);
            Assert.AreEqual(0, secondManager.Sessions.Single().History.Count);
            Assert.AreEqual(AtcProcessedEventPersistenceStatus.Healthy,
                secondManager.ProcessedEventPersistenceStatus);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void Manager_LoadsStoredDuplicateForTheSameSessionId()
    {
        var directory = NewDirectory();
        try
        {
            var path = Path.Combine(directory, "processed-events.jsonl");
            var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
            const string message = "CCA1234，申请滑行。";
            var payload = JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                record = new
                {
                    eventId = "event-1",
                    sessionId = session.SessionId,
                    messageHash = MessageHash(message)
                }
            });
            File.WriteAllText(path, payload + "\n", new UTF8Encoding(false));

            var manager = new AtcSessionManager(new AtcProcessedEventJournalFileStore(path));
            manager.RegisterSession("aircraft-a", session);

            var duplicate = manager.ProcessPilotMessage("aircraft-a", message, "event-1");

            Assert.AreEqual(AtcPilotMessageRoutingStatus.DuplicateEvent, duplicate.Status);
            Assert.AreEqual(0, manager.Sessions.Single().History.Count);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void Manager_DegradesToMemoryWhenStoredFileIsInvalid()
    {
        var directory = NewDirectory();
        try
        {
            var path = Path.Combine(directory, "processed-events.jsonl");
            File.WriteAllText(path, "not-json\n", new UTF8Encoding(false));
            var manager = new AtcSessionManager(new AtcProcessedEventJournalFileStore(path));

            Assert.AreEqual(AtcProcessedEventPersistenceStatus.Degraded,
                manager.ProcessedEventPersistenceStatus);
            Assert.AreEqual("INVALID_JSON", manager.ProcessedEventPersistenceErrorCode);

            manager.RegisterSession("aircraft-a",
                new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" }));
            var first = manager.ProcessPilotMessage("aircraft-a", "CCA1234，申请滑行。", "event-1");
            var duplicate = manager.ProcessPilotMessage("aircraft-a", "CCA1234，申请滑行。", "event-1");

            Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, first.Status);
            Assert.AreEqual(AtcPilotMessageRoutingStatus.DuplicateEvent, duplicate.Status);
            Assert.AreEqual(1, manager.Sessions.Single().History.Count);
            Assert.AreEqual(AtcProcessedEventPersistenceStatus.Degraded,
                manager.ProcessedEventPersistenceStatus);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void FileStore_RejectsInvalidRecordWithoutCreatingFile()
    {
        var directory = NewDirectory();
        try
        {
            var path = Path.Combine(directory, "processed-events.jsonl");
            var store = new AtcProcessedEventJournalFileStore(path);

            var appended = store.TryAppend(
                new AtcProcessedEventRecord
                {
                    EventId = "event-1",
                    SessionId = "session-1",
                    MessageHash = "not-a-hash"
                },
                out var errorCode);

            Assert.IsFalse(appended);
            Assert.AreEqual("INVALID_RECORD", errorCode);
            Assert.IsFalse(File.Exists(path));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static string MessageHash(string message) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(message)));

    private static string NewDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ChineseAiAtcProcessedEvents-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
