using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Builds an honest coverage report for the project-authored frequency plan. It never
/// treats an ACC backbone or sample plan as national airport coverage.
/// </summary>
public sealed class FrequencyPlanCoverageReportBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly FrequencyPlanValidator _validator = new();

    public FrequencyPlanCoverageReport Build(
        FrequencyPlan plan,
        DateTimeOffset? generatedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var generatedAt = generatedAtUtc ?? DateTimeOffset.UtcNow;
        if (generatedAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("Coverage report timestamp must be UTC.", nameof(generatedAtUtc));

        var validation = _validator.Validate(plan);
        var targetAirports = plan.CoverageScope?.TargetAirportCount ?? plan.Airports.Count;
        var expectedPositions = targetAirports * 5;
        var configuredPositions = plan.Airports
            .SelectMany(airport => RequiredPositions(airport.Positions))
            .Count(position => position is not null);
        var configuredLogicalPositions = plan.Airports
            .SelectMany(airport => AllPositions(airport.Positions))
            .Count(position => position is not null);
        var sectors = plan.Cities.SelectMany(city => city.AccSectors).ToList();
        var assignedAccFrequencies = sectors.Count(sector =>
            sector.Enabled
            && FrequencyPlanValidator.IsValidFrequencyAssignment(sector.Frequency, out _));
        // A merged position shares its communication group's frequency. Count
        // each distinct enabled valid frequency per airport, not each logical seat.
        var assignedAirportFrequencies = plan.Airports.Sum(airport => AllPositions(airport.Positions)
            .Where(position => position is { Enabled: true }
                && FrequencyPlanValidator.IsValidFrequencyAssignment(position.Frequency, out _))
            .Select(position => position!.Frequency.FrequencyMHz)
            .Distinct()
            .Count());
        var missingFrequencies = CountMissingFrequencies(plan, sectors);
        var isComplete = targetAirports > 0
            && plan.Airports.Count >= targetAirports
            && configuredPositions >= expectedPositions
            && missingFrequencies == 0
            && validation.ErrorCount == 0
            && validation.WarningCount == 0;
        var stage = isComplete
            ? FrequencyPlanCoverageStage.Complete
            : plan.Airports.Count == 0 && sectors.Count > 0
                ? FrequencyPlanCoverageStage.AccBackboneOnly
                : plan.Airports.Count == 0 && sectors.Count == 0
                    ? FrequencyPlanCoverageStage.Empty
                    : FrequencyPlanCoverageStage.Partial;

        return new FrequencyPlanCoverageReport
        {
            GeneratedAtUtc = generatedAt,
            PlanId = plan.PlanId,
            PlanVersion = plan.PlanVersion,
            CoverageStage = stage,
            IsComplete = isComplete,
            TargetAirportCount = targetAirports,
            RegisteredAirportCount = plan.Airports.Count,
            ExpectedAirportPositionCount = expectedPositions,
            ConfiguredAirportPositionCount = configuredPositions,
            AirportCoveragePercent = Percentage(plan.Airports.Count, targetAirports),
            AirportPositionCoveragePercent = Percentage(configuredPositions, expectedPositions),
            ConfiguredAirportLogicalPositionCount = configuredLogicalPositions,
            AirportCommunicationGroupCount = assignedAirportFrequencies,
            CityOrServiceAreaNodeCount = plan.Cities.Count,
            AccSectorCount = sectors.Count,
            AssignedFrequencyCount = assignedAccFrequencies + assignedAirportFrequencies,
            AccFrequencyAssignedCount = assignedAccFrequencies,
            MissingFrequencyCount = missingFrequencies,
            HandoffRouteCount = plan.HandoffRoutes.Count,
            ValidationErrorCount = validation.ErrorCount,
            ValidationWarningCount = validation.WarningCount,
            ValidationIssues = validation.Issues.ToList()
        };
    }

    public string ToJson(FrequencyPlanCoverageReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, JsonOptions);
    }

    public string ToMarkdown(FrequencyPlanCoverageReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var builder = new StringBuilder();
        builder.AppendLine("# 全国原创频率计划覆盖报告");
        builder.AppendLine();
        builder.AppendLine($"- 生成时间（UTC）：{report.GeneratedAtUtc:yyyy-MM-dd HH:mm:ss}");
        builder.AppendLine($"- 计划：{report.PlanId} / {report.PlanVersion}");
        builder.AppendLine($"- 覆盖阶段：{StageLabel(report.CoverageStage)}");
        builder.AppendLine($"- 是否完整：{(report.IsComplete ? "是" : "否")}");
        builder.AppendLine();
        builder.AppendLine("## 机场与机场席位");
        builder.AppendLine();
        builder.AppendLine("| 指标 | 当前 | 目标 | 覆盖率 |");
        builder.AppendLine("|---|---:|---:|---:|");
        builder.AppendLine($"| 机场 | {report.RegisteredAirportCount} | {report.TargetAirportCount} | {FormatPercent(report.AirportCoveragePercent)}% |");
        builder.AppendLine($"| 机场标准席位 | {report.ConfiguredAirportPositionCount} | {report.ExpectedAirportPositionCount} | {FormatPercent(report.AirportPositionCoveragePercent)}% |");
        builder.AppendLine();
        builder.AppendLine("## 城市/服务区、区调与交接");
        builder.AppendLine();
        builder.AppendLine($"- 已配置机场逻辑席位：{report.ConfiguredAirportLogicalPositionCount}；机场通信组：{report.AirportCommunicationGroupCount}");
        builder.AppendLine($"- 已登记城市/服务区节点：{report.CityOrServiceAreaNodeCount}");
        builder.AppendLine($"- 已配置 ACC 区调扇区：{report.AccSectorCount}");
        builder.AppendLine($"- 已配置有效频率：{report.AssignedFrequencyCount}（机场 {report.AssignedFrequencyCount - report.AccFrequencyAssignedCount} + ACC {report.AccFrequencyAssignedCount}）");
        builder.AppendLine($"- 未配置或无效频率：{report.MissingFrequencyCount}");
        builder.AppendLine($"- 区调交接路线：{report.HandoffRouteCount}");
        builder.AppendLine();
        builder.AppendLine("## 校验结果");
        builder.AppendLine();
        builder.AppendLine($"- 错误：{report.ValidationErrorCount}");
        builder.AppendLine($"- 警告：{report.ValidationWarningCount}");
        foreach (var issue in report.ValidationIssues)
            builder.AppendLine($"- {issue.Code}（{issue.Severity}，{issue.Path}）：{issue.Message}");
        builder.AppendLine();
        builder.AppendLine("## 边界");
        builder.AppendLine();
        builder.AppendLine("- 该报告只描述 `data/frequency-plan.json` 的频率计划；机场使用项目目录 ID，MSFS 2024 设施/场景绑定由独立映射账本核验，不要求在本计划中填写 `simAirportIdent`。");
        builder.AppendLine("- 频率计划覆盖完整不等于 MSFS 2024 设施绑定、Windows Host、真实 COM 或实机验收完成。");
        return builder.ToString();
    }

    private static IEnumerable<FrequencyPosition?> RequiredPositions(AirportFrequencyPositions positions) =>
    [
        positions.ClearanceDelivery,
        positions.Ground,
        positions.Tower,
        positions.Departure,
        positions.Approach
    ];

    private static IEnumerable<FrequencyPosition?> AllPositions(AirportFrequencyPositions positions) =>
    [
        positions.ClearanceDelivery,
        positions.Ground,
        positions.Apron,
        positions.Tower,
        positions.Departure,
        positions.Approach
    ];

    private static int CountMissingFrequencies(
        FrequencyPlan plan,
        IReadOnlyList<FrequencyAccSector> sectors)
    {
        var missing = sectors.Count(sector =>
            sector.Enabled
            && !FrequencyPlanValidator.IsValidFrequencyAssignment(sector.Frequency, out _));

        foreach (var airport in plan.Airports)
        {
            foreach (var position in AllPositions(airport.Positions))
            {
                if (position is { Enabled: true }
                    && !FrequencyPlanValidator.IsValidFrequencyAssignment(position.Frequency, out _))
                    missing++;
            }
        }

        return missing;
    }

    private static double Percentage(int current, int target) =>
        target <= 0 ? 0 : Math.Round(current * 100d / target, 2, MidpointRounding.AwayFromZero);

    private static string FormatPercent(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string StageLabel(FrequencyPlanCoverageStage stage) => stage switch
    {
        FrequencyPlanCoverageStage.Empty => "空目录",
        FrequencyPlanCoverageStage.AccBackboneOnly => "仅区调骨干",
        FrequencyPlanCoverageStage.Partial => "部分覆盖",
        FrequencyPlanCoverageStage.Complete => "完整",
        _ => "未知"
    };
}
