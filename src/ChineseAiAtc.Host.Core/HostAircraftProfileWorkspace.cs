using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-facing local persistence for per-aircraft capability declarations.
/// Only the aircraft title, declared type/category and capability states are stored.
/// Paid-licence and modified-version confirmations are intentionally never persisted:
/// loading a profile still requires the operator to confirm them again before evaluating.
/// </summary>
public sealed class HostAircraftProfileWorkspace
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "aircraft-profiles.json";
    public const int CurrentSchemaVersion = 1;
    public const int MaxProfiles = 100;
    private const long MaxFileBytes = 256 * 1024;
    private const int MaxTitleLength = 256;
    private const int MaxAircraftTypeLength = 256;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Dictionary<string, StoredProfile> _profiles = new(StringComparer.OrdinalIgnoreCase);
    private bool _loaded;

    public HostAircraftProfileWorkspace(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("机模档案文件路径不能为空。", nameof(filePath));

        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public string LoadStatus { get; private set; } = "尚未读取机模档案。";

    public bool HadLoadWarning { get; private set; }

    public int ProfileCount => _profiles.Count;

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
    /// Loads saved profiles. Missing files are normal; malformed, oversized or unsupported
    /// files are ignored with a warning while valid profiles are kept.
    /// </summary>
    public void Load()
    {
        _profiles.Clear();
        HadLoadWarning = false;
        _loaded = true;
        try
        {
            if (!File.Exists(FilePath))
            {
                LoadStatus = "未发现机模档案。";
                return;
            }

            var length = new FileInfo(FilePath).Length;
            if (length > MaxFileBytes)
            {
                HadLoadWarning = true;
                LoadStatus = $"机模档案文件超过 {MaxFileBytes / 1024} KiB，未加载。";
                return;
            }

            var json = File.ReadAllText(FilePath);
            var file = JsonSerializer.Deserialize<ProfileFile>(json, SerializerOptions);
            if (file is null || file.Version != CurrentSchemaVersion || file.Profiles is null)
            {
                HadLoadWarning = true;
                LoadStatus = "机模档案文件版本不受支持或缺少档案列表，未加载。";
                return;
            }

            var rejected = 0;
            foreach (var entry in file.Profiles)
            {
                if (!TryCreateProfile(entry, out var title, out var profile))
                {
                    rejected++;
                    continue;
                }
                if (_profiles.Count >= MaxProfiles && !_profiles.ContainsKey(title))
                {
                    rejected++;
                    continue;
                }
                _profiles[title] = profile;
            }

            if (rejected > 0)
            {
                HadLoadWarning = true;
                LoadStatus = $"已读取 {_profiles.Count} 条机模档案，忽略 {rejected} 条无效或超出上限的记录。";
            }
            else
            {
                LoadStatus = $"已读取 {_profiles.Count} 条机模档案；不包含付费授权或修改版核实。";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or NotSupportedException or SecurityException)
        {
            _profiles.Clear();
            HadLoadWarning = true;
            LoadStatus = $"读取机模档案失败，未加载：{error.Message}";
        }
    }

    public bool HasProfile(string? title) =>
        NormalizeTitle(title) is { } normalized && _profiles.ContainsKey(normalized);

    /// <summary>Returns the saved declaration. Licence and modified-version flags are always false.</summary>
    public AircraftCapabilityProfile? Find(string? title)
    {
        if (NormalizeTitle(title) is not { } normalized || !_profiles.TryGetValue(normalized, out var stored))
            return null;

        return new AircraftCapabilityProfile
        {
            AircraftType = stored.AircraftType,
            Category = stored.Category,
            PaidLicenceConfirmed = false,
            ModifiedCompatibilityVerified = false,
            Capabilities = stored.Capabilities.ToDictionary(item => item.Capability, item => item.Specific),
            GenericCapabilities = stored.Capabilities.ToDictionary(item => item.Capability, item => item.Generic)
        };
    }

    /// <summary>Saves a declaration for an aircraft title. Confirmation flags are removed.</summary>
    public void Save(string? title, AircraftCapabilityProfile? profile)
    {
        if (!_loaded) Load();
        var normalized = NormalizeTitle(title)
            ?? throw new ArgumentException("机模档案标题需为 1–256 个非控制字符。", nameof(title));
        if (profile is null)
            throw new ArgumentException("机模档案声明不能为空。", nameof(profile));
        if (!Enum.IsDefined(profile.Category))
            throw new ArgumentException("机模档案分类无效。", nameof(profile));

        var aircraftType = NormalizeOptional(profile.AircraftType, MaxAircraftTypeLength, "机模类型");
        var entries = BuildEntries(profile.Capabilities, profile.GenericCapabilities);
        if (_profiles.Count >= MaxProfiles && !_profiles.ContainsKey(normalized))
            throw new InvalidOperationException($"机模档案最多保存 {MaxProfiles} 条。");

        var previous = _profiles.TryGetValue(normalized, out var old) ? old : null;
        _profiles[normalized] = new StoredProfile(
            normalized, aircraftType, profile.Category, entries);
        try
        {
            Persist();
        }
        catch
        {
            if (previous is null) _profiles.Remove(normalized);
            else _profiles[normalized] = previous;
            throw;
        }

        HadLoadWarning = false;
        LoadStatus = $"已保存机模档案「{normalized}」；未保存付费授权或修改版核实。";
    }

    public bool Delete(string? title)
    {
        if (!_loaded) Load();
        if (NormalizeTitle(title) is not { } normalized || !_profiles.Remove(normalized))
            return false;

        Persist();
        HadLoadWarning = false;
        LoadStatus = $"已删除机模档案「{normalized}」。";
        return true;
    }

    private void Persist()
    {
        var directory = Path.GetDirectoryName(FilePath)
            ?? throw new InvalidOperationException("机模档案文件缺少目录。");
        Directory.CreateDirectory(directory);

        var temp = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            var file = new ProfileFile
            {
                Version = CurrentSchemaVersion,
                Profiles = _profiles.Values
                    .OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
                    .Select(item => new ProfileEntry
                    {
                        Title = item.Title,
                        AircraftType = item.AircraftType,
                        Category = item.Category,
                        Capabilities = item.Capabilities.Select(entry => new CapabilityEntry
                        {
                            Capability = entry.Capability,
                            Specific = entry.Specific,
                            Generic = entry.Generic
                        }).ToList()
                    }).ToList()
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

    private static bool TryCreateProfile(ProfileEntry? entry, out string title,
        out StoredProfile profile)
    {
        title = string.Empty;
        profile = null!;
        if (entry is null || NormalizeTitle(entry.Title) is not { } normalized
            || !Enum.IsDefined(entry.Category)
            || !TryNormalizeOptional(entry.AircraftType, out var aircraftType))
            return false;

        var capabilities = new Dictionary<AircraftCapability, AircraftCapabilityState>();
        var generic = new Dictionary<AircraftCapability, AircraftCapabilityState>();
        var seen = new HashSet<AircraftCapability>();
        if (entry.Capabilities is null || entry.Capabilities.Count > Enum.GetValues<AircraftCapability>().Length)
            return false;

        foreach (var capability in entry.Capabilities)
        {
            if (capability is null || !seen.Add(capability.Capability)
                || !Enum.IsDefined(capability.Capability)
                || !Enum.IsDefined(capability.Specific)
                || !Enum.IsDefined(capability.Generic))
                return false;

            capabilities[capability.Capability] = capability.Specific;
            generic[capability.Capability] = capability.Generic;
        }

        title = normalized;
        profile = new StoredProfile(normalized, aircraftType, entry.Category,
            Enum.GetValues<AircraftCapability>().Select(key =>
                new StoredCapability(key,
                    capabilities.GetValueOrDefault(key, AircraftCapabilityState.Unknown),
                    generic.GetValueOrDefault(key, AircraftCapabilityState.Unknown))).ToList());
        return true;
    }

    private static List<StoredCapability> BuildEntries(
        IReadOnlyDictionary<AircraftCapability, AircraftCapabilityState>? specific,
        IReadOnlyDictionary<AircraftCapability, AircraftCapabilityState>? generic)
    {
        ValidateStates(specific, nameof(specific));
        ValidateStates(generic, nameof(generic));
        var entries = new List<StoredCapability>();
        foreach (var capability in Enum.GetValues<AircraftCapability>())
        {
            var specificState = GetState(specific, capability);
            var genericState = GetState(generic, capability);
            entries.Add(new StoredCapability(capability, specificState, genericState));
        }
        return entries;
    }

    private static void ValidateStates(
        IReadOnlyDictionary<AircraftCapability, AircraftCapabilityState>? states, string label)
    {
        if (states is null) return;
        foreach (var (capability, state) in states)
        {
            if (!Enum.IsDefined(capability) || !Enum.IsDefined(state))
                throw new ArgumentException($"机模能力声明包含无效值：{capability}。", label);
        }
    }

    private static AircraftCapabilityState GetState(
        IReadOnlyDictionary<AircraftCapability, AircraftCapabilityState>? states,
        AircraftCapability capability)
    {
        if (states is null || !states.TryGetValue(capability, out var state))
            return AircraftCapabilityState.Unknown;
        if (!Enum.IsDefined(state))
            throw new ArgumentException($"机模能力状态无效：{capability}。", nameof(states));
        return state;
    }

    private static string? NormalizeTitle(string? title)
    {
        var trimmed = title?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxTitleLength
            || trimmed.Any(char.IsControl))
            return null;
        return trimmed;
    }

    private static string? NormalizeOptional(string? value, int maxLength, string label)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        if (trimmed.Length > maxLength || trimmed.Any(char.IsControl))
            throw new ArgumentException($"{label}需不超过 {maxLength} 个非控制字符。", nameof(value));
        return trimmed;
    }

    private static bool TryNormalizeOptional(string? value, out string? normalized)
    {
        normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            normalized = null;
            return true;
        }
        if (normalized.Length > MaxAircraftTypeLength || normalized.Any(char.IsControl))
        {
            normalized = null;
            return false;
        }
        return true;
    }

    private sealed record StoredCapability(
        AircraftCapability Capability, AircraftCapabilityState Specific, AircraftCapabilityState Generic);

    private sealed record StoredProfile(
        string Title,
        string? AircraftType,
        AircraftAddonCategory Category,
        IReadOnlyList<StoredCapability> Capabilities);

    private sealed class CapabilityEntry
    {
        public AircraftCapability Capability { get; set; }
        public AircraftCapabilityState Specific { get; set; }
        public AircraftCapabilityState Generic { get; set; }
    }

    private sealed class ProfileEntry
    {
        public string? Title { get; set; }
        public string? AircraftType { get; set; }
        public AircraftAddonCategory Category { get; set; }
        public List<CapabilityEntry>? Capabilities { get; set; }
    }

    private sealed class ProfileFile
    {
        public int Version { get; set; }
        public List<ProfileEntry>? Profiles { get; set; }
    }
}
