using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostHistoryWorkspaceTests
{
    private static string NewDirectory() =>
        Directory.CreateTempSubdirectory("ATC host history ").FullName;

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public void HostWorkspace_WithHistoryStore_PersistsAndSearchesCallsAcrossRestart()
    {
        var directory = NewDirectory();
        try
        {
            var history = new HostHistoryWorkspace(directory);
            var workspace = new HostSessionWorkspace(eventJournalSink: history.Store);
            workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);

            var result = workspace.SendPilotMessageByAircraftKey(
                "aircraft-a", "CCA1234，地面，申请滑行。");
            var summary = workspace.Sessions.Single();

            Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
            Assert.AreEqual(AtcSessionEventJournalPersistenceStatus.Healthy,
                summary.EventJournalPersistenceStatus);
            Assert.IsNull(summary.EventJournalPersistenceErrorCode);
            Assert.IsTrue(summary.EventJournalCount > 0);

            var reopened = new HostHistoryWorkspace(directory);
            var sessions = reopened.ListSessions();
            Assert.AreEqual(1, sessions.Count);
            Assert.AreEqual(summary.SessionId, sessions[0].SessionId);

            var calls = reopened.SearchCallHistory(new AtcCallHistorySearchQuery
            {
                SessionId = summary.SessionId,
                Callsign = "CCA1234",
                Text = "申请滑行",
                ControllerStation = AtcStation.Ground
            });
            Assert.AreEqual(1, calls.Count);
            Assert.AreEqual(summary.SessionId, calls[0].SessionId);
            Assert.AreEqual("CCA1234", calls[0].Callsign);
            Assert.IsNotNull(calls[0].ControllerResponse);
            Assert.AreEqual(AtcStation.Ground, calls[0].ControllerStation);

            using var export = new MemoryStream();
            reopened.ExportSession(summary.SessionId, export);
            Assert.IsTrue(export.Length > 0);
            export.Position = 0;
            using var reader = new StreamReader(export);
            var lines = new List<string>();
            while (reader.ReadLine() is { } line)
                lines.Add(line);
            Assert.AreEqual(summary.EventJournalCount, lines.Count);
            using var firstLine = JsonDocument.Parse(lines[0]);
            Assert.AreEqual(
                AtcSessionEventJournalFileStore.CurrentSchemaVersion,
                firstLine.RootElement.GetProperty("schemaVersion").GetInt32());
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void PersistenceFailure_DegradesSummaryWithoutBlockingAtrProcessing()
    {
        var directory = NewDirectory();
        try
        {
            var blockedPath = Path.Combine(directory, "history-as-file");
            File.WriteAllText(blockedPath, "occupied");
            var history = new HostHistoryWorkspace(blockedPath);
            var workspace = new HostSessionWorkspace(eventJournalSink: history.Store);
            workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);

            var result = workspace.SendPilotMessageByAircraftKey(
                "aircraft-a", "CCA1234，地面，申请滑行。");
            var summary = workspace.Sessions.Single();

            Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
            Assert.IsNotNull(result.Response);
            Assert.AreEqual(1, summary.HistoryCount);
            Assert.AreEqual(AtcSessionEventJournalPersistenceStatus.Degraded,
                summary.EventJournalPersistenceStatus);
            Assert.IsFalse(string.IsNullOrWhiteSpace(summary.EventJournalPersistenceErrorCode));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void ExportSessionFile_RejectsHistoryDirectoryAndWritesOutside()
    {
        var directory = NewDirectory();
        var exportDirectory = NewDirectory();
        try
        {
            var history = new HostHistoryWorkspace(directory);
            var workspace = new HostSessionWorkspace(eventJournalSink: history.Store);
            workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
            workspace.SendPilotMessageByAircraftKey("aircraft-a", "CCA1234，地面，申请滑行。");
            var sessionId = workspace.Sessions.Single().SessionId;

            Assert.ThrowsException<ArgumentException>(() =>
                history.ExportSession(sessionId, Path.Combine(directory, "export.jsonl")));

            var destination = Path.Combine(exportDirectory, sessionId + ".jsonl");
            history.ExportSession(sessionId, destination);
            Assert.IsTrue(File.Exists(destination));
            Assert.IsFalse(Directory.EnumerateFiles(exportDirectory).Any(
                path => path != destination));
            var exported = new AtcSessionEventJournalFileStore(exportDirectory);
            Assert.AreEqual(sessionId, exported.ListSessions().Single().SessionId);
        }
        finally
        {
            DeleteDirectory(directory);
            DeleteDirectory(exportDirectory);
        }
    }

    [TestMethod]
    public void HostHistoryWorkspace_ReadsStoredReadbackLifecycle()
    {
        var directory = NewDirectory();
        try
        {
            var history = new HostHistoryWorkspace(directory);
            var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" }, eventJournalSink: history.Store);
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

            var events = new HostHistoryWorkspace(directory)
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
                events.Select(item => item.Type).ToArray());
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void HostWorkspace_RetentionPreviewProtectsActiveSessionsAndExecuteDeletesInactive()
    {
        var directory = NewDirectory();
        try
        {
            var history = new HostHistoryWorkspace(directory);
            var older = new HostSessionWorkspace(eventJournalSink: history.Store);
            older.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
            older.SendPilotMessageByAircraftKey("aircraft-a", "CCA1234，地面，申请滑行。");
            var olderSessionId = older.Sessions.Single().SessionId;

            Thread.Sleep(5);
            var newer = new HostSessionWorkspace(eventJournalSink: history.Store);
            newer.AddAircraft("aircraft-b", "CES5678", AtcStation.Ground);
            newer.SendPilotMessageByAircraftKey("aircraft-b", "CES5678，地面，申请滑行。");
            var activeSessionId = newer.Sessions.Single().SessionId;

            var policy = new CallHistoryRetentionPolicy { MaxSessions = 1 };
            var preview = history.PreviewRetention(policy, newer.ActiveSessionIds);
            Assert.AreEqual(1, preview.PlannedDeleteCount);
            Assert.AreEqual(0, preview.DeletedCount);
            Assert.IsTrue(preview.Items.Any(item =>
                item.SessionId == olderSessionId
                && item.Action == CallHistoryRetentionAction.Delete));
            Assert.IsTrue(preview.Items.Any(item =>
                item.SessionId == activeSessionId
                && item.Action == CallHistoryRetentionAction.Keep));
            Assert.IsTrue(File.Exists(Path.Combine(directory, olderSessionId + ".jsonl")));

            var applied = history.ExecuteRetention(policy, newer.ActiveSessionIds);
            Assert.AreEqual(1, applied.DeletedCount);
            Assert.IsFalse(File.Exists(Path.Combine(directory, olderSessionId + ".jsonl")));
            Assert.IsTrue(File.Exists(Path.Combine(directory, activeSessionId + ".jsonl")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }
}
