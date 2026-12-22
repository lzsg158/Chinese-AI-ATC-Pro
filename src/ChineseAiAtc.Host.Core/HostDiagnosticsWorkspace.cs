using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-facing one-click offline system diagnostics (R16.11). It binds the
/// Host data directory, local diagnostics storage, audio settings file and
/// the user-selected Bridge path, and exports a sanitized JSON/Markdown
/// report. It never starts the Bridge, connects to MSFS, touches a real COM
/// radio, plays audio or calls speech services.
/// </summary>
public sealed class HostDiagnosticsWorkspace
{
    public const string DiagnosticsDirectoryName = "diagnostics";

    private readonly IDiagnosticsService _service;

    public HostDiagnosticsWorkspace(
        string dataDirectory,
        string storageDirectory,
        string? audioSettingsPath,
        string? bridgePath = null,
        IDiagnosticsService? service = null)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
            throw new ArgumentException("诊断数据目录不能为空。", nameof(dataDirectory));
        if (string.IsNullOrWhiteSpace(storageDirectory))
            throw new ArgumentException("诊断存储目录不能为空。", nameof(storageDirectory));

        DataDirectory = Path.GetFullPath(dataDirectory);
        StorageDirectory = Path.GetFullPath(storageDirectory);
        AudioSettingsPath = string.IsNullOrWhiteSpace(audioSettingsPath)
            ? null
            : Path.GetFullPath(audioSettingsPath);
        BridgePath = string.IsNullOrWhiteSpace(bridgePath) ? null : bridgePath.Trim();
        _service = service ?? new SystemDiagnosticsService();
    }

    public string DataDirectory { get; }

    public string StorageDirectory { get; }

    public string? AudioSettingsPath { get; }

    public string? BridgePath { get; }

    public SystemDiagnosticsReport? LastReport { get; private set; }

    public static string DefaultStorageDirectory
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("无法确定当前用户的本地应用数据目录。");
            return Path.Combine(
                root,
                HostAudioSettingsWorkspace.ApplicationDirectoryName,
                DiagnosticsDirectoryName);
        }
    }

    /// <summary>Creates a workspace with Host default locations.</summary>
    public static HostDiagnosticsWorkspace CreateDefault(string? bridgePath = null) =>
        new(
            HostCoverageWorkspace.DefaultDataDirectory,
            DefaultStorageDirectory,
            HostAudioSettingsWorkspace.DefaultFilePath,
            bridgePath);

    /// <summary>Runs the offline diagnostics and remembers the report.</summary>
    public SystemDiagnosticsReport Run()
    {
        LastReport = _service.Run(new SystemDiagnosticsOptions
        {
            DataDirectory = DataDirectory,
            StorageDirectory = StorageDirectory,
            AudioSettingsPath = AudioSettingsPath,
            BridgePath = BridgePath,
            ApplicationName = "Chinese AI ATC Pro Host"
        });
        return LastReport;
    }

    public string ToJson() =>
        SystemDiagnosticsReportExporter.ToJson(RequireReport());

    public string ToMarkdown() =>
        SystemDiagnosticsReportExporter.ToMarkdown(RequireReport());

    public void ExportJson(string outputPath, bool overwrite = false) =>
        SystemDiagnosticsReportExporter.Export(
            RequireReport(), outputPath, markdown: false, overwrite, ProtectedPaths());

    public void ExportMarkdown(string outputPath, bool overwrite = false) =>
        SystemDiagnosticsReportExporter.Export(
            RequireReport(), outputPath, markdown: true, overwrite, ProtectedPaths());

    private SystemDiagnosticsReport RequireReport() =>
        LastReport ?? throw new InvalidOperationException("尚未运行系统诊断。");

    private IEnumerable<string> ProtectedPaths()
    {
        yield return Path.Combine(DataDirectory, SystemDiagnosticsService.AirportCatalogFileName);
        yield return Path.Combine(DataDirectory, SystemDiagnosticsService.FrequencyPlanFileName);
        yield return Path.Combine(DataDirectory, SystemDiagnosticsService.AirportMappingFileName);
        if (AudioSettingsPath is not null)
            yield return AudioSettingsPath;
        if (!string.IsNullOrWhiteSpace(BridgePath))
            yield return BridgePath;
    }
}
