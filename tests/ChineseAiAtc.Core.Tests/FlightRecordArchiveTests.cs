using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FlightRecordArchiveTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);

    private string _root = string.Empty;
    private string _records = string.Empty;

    [TestInitialize]
    public void SetUp() => EnsureSetUp();

    private void EnsureSetUp()
    {
        if (_root.Length > 0)
            return;
        _root = Directory.CreateTempSubdirectory("atc-flight-archive-").FullName;
        _records = Path.Combine(_root, "records");
        Directory.CreateDirectory(_records);
    }

    [TestCleanup]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    private static FlightRecordEvent Event(
        string flightId, long sequence, int minutes,
        FlightRecordEventType type = FlightRecordEventType.StatusObserved,
        FlightPhase phase = FlightPhase.Cruise,
        string callsign = "CCA1234") =>
        new()
        {
            FlightId = flightId,
            Callsign = callsign,
            Sequence = sequence,
            TimestampUtc = Start.AddMinutes(minutes),
            Type = type,
            Phase = phase,
            AltitudeFeet = type == FlightRecordEventType.StatusObserved ? 35000 : null,
            ToFrequencyMHz = type == FlightRecordEventType.FrequencyChanged
                ? 120.300m
                : null
        };

    private string WriteFile(string name, params FlightRecordEvent[] events)
    {
        EnsureSetUp();
        var path = Path.Combine(_records, name);
        File.WriteAllLines(path, events.Select(FlightRecordJson.Serialize));
        return path;
    }

    private FlightRecordArchive Archive()
    {
        EnsureSetUp();
        return new FlightRecordArchive(_records, () => Start.AddDays(30));
    }

    private void SeedTwoFlights()
    {
        WriteFile("a.jsonl",
            Event("flight-1", 1, 0, FlightRecordEventType.FlightStarted, FlightPhase.Parked),
            Event("flight-1", 2, 10),
            Event("flight-2", 1, 5, callsign: "CES5678"));
        WriteFile("b.jsonl",
            Event("flight-1", 3, 20, FlightRecordEventType.FrequencyChanged),
            Event("flight-2", 2, 15, FlightRecordEventType.PhaseChanged,
                FlightPhase.Descent, "CES5678"));
    }

    [TestMethod]
    public void Search_FiltersByFlightTimeTypePhaseAndCallsign()
    {
        SeedTwoFlights();
        var archive = Archive();

        Assert.AreEqual(3, archive.Search(
            new FlightRecordQuery { FlightId = "flight-1" }).Events.Count);
        Assert.AreEqual(2, archive.Search(new FlightRecordQuery
        {
            FromUtc = Start.AddMinutes(10),
            ToUtc = Start.AddMinutes(20)
        }).Events.Count);
        var frequency = archive.Search(new FlightRecordQuery
        {
            Types = [FlightRecordEventType.FrequencyChanged]
        });
        Assert.AreEqual(1, frequency.Events.Count);
        Assert.AreEqual(120.300m, frequency.Events[0].ToFrequencyMHz);
        Assert.AreEqual(1, archive.Search(new FlightRecordQuery
        {
            Phase = FlightPhase.Descent
        }).Events.Count);
        Assert.AreEqual(2, archive.Search(new FlightRecordQuery
        {
            Callsign = "ces5678"
        }).Events.Count);
        Assert.ThrowsException<ArgumentException>(() => archive.Search(
            new FlightRecordQuery { FromUtc = Start, ToUtc = Start }));
    }

    [TestMethod]
    public void Search_EmptyResultAndStableOrder_SourceUnmodified()
    {
        SeedTwoFlights();
        var before = Directory.GetFiles(_records)
            .ToDictionary(path => path, File.ReadAllText);
        var archive = Archive();

        var empty = archive.Search(new FlightRecordQuery { FlightId = "missing" });
        Assert.AreEqual(0, empty.Events.Count);
        Assert.AreEqual(2, empty.FilesScanned);

        var all = archive.Search(new FlightRecordQuery());
        CollectionAssert.AreEqual(
            new[] { "flight-1:1", "flight-2:1", "flight-1:2", "flight-2:2", "flight-1:3" },
            all.Events.Select(e => $"{e.FlightId}:{e.Sequence}").ToArray());
        foreach (var (path, content) in before)
            Assert.AreEqual(content, File.ReadAllText(path));
    }

    [TestMethod]
    public void ExportFlight_RoundTripPreservesOrderGapsAndDuplicates()
    {
        EnsureSetUp();
        WriteFile("a.jsonl",
            Event("flight-1", 1, 0), Event("flight-1", 2, 10),
            Event("flight-1", 5, 40));
        WriteFile("b.jsonl", Event("flight-1", 2, 10) with { AltitudeFeet = 1000 });
        var destination = Path.Combine(_root, "export", "flight-1.json");

        var result = Archive().ExportFlight("flight-1", destination);
        Assert.IsTrue(result.Found);
        Assert.AreEqual(3, result.EventCount);
        Assert.AreEqual(1, result.Gaps.Count);
        Assert.AreEqual(3, result.Gaps[0].FromSequence);
        Assert.AreEqual(4, result.Gaps[0].ToSequence);
        Assert.AreEqual(1, result.DuplicateCount);

        var document = FlightRecordArchive.LoadExport(destination);
        CollectionAssert.AreEqual(
            new long[] { 1, 2, 5 },
            document.Events.Select(e => e.Sequence).ToArray());
        Assert.AreEqual(35000, document.Events[1].AltitudeFeet);
        Assert.AreEqual(1, document.Gaps.Count);
        Assert.IsFalse(document.Events.Any(e => e.Sequence is 3 or 4));
    }

    [TestMethod]
    public void ExportFlight_NotFoundWritesNothing_AndOverwriteIsExplicit()
    {
        SeedTwoFlights();
        var archive = Archive();
        var missing = Path.Combine(_root, "missing.json");
        var result = archive.ExportFlight("nope", missing);
        Assert.IsFalse(result.Found);
        Assert.IsFalse(File.Exists(missing));

        var destination = Path.Combine(_root, "flight-1.json");
        archive.ExportFlight("flight-1", destination);
        Assert.ThrowsException<IOException>(() =>
            archive.ExportFlight("flight-1", destination));
        archive.ExportFlight("flight-1", destination, overwrite: true);
        Assert.ThrowsException<ArgumentException>(() =>
            archive.ExportFlight("flight-1", Path.Combine(_records, "a.jsonl"),
                overwrite: true));
    }

    [TestMethod]
    public void ExportFlight_RejectsDestinationInsideSourceDirectory()
    {
        SeedTwoFlights();
        var destination = Path.Combine(_records, "export.jsonl");

        Assert.ThrowsException<ArgumentException>(() =>
            Archive().ExportFlight("flight-1", destination));
        Assert.IsFalse(File.Exists(destination));
    }

    [TestMethod]
    public void Search_CorruptHalfLineMissingDirectoryAndDuplicatesAreReported()
    {
        var path = WriteFile("a.jsonl", Event("flight-1", 1, 0));
        File.AppendAllText(path, "{\"flightId\":\"flight-1\",\"seque");
        WriteFile("b.jsonl", Event("flight-1", 1, 0) with { AltitudeFeet = 1000 });

        var result = Archive().Search(new FlightRecordQuery());
        Assert.AreEqual(1, result.Events.Count);
        Assert.AreEqual(35000, result.Events[0].AltitudeFeet);
        Assert.AreEqual(1, result.DuplicateCount);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "MALFORMED_JSON"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "DUPLICATE_SEQUENCE"));

        var missing = new FlightRecordArchive(
            Path.Combine(_root, "does-not-exist")).Search(new FlightRecordQuery());
        Assert.AreEqual(0, missing.Events.Count);
        Assert.IsTrue(missing.Issues.Any(
            issue => issue.Code == "SOURCE_DIRECTORY_MISSING"));
    }

    private string WriteAgedFile(string name, DateTimeOffset lastWrite, int bytes = 10)
    {
        EnsureSetUp();
        var path = Path.Combine(_records, name);
        File.WriteAllText(path, new string('x', bytes));
        File.SetLastWriteTimeUtc(path, lastWrite.UtcDateTime);
        return path;
    }

    [TestMethod]
    public void Retention_MaxFilesKeepsNewestBoundary()
    {
        var now = Start.AddDays(30);
        WriteAgedFile("old.jsonl", now.AddDays(-3));
        WriteAgedFile("mid.jsonl", now.AddDays(-2));
        WriteAgedFile("new.jsonl", now.AddDays(-1));

        var result = Archive().ApplyRetention(
            new FlightRecordRetentionPolicy { MaxFiles = 2 });
        CollectionAssert.AreEqual(new[] { "old.jsonl" }, result.DeletedFiles.ToArray());
        Assert.IsTrue(File.Exists(Path.Combine(_records, "mid.jsonl")));
        Assert.IsTrue(File.Exists(Path.Combine(_records, "new.jsonl")));
    }

    [TestMethod]
    public void Retention_MaxAgeBoundaryKeepsExactlyAtCutoff()
    {
        var now = Start.AddDays(30);
        WriteAgedFile("expired.jsonl", now.AddDays(-7).AddSeconds(-1));
        WriteAgedFile("boundary.jsonl", now.AddDays(-7));
        WriteAgedFile("fresh.jsonl", now.AddDays(-1));

        var result = Archive().ApplyRetention(
            new FlightRecordRetentionPolicy { MaxAge = TimeSpan.FromDays(7) });
        CollectionAssert.AreEqual(
            new[] { "expired.jsonl" }, result.DeletedFiles.ToArray());
        Assert.IsTrue(File.Exists(Path.Combine(_records, "boundary.jsonl")));
    }

    [TestMethod]
    public void Retention_MaxTotalBytesDeletesOldestFirst()
    {
        var now = Start.AddDays(30);
        WriteAgedFile("old.jsonl", now.AddDays(-3), bytes: 100);
        WriteAgedFile("mid.jsonl", now.AddDays(-2), bytes: 100);
        WriteAgedFile("new.jsonl", now.AddDays(-1), bytes: 100);

        var result = Archive().ApplyRetention(
            new FlightRecordRetentionPolicy { MaxTotalBytes = 150 });
        CollectionAssert.AreEqual(
            new[] { "mid.jsonl", "old.jsonl" },
            result.DeletedFiles.OrderBy(name => name).ToArray());
        Assert.AreEqual(200, result.BytesFreed);
        Assert.IsTrue(File.Exists(Path.Combine(_records, "new.jsonl")));
    }

    [TestMethod]
    public void Retention_ActiveFileIsNeverDeleted()
    {
        var now = Start.AddDays(30);
        var active = WriteAgedFile("active.jsonl", now.AddDays(-30));
        WriteAgedFile("old.jsonl", now.AddDays(-20));
        WriteAgedFile("new.jsonl", now.AddDays(-1));
        var activeContent = File.ReadAllText(active);

        var result = Archive().ApplyRetention(
            new FlightRecordRetentionPolicy
            {
                MaxFiles = 1,
                MaxAge = TimeSpan.FromDays(7)
            },
            activeFilePath: active);
        CollectionAssert.AreEqual(
            new[] { "active.jsonl" }, result.SkippedActiveFiles.ToArray());
        Assert.IsTrue(File.Exists(active));
        Assert.AreEqual(activeContent, File.ReadAllText(active));
        Assert.IsFalse(File.Exists(Path.Combine(_records, "old.jsonl")));
    }

    [TestMethod]
    public void Retention_DeleteFailureKeepsOriginalAndReports()
    {
        EnsureSetUp();
        var now = Start.AddDays(30);
        // A directory named *.jsonl cannot be deleted as a file.
        var blocked = Path.Combine(_records, "blocked.jsonl");
        Directory.CreateDirectory(blocked);
        Directory.SetLastWriteTimeUtc(blocked, now.AddDays(-30).UtcDateTime);
        WriteAgedFile("new.jsonl", now.AddDays(-1));

        var result = Archive().ApplyRetention(
            new FlightRecordRetentionPolicy { MaxAge = TimeSpan.FromDays(7) });
        Assert.AreEqual(1, result.Failures.Count);
        Assert.AreEqual("blocked.jsonl", result.Failures[0].FileName);
        Assert.IsTrue(Directory.Exists(blocked));
        Assert.AreEqual(0, result.DeletedFiles.Count);
    }

    [TestMethod]
    public void Retention_InvalidPolicyAndMissingDirectory()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            Archive().ApplyRetention(new FlightRecordRetentionPolicy()));
        Assert.ThrowsException<ArgumentException>(() =>
            Archive().ApplyRetention(
                new FlightRecordRetentionPolicy { MaxFiles = 0 }));
        var missing = new FlightRecordArchive(Path.Combine(_root, "nope"))
            .ApplyRetention(new FlightRecordRetentionPolicy { MaxFiles = 1 });
        Assert.AreEqual(0, missing.DeletedFiles.Count);
        Assert.AreEqual(0, missing.Failures.Count);
    }
}
