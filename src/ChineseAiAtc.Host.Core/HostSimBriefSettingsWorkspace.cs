using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-facing optional local persistence for a SimBrief username. It never stores a password,
/// OAuth token, or standing fetch authorization: each fetch still requires explicit consent.
/// Invalid or unreadable files are ignored with a warning instead of preventing OFP preview.
/// </summary>
public sealed class HostSimBriefSettingsWorkspace
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "simbrief-settings.json";
    public const int CurrentSchemaVersion = 1;
    private const long MaxFileBytes = 16 * 1024;
    private const int MaxUsernameLength = 128;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public HostSimBriefSettingsWorkspace(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("SimBrief 设置文件路径不能为空。", nameof(filePath));

        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public string Username { get; private set; } = string.Empty;

    public bool HasStoredUsername => Username.Length > 0;

    public string LoadStatus { get; private set; } = "尚未读取 SimBrief 账号设置。";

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
    /// Loads an optional remembered username. A missing file is not a warning. Unreadable,
    /// oversized, unsupported-version, or invalid-username files leave the workspace empty.
    /// </summary>
    public void Load()
    {
        Username = string.Empty;
        HadLoadWarning = false;
        try
        {
            if (!File.Exists(FilePath))
            {
                LoadStatus = "未发现 SimBrief 账号设置。";
                return;
            }

            var length = new FileInfo(FilePath).Length;
            if (length > MaxFileBytes)
            {
                HadLoadWarning = true;
                LoadStatus = $"SimBrief 账号设置文件超过 {MaxFileBytes / 1024} KiB，未加载用户名。";
                return;
            }

            var json = File.ReadAllText(FilePath);
            var file = JsonSerializer.Deserialize<SimBriefSettingsFile>(json, SerializerOptions);
            if (file is null || file.Version != CurrentSchemaVersion)
            {
                HadLoadWarning = true;
                LoadStatus = "SimBrief 账号设置文件版本不受支持，未加载用户名。";
                return;
            }

            var username = file.Username?.Trim();
            if (!IsValidUsername(username))
            {
                HadLoadWarning = true;
                LoadStatus = "SimBrief 账号设置中的用户名无效，已忽略。";
                return;
            }

            Username = username!;
            LoadStatus = "已读取 SimBrief 用户名；不含密码或授权。";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or NotSupportedException or SecurityException)
        {
            Username = string.Empty;
            HadLoadWarning = true;
            LoadStatus = $"读取 SimBrief 账号设置失败，未加载用户名：{error.Message}";
        }
    }

    /// <summary>Saves only the trimmed username with an atomic file replacement.</summary>
    public void SaveUsername(string? username)
    {
        var trimmed = username?.Trim();
        if (!IsValidUsername(trimmed))
            throw new ArgumentException("SimBrief 用户名需为 1–128 个非控制字符。", nameof(username));

        var directory = Path.GetDirectoryName(FilePath)
            ?? throw new InvalidOperationException("SimBrief 设置文件缺少目录。");
        Directory.CreateDirectory(directory);

        var temporary = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            using (var stream = new FileStream(
                temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new SimBriefSettingsFile
                {
                    Version = CurrentSchemaVersion,
                    Username = trimmed
                }, SerializerOptions);
            }

            File.Move(temporary, FilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }

        Username = trimmed!;
        HadLoadWarning = false;
        LoadStatus = "已保存 SimBrief 用户名；不含密码或授权，每次读取仍需主动勾选授权。";
    }

    /// <summary>Removes any remembered username from memory and disk.</summary>
    public void Clear()
    {
        Username = string.Empty;
        if (File.Exists(FilePath))
            File.Delete(FilePath);

        HadLoadWarning = false;
        LoadStatus = "已清除保存的 SimBrief 用户名。";
    }

    private static bool IsValidUsername(string? username) =>
        !string.IsNullOrWhiteSpace(username)
        && username.Length <= MaxUsernameLength
        && !username.Any(char.IsControl);

    private sealed class SimBriefSettingsFile
    {
        public int Version { get; set; }
        public string? Username { get; set; }
    }
}
