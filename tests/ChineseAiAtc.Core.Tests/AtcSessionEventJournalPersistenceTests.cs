using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using System.Text;
using System.Text.Json;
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
    public void SearchCallHistory_FiltersAcrossSessionsAndReturnsNewestFirst()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var older = new AtcSession(eventJournalSink: store);
            older.SetActiveStation(AtcStation.Ground);
            older.ProcessPilotMessage("CCA1234，地面，申请滑行。");

            Thread.Sleep(2);

            var newer = new AtcSession(eventJournalSink: store);
            newer.SetActiveStation(AtcStation.Tower);
            newer.ProcessPilotMessage("MU123，塔台，报告高度三千英尺。");

            var reader = new AtcSessionEventJournalFileStore(directory);
            var all = reader.SearchCallHistory(new AtcCallHistorySearchQuery());
            Assert.AreEqual(2, all.Count);
            Assert.AreEqual("MU123", all[0].Callsign);
            Assert.AreEqual("CCA1234", all[1].Callsign);

            var byCallsign = reader.SearchCallHistory(new AtcCallHistorySearchQuery
            {
                Callsign = "cca1234",
                Text = "申请滑行",
                ControllerStation = AtcStation.Ground
            });
            Assert.AreEqual(1, byCallsign.Count);
            Assert.AreEqual(older.SessionId, byCallsign[0].SessionId);

            var bySession = reader.SearchCallHistory(new AtcCallHistorySearchQuery
            {
                SessionId = newer.SessionId,
                Text = "报告高度"
            });
            Assert.AreEqual(1, bySession.Count);
            Assert.AreEqual("MU123", bySession[0].Callsign);

            var noMatch = reader.SearchCallHistory(new AtcCallHistorySearchQuery
            {
                Callsign = "CCA1234",
                ControllerStation = AtcStation.Tower
            });
            Assert.AreEqual(0, noMatch.Count);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void SearchCallHistory_AppliesUtcTimeBoundsAndResultLimit()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var first = new AtcSession(eventJournalSink: store);
            first.SetActiveStation(AtcStation.Ground);
            first.ProcessPilotMessage("CCA1234，地面，申请滑行。");

            Thread.Sleep(2);

            var second = new AtcSession(eventJournalSink: store);
            second.SetActiveStation(AtcStation.Ground);
            second.ProcessPilotMessage("CCA1235，地面，申请滑行。");

            var reader = new AtcSessionEventJournalFileStore(directory);
            var firstCall = reader.ReadCallHistory(first.SessionId).Single();
            var secondCall = reader.ReadCallHistory(second.SessionId).Single();

            var bounded = reader.SearchCallHistory(new AtcCallHistorySearchQuery
            {
                FromUtc = firstCall.ReceivedAtUtc,
                ToUtc = secondCall.ReceivedAtUtc,
                MaxResults = 1
            });

            Assert.AreEqual(1, bounded.Count);
            Assert.AreEqual(second.SessionId, bounded[0].SessionId);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void SearchCallHistory_RejectsInvalidFiltersAndBounds()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);

            Assert.ThrowsException<ArgumentException>(() =>
                store.SearchCallHistory(new AtcCallHistorySearchQuery { SessionId = "not-a-guid" }));
            Assert.ThrowsException<ArgumentException>(() =>
                store.SearchCallHistory(new AtcCallHistorySearchQuery { ControllerStation = AtcStation.Unknown }));
            Assert.ThrowsException<ArgumentException>(() =>
                store.SearchCallHistory(new AtcCallHistorySearchQuery
                {
                    FromUtc = DateTimeOffset.UtcNow,
                    ToUtc = DateTimeOffset.UtcNow.AddMinutes(-1)
                }));
            Assert.ThrowsException<ArgumentException>(() =>
                store.SearchCallHistory(new AtcCallHistorySearchQuery
                {
                    FromUtc = new DateTimeOffset(2026, 12, 17, 8, 0, 0, TimeSpan.FromHours(8))
                }));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
                store.SearchCallHistory(new AtcCallHistorySearchQuery { MaxResults = 0 }));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
                store.SearchCallHistory(new AtcCallHistorySearchQuery { MaxResults = 10_001 }));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void SearchCallHistory_RejectsCorruptSessionInsteadOfReturningPartialResults()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var valid = new AtcSession(eventJournalSink: store);
            valid.SetActiveStation(AtcStation.Ground);
            valid.ProcessPilotMessage("CCA1234，地面，申请滑行。");

            var corruptId = Guid.NewGuid().ToString("N");
            File.WriteAllText(Path.Combine(directory, corruptId + ".jsonl"), "{not-json}\n");

            var reader = new AtcSessionEventJournalFileStore(directory);
            Assert.ThrowsException<InvalidDataException>(() =>
                reader.SearchCallHistory(new AtcCallHistorySearchQuery()));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void WriteSessionJsonLines_ExportsValidatedEventsWithoutChangingSourceOrClosingStream()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var session = new AtcSession(eventJournalSink: store);
            session.SetActiveStation(AtcStation.Ground);
            session.ProcessPilotMessage("CCA1234，地面，申请滑行。");
            var before = store.ReadSession(session.SessionId).ToArray();

            using var destination = new MemoryStream();
            store.WriteSessionJsonLines(session.SessionId, destination);

            Assert.IsTrue(destination.CanWrite);
            var lines = Encoding.UTF8.GetString(destination.ToArray())
                .Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.AreEqual(before.Length, lines.Length);

            for (var index = 0; index < lines.Length; index++)
            {
                using var document = JsonDocument.Parse(lines[index]);
                Assert.AreEqual(AtcSessionEventJournalFileStore.CurrentSchemaVersion, document.RootElement.GetProperty("schemaVersion").GetInt32());
                var exportedEvent = document.RootElement.GetProperty("event");
                Assert.AreEqual(before[index].EventId, exportedEvent.GetProperty("eventId").GetString());
                Assert.AreEqual(before[index].SessionId, exportedEvent.GetProperty("sessionId").GetString());
                Assert.AreEqual(before[index].Sequence, exportedEvent.GetProperty("sequence").GetInt64());
            }

            CollectionAssert.AreEqual(before, store.ReadSession(session.SessionId).ToArray());
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void WriteSessionJsonLines_RejectsNonWritableDestination()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var session = new AtcSession(eventJournalSink: store);
            session.SetActiveStation(AtcStation.Ground);

            using var destination = new MemoryStream(new byte[1], writable: false);
            Assert.ThrowsException<ArgumentException>(() =>
                store.WriteSessionJsonLines(session.SessionId, destination));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void ReadCallHistory_PairsMessagesAndResponsesInOriginalOrder()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var session = new AtcSession(eventJournalSink: store);
            session.SetActiveStation(AtcStation.Ground);
            session.ProcessPilotMessage("CCA1234，地面，申请滑行。");
            session.ProcessPilotMessage("CCA1234，滑行道A，等待跑道36外。");

            var history = new AtcSessionEventJournalFileStore(directory)
                .ReadCallHistory(session.SessionId);

            Assert.AreEqual(2, history.Count);
            Assert.AreEqual("CCA1234", history[0].Callsign);
            Assert.AreEqual("CCA1234，地面，申请滑行。", history[0].PilotMessage);
            Assert.IsFalse(string.IsNullOrWhiteSpace(history[0].ControllerResponse));
            Assert.IsNotNull(history[0].ResponseAtUtc);
            Assert.IsTrue(history[0].ResponseSequence > history[0].ReceivedSequence);
            Assert.AreEqual("CCA1234，滑行道A，等待跑道36外。", history[1].PilotMessage);
            Assert.IsTrue(history[0].ReceivedSequence < history[1].ReceivedSequence);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void ReadCallHistory_RetainsPilotMessageWhenResponseWasNotDurablyRecorded()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var sessionId = Guid.NewGuid().ToString("N");
            Assert.IsTrue(store.TryAppend(new AtcSessionEvent
            {
                SessionId = sessionId,
                Sequence = 1,
                Timestamp = DateTimeOffset.UtcNow,
                Type = AtcSessionEventType.PilotMessageReceived,
                CorrelationId = Guid.NewGuid().ToString("N"),
                Callsign = "CCA1234",
                Text = "CCA1234，地面，申请滑行。"
            }, out _));

            var history = store.ReadCallHistory(sessionId);

            Assert.AreEqual(1, history.Count);
            Assert.IsNull(history[0].ControllerResponse);
            Assert.IsNull(history[0].ResponseAtUtc);
            Assert.IsNull(history[0].ResponseSequence);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void ReadCallHistory_RejectsResponseRecordedBeforeItsPilotMessage()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var sessionId = Guid.NewGuid().ToString("N");
            var correlationId = Guid.NewGuid().ToString("N");
            var timestamp = DateTimeOffset.UtcNow;
            Assert.IsTrue(store.TryAppend(new AtcSessionEvent
            {
                SessionId = sessionId,
                Sequence = 1,
                Timestamp = timestamp,
                Type = AtcSessionEventType.ControllerResponseGenerated,
                CorrelationId = correlationId,
                Text = "请滑行至跑道外等待。"
            }, out _));
            Assert.IsTrue(store.TryAppend(new AtcSessionEvent
            {
                SessionId = sessionId,
                Sequence = 2,
                Timestamp = timestamp.AddTicks(1),
                Type = AtcSessionEventType.PilotMessageReceived,
                CorrelationId = correlationId,
                Text = "CCA1234，申请滑行。"
            }, out _));

            Assert.ThrowsException<InvalidDataException>(() => store.ReadCallHistory(sessionId));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void CallAndReadbackHistoryViews_AreReadOnly()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var session = new AtcSession(eventJournalSink: store);
            session.SetActiveStation(AtcStation.Ground);
            session.ProcessPilotMessage("CCA1234，地面，申请滑行。");

            var reader = new AtcSessionEventJournalFileStore(directory);
            var calls = reader.ReadCallHistory(session.SessionId);
            var readbacks = reader.ReadReadbackHistory(session.SessionId);

            Assert.ThrowsException<NotSupportedException>(() =>
                ((IList<AtcCallHistoryEntry>)calls).Add(calls[0]));
            Assert.AreEqual(0, readbacks.Count);
            Assert.ThrowsException<NotSupportedException>(() =>
                ((IList<AtcSessionEvent>)readbacks).Add(new AtcSessionEvent()));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void ReadCallHistory_RejectsResponseWithoutMatchingPilotMessage()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var sessionId = Guid.NewGuid().ToString("N");
            Assert.IsTrue(store.TryAppend(new AtcSessionEvent
            {
                SessionId = sessionId,
                Sequence = 1,
                Timestamp = DateTimeOffset.UtcNow,
                Type = AtcSessionEventType.ControllerResponseGenerated,
                CorrelationId = Guid.NewGuid().ToString("N"),
                Text = "请滑行至跑道外等待。"
            }, out _));

            Assert.ThrowsException<InvalidDataException>(() => store.ReadCallHistory(sessionId));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void ReadReadbackHistory_ReturnsTheFullReadbackLifecycleInSequence()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" }, eventJournalSink: store);
            session.ConfigureReadbackMode(ReadbackMode.ManualClick);
            session.SetPendingReadbackInstruction(new ReadbackInstruction
            {
                Id = Guid.NewGuid().ToString("N"),
                Callsign = "CCA1234",
                Runway = "36",
                AltitudeFeet = 3000
            });
            session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);
            session.VerifyReadback("CCA1234，跑道36号，保持高度4000英尺。");

            var history = new AtcSessionEventJournalFileStore(directory)
                .ReadReadbackHistory(session.SessionId);

            CollectionAssert.AreEqual(
                new[]
                {
                    AtcSessionEventType.ReadbackModeChanged,
                    AtcSessionEventType.ReadbackInstructionAssigned,
                    AtcSessionEventType.ReadbackAwaitingTrigger,
                    AtcSessionEventType.ReadbackDispatched,
                    AtcSessionEventType.ReadbackVerified,
                    AtcSessionEventType.ReadbackCorrectionGenerated
                },
                history.Select(item => item.Type).ToArray());
            Assert.IsTrue(history.Zip(history.Skip(1), (first, second) =>
                second.Sequence > first.Sequence).All(isIncreasing => isIncreasing));
            Assert.IsTrue(history.Any(item =>
                item.Type == AtcSessionEventType.ReadbackCorrectionGenerated
                && item.Text!.Contains("应为3000英尺")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void FileStore_RejectsPropertyNamesThatDifferOnlyByCase()
    {
        var directory = NewDirectory();
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var sessionId = Guid.NewGuid().ToString("N");
            Assert.IsTrue(store.TryAppend(CreateEvent(sessionId, 1), out _));

            var path = Path.Combine(directory, sessionId + ".jsonl");
            var line = File.ReadAllText(path);
            var currentVersion = AtcSessionEventJournalFileStore.CurrentSchemaVersion;
            line = line.Replace(
                $"\"schemaVersion\":{currentVersion}",
                $"\"SchemaVersion\":{currentVersion},\"schemaVersion\":{currentVersion}",
                StringComparison.Ordinal);
            File.WriteAllText(path, line);

            Assert.ThrowsException<InvalidDataException>(() => store.ReadSession(sessionId));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(3)]
    public void FileStore_ReadsLegacySchemaVersionTwoAndThreeEvents(int version)
    {
        var directory = NewDirectory();
        try
        {
            var sessionId = Guid.NewGuid().ToString("N");
            var eventId = Guid.NewGuid().ToString("N");
            var timestamp = DateTimeOffset.UtcNow;
            var legacyLine = JsonSerializer.Serialize(new
            {
                schemaVersion = version,
                @event = new
                {
                    eventId,
                    sessionId,
                    sequence = 1,
                    timestamp,
                    type = "readbackDispatched",
                    text = "legacy-playback-era"
                }
            });
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, sessionId + ".jsonl"),
                legacyLine + "\n",
                new UTF8Encoding(false));

            var store = new AtcSessionEventJournalFileStore(directory);
            var restored = store.ReadSession(sessionId);

            Assert.AreEqual(1, restored.Count);
            Assert.AreEqual(AtcSessionEventType.ReadbackDispatched, restored[0].Type);
            Assert.IsNull(restored[0].ReadbackPlaybackStatus);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void FileStore_ReadsLegacySchemaVersionOneEvents()
    {
        var directory = NewDirectory();
        try
        {
            var sessionId = Guid.NewGuid().ToString("N");
            var eventId = Guid.NewGuid().ToString("N");
            var timestamp = DateTimeOffset.UtcNow;
            var legacyLine = JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                @event = new
                {
                    eventId,
                    sessionId,
                    sequence = 1,
                    timestamp,
                    type = "pilotMessageReceived",
                    text = "legacy-event"
                }
            });
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, sessionId + ".jsonl"),
                legacyLine + "\n",
                new UTF8Encoding(false));

            var store = new AtcSessionEventJournalFileStore(directory);
            var restored = store.ReadSession(sessionId);

            Assert.AreEqual(1, restored.Count);
            Assert.AreEqual(eventId, restored[0].EventId);
            Assert.AreEqual(AtcSessionEventType.PilotMessageReceived, restored[0].Type);
            Assert.AreEqual("legacy-event", restored[0].Text);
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
