using System.Globalization;
using System.Text;
using System.Windows;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class CoverageWindow : Window
{
    private readonly HostCoverageWorkspace _workspace;
    private readonly HostRouteReleaseCoordinator? _routeRelease;
    private readonly string? _flightKey;
    private readonly Func<SimBriefPlanResult?>? _activePlanProvider;

    public CoverageWindow(
        HostCoverageWorkspace workspace,
        HostRouteReleaseCoordinator? routeRelease = null,
        string? flightKey = null,
        Func<SimBriefPlanResult?>? activePlanProvider = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        InitializeComponent();
        _workspace = workspace;
        _routeRelease = routeRelease;
        _flightKey = flightKey;
        _activePlanProvider = activePlanProvider;
        Refresh();
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();

    private void RoutePreviewButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new RoutePreviewWindow(_workspace.DataDirectory, _routeRelease, _flightKey, _activePlanProvider)
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void Refresh()
    {
        _workspace.Load();
        StatusText.Text = _workspace.LoadStatus;

        var frequency = _workspace.FrequencyPlanCoverage;
        if (frequency is null)
        {
            FrequencySummaryText.Text = "频率计划覆盖不可用。";
            ValidationIssuesGrid.ItemsSource = null;
        }
        else
        {
            var text = new StringBuilder();
            text.AppendLine($"计划：{frequency.PlanId} / {frequency.PlanVersion}");
            text.AppendLine($"覆盖阶段：{StageLabel(frequency.CoverageStage)}（{(frequency.IsComplete ? "完整" : "未完整")}）");
            text.AppendLine($"机场：{frequency.RegisteredAirportCount}/{frequency.TargetAirportCount}（{FormatPercent(frequency.AirportCoveragePercent)}%）");
            text.AppendLine($"机场标准席位：{frequency.ConfiguredAirportPositionCount}/{frequency.ExpectedAirportPositionCount}（{FormatPercent(frequency.AirportPositionCoveragePercent)}%）");
            text.AppendLine($"机场逻辑席位：{frequency.ConfiguredAirportLogicalPositionCount}；机场通信组：{frequency.AirportCommunicationGroupCount}");
            text.AppendLine($"城市/服务区节点：{frequency.CityOrServiceAreaNodeCount}");
            text.AppendLine($"ACC 区调扇区：{frequency.AccSectorCount}");
            text.AppendLine($"已配置有效频率：{frequency.AssignedFrequencyCount}（机场 {frequency.AssignedFrequencyCount - frequency.AccFrequencyAssignedCount} + ACC {frequency.AccFrequencyAssignedCount}）");
            text.AppendLine($"未配置或无效频率：{frequency.MissingFrequencyCount}");
            text.AppendLine($"交接路线：{frequency.HandoffRouteCount}");
            text.AppendLine($"校验：{frequency.ValidationErrorCount} 错误 / {frequency.ValidationWarningCount} 警告");
            FrequencySummaryText.Text = text.ToString();
            ValidationIssuesGrid.ItemsSource = frequency.ValidationIssues;
        }

        var mapping = _workspace.AirportMappingCoverage;
        if (mapping is null)
        {
            AirportMappingSummaryText.Text = "机场设施映射覆盖不可用。";
            AirportMappingGeometryText.Text = string.Empty;
            UnresolvedAirportsGrid.ItemsSource = null;
        }
        else
        {
            var text = new StringBuilder();
            text.AppendLine($"机场目录：{mapping.CatalogueAirportCount}；映射账本：{mapping.LedgerAirportCount}");
            text.AppendLine($"设施已核验：{mapping.FacilityVerifiedCount}/{mapping.CatalogueAirportCount}（{FormatPercent(mapping.FacilityCoveragePercent)}%）；待处理：{mapping.PendingCount}");
            text.AppendLine($"匹配状态：建议 {mapping.SuggestedCount}，歧义 {mapping.AmbiguousCount}，无同名候选 {mapping.NoExactNameCandidateCount}，已拒绝 {mapping.RejectedCount}，不可用 {mapping.UnavailableCount}");
            text.AppendLine($"地景：已核验 {mapping.VisualSceneryVerifiedCount}，仅设施 {mapping.FacilityOnlySceneCount}，未核验 {mapping.SceneNotVerifiedCount}，不可用 {mapping.SceneUnavailableCount}");
            AirportMappingSummaryText.Text = text.ToString();

            var geometry = mapping.Geometry;
            var geometryText = new StringBuilder();
            geometryText.AppendLine("几何记录计数（记录完整 / 部分 / 无记录 / 未知）：");
            geometryText.AppendLine($"跑道：{GeometryCounts(geometry.Runways)}");
            geometryText.AppendLine($"滑行网络：{GeometryCounts(geometry.TaxiwayNetwork)}");
            geometryText.AppendLine($"机坪：{GeometryCounts(geometry.Aprons)}");
            geometryText.AppendLine($"停机位：{GeometryCounts(geometry.Parking)}");
            geometryText.AppendLine($"廊桥：{GeometryCounts(geometry.Jetways)}");
            AirportMappingGeometryText.Text = geometryText.ToString();
            UnresolvedAirportsGrid.ItemsSource = mapping.UnresolvedAirports;
        }
    }

    private static string GeometryCounts(AirportMappingGeometryStatusCounts counts) =>
        $"{counts.RecordsPresent} / {counts.Partial} / {counts.NoRecords} / {counts.Unknown}";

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
    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        var visible = AdvancedModeCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        CoverageCodeColumn.Visibility = visible;
        CoveragePathColumn.Visibility = visible;
        CoverageIdColumn.Visibility = visible;
        CoverageCandidateColumn.Visibility = visible;
    }

}
