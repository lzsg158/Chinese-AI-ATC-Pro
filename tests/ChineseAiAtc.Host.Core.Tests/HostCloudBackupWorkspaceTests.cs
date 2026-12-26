using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostCloudBackupWorkspaceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 26, 0, 0, 0, TimeSpan.Zero);

    private string _root = string.Empty;

    [TestInitialize]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("atc-host-backup-").FullName;
    }

    [TestCleanup]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    private HostCloudBackupWorkspace Workspace(string? backupDirectory = null, bool enabled = false)
    {
        var flights = Path.Combine(_root, "flights");
        var data = Path.Combine(_root, "data");
        Directory.CreateDirectory(flights);
        var events = new[]
        {
            new FlightRecordEvent
            {
                FlightId = "FLIGHT-1", Callsign = "CCA123", Sequence = 1, TimestampUtc = Start,
                Type = FlightRecordEventType.FlightStarted, Phase = FlightPhase.Parked
            },
            new FlightRecordEvent
            {
                FlightId = "FLIGHT-2", Callsign = "CES456", Sequence = 1, TimestampUtc = Start.AddMinutes(5),
                Type = FlightRecordEventType.FlightStarted, Phase = FlightPhase.Parked
            }
        };
        File.WriteAllLines(Path.Combine(flights, "seed.jsonl"), events.Select(FlightRecordJson.Serialize));
        var workspace = new HostCloudBackupWorkspace(flights, data, () => Start.AddHours(1));
        if (backupDirectory is not null)
        {
            var error = workspace.SaveSettings(new CloudBackupSettings
            {
                Enabled = enabled,
                BackupDirectory = backupDirectory,
                KeepPerFlight = 2
            });
            Assert.IsNull(error);
        }
        return workspace;
    }

    [TestMethod]
    public void SettingsSaveAndReloadAroundRestart()
    {
        var backup = Path.Combine(_root, "backup");
        var workspace = Workspace(backup, enabled: true);
        Assert.IsFalse(workspace.HadLoadWarning);
        var reopened = new HostCloudBackupWorkspace(workspace.FlightsDirectory, workspace.DataDirectory,
            () => Start.AddHours(1));
        Assert.IsTrue(reopened.Settings.Enabled);
        Assert.AreEqual(2, reopened.Settings.KeepPerFlight);
        Assert.AreEqual(backup, reopened.Settings.BackupDirectory);
    }

    [TestMethod]
    public async Task BackupAllWritesBothFlightsAndRestoreWorks()
    {
        var backup = Path.Combine(_root, "backup");
        var workspace = Workspace(backup, enabled: true);
        var all = await workspace.BackupAllAsync();
        Assert.AreEqual(2, all.Attempted);
        Assert.AreEqual(2, all.Succeeded);
        Assert.AreEqual(0, all.Failed);
        var files = await workspace.ListBackupsAsync();
        Assert.AreEqual(2, files.Count);
        var destination = Path.Combine(_root, "restored.json");
        var restored = await workspace.RestoreAsync(files[0], destination);
        Assert.IsTrue(restored.Succeeded, restored.Message);
        Assert.IsTrue(File.Exists(destination));
    }

    [TestMethod]
    public async Task DisabledBackupFailsClosedAndInvalidSettingsRejected()
    {
        var workspace = Workspace(Path.Combine(_root, "backup"), enabled: false);
        var result = await workspace.BackupFlightAsync("FLIGHT-1");
        Assert.IsFalse(result.Succeeded);
        Assert.IsNotNull(workspace.SaveSettings(new CloudBackupSettings
        {
            Enabled = true,
            BackupDirectory = "",
            KeepPerFlight = 0
        }));
        Assert.AreEqual(0, (await workspace.ListBackupsAsync()).Count);
    }
}
