using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Strict local storage for non-secret Doubao TTS settings. The file contains only
/// endpoint, resource ID, auth mode, environment-variable names, local voice allowlist
/// and voice assignments; no key is ever serialized. Missing files are normal; malformed or oversized files are rejected.
/// </summary>
public sealed class DoubaoTtsSettingsStore
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxFileBytes = 16 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public DoubaoTtsSettingsLoadResult Load(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return new() { Message = "设置文件路径为空，未载入豆包 TTS 设置。" };

        var fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
            return new() { Message = "尚未配置豆包 TTS；密钥不会保存在设置文件中。" };

        try
        {
            var info = new FileInfo(fullPath);
            if (info.Length > MaxFileBytes)
                return new() { Message = "豆包 TTS 设置文件过大，已忽略；不会输出文件内容。" };
            var text = File.ReadAllText(fullPath, Encoding.UTF8);
            var file = JsonSerializer.Deserialize<StoredSettings>(text, SerializerOptions);
            if (file is null || file.Version != CurrentSchemaVersion)
                return new() { Message = "豆包 TTS 设置文件缺少受支持的版本，已忽略。" };
            if (file.Endpoint is null || file.ResourceId is null || file.AuthMode is null)
                return new() { Message = "豆包 TTS 设置文件缺少必要字段，已忽略。" };

            var settings = new DoubaoTtsSettings
            {
                Endpoint = file.Endpoint,
                ResourceId = file.ResourceId,
                AuthMode = file.AuthMode.Value,
                ApiKeyEnvironmentVariable = file.ApiKeyEnvironmentVariable ?? string.Empty,
                AppKeyEnvironmentVariable = file.AppKeyEnvironmentVariable ?? string.Empty,
                AccessKeyEnvironmentVariable = file.AccessKeyEnvironmentVariable ?? string.Empty,
                AuthorizedVoiceTypes = file.AuthorizedVoiceTypes ?? Array.Empty<string>(),
                VoiceAssignments = file.VoiceAssignments ?? Array.Empty<TtsVoiceAssignment>()
            };
            var issues = DoubaoTtsSettingsValidator.Validate(settings);
            if (issues.Count > 0)
                return new() { Message = "豆包 TTS 设置无效：" + string.Join("；", issues) };

            return new() { IsLoaded = true, Settings = settings, Message = "已载入豆包 TTS 设置；密钥仍未载入。" };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                                   or NotSupportedException or System.Security.SecurityException)
        {
            return new() { Message = "豆包 TTS 设置文件无法读取或格式不受支持，已忽略；不会输出文件内容。" };
        }
    }

    public DoubaoTtsSettingsSaveResult Save(string? filePath, DoubaoTtsSettings? settings)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return new() { Message = "设置文件路径为空，未保存豆包 TTS 设置。" };

        var issues = DoubaoTtsSettingsValidator.Validate(settings);
        if (issues.Count > 0)
            return new() { Message = "豆包 TTS 设置无效：" + string.Join("；", issues) };

        var fullPath = Path.GetFullPath(filePath);
        var tempPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var file = new StoredSettings
            {
                Version = CurrentSchemaVersion,
                Endpoint = settings!.Endpoint,
                ResourceId = settings.ResourceId,
                AuthMode = settings.AuthMode,
                ApiKeyEnvironmentVariable = settings.ApiKeyEnvironmentVariable,
                AppKeyEnvironmentVariable = settings.AppKeyEnvironmentVariable,
                AccessKeyEnvironmentVariable = settings.AccessKeyEnvironmentVariable,
                AuthorizedVoiceTypes = settings.AuthorizedVoiceTypes ?? Array.Empty<string>(),
                VoiceAssignments = settings.VoiceAssignments ?? Array.Empty<TtsVoiceAssignment>()
            };
            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(file, SerializerOptions));
            if (bytes.Length > MaxFileBytes)
                return new() { Message = "豆包 TTS 设置过大，未保存。" };

            File.WriteAllBytes(tempPath, bytes);
            File.Move(tempPath, fullPath, overwrite: true);
            return new() { IsSaved = true, Message = "已保存豆包 TTS 非密钥设置；密钥仍需通过环境变量提供。" };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                   or NotSupportedException or System.Security.SecurityException)
        {
            return new() { Message = "豆包 TTS 设置无法保存；不会输出文件内容或凭据。" };
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* ignored */ }
        }
    }

    private sealed record StoredSettings
    {
        public int Version { get; init; }
        public string? Endpoint { get; init; }
        public string? ResourceId { get; init; }
        public DoubaoTtsAuthMode? AuthMode { get; init; }
        public string? ApiKeyEnvironmentVariable { get; init; }
        public string? AppKeyEnvironmentVariable { get; init; }
        public string? AccessKeyEnvironmentVariable { get; init; }
        public string[]? AuthorizedVoiceTypes { get; init; }
        public TtsVoiceAssignment[]? VoiceAssignments { get; init; }
    }
}
