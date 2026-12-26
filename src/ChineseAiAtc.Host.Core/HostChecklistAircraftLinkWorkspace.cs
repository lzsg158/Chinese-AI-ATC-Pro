using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-local persistence for operator-declared checklist aircraft-class links.
/// The operator explicitly binds a Bridge aircraft title to one checklist class;
/// the workspace never infers a class from a title and never matches a missing title.
/// </summary>
public sealed class HostChecklistAircraftLinkWorkspace
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "checklist-aircraft-links.json";
    public const int CurrentSchemaVersion = 1;
    public const int MaxLinks = 100;
    private const long MaxFileBytes = 128 * 1024;
    private const int MaxTitleLength = 256;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Dictionary<string, ChecklistAircraftClass> _links =
        new(StringComparer.OrdinalIgnoreCase);
    private bool _loaded;

    public HostChecklistAircraftLinkWorkspace(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("检查单机型联动文件路径不能为空。", nameof(filePath));

        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public string LoadStatus { get; private set; } = "尚未读取检查单机型联动。";

    public bool HadLoadWarning { get; private set; }

    public int LinkCount => _links.Count;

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
    /// Loads saved operator links. Missing files are normal; malformed, oversized,
    /// duplicate or unsupported entries are ignored with a warning.
    /// </summary>
    public void Load()
    {
        _links.Clear();
        HadLoadWarning = false;
        _loaded = true;
        try
        {
            if (!File.Exists(FilePath))
            {
                LoadStatus = "未发现检查单机型联动。";
                return;
            }

            if (new FileInfo(FilePath).Length > MaxFileBytes)
            {
                HadLoadWarning = true;
                LoadStatus = $"检查单机型联动文件超过 {MaxFileBytes / 1024} KiB，未加载。";
                return;
            }

            var json = File.ReadAllText(FilePath);
            var file = JsonSerializer.Deserialize<LinkFile>(json, SerializerOptions);
            if (file is null || file.Version != CurrentSchemaVersion || file.Links is null)
            {
                HadLoadWarning = true;
                LoadStatus = "检查单机型联动文件版本不受支持或缺少联动列表，未加载。";
                return;
            }

            var rejected = 0;
            foreach (var entry in file.Links)
            {
                if (entry is null
                    || NormalizeTitle(entry.Title) is not { } title
                    || !Enum.IsDefined(entry.AircraftClass)
                    || _links.ContainsKey(title)
                    || _links.Count >= MaxLinks)
                {
                    rejected++;
                    continue;
                }

                _links[title] = entry.AircraftClass;
            }

            if (rejected > 0)
            {
                HadLoadWarning = true;
                LoadStatus = $"已读取 {_links.Count} 条检查单机型联动，忽略 {rejected} 条无效、重复或超出上限的记录。";
            }
            else
            {
                LoadStatus = $"已读取 {_links.Count} 条检查单机型联动。";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or NotSupportedException or SecurityException)
        {
            _links.Clear();
            HadLoadWarning = true;
            LoadStatus = $"读取检查单机型联动失败，未加载：{error.Message}";
        }
    }

    /// <summary>Returns the explicitly declared checklist class, or null when unlinked/unknown.</summary>
    public ChecklistAircraftClass? Find(string? title)
    {
        if (!_loaded) Load();
        if (NormalizeTitle(title) is not { } normalized || !_links.TryGetValue(normalized, out var aircraftClass))
            return null;

        return aircraftClass;
    }

    /// <summary>Binds an operator-selected aircraft title to a checklist class and persists it.</summary>
    public void Bind(string? title, ChecklistAircraftClass aircraftClass)
    {
        if (!_loaded) Load();
        var normalized = NormalizeTitle(title)
            ?? throw new ArgumentException("机模标题需为 1–256 个非控制字符。", nameof(title));
        if (!Enum.IsDefined(aircraftClass))
            throw new ArgumentException("检查单机型类别无效。", nameof(aircraftClass));
        if (_links.Count >= MaxLinks && !_links.ContainsKey(normalized))
            throw new InvalidOperationException($"检查单机型联动最多保存 {MaxLinks} 条。");

        var previous = _links.TryGetValue(normalized, out var old) ? old : (ChecklistAircraftClass?)null;
        _links[normalized] = aircraftClass;
        try
        {
            Persist();
        }
        catch
        {
            if (previous is null) _links.Remove(normalized);
            else _links[normalized] = previous.Value;
            throw;
        }

        HadLoadWarning = false;
        LoadStatus = $"已保存机模「{normalized}」的检查单类别：{CopilotChecklistLibrary.GetAircraftClassLabel(aircraftClass)}。";
    }

    public bool Unbind(string? title)
    {
        if (!_loaded) Load();
        if (NormalizeTitle(title) is not { } normalized || !_links.Remove(normalized, out var previous))
            return false;

        try
        {
            Persist();
        }
        catch
        {
            _links[normalized] = previous;
            throw;
        }

        HadLoadWarning = false;
        LoadStatus = $"已移除机模「{normalized}」的检查单联动。";
        return true;
    }

    private void Persist()
    {
        var directory = Path.GetDirectoryName(FilePath)
            ?? throw new InvalidOperationException("检查单机型联动文件缺少目录。");
        Directory.CreateDirectory(directory);

        var temp = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            var file = new LinkFile
            {
                Version = CurrentSchemaVersion,
                Links = _links
                    .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(item => (LinkEntry?)new LinkEntry { Title = item.Key, AircraftClass = item.Value })
                    .ToList()
            };

            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, file, SerializerOptions);
            }

            File.Move(temp, FilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    private static string? NormalizeTitle(string? title)
    {
        var trimmed = title?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxTitleLength
            || trimmed.Any(char.IsControl))
            return null;

        return trimmed;
    }

    private sealed class LinkFile
    {
        public int Version { get; set; }
        public List<LinkEntry?>? Links { get; set; }
    }

    private sealed class LinkEntry
    {
        public string? Title { get; set; }
        public ChecklistAircraftClass AircraftClass { get; set; }
    }
}
