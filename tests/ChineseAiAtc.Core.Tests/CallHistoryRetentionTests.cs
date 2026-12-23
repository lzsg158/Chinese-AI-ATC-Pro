using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

#pragma warning disable CA1416 // The read-only directory test uses Unix file modes and is inconclusive elsewhere.

// R01.09: local call-history retention cleanup (Core only).
[TestClass]
public sealed class CallHistoryRetentionTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void Setup() =>
        _directory = Path.Combine(
            Path.GetTempPath(), "atc-retention-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private string WriteSession(DateTimeOffset lastEventAt, int events = 1)
    {
        var store = new AtcSessionEventJournalFileStore(_directory);
        var sessionId = Guid.NewGuid().ToString("N");
        for (var i = 1; i <= events; i++)
        {
            var ok = store.TryAppend(new AtcSessionEvent
            {
                SessionId = sessionId,
                Sequence = i,
                Timestamp = lastEventAt.AddMinutes(i - events),
                Type = AtcSessionEventType.PilotMessageReceived,
                CorrelationId = Guid.NewGuid().ToString("N"),
                Callsign = "CCA1234",
                Text = "CCA1234 request taxi"
            }, out var error);
            Assert.IsTrue(ok, error);
        }
        return sessionId;
    }

    private CallHistoryRetentionService Service() =>
        new(_directory, () => Now);

    private string PathFor(string sessionId) =>
        Path.Combine(_directory, sessionId + ".jsonl");

    [TestMethod]
    public void Policy_RequiresAtLeastOneValidLimit()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            Service().Preview(new CallHistoryRetentionPolicy()));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            Service().Preview(new CallHistoryRetentionPolicy { MaxAgeDays = 0 }));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            Service().Preview(new CallHistoryRetentionPolicy { MaxSessions = 0 }));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            Service().Preview(new CallHistoryRetentionPolicy { MaxTotalBytes = -1 }));
    }

    [TestMethod]
    public void MissingDirectory_ReportsEmptyWithoutThrowing()
    {
        var report = Service().Execute(
            new CallHistoryRetentionPolicy { MaxAgeDays = 30 });
        Assert.IsFalse(report.DirectoryExists);
        Assert.AreEqual(0, report.Items.Count);
        Assert.AreEqual(0, report.DeletedCount);
        Assert.AreEqual(0, report.BytesFreed);
    }

    [TestMethod]
    public void AgeCleanup_PreviewThenExecute()
    {
        var old = WriteSession(Now.AddDays(-40));
        var recent = WriteSession(Now.AddDays(-1));
        var policy = new CallHistoryRetentionPolicy { MaxAgeDays = 30 };

        var preview = Service().Preview(policy);
        Assert.IsTrue(preview.IsPreview);
        Assert.AreEqual(1, preview.PlannedDeleteCount);
        Assert.AreEqual(0, preview.DeletedCount);
        Assert.AreEqual(0, preview.BytesFreed);
        Assert.IsTrue(preview.PlannedBytesFreed > 0);
        Assert.AreEqual(1, preview.RetainedCount);
        Assert.IsTrue(File.Exists(PathFor(old)));

        var executed = Service().Execute(policy);
        Assert.AreEqual(1, executed.DeletedCount);
        Assert.AreEqual(preview.PlannedBytesFreed, executed.BytesFreed);
        Assert.IsFalse(File.Exists(PathFor(old)));
        Assert.IsTrue(File.Exists(PathFor(recent)));
        var item = executed.Items.Single(i => i.SessionId == old);
        Assert.AreEqual(CallHistoryRetentionReason.Expired, item.Reason);
    }

    [TestMethod]
    public void CountCleanup_DeletesOldestFirst()
    {
        var oldest = WriteSession(Now.AddDays(-3));
        var middle = WriteSession(Now.AddDays(-2));
        var newest = WriteSession(Now.AddDays(-1));

        var report = Service().Execute(
            new CallHistoryRetentionPolicy { MaxSessions = 1 });

        Assert.AreEqual(2, report.DeletedCount);
        Assert.AreEqual(1, report.RetainedCount);
        Assert.IsFalse(File.Exists(PathFor(oldest)));
        Assert.IsFalse(File.Exists(PathFor(middle)));
        Assert.IsTrue(File.Exists(PathFor(newest)));
        Assert.IsTrue(report.Items
            .Where(i => i.Action == CallHistoryRetentionAction.Delete)
            .All(i => i.Reason == CallHistoryRetentionReason.ExceedsSessionCount));
    }

    [TestMethod]
    public void ByteCleanup_DeletesOldestUntilUnderLimit()
    {
        var oldest = WriteSession(Now.AddDays(-3), events: 5);
        var newest = WriteSession(Now.AddDays(-1));
        var newestSize = new FileInfo(PathFor(newest)).Length;

        var report = Service().Execute(
            new CallHistoryRetentionPolicy { MaxTotalBytes = newestSize });

        Assert.AreEqual(1, report.DeletedCount);
        Assert.IsFalse(File.Exists(PathFor(oldest)));
        Assert.IsTrue(File.Exists(PathFor(newest)));
        Assert.AreEqual(CallHistoryRetentionReason.ExceedsTotalBytes,
            report.Items.Single(i => i.SessionId == oldest).Reason);
    }

    [TestMethod]
    public void ActiveSession_NeverDeletedEvenWhenExpiredAndOverLimits()
    {
        var active = WriteSession(Now.AddDays(-90));
        var other = WriteSession(Now.AddDays(-80));

        var report = Service().Execute(
            new CallHistoryRetentionPolicy { MaxAgeDays = 30, MaxSessions = 1 },
            new[] { active });

        Assert.IsTrue(File.Exists(PathFor(active)));
        Assert.IsFalse(File.Exists(PathFor(other)));
        var item = report.Items.Single(i => i.SessionId == active);
        Assert.AreEqual(CallHistoryRetentionAction.Keep, item.Action);
        Assert.AreEqual(CallHistoryRetentionReason.ActiveSession, item.Reason);
    }

    [TestMethod]
    public void CorruptAndUnknownFiles_SkippedListedAndUntouched()
    {
        Directory.CreateDirectory(_directory);
        var corruptId = Guid.NewGuid().ToString("N");
        File.WriteAllText(PathFor(corruptId), "{not json}\n");
        var truncatedId = Guid.NewGuid().ToString("N");
        File.WriteAllText(PathFor(truncatedId), "{\"SchemaVersion\":3");
        File.WriteAllText(Path.Combine(_directory, "notes.txt"), "keep me");
        File.WriteAllText(Path.Combine(_directory, "random.jsonl"), "{}\n");
        Directory.CreateDirectory(Path.Combine(_directory, "subdir"));
        File.WriteAllText(
            Path.Combine(_directory, "subdir", "nested.jsonl"), "{}\n");
        var valid = WriteSession(Now.AddDays(-40));

        var report = Service().Execute(
            new CallHistoryRetentionPolicy { MaxAgeDays = 30 });

        Assert.AreEqual(1, report.DeletedCount);
        Assert.IsFalse(File.Exists(PathFor(valid)));
        Assert.AreEqual(5, report.SkippedCount);
        Assert.IsTrue(File.Exists(PathFor(corruptId)));
        Assert.IsTrue(File.Exists(PathFor(truncatedId)));
        Assert.IsTrue(File.Exists(Path.Combine(_directory, "notes.txt")));
        Assert.IsTrue(File.Exists(Path.Combine(_directory, "random.jsonl")));
        Assert.IsTrue(File.Exists(
            Path.Combine(_directory, "subdir", "nested.jsonl")));
        Assert.AreEqual(CallHistoryRetentionReason.CorruptOrIncomplete,
            report.Items.Single(i => i.SessionId == corruptId).Reason);
        Assert.AreEqual(CallHistoryRetentionReason.UnknownFile,
            report.Items.Single(i => i.FileName == "notes.txt").Reason);
    }

    [TestMethod]
    public void ReportStatistics_CountsAndBytesAddUp()
    {
        WriteSession(Now.AddDays(-40));
        WriteSession(Now.AddDays(-50));
        WriteSession(Now.AddDays(-1));
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "keep.txt"), "x");

        var report = Service().Execute(
            new CallHistoryRetentionPolicy { MaxAgeDays = 30 });

        Assert.AreEqual(2, report.DeletedCount);
        Assert.AreEqual(1, report.RetainedCount);
        Assert.AreEqual(1, report.SkippedCount);
        Assert.AreEqual(0, report.FailedCount);
        Assert.AreEqual(
            report.Items
                .Where(i => i.Action == CallHistoryRetentionAction.Delete)
                .Sum(i => i.SizeBytes),
            report.BytesFreed);
        Assert.AreEqual(report.Items.Count,
            report.RetainedCount + report.DeletedCount
            + report.SkippedCount + report.FailedCount);
    }

    [TestMethod]
    public void WithinPolicy_NothingDeleted()
    {
        var session = WriteSession(Now.AddDays(-1));
        var report = Service().Execute(new CallHistoryRetentionPolicy
        {
            MaxAgeDays = 30,
            MaxSessions = 10,
            MaxTotalBytes = 10_000_000
        });
        Assert.AreEqual(0, report.DeletedCount);
        Assert.AreEqual(1, report.RetainedCount);
        Assert.IsTrue(File.Exists(PathFor(session)));
    }

    [TestMethod]
    public void DeleteFailure_ReportedHonestlyNotAsSuccess()
    {
        if (!OperatingSystem.IsLinux())
            Assert.Inconclusive("Read-only directory check is Linux-only.");
        var old = WriteSession(Now.AddDays(-40));
        File.SetUnixFileMode(_directory,
            UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var report = Service().Execute(
                new CallHistoryRetentionPolicy { MaxAgeDays = 30 });
            if (report.DeletedCount == 1)
                Assert.Inconclusive("Running with privileges that bypass directory permissions.");
            Assert.AreEqual(0, report.DeletedCount);
            Assert.AreEqual(1, report.FailedCount);
            Assert.AreEqual(0, report.BytesFreed);
            Assert.IsTrue(File.Exists(PathFor(old)));
            var item = report.Items.Single(i => i.SessionId == old);
            Assert.AreEqual(CallHistoryRetentionAction.Failed, item.Action);
            Assert.AreEqual(CallHistoryRetentionReason.DeleteFailed, item.Reason);
        }
        finally
        {
            File.SetUnixFileMode(_directory,
                UnixFileMode.UserRead | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute);
        }
    }
}

#pragma warning restore CA1416
