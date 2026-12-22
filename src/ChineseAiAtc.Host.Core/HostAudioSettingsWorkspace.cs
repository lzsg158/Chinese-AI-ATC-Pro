using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-facing local persistence for per-role audio settings. It validates profiles through
/// GlobalAudioSettings, ignores invalid stored profiles with a warning, and never verifies
/// provider voice authorization. Audio synthesis is not part of this workspace.
/// </summary>
public sealed class HostAudioSettingsWorkspace
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "audio-settings.json";
    public const int CurrentSchemaVersion = 1;
    private const long MaxFileBytes = 256 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public HostAudioSettingsWorkspace(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("音频设置文件路径不能为空。", nameof(filePath));

        FilePath = Path.GetFullPath(filePath);
        Settings = new GlobalAudioSettings();
    }

    public string FilePath { get; }

    public GlobalAudioSettings Settings { get; }

    public string LoadStatus { get; private set; } = "尚未读取音频设置。";

    public bool HadLoadWarning { get; private set; }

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

    /// <summary>
    /// Loads a previously saved settings file. A missing file uses defaults without warning;
    /// unreadable, oversized, unsupported-version or invalid-profile files keep or restore
    /// defaults and report the reason in LoadStatus instead of throwing.
    /// </summary>
    public void Load()
    {
        Settings.Reset();
        HadLoadWarning = false;
        try
        {
            if (!File.Exists(FilePath))
            {
                LoadStatus = "未发现音频设置文件，使用默认值。";
                return;
            }

            var length = new FileInfo(FilePath).Length;
            if (length > MaxFileBytes)
            {
                HadLoadWarning = true;
                LoadStatus = $"音频设置文件超过 {MaxFileBytes / 1024} KiB，已使用默认值。";
                return;
            }

            var json = File.ReadAllText(FilePath);
            var file = JsonSerializer.Deserialize<AudioSettingsFile>(json, SerializerOptions);
            if (file is null || file.Version != CurrentSchemaVersion)
            {
                HadLoadWarning = true;
                LoadStatus = "音频设置文件版本不受支持，已使用默认值。";
                return;
            }

            if (file.Profiles is null)
            {
                HadLoadWarning = true;
                LoadStatus = "音频设置文件缺少角色列表，已使用默认值。";
                return;
            }

            var invalidRoles = new List<string>();
            var applied = 0;
            foreach (var profile in file.Profiles)
            {
                if (profile is null)
                    continue;

                var result = Settings.UpdateProfile(profile);
                if (result.IsUpdated)
                    applied++;
                else
                    invalidRoles.Add(profile.Role.ToString());
            }

            if (invalidRoles.Count > 0)
            {
                HadLoadWarning = true;
                LoadStatus = $"已读取音频设置 {applied} 条；忽略无效角色配置：{string.Join(", ", invalidRoles)}。";
            }
            else
            {
                LoadStatus = $"已读取 {applied} 条音频角色设置。";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or NotSupportedException
            or System.Security.SecurityException)
        {
            Settings.Reset();
            HadLoadWarning = true;
            LoadStatus = $"读取音频设置失败，已使用默认值：{error.Message}";
        }
    }

    /// <summary>Atomically writes the current role settings as versioned JSON.</summary>
    public void Save()
    {
        var directory = Path.GetDirectoryName(FilePath)
            ?? throw new InvalidOperationException("音频设置文件缺少目录。");
        Directory.CreateDirectory(directory);

        var temporary = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            using (var stream = new FileStream(
                temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var file = new AudioSettingsFile
                {
                    Version = CurrentSchemaVersion,
                    Profiles = Settings.Snapshot().ToList()
                };
                JsonSerializer.Serialize(stream, file, SerializerOptions);
            }

            File.Move(temporary, FilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private sealed class AudioSettingsFile
    {
        public int Version { get; set; }
        public List<AudioRoleProfile>? Profiles { get; set; }
    }
}
