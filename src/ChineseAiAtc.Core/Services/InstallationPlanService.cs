using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Pure planning logic for the unified installer, updater and uninstaller. It never
/// accesses the filesystem or registry; callers supply existing file hashes. Real
/// Windows installation, MSFS detection and uninstall are recorded as PC verification.
/// </summary>
public static class InstallationPlanService
{
    public const int MaximumFiles = 10000;
    public const long MaximumFileLength = 4L * 1024 * 1024 * 1024;

    public static IReadOnlyList<string> Validate(SetupManifest? manifest)
    {
        var issues = new List<string>();
        if (manifest is null)
        {
            issues.Add("安装清单为空。");
            return issues;
        }
        if (manifest.SchemaVersion != 1)
            issues.Add("安装清单 schemaVersion 必须为 1。");
        if (!string.Equals(manifest.ProductId, InstallationConstants.ProductId, StringComparison.Ordinal))
            issues.Add("安装清单产品标识不匹配。");
        if (!Version.TryParse(manifest.Version, out var version) ||
            version.Major < 0 || string.IsNullOrWhiteSpace(manifest.Version))
            issues.Add("安装版本必须是有效版本号。");
        if (!IsSafeFileName(manifest.SetupExecutableName))
            issues.Add("安装程序文件名无效。");
        if (manifest.Files is null || manifest.Files.Count == 0 || manifest.Files.Count > MaximumFiles)
        {
            issues.Add($"安装清单必须列出 1 至 {MaximumFiles} 个文件。");
            return issues;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in manifest.Files)
        {
            if (entry is null || !IsSafeRelativePath(entry.RelativePath))
                issues.Add($"文件路径不安全：{entry?.RelativePath}");
            else if (!seen.Add(entry.RelativePath))
                issues.Add($"安装清单包含重复文件：{entry.RelativePath}");
            if (entry is not null && (entry.Length < 0 || entry.Length > MaximumFileLength))
                issues.Add($"文件大小超出范围：{entry?.RelativePath}");
            if (entry is not null && !IsSha256(entry.Sha256))
                issues.Add($"文件 SHA-256 无效：{entry?.RelativePath}");
        }
        return issues;
    }

    public static InstallPlan BuildInstallPlan(
        SetupManifest manifest,
        IReadOnlyDictionary<string, string>? existingFiles)
    {
        var issues = Validate(manifest);
        if (issues.Count > 0)
            return new InstallPlan(false, [], issues);

        var operations = new List<InstallFileOperation>();
        foreach (var entry in manifest.Files)
        {
            var existing = existingFiles is not null &&
                           existingFiles.TryGetValue(entry.RelativePath, out var hash)
                ? hash
                : null;
            operations.Add(existing is not null &&
                           string.Equals(existing, entry.Sha256, StringComparison.OrdinalIgnoreCase)
                ? new InstallFileOperation(entry.RelativePath, InstallOperationKind.Skip,
                    entry.Sha256, "已有相同文件。")
                : new InstallFileOperation(entry.RelativePath, InstallOperationKind.Write,
                    entry.Sha256, existing is null ? "新增文件。" : "文件校验值不同，更新。"));
        }
        return new InstallPlan(true, operations, []);
    }

    public static IReadOnlyList<string> ValidateUpdate(string currentVersion, string targetVersion)
    {
        var issues = new List<string>();
        if (!Version.TryParse(currentVersion, out var current))
            issues.Add("当前版本号无效。");
        if (!Version.TryParse(targetVersion, out var target))
            issues.Add("目标版本号无效。");
        if (issues.Count == 0 && target <= current)
            issues.Add("目标版本必须高于当前版本；不支持降级更新。");
        return issues;
    }

    public static UninstallPlan BuildUninstallPlan(
        SetupManifest manifest,
        IReadOnlySet<string> installedFiles,
        bool removeUserData = false)
    {
        var issues = Validate(manifest);
        if (issues.Count > 0)
            return new UninstallPlan(false, [], [], issues);

        var installed = new HashSet<string>(installedFiles ?? new HashSet<string>(),
            StringComparer.OrdinalIgnoreCase);
        var files = manifest.Files
            .Where(entry => installed.Contains(entry.RelativePath))
            .Select(entry => entry.RelativePath)
            .ToList();
        var userData = removeUserData
            ? []
            : InstallationConstants.KnownUserDataPaths.ToList();
        return new UninstallPlan(true, files, userData, []);
    }

    private static bool IsSafeFileName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        name.Length <= 128 &&
        name.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) < 0 &&
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    private static bool IsSafeRelativePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 240) return false;
        if (path.StartsWith('/') || path.StartsWith('\\')) return false;
        if (path.Contains(':') || path.Contains('\0')) return false;
        var segments = path.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0) return false;
        return segments.All(segment => segment != "." && segment != "..");
    }

    private static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(ch => Uri.IsHexDigit(ch));
}
