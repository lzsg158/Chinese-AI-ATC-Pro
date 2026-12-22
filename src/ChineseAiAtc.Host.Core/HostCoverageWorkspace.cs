using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Loads Host-local frequency-plan and airport-mapping coverage sources and builds
/// read-only reports. It does not connect to MSFS, tune radios, or mark computer
/// verification tasks as passed.
/// </summary>
public sealed class HostCoverageWorkspace
{
    public const string FrequencyPlanFileName = "frequency-plan.json";
    public const string AirportCatalogFileName = "airport-catalog.json";
    public const string AirportMappingFileName = "msfs-airport-mapping.json";

    public HostCoverageWorkspace(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
            throw new ArgumentException("覆盖数据目录不能为空。", nameof(dataDirectory));

        DataDirectory = Path.GetFullPath(dataDirectory);
    }

    public string DataDirectory { get; }

    public FrequencyPlanCoverageReport? FrequencyPlanCoverage { get; private set; }

    public AirportMappingCoverageReport? AirportMappingCoverage { get; private set; }

    public string LoadStatus { get; private set; } = "尚未读取覆盖数据。";

    public bool HadLoadWarning { get; private set; }

    public static string DefaultDataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    /// <summary>
    /// Reads both local coverage sources independently. A missing or malformed source
    /// clears only its own report and is described in LoadStatus; the other report
    /// remains available.
    /// </summary>
    public void Load()
    {
        FrequencyPlanCoverage = null;
        AirportMappingCoverage = null;
        HadLoadWarning = false;
        var messages = new List<string>();

        LoadFrequencyPlan(messages);
        LoadAirportMapping(messages);

        LoadStatus = messages.Count == 0 ? "没有可显示的覆盖数据。" : string.Join(" ", messages);
    }

    private void LoadFrequencyPlan(List<string> messages)
    {
        var path = Path.Combine(DataDirectory, FrequencyPlanFileName);
        try
        {
            if (!File.Exists(path))
            {
                HadLoadWarning = true;
                messages.Add($"未找到频率计划文件：{path}。");
                return;
            }

            var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(path));
            var report = new FrequencyPlanCoverageReportBuilder().Build(plan);
            FrequencyPlanCoverage = report;
            if (report.ValidationErrorCount > 0 || report.ValidationWarningCount > 0)
                HadLoadWarning = true;
            messages.Add(
                $"频率计划 {report.PlanVersion}：{report.RegisteredAirportCount}/{report.TargetAirportCount} 机场，" +
                $"{report.ConfiguredAirportPositionCount}/{report.ExpectedAirportPositionCount} 标准席位，" +
                $"{report.AssignedFrequencyCount} 个有效频率，{report.ValidationErrorCount} 错误/{report.ValidationWarningCount} 警告。");
        }
        catch (Exception error) when (IsDataError(error))
        {
            HadLoadWarning = true;
            messages.Add($"读取频率计划失败：{error.Message}");
        }
    }

    private void LoadAirportMapping(List<string> messages)
    {
        var catalogPath = Path.Combine(DataDirectory, AirportCatalogFileName);
        var mappingPath = Path.Combine(DataDirectory, AirportMappingFileName);
        try
        {
            if (!File.Exists(catalogPath) || !File.Exists(mappingPath))
            {
                HadLoadWarning = true;
                messages.Add("未找到机场目录或机场映射账本文件。");
                return;
            }

            var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(catalogPath));
            var ledger = MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(mappingPath));
            var report = new AirportMappingCoverageReportBuilder().Build(catalog, ledger);
            AirportMappingCoverage = report;
            messages.Add(
                $"机场设施映射：{report.FacilityVerifiedCount}/{report.CatalogueAirportCount} 已核验，" +
                $"{report.PendingCount} 待处理。");
        }
        catch (Exception error) when (IsDataError(error))
        {
            HadLoadWarning = true;
            messages.Add($"读取机场设施映射失败：{error.Message}");
        }
    }

    private static bool IsDataError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException
            or InvalidDataException or NotSupportedException or ArgumentException
            or System.Security.SecurityException;
}
