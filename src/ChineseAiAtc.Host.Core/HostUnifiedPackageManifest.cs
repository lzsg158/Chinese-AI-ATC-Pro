using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChineseAiAtc.Host.Core;

/// <summary>One file inside the unified Host+Bridge package, with its SHA-256.</summary>
public sealed record HostUnifiedPackageFileEntry(
    string RelativePath,
    long Bytes,
    string Sha256);

/// <summary>
/// A runtime dependency of the unified package. <see cref="Bundled"/> is false
/// for components that must already exist on the user's PC; such components
/// are never copied into the package by the packaging script.
/// </summary>
public sealed record HostUnifiedPackageDependency(
    string Name,
    bool Bundled,
    string RedistributableStatus,
    string ProvidedBy,
    string Note);

/// <summary>
/// Manifest of the unified Host+Bridge package (package-manifest.json).
/// <see cref="LiveSimulatorValidation"/> stays "not-run" until a real
/// Windows/MSFS run verifies the package; packaging never claims it.
/// </summary>
public sealed record HostUnifiedPackageManifest(
    int SchemaVersion,
    string PackageId,
    string Version,
    string CommitSha,
    string CreatedAtUtc,
    string Target,
    string HostExecutable,
    string BridgeExecutable,
    IReadOnlyList<HostUnifiedPackageFileEntry> Files,
    IReadOnlyList<HostUnifiedPackageDependency> Dependencies,
    string LiveSimulatorValidation);

/// <summary>
/// Builds and writes the unified package manifest. Fail-closed: a missing or
/// empty required file, or a file that must not be redistributed, aborts the
/// build and no manifest is written. The PowerShell packaging script
/// (tools/package_unified_host_bridge.ps1) applies the same rules and schema
/// when assembling the actual package on Windows.
/// </summary>
public static class HostUnifiedPackageManifestBuilder
{
    public const string ManifestFileName = "package-manifest.json";
    public const string PackageId = "chinese-ai-atc-pro-unified-host-bridge";
    public const string HostExecutableRelativePath = "ChineseAiAtc.Host.exe";
    public const string BridgeExecutableRelativePath = "bridge/ChineseAiAtcBridge.exe";

    /// <summary>Files that must exist and be non-empty for a valid package.</summary>
    public static readonly IReadOnlyList<string> RequiredRelativePaths =
    [
        HostExecutableRelativePath,
        "ChineseAiAtc.Host.dll",
        "ChineseAiAtc.Host.runtimeconfig.json",
        "ChineseAiAtc.Host.deps.json",
        BridgeExecutableRelativePath,
        "data/airport-catalog.json",
        "data/msfs-airport-mapping.json",
        "data/real-atc-airspace.json",
        "data/frequency-plan.json"
    ];

    /// <summary>
    /// Files that must never be bundled. SimConnect.dll redistribution rights
    /// are unconfirmed for this project (the repository deliberately does not
    /// bundle Microsoft SDK files), so its presence fails packaging instead of
    /// silently shipping it.
    /// </summary>
    public static readonly IReadOnlyList<string> ForbiddenFileNames =
        ["SimConnect.dll", "SimConnect_internal.dll", "SimConnect.msi"];

    public static readonly IReadOnlyList<HostUnifiedPackageDependency> DefaultDependencies =
    [
        new("Microsoft .NET 8 runtime (win-x64, self-contained)", true,
            "redistributable", "Bundled with the package",
            "Host is published self-contained; no separate .NET install is required."),
        new("SimConnect.dll", false,
            "unconfirmed-do-not-bundle", "MSFS 2024 installation on the user's PC (auto-detected)",
            "Redistribution is not confirmed for this project, so the package "
            + "does not contain it. The Bridge dynamically loads the "
            + "SimConnect_internal.dll that ships with the user's own MSFS 2024 "
            + "installation (SDK copy only as a developer fallback); no SDK "
            + "install and no manual DLL handling is required."),
        new("Microsoft Flight Simulator 2024", false,
            "not-redistributable", "User's own installation",
            "Must be running and loaded into a flight for Bridge telemetry.")
    ];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static HostUnifiedPackageManifest Build(
        string packageDirectory,
        string version,
        string commitSha,
        DateTimeOffset createdAtUtc)
    {
        if (string.IsNullOrWhiteSpace(packageDirectory) || !Directory.Exists(packageDirectory))
            throw new InvalidOperationException($"打包目录不存在：{packageDirectory}");
        if (string.IsNullOrWhiteSpace(version))
            throw new InvalidOperationException("打包版本不能为空。");
        if (string.IsNullOrWhiteSpace(commitSha))
            throw new InvalidOperationException("打包提交号不能为空（未知时须显式写 unknown，不得编造）。");

        var root = Path.GetFullPath(packageDirectory);
        var entries = new List<HostUnifiedPackageFileEntry>();
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (string.Equals(relative, ManifestFileName, StringComparison.OrdinalIgnoreCase))
                continue;
            var name = Path.GetFileName(file);
            if (ForbiddenFileNames.Any(forbidden =>
                    string.Equals(name, forbidden, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException(
                    $"打包目录含禁止分发文件 {relative}：其再分发许可未确认，不得打包。");
            }
            var info = new FileInfo(file);
            entries.Add(new HostUnifiedPackageFileEntry(
                relative, info.Length, ComputeSha256(file)));
        }
        entries.Sort(static (a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));

        var byPath = entries.ToDictionary(
            entry => entry.RelativePath, StringComparer.OrdinalIgnoreCase);
        var missing = RequiredRelativePaths
            .Where(required => !byPath.TryGetValue(required, out var entry) || entry.Bytes <= 0)
            .ToArray();
        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                "打包缺少必需文件（或文件为空），已中止：" + string.Join(", ", missing));
        }

        return new HostUnifiedPackageManifest(
            SchemaVersion: 1,
            PackageId: PackageId,
            Version: version.Trim(),
            CommitSha: commitSha.Trim(),
            CreatedAtUtc: createdAtUtc.ToUniversalTime().ToString("o"),
            Target: "win-x64",
            HostExecutable: HostExecutableRelativePath,
            BridgeExecutable: BridgeExecutableRelativePath,
            Files: entries,
            Dependencies: DefaultDependencies,
            LiveSimulatorValidation: "not-run");
    }

    /// <summary>
    /// Builds the manifest and writes it atomically. On any validation
    /// failure nothing is written, so a partial package never looks complete.
    /// </summary>
    public static HostUnifiedPackageManifest WriteTo(
        string packageDirectory,
        string version,
        string commitSha,
        DateTimeOffset createdAtUtc)
    {
        var manifest = Build(packageDirectory, version, commitSha, createdAtUtc);
        var manifestPath = Path.Combine(Path.GetFullPath(packageDirectory), ManifestFileName);
        var temp = manifestPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(manifest, SerializerOptions));
        File.Move(temp, manifestPath, overwrite: true);
        return manifest;
    }

    public static string ComputeSha256(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
