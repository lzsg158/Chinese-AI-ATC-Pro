using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Demo;

/// <summary>
/// Demo entry point for R16.11 one-click offline system diagnostics.
/// Exit codes: 0 = no failed/no-permission check, 2 = report produced with
/// failures, 64 = usage error, 65 = export error.
/// </summary>
public static class SystemDiagnosticsCli
{
    public const string Usage =
        "用法：diagnostics [--data-dir <目录>] [--storage-dir <目录>] " +
        "[--audio-settings <文件>] [--bridge <ChineseAiAtcBridge.exe>] " +
        "[--output <报告.json|.md>] [--json|--markdown] [--overwrite]";

    public static int Run(string[] args)
    {
        string? dataDirectory = null;
        string? storageDirectory = null;
        string? audioSettingsPath = null;
        string? bridgePath = null;
        string? outputPath = null;
        bool? markdown = null;
        var overwrite = false;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--data-dir" when TryTake(args, ref index, out var data):
                    dataDirectory = data;
                    break;
                case "--storage-dir" when TryTake(args, ref index, out var storage):
                    storageDirectory = storage;
                    break;
                case "--audio-settings" when TryTake(args, ref index, out var audio):
                    audioSettingsPath = audio;
                    break;
                case "--bridge" when TryTake(args, ref index, out var bridge):
                    bridgePath = bridge;
                    break;
                case "--output" when TryTake(args, ref index, out var output):
                    outputPath = output;
                    break;
                case "--json":
                    markdown = false;
                    break;
                case "--markdown":
                    markdown = true;
                    break;
                case "--overwrite":
                    overwrite = true;
                    break;
                default:
                    Console.Error.WriteLine(Usage);
                    return 64;
            }
        }

        var localAppData =
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appDirectory = string.IsNullOrWhiteSpace(localAppData)
            ? null
            : Path.Combine(localAppData, "ChineseAiAtcPro");
        dataDirectory ??= Path.Combine(AppContext.BaseDirectory, "data");
        storageDirectory ??= appDirectory is null
            ? null
            : Path.Combine(appDirectory, "diagnostics");
        audioSettingsPath ??= appDirectory is null
            ? null
            : Path.Combine(appDirectory, "audio-settings.json");

        var report = new SystemDiagnosticsService().Run(new SystemDiagnosticsOptions
        {
            DataDirectory = dataDirectory,
            StorageDirectory = storageDirectory,
            AudioSettingsPath = audioSettingsPath,
            BridgePath = bridgePath,
            ApplicationName = "Chinese AI ATC Pro Demo"
        });

        var useMarkdown = markdown
            ?? (outputPath is not null
                && (outputPath.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                    || outputPath.EndsWith(".markdown", StringComparison.OrdinalIgnoreCase)));

        try
        {
            if (outputPath is null)
            {
                Console.WriteLine(useMarkdown
                    ? SystemDiagnosticsReportExporter.ToMarkdown(report)
                    : SystemDiagnosticsReportExporter.ToJson(report));
            }
            else
            {
                SystemDiagnosticsReportExporter.Export(
                    report, outputPath, useMarkdown, overwrite,
                    ProtectedPaths(dataDirectory, audioSettingsPath, bridgePath));
                Console.Error.WriteLine(
                    $"系统诊断报告已导出：{Path.GetFullPath(outputPath)}；" +
                    $"通过 {report.Summary.PassedCount}，警告 {report.Summary.WarningCount}，" +
                    $"失败 {report.Summary.FailedCount}，未测 {report.Summary.NotTestedCount}，" +
                    $"无权限 {report.Summary.NoPermissionCount}。");
            }
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or NotSupportedException
            or System.Security.SecurityException)
        {
            Console.Error.WriteLine($"无法导出系统诊断报告：{error.Message}");
            return 65;
        }

        return report.Summary.FailedCount > 0 || report.Summary.NoPermissionCount > 0
            ? 2
            : 0;
    }

    private static bool TryTake(string[] args, ref int index, out string value)
    {
        if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
        {
            value = string.Empty;
            return false;
        }
        value = args[++index];
        return true;
    }

    private static IEnumerable<string> ProtectedPaths(
        string dataDirectory, string? audioSettingsPath, string? bridgePath)
    {
        yield return Path.Combine(dataDirectory, SystemDiagnosticsService.AirportCatalogFileName);
        yield return Path.Combine(dataDirectory, SystemDiagnosticsService.FrequencyPlanFileName);
        yield return Path.Combine(dataDirectory, SystemDiagnosticsService.AirportMappingFileName);
        if (!string.IsNullOrWhiteSpace(audioSettingsPath))
            yield return audioSettingsPath;
        if (!string.IsNullOrWhiteSpace(bridgePath))
            yield return bridgePath;
    }
}
