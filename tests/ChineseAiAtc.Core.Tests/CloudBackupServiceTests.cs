using System.Text;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CloudBackupServiceTests
{
    private static FlightRecordEvent Event(long sequence, string flightId) => new()
    {
        SchemaVersion = 1,
        FlightId = flightId,
        Callsign = "CCA123",
        Sequence = sequence,
        TimestampUtc = new DateTimeOffset(2026, 12, 26, 0, 0, 0, TimeSpan.Zero).AddSeconds(sequence),
        Type = FlightRecordEventType.StatusObserved,
        Phase = FlightPhase.Cruise,
        AltitudeFeet = 35000
    };

    private static string MakeArchive(out FlightRecordArchive archive)
    {
        var directory = Path.Combine(Path.GetTempPath(), "atc-cloud-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var events = new[]
        {
            Event(1, "FLIGHT-1"), Event(2, "FLIGHT-1"), Event(1, "FLIGHT-2")
        };
        File.WriteAllLines(Path.Combine(directory, "seed.jsonl"), events.Select(FlightRecordJson.Serialize));
        archive = new FlightRecordArchive(directory, () => DateTimeOffset.UtcNow);
        return directory;
    }

    [TestMethod]
    public async Task BackupUploadsExportAndPrunesOlderVersions()
    {
        var source = MakeArchive(out var archive);
        var backupDirectory = Path.Combine(Path.GetTempPath(), "atc-backup-test-" + Guid.NewGuid().ToString("N"));
        var transport = new LocalDirectoryCloudBackupTransport(backupDirectory);
        var times = new Queue<DateTimeOffset>(new[]
        {
            new DateTimeOffset(2026, 12, 26, 0, 0, 1, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 26, 0, 0, 2, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 26, 0, 0, 3, TimeSpan.Zero)
        });
        var service = new CloudBackupService(archive, transport,
            new CloudBackupPolicy { Enabled = true, KeepPerFlight = 2 }, () => times.Dequeue());
        try
        {
            var first = await service.BackupFlightAsync("FLIGHT-1");
            Assert.IsTrue(first.Succeeded, first.Message);
            Assert.IsNotNull(first.RemoteName);
            Assert.IsTrue(CloudBackupNaming.IsSafeName(first.RemoteName));
            var second = await service.BackupFlightAsync("FLIGHT-1");
            Assert.IsTrue(second.Succeeded, second.Message);
            var third = await service.BackupFlightAsync("FLIGHT-1");
            Assert.IsTrue(third.Succeeded, third.Message);
            var names = await transport.ListAsync();
            Assert.AreEqual(2, names.Count(name => name.Contains("FLIGHT-1", StringComparison.Ordinal)));
            Assert.IsTrue(names.Contains(third.RemoteName!));
            Assert.IsFalse(names.Contains(first.RemoteName!));
        }
        finally
        {
            TryDelete(source);
            TryDelete(backupDirectory);
        }
    }

    [TestMethod]
    public async Task DisabledBackupWritesNothingAndReports()
    {
        var source = MakeArchive(out var archive);
        var backupDirectory = Path.Combine(Path.GetTempPath(), "atc-backup-test-" + Guid.NewGuid().ToString("N"));
        var transport = new LocalDirectoryCloudBackupTransport(backupDirectory);
        var service = new CloudBackupService(archive, transport);
        try
        {
            var result = await service.BackupFlightAsync("FLIGHT-1");
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(Directory.Exists(backupDirectory) && Directory.EnumerateFiles(backupDirectory).Any());
            Assert.IsTrue(File.Exists(Path.Combine(source, "flight-records.jsonl"))
                          || Directory.EnumerateFiles(source, "*.jsonl").Any());
        }
        finally
        {
            TryDelete(source);
            TryDelete(backupDirectory);
        }
    }

    [TestMethod]
    public async Task RestoreRejectsUnrelatedJsonAndBadNames()
    {
        var source = MakeArchive(out var archive);
        var backupDirectory = Path.Combine(Path.GetTempPath(), "atc-backup-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(backupDirectory);
        await File.WriteAllTextAsync(Path.Combine(backupDirectory, "flight-x.json"), "{\"kind\":\"other\"}");
        var transport = new LocalDirectoryCloudBackupTransport(backupDirectory);
        var service = new CloudBackupService(archive, transport, new CloudBackupPolicy { Enabled = true });
        var destination = Path.Combine(Path.GetTempPath(), "atc-restore-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var badName = await service.RestoreAsync("../evil.json", destination);
            Assert.IsFalse(badName.Succeeded);
            var badContent = await service.RestoreAsync("flight-x.json", destination);
            Assert.IsFalse(badContent.Succeeded);
            Assert.IsFalse(File.Exists(destination));
            var missing = await service.RestoreAsync("flight-missing.json", destination);
            Assert.IsFalse(missing.Succeeded);
        }
        finally
        {
            TryDelete(source);
            TryDelete(backupDirectory);
            TryDeleteFile(destination);
        }
    }

    [TestMethod]
    public async Task RestoreValidatesExportAndKeepsOriginalArchive()
    {
        var source = MakeArchive(out var archive);
        var backupDirectory = Path.Combine(Path.GetTempPath(), "atc-backup-test-" + Guid.NewGuid().ToString("N"));
        var transport = new LocalDirectoryCloudBackupTransport(backupDirectory);
        var service = new CloudBackupService(archive, transport,
            new CloudBackupPolicy { Enabled = true }, () => new DateTimeOffset(2026, 12, 26, 0, 0, 5, TimeSpan.Zero));
        var destination = Path.Combine(Path.GetTempPath(), "atc-restore-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var backup = await service.BackupFlightAsync("FLIGHT-1");
            Assert.IsTrue(backup.Succeeded, backup.Message);
            var restore = await service.RestoreAsync(backup.RemoteName!, destination);
            Assert.IsTrue(restore.Succeeded, restore.Message);
            Assert.IsTrue(File.Exists(destination));
            var original = archive.Search(new FlightRecordQuery { FlightId = "FLIGHT-1" });
            Assert.AreEqual(2, original.Events.Count);
        }
        finally
        {
            TryDelete(source);
            TryDelete(backupDirectory);
            TryDeleteFile(destination);
        }
    }

    private static void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
