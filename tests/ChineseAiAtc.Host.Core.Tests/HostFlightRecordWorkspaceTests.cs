using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostFlightRecordWorkspaceTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);

    private static string NewDirectory() =>
        Directory.CreateTempSubdirectory("ATC host flights ").FullName;

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private static FlightRecordEventDraft Draft(string flightId = "flight-1") =>
        new()
        {
            FlightId = flightId,
            Callsign = "CCA1234",
            Type = FlightRecordEventType.StatusObserved,
            Phase = FlightPhase.Cruise,
            AltitudeFeet = 35000,
            GroundSpeedKnots = 450,
            IsOnGround = false
        };

    private static string WriteRecord(string directory, string fileName = "records.jsonl",
        string flightId = "flight-1")
    {
        var path = Path.Combine(directory, fileName);
        var clock = Start;
        var recorder = new FlightRecorder(
            () =>
            {
                var current = clock;
                clock = clock.AddSeconds(5);
                return current;
            },
            new JsonlFlightRecordStore(path));
        recorder.Record(Draft(flightId));
        return path;
    }

    [TestMethod]
    public void DefaultDirectory_UsesLocalFlightsDirectory()
    {
        Assert.IsTrue(HostFlightRecordWorkspace.DefaultDirectory.EndsWith(
            Path.Combine(HostFlightRecordWorkspace.ApplicationDirectoryName,
                HostFlightRecordWorkspace.FlightsDirectoryName),
            StringComparison.Ordinal));
    }

    [TestMethod]
    public void Search_ReturnsEventsAndReportsMalformedLines()
    {
        var directory = NewDirectory();
        try
        {
            Directory.CreateDirectory(directory);
            var path = WriteRecord(directory);
            File.AppendAllText(path, "not-json\n");
            var workspace = new HostFlightRecordWorkspace(directory);

            var result = workspace.Search(new FlightRecordQuery());
            Assert.AreEqual(1, result.Events.Count);
            Assert.AreEqual("flight-1", result.Events[0].FlightId);
            Assert.AreEqual(35000, result.Events[0].AltitudeFeet);
            Assert.AreEqual(1, result.Issues.Count);
            Assert.AreEqual("MALFORMED_JSON", result.Issues[0].Code);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void ExportFlight_RejectsDestinationInsideArchiveAndWritesOutside()
    {
        var directory = NewDirectory();
        var exportDirectory = NewDirectory();
        try
        {
            Directory.CreateDirectory(directory);
            WriteRecord(directory);
            var workspace = new HostFlightRecordWorkspace(directory);

            Assert.ThrowsException<ArgumentException>(() =>
                workspace.ExportFlight("flight-1", Path.Combine(directory, "export.json")));

            var destination = Path.Combine(exportDirectory, "export.json");
            var result = workspace.ExportFlight("flight-1", destination);
            Assert.IsTrue(result.Found);
            Assert.AreEqual(1, result.EventCount);
            Assert.AreEqual(destination, result.DestinationPath);
            var document = FlightRecordArchive.LoadExport(destination);
            Assert.AreEqual("flight-1", document.FlightId);
            Assert.AreEqual(1, document.Events.Count);
        }
        finally
        {
            DeleteDirectory(directory);
            DeleteDirectory(exportDirectory);
        }
    }

    [TestMethod]
    public void ApplyRetention_DeletesOnlyOlderRecordFiles()
    {
        var directory = NewDirectory();
        try
        {
            Directory.CreateDirectory(directory);
            var older = WriteRecord(directory, "older.jsonl", "flight-older");
            var newer = WriteRecord(directory, "newer.jsonl", "flight-newer");
            File.SetLastWriteTimeUtc(older, new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc));
            File.SetLastWriteTimeUtc(newer, new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc));
            var workspace = new HostFlightRecordWorkspace(directory);

            var result = workspace.ApplyRetention(
                new FlightRecordRetentionPolicy { MaxFiles = 1 },
                activeFilePath: newer);

            Assert.IsFalse(File.Exists(older));
            Assert.IsTrue(File.Exists(newer));
            Assert.IsTrue(result.DeletedFiles.Any(file => file.EndsWith("older.jsonl", StringComparison.Ordinal)));
            Assert.IsTrue(result.KeptFiles.Any(file => file.EndsWith("newer.jsonl", StringComparison.Ordinal)));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }
}
