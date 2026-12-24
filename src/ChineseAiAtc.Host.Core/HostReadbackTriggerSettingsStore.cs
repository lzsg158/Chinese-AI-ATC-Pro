using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>Host-local readback trigger preference. It stores no credentials or audio.</summary>
public sealed record HostReadbackTriggerSettings
{
    public const string DefaultPttKey = "F8";

    public ReadbackMode Mode { get; init; } = ReadbackMode.Automatic;

    public string PttKey { get; init; } = DefaultPttKey;

    public static bool IsValidPttKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && key.Length is >= 1 and <= 32
        && char.IsAsciiLetter(key[0]) && key.All(char.IsAsciiLetterOrDigit);
}

/// <summary>
/// Strict JSON persistence for the readback trigger mode and demonstrator PTT key.
/// The key is deliberately limited to a window-local input demonstration until
/// global keyboard and joystick PTT are validated on Windows.
/// </summary>
public sealed class HostReadbackTriggerSettingsStore
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "readback-trigger.json";
    public const int CurrentSchemaVersion = 1;
    private const long MaxFileBytes = 8 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    private bool _loaded;

    public HostReadbackTriggerSettingsStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("复诵设置文件路径不能为空。", nameof(filePath));
        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public string LoadStatus { get; private set; } = "尚未读取复诵设置。";

    public bool HadLoadWarning { get; private set; }

    public HostReadbackTriggerSettings Settings { get; private set; } = new();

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

    public void Load()
    {
        _loaded = true;
        Settings = new HostReadbackTriggerSettings();
        HadLoadWarning = false;
        try
        {
            if (!File.Exists(FilePath))
            {
                LoadStatus = "未发现复诵设置，使用默认自动模式与 F8 演示键。";
                return;
            }

            if (new FileInfo(FilePath).Length > MaxFileBytes)
            {
                HadLoadWarning = true;
                LoadStatus = "复诵设置文件超过 8 KiB，已忽略并使用默认值。";
                return;
            }

            var file = JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(FilePath), SerializerOptions);
            if (file is null || file.Version != CurrentSchemaVersion
                || !Enum.IsDefined(file.Mode) || !HostReadbackTriggerSettings.IsValidPttKey(file.PttKey))
            {
                HadLoadWarning = true;
                LoadStatus = "复诵设置版本或字段无效，已忽略并使用默认值。";
                return;
            }

            Settings = new HostReadbackTriggerSettings { Mode = file.Mode, PttKey = file.PttKey };
            LoadStatus = $"已读取复诵设置：{file.Mode} / {file.PttKey}。";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or NotSupportedException or SecurityException)
        {
            HadLoadWarning = true;
            LoadStatus = $"读取复诵设置失败，已使用默认值：{error.Message}";
        }
    }

    public void Save(HostReadbackTriggerSettings settings)
    {
        if (!Enum.IsDefined(settings.Mode))
            throw new ArgumentException("复诵模式无效。", nameof(settings));
        if (!HostReadbackTriggerSettings.IsValidPttKey(settings.PttKey))
            throw new ArgumentException("PTT 演示键名无效。", nameof(settings));

        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

        var payload = JsonSerializer.Serialize(new StoredSettings
        {
            Version = CurrentSchemaVersion, Mode = settings.Mode, PttKey = settings.PttKey
        }, SerializerOptions);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, payload);
        File.Move(temporary, FilePath, overwrite: true);
        Settings = new HostReadbackTriggerSettings { Mode = settings.Mode, PttKey = settings.PttKey };
        _loaded = true;
        HadLoadWarning = false;
        LoadStatus = $"已保存复诵设置：{settings.Mode} / {settings.PttKey}。";
    }

    public HostReadbackTriggerSettings EnsureLoaded()
    {
        if (!_loaded) Load();
        return Settings;
    }

    private sealed class StoredSettings
    {
        public int Version { get; set; }
        public ReadbackMode Mode { get; set; }
        public string PttKey { get; set; } = string.Empty;
    }
}
