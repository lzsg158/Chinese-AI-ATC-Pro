using System.IO;
using System.Text;
using System.Windows;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

public partial class RoutePreviewWindow : Window
{
    private readonly HostRoutePreviewWorkspace _workspace;
    private readonly HostRouteReleaseCoordinator _release;
    private readonly string _flightKey;
    private readonly Func<SimBriefPlanResult?>? _activePlanProvider;

    public RoutePreviewWindow(
        string dataDirectory,
        HostRouteReleaseCoordinator? releaseCoordinator = null,
        string? flightKey = null,
        Func<SimBriefPlanResult?>? activePlanProvider = null)
    {
        InitializeComponent();
        _workspace = new HostRoutePreviewWorkspace(dataDirectory);
        _release = releaseCoordinator ?? new HostRouteReleaseCoordinator();
        _flightKey = string.IsNullOrWhiteSpace(flightKey) ? "__preview__" : flightKey.Trim();
        _activePlanProvider = activePlanProvider;
        _workspace.Load();
        PlanStatusText.Text = _workspace.LoadStatus;
        SummaryText.Text = "尚未生成航线区调。确认飞行计划后点“一键自动生成并激活”。";
        StatusText.Text = "本页只生成并校验航线区调，不连接模拟器，不执行转频。";
        var activePlan = activePlanProvider?.Invoke();
        ActivePlanText.Text = activePlan is null
            ? "当前会话尚无已确认的飞行计划；请先在“飞行计划”中导入或填写并确认计划。"
            : $"当前计划：{activePlan.Callsign ?? "未提供呼号"} "
                + $"{activePlan.OriginIcao ?? "?"}→{activePlan.DestinationIcao ?? "?"}；"
                + $"{activePlan.SourceDisclosure}；导航身份未验证。";
        RefreshActiveRoute();
    }

    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        var advanced = AdvancedModeCheckBox.IsChecked == true;
        AdvancedPanel.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        var technical = advanced ? Visibility.Visible : Visibility.Collapsed;
        SegmentPositionIdColumn.Visibility = technical;
        SegmentRadioColumn.Visibility = technical;
        SegmentCombinedColumn.Visibility = technical;
        SegmentCombinedWithColumn.Visibility = technical;
        HandoffRouteColumn.Visibility = technical;
        IssueCodeColumn.Visibility = technical;
        IssuePositionColumn.Visibility = technical;
        RefreshActiveRoute();
    }

    private void SelectCatalogButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择审核航线包 JSON",
            Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
            CatalogPathBox.Text = dialog.FileName;
    }

    private void ActivateButton_Click(object sender, RoutedEventArgs e)
    {
        var routePath = RoutePathBox.Text.Trim();
        var catalogPath = CatalogPathBox.Text.Trim();
        var sha = ReviewShaBox.Text.Trim();
        if (routePath.Length == 0)
        {
            ReleaseStatusText.Text = "请先选择路线 JSON 文件。";
            return;
        }
        if (catalogPath.Length == 0)
        {
            ReleaseStatusText.Text = "请选择审核航线包 JSON 文件。";
            return;
        }
        if (sha.Length == 0)
        {
            ReleaseStatusText.Text = "请输入独立审核记录中的 SHA-256。";
            return;
        }

        HostRouteReleaseResult result;
        try
        {
            result = _release.ActivateFiles(_flightKey, routePath, catalogPath, sha);
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            ReleaseStatusText.Text = $"放行操作失败：{error.Message}";
            return;
        }
        ShowReleaseResult(result);
    }

    private void ActivateAutomaticButton_Click(object sender, RoutedEventArgs e)
    {
        var plan = _activePlanProvider?.Invoke();
        if (plan is null)
        {
            PlanReleaseStatusText.Text = "当前会话没有已确认的飞行计划；请先导入并确认计划。";
            return;
        }
        try
        {
            var result = _release.ActivateAutomatic(_flightKey, plan);
            ShowReleaseResult(result);
            PlanReleaseStatusText.Text = ReleaseStatusText.Text;
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            PlanReleaseStatusText.Text = $"自动生成材料失败：{error.Message}";
        }
    }

    private void ActivatePlanButton_Click(object sender, RoutedEventArgs e)
    {
        var plan = _activePlanProvider?.Invoke();
        if (plan is null)
        {
            PlanReleaseStatusText.Text = "当前会话没有已确认的飞行计划；请先导入并确认计划。";
            return;
        }
        var catalogPath = CatalogPathBox.Text.Trim();
        var sha = ReviewShaBox.Text.Trim();
        if (catalogPath.Length == 0)
        {
            PlanReleaseStatusText.Text = "请先在高级模式中选择审核航线包 JSON 文件。";
            return;
        }
        if (sha.Length == 0)
        {
            PlanReleaseStatusText.Text = "请先在高级模式中输入独立审核记录中的 SHA-256。";
            return;
        }

        var departure = PlanDeparturePositionBox.Text.Trim();
        var approach = PlanApproachPositionBox.Text.Trim();
        HostRouteReleaseResult result;
        try
        {
            result = _release.ActivatePlanFiles(_flightKey, plan,
                PlanOriginBox.Text.Trim(), PlanDestinationBox.Text.Trim(),
                PlanNavigationVersionBox.Text.Trim(),
                departure.Length == 0 ? null : departure,
                approach.Length == 0 ? null : approach,
                catalogPath, sha);
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            PlanReleaseStatusText.Text = $"用当前计划放行失败：{error.Message}";
            return;
        }
        ShowReleaseResult(result);
        PlanReleaseStatusText.Text = ReleaseStatusText.Text;
    }

    private void RerouteButton_Click(object sender, RoutedEventArgs e)
    {
        var active = _release.ActiveRoute(_flightKey);
        if (active is null)
        {
            ReleaseStatusText.Text = "当前航空器尚未发布放行状态，无法改航。";
            return;
        }

        var routePath = RoutePathBox.Text.Trim();
        var catalogPath = CatalogPathBox.Text.Trim();
        var sha = ReviewShaBox.Text.Trim();
        var fix = AnchorFixBox.Text.Trim();
        var position = AnchorPositionBox.Text.Trim();
        if (routePath.Length == 0)
        {
            ReleaseStatusText.Text = "请选择修订后的完整路线 JSON 文件。";
            return;
        }
        if (catalogPath.Length == 0 || sha.Length == 0)
        {
            ReleaseStatusText.Text = "请选择审核航线包并输入独立审核记录中的 SHA-256。";
            return;
        }
        if (!int.TryParse(AnchorLegIndexBox.Text.Trim(), out var legIndex) || legIndex < 0)
        {
            ReleaseStatusText.Text = "锚点航段序号必须是非负整数。";
            return;
        }
        if (fix.Length == 0 || position.Length == 0)
        {
            ReleaseStatusText.Text = "请填写已核实的锚点航点与责任席。";
            return;
        }

        HostRouteReleaseResult result;
        try
        {
            result = _release.RerouteFiles(_flightKey, active.Stamp, legIndex, fix, position,
                routePath, catalogPath, sha);
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            ReleaseStatusText.Text = $"改航操作失败：{error.Message}";
            return;
        }
        ShowReleaseResult(result);
    }

    private void CancelRerouteButton_Click(object sender, RoutedEventArgs e)
    {
        var active = _release.ActiveRoute(_flightKey);
        if (active is null)
        {
            ReleaseStatusText.Text = "当前航空器尚未发布放行状态，无可取消的改航。";
            return;
        }

        var result = _release.CancelReroute(_flightKey, active.Stamp);
        ShowReleaseResult(result);
    }

    private void ShowReleaseResult(HostRouteReleaseResult result)
    {
        RefreshActiveRoute();
        ReleaseStatusText.Text = result.Accepted
            ? $"{result.Message}（{result.Code}）"
            : $"操作被拒绝（{result.Code}）：{result.Message}";
    }

    private void RefreshActiveRoute()
    {
        var active = _release.ActiveRoute(_flightKey);
        if (active is null)
        {
            ActiveRouteText.Text = "航线区调尚未激活。";
            AutomaticResultGrid.ItemsSource = null;
            ResultSummaryText.Text =
                "尚未生成航线区调。确认飞行计划后点“一键自动生成并激活”，结果会显示在下方表格。";
            return;
        }

        var rows = new List<AutomaticRouteRow>();
        for (var i = 0; i < active.Assignments.Count; i++)
        {
            var assignment = active.Assignments[i];
            var leg = assignment.LegIndex >= 0 && assignment.LegIndex < active.Plan.Legs.Count
                ? active.Plan.Legs[assignment.LegIndex]
                : null;
            var next = i + 1 < active.Assignments.Count
                ? active.Assignments[i + 1].PositionId
                : "到达后按进近/塔台指令";
            rows.Add(new AutomaticRouteRow(
                $"第 {assignment.LegIndex + 1} 段",
                leg is null ? "航路待确认" : $"{leg.FromFixId} → {leg.ToFixId}",
                assignment.PositionId,
                i + 1 < active.Assignments.Count ? $"交接至 {next}" : next));
        }
        AutomaticResultGrid.ItemsSource = rows;
        ResultSummaryText.Text =
            $"已生成：{active.Plan.Legs.Count} 个航段、{rows.Count} 个责任席安排。" +
            "频率与交接细节见“航段与频率”“席位交接”页；有问题时看“问题”页。";

        ActiveRouteText.Text =
            $"航线区调已激活：{active.Plan.Legs.Count} 个航段，" +
            $"{active.Assignments.Count} 个责任席安排。";
        if (AdvancedModeCheckBox.IsChecked == true)
        {
            var assignments = string.Join("、",
                active.Assignments.Select(a => $"{a.LegIndex}→{a.PositionId}"));
            ActiveRouteText.Text +=
                $"\n当前会话/预览键：{_flightKey}" +
                $"\n生效版本：{active.Stamp}" +
                $"\n路线键：{active.RouteKey}" +
                $"\n审核包 SHA-256：{active.CatalogSha256}" +
                $"\n责任席：{assignments}";
        }
    }

    private void SelectRouteButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择路线 JSON",
            Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
            RoutePathBox.Text = dialog.FileName;
    }

    private void SelectClaimsButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择逐段责任席 JSON",
            Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
            ClaimsPathBox.Text = dialog.FileName;
    }

    private void ParseButton_Click(object sender, RoutedEventArgs e)
    {
        var routePath = RoutePathBox.Text.Trim();
        var claimsPath = ClaimsPathBox.Text.Trim();
        if (routePath.Length == 0)
        {
            StatusText.Text = "请先选择路线 JSON 文件。";
            return;
        }
        if (claimsPath.Length == 0)
        {
            StatusText.Text = "请先选择逐段责任席 JSON 文件。";
            return;
        }

        HostRoutePreviewResult result;
        try
        {
            result = _workspace.PreviewFiles(routePath, claimsPath);
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            StatusText.Text = $"航线预览失败：{error.Message}";
            return;
        }

        SegmentsGrid.ItemsSource = result.Segments;
        HandoffsGrid.ItemsSource = result.Handoffs;
        IssuesGrid.ItemsSource = result.Issues;
        SummaryText.Text = BuildSummary(result);
        StatusText.Text = result.IsReady
            ? $"预览通过：{result.Segments.Count} 个航段、{result.Handoffs.Count} 条交接边；仅离线模拟，不执行放行或转频。"
            : $"预览未通过：{result.Issues.Count} 个问题；未发布部分结果。";
    }

    private static string BuildSummary(HostRoutePreviewResult result)
    {
        var text = new StringBuilder();
        text.AppendLine(result.IsReady
            ? "解析结果：通过（仅离线模拟，不执行放行或转频）。"
            : "解析结果：未通过（未发布部分结果）。");
        text.AppendLine(string.IsNullOrWhiteSpace(result.PlanId)
            ? "正式频率计划：不可用（请查看问题页）。"
            : $"正式频率计划：{result.PlanId} / {result.PlanVersion}。");
        text.AppendLine($"路线：{result.OriginAirportId ?? "?"} → {result.DestinationAirportId ?? "?"}");
        text.AppendLine($"路线键：{(result.RouteKey.Length == 0 ? "（无）" : result.RouteKey)}");
        text.AppendLine($"航段 {result.Segments.Count}，交接 {result.Handoffs.Count}，问题 {result.Issues.Count}。");
        return text.ToString();
    }

    private sealed record AutomaticRouteRow(
        string LegLabel, string RouteLabel, string PositionLabel, string NextLabel);

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
