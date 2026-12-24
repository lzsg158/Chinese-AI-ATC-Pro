using System.Security;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Host-facing access to the non-secret Doubao STT settings file and
/// read-only credential presence checks. It never returns or logs a secret value.</summary>
public sealed class HostDoubaoSttSettingsWorkspace
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "doubao-stt-settings.json";

    private readonly DoubaoSttSettingsStore _store = new();

    public HostDoubaoSttSettingsWorkspace(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("豆包 STT 设置文件路径不能为空。", nameof(filePath));
        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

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

    public DoubaoSttSettingsLoadResult Load() => _store.Load(FilePath);

    public DoubaoSttSettingsSaveResult Save(DoubaoSttSettings? settings) => _store.Save(FilePath, settings);

    /// <summary>Reports whether each configured environment variable currently has a
    /// value. Only the boolean and variable name leave this method.</summary>
    public IReadOnlyList<HostCredentialPresence> CheckCredentialPresence(DoubaoSttSettings? settings)
    {
        if (settings is null)
            return [];

        var names = settings.AuthMode == DoubaoSttAuthMode.AppKeyAndAccessKey
            ? new[] { settings.AppKeyEnvironmentVariable, settings.AccessKeyEnvironmentVariable }
            : new[] { settings.ApiKeyEnvironmentVariable };
        return names
            .Where(static n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.Ordinal)
            .Select(static n => new HostCredentialPresence(n, HasValue(n)))
            .ToArray();
    }

    private static bool HasValue(string name)
    {
        try
        {
            return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name));
        }
        catch (Exception ex) when (ex is SecurityException or ArgumentException)
        {
            return false;
        }
    }
}

public sealed record HostCredentialPresence(string EnvironmentVariable, bool IsSet);
