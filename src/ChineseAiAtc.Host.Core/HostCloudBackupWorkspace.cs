using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Outcome of backing up every locally recorded flight.</summary>
public sealed record HostCloudBackupAllResult
{
    public int Attempted { get; init; }
    public int Succeeded { get; init; }
    public int Failed { get; init; }
    public IReadOnlyList<CloudBackupResult> Results { get; init; } = [];
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// Offline-capable host workspace for optional cloud backup (R15.08). The operator picks
/// a local or already-synced folder; this workspace exports local flight records into that
/// folder and can restore them. It does not implement a cloud provider client and never
/// reports a cloud sync as confirmed.
/// </summary>
public sealed class HostCloudBackupWorkspace
{
    public const string SettingsFileName = "cloud-backup-settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 32
    };

    public HostCloudBackupWorkspace(
        string flightsDirectory,
        string dataDirectory,
        Func<DateTimeOffset>? utcNow = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(flightsDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        FlightsDirectory = Path.GetFullPath(flightsDirectory);
        DataDirectory = Path.GetFullPath(dataDirectory);
        SettingsPath = Path.Combine(DataDirectory, SettingsFileName);
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        LoadSettings();
    }

    private readonly Func<DateTimeOffset> _utcNow;
    public string FlightsDirectory { get; }
    public string DataDirectory { get; }
    public string SettingsPath { get; }
    public CloudBackupSettings Settings { get; private set; } = new();
    public string LoadStatus { get; private set; } = "尚未读取备份设置。";
    public bool HadLoadWarning { get; private set; }

    public static string DefaultDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChineseAiAtcPro");

    public static string DefaultFlightsDirectory => Path.Combine(DefaultDataDirectory, "flights");

    public void LoadSettings()
    {
        HadLoadWarning = false;
        if (!File.Exists(SettingsPath))
        {
            Settings = new CloudBackupSettings();
            LoadStatus = "还没有备份设置；云备份默认关闭。";
            return;
        }
        try
        {
            var json = File.ReadAllText(SettingsPath);
            var loaded = JsonSerializer.Deserialize<CloudBackupSettings>(json, JsonOptions);
            if (loaded is null)
                throw new InvalidDataException("备份设置为空。");
            if (loaded.Validate().Count > 0)
                throw new InvalidDataException(string.Join(" ", loaded.Validate()));
            Settings = loaded;
            LoadStatus = "已读取备份设置。";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                           or JsonException or InvalidDataException
                                           or NotSupportedException or ArgumentException
                                           or System.Security.SecurityException)
        {
            Settings = new CloudBackupSettings();
            HadLoadWarning = true;
            LoadStatus = "备份设置无法读取，已恢复为默认关闭；未改动设置文件。";
        }
    }

    /// <summary>Saves validated settings atomically; returns null on success or a message.</summary>
    public string? SaveSettings(CloudBackupSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var issues = settings.Validate();
        if (issues.Count > 0)
            return string.Join(" ", issues);
        var normalized = settings with
        {
            BackupDirectory = settings.BackupDirectory.Trim()
        };
        try
        {
            Directory.CreateDirectory(DataDirectory);
            var temp = SettingsPath + ".tmp-" + Guid.NewGuid().ToString("N");
            File.WriteAllText(temp, JsonSerializer.Serialize(normalized, JsonOptions));
            File.Move(temp, SettingsPath, overwrite: true);
            Settings = normalized;
            LoadStatus = "已保存备份设置。";
            HadLoadWarning = false;
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                           or NotSupportedException or ArgumentException
                                           or System.Security.SecurityException)
        {
            return "保存备份设置失败；原设置未被修改。";
        }
    }

    public CloudBackupPolicy BuildPolicy() => new()
    {
        Enabled = Settings.Enabled,
        KeepPerFlight = Settings.KeepPerFlight
    };

    public CloudBackupService CreateService()
    {
        var archive = new FlightRecordArchive(FlightsDirectory, _utcNow);
        var transport = new LocalDirectoryCloudBackupTransport(
            string.IsNullOrWhiteSpace(Settings.BackupDirectory)
                ? Path.Combine(DataDirectory, "cloud-backup")
                : Settings.BackupDirectory);
        return new CloudBackupService(archive, transport, BuildPolicy(), _utcNow);
    }

    public async Task<CloudBackupResult> BackupFlightAsync(
        string flightId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await CreateService().BackupFlightAsync(flightId, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                           or ArgumentException or NotSupportedException
                                           or JsonException or System.Security.SecurityException)
        {
            return new CloudBackupResult { Message = "备份失败，本地记录未改动。" };
        }
    }

    public async Task<HostCloudBackupAllResult> BackupAllAsync(
        CancellationToken cancellationToken = default)
    {
        var archive = new FlightRecordArchive(FlightsDirectory, _utcNow);
        var flights = archive.Search(new FlightRecordQuery()).Events
            .Select(recordEvent => recordEvent.FlightId)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(flightId => flightId, StringComparer.Ordinal)
            .ToArray();
        if (flights.Length == 0)
            return new HostCloudBackupAllResult { Message = "没有可备份的本地航班记录。" };

        var results = new List<CloudBackupResult>(flights.Length);
        foreach (var flightId in flights)
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.Add(await BackupFlightAsync(flightId, cancellationToken).ConfigureAwait(false));
        }
        var succeeded = results.Count(result => result.Succeeded);
        var failed = results.Count - succeeded;
        return new HostCloudBackupAllResult
        {
            Attempted = results.Count,
            Succeeded = succeeded,
            Failed = failed,
            Results = results,
            Message = failed == 0
                ? $"已备份 {succeeded} 个航班；本地记录未改动。"
                : $"已备份 {succeeded} 个航班，{failed} 个失败；详情见列表。"
        };
    }

    public async Task<IReadOnlyList<string>> ListBackupsAsync(
        CancellationToken cancellationToken = default)
    {
        var directory = string.IsNullOrWhiteSpace(Settings.BackupDirectory)
            ? Path.Combine(DataDirectory, "cloud-backup")
            : Settings.BackupDirectory;
        var transport = new LocalDirectoryCloudBackupTransport(directory);
        return await transport.ListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<CloudBackupRestoreResult> RestoreAsync(
        string remoteName,
        string destinationPath,
        bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await CreateService().RestoreAsync(remoteName, destinationPath, overwrite, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                           or ArgumentException or NotSupportedException
                                           or JsonException or System.Security.SecurityException)
        {
            return new CloudBackupRestoreResult { Message = "恢复失败，本地原始记录未改动。" };
        }
    }
}
