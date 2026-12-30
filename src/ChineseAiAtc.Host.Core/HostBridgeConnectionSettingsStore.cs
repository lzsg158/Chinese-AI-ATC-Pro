using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-local Bridge connection preference: the last valid Bridge executable
/// path and initial station index, so restarting the Host does not blank the
/// connection controls. Stores no credentials.
/// </summary>
public sealed record HostBridgeConnectionSettings
{
    public string? BridgePath { get; init; }
    public bool ExplicitCustomBridge { get; init; }
    public const int AutomaticStationIndex = 7;
    public int StationIndex { get; init; } = AutomaticStationIndex;
    // Legacy index 2 was the hard-coded product default, indistinguishable
    // from a manual choice. A new explicit selection is always retained.
    public int StationSelectionVersion { get; init; }
}

public sealed class HostBridgeConnectionSettingsStore
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "bridge-connection.json";
    public const string BridgeExecutableName = "ChineseAiAtcBridge.exe";
    private const long MaxFileBytes = 8 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    public HostBridgeConnectionSettingsStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Bridge 连接设置文件路径不能为空。", nameof(filePath));
        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }
    public HostBridgeConnectionSettings Settings { get; private set; } = new();
    public string LoadStatus { get; private set; } = "尚未读取 Bridge 连接设置。";

    public static string DefaultFilePath
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("无法确定当前用户的本地应用数据目录。");
            return Path.Combine(root, ApplicationDirectoryName, FileName);
        }
    }

    /// <summary>A path is usable only as a fully qualified existing Bridge exe.</summary>
    public static bool IsUsableBridgePath(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && Path.IsPathFullyQualified(path.Trim())
        && string.Equals(Path.GetFileName(path.Trim()), BridgeExecutableName,
            StringComparison.OrdinalIgnoreCase)
        && File.Exists(path.Trim());

    /// <summary>
    /// One-click discovery for a unified package: Bridge beside the Host or in
    /// a bridge subfolder. Returns null when no bundled Bridge exists; never
    /// guesses other locations.
    /// </summary>
    public static string? DiscoverBundledBridgePath(string hostBaseDirectory)
    {
        if (string.IsNullOrWhiteSpace(hostBaseDirectory))
            return null;
        foreach (var candidate in new[]
        {
            Path.Combine(hostBaseDirectory, BridgeExecutableName),
            Path.Combine(hostBaseDirectory, "bridge", BridgeExecutableName),
            Path.Combine(hostBaseDirectory, "Bridge", BridgeExecutableName)
        })
        {
            if (File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }
        return null;
    }

    /// <summary>
    /// A unified distribution should pair its Host with its own Bridge.
    /// A legacy remembered path can point at another extracted version.
    /// Only an explicit custom selection wins over the packaged executable.
    /// </summary>
    public static string? SelectStartupBridgePath(string hostBaseDirectory,
        HostBridgeConnectionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var remembered = IsUsableBridgePath(settings.BridgePath) ? settings.BridgePath!.Trim() : null;
        if (settings.ExplicitCustomBridge && remembered is not null)
            return remembered;
        return DiscoverBundledBridgePath(hostBaseDirectory) ?? remembered;
    }

    public void Load()
    {
        Settings = new HostBridgeConnectionSettings();
        try
        {
            if (!File.Exists(FilePath))
            {
                LoadStatus = "无已保存的 Bridge 连接设置。";
                return;
            }
            var info = new FileInfo(FilePath);
            if (info.Length > MaxFileBytes)
            {
                LoadStatus = "Bridge 连接设置文件过大，已忽略。";
                return;
            }
            var loaded = JsonSerializer.Deserialize<HostBridgeConnectionSettings>(
                File.ReadAllText(FilePath), SerializerOptions);
            if (loaded is null || loaded.StationIndex < 0 || loaded.StationIndex > HostBridgeConnectionSettings.AutomaticStationIndex)
            {
                LoadStatus = "Bridge 连接设置无效，已忽略。";
                return;
            }
            if (loaded.StationSelectionVersion == 0 && loaded.StationIndex == 2)
                loaded = loaded with { StationIndex = HostBridgeConnectionSettings.AutomaticStationIndex };
            // A remembered path that no longer exists is dropped, not shown
            // as if it could connect.
            Settings = IsUsableBridgePath(loaded.BridgePath)
                ? loaded with { BridgePath = loaded.BridgePath!.Trim() }
                : loaded with { BridgePath = null };
            LoadStatus = Settings.BridgePath is null
                ? "已保存的 Bridge 路径不可用，已清空。"
                : "已恢复上次的 Bridge 路径。";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or ArgumentException or NotSupportedException)
        {
            Settings = new HostBridgeConnectionSettings();
            LoadStatus = $"Bridge 连接设置读取失败，已忽略：{error.Message}";
        }
    }

    public bool Save(string? bridgePath, int stationIndex, bool explicitCustomBridge = false)
    {
        if (stationIndex < 0 || stationIndex > HostBridgeConnectionSettings.AutomaticStationIndex)
            return false;
        var settings = new HostBridgeConnectionSettings
        {
            BridgePath = IsUsableBridgePath(bridgePath) ? bridgePath!.Trim() : null,
            ExplicitCustomBridge = explicitCustomBridge && IsUsableBridgePath(bridgePath),
            StationIndex = stationIndex,
            StationSelectionVersion = 1
        };
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, SerializerOptions));
            File.Move(temp, FilePath, overwrite: true);
            Settings = settings;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            LoadStatus = $"Bridge 连接设置保存失败：{error.Message}";
            return false;
        }
    }
}
