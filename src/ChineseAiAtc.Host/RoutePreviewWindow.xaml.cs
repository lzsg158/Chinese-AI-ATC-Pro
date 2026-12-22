using System.IO;
using System.Text;
using System.Windows;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

public partial class RoutePreviewWindow : Window
{
    private readonly HostRoutePreviewWorkspace _workspace;

    public RoutePreviewWindow(string dataDirectory)
    {
        InitializeComponent();
        _workspace = new HostRoutePreviewWorkspace(dataDirectory);
        _workspace.Load();
        PlanStatusText.Text = _workspace.LoadStatus;
        SummaryText.Text = "尚未解析路线。请选择路线 JSON 和逐段责任席 JSON。";
        StatusText.Text = "离线预览只读取正式频率计划 0.4.0，不连接 MSFS，不执行转频。";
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

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
