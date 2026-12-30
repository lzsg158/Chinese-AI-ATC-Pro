using System.IO;
using System.Text;
using System.Windows;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

public partial class ClearanceReviewWindow : Window
{
    private readonly HostClearanceReviewWorkspace _workspace;
    private bool _reviewing;

    public ClearanceReviewWindow(HostClearanceReviewWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        InitializeComponent();
        _workspace = workspace;
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_reviewing) return;
        var dialog = new OpenFileDialog
        {
            Title = "选择许可审核请求",
            Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true)
        {
            RequestPathTextBox.Text = dialog.FileName;
            ReviewButton_Click(this, new RoutedEventArgs());
        }
    }

    private async void ReviewButton_Click(object sender, RoutedEventArgs e)
    {
        if (_reviewing) return;
        _reviewing = true;
        ReviewButton.IsEnabled = false;
        BrowseButton.IsEnabled = false;
        RequestPathTextBox.IsEnabled = false;
        StatusText.Text = "正在审核...";
        try
        {
            var result = await _workspace.ReviewFileAsync(RequestPathTextBox.Text);
            if (!result.Evaluated || result.Validation is null)
            {
                ReportTextBox.Text = string.Empty;
                StatusText.Text = result.Message;
                return;
            }

            ReportTextBox.Text = FormatResult(result);
            StatusText.Text = result.Validation.CanPresentForControllerReview
                ? "审核完成：可提交管制员复核（未发出许可）。"
                : "审核完成：审核未通过（未发出许可）。";
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or IOException or NotSupportedException)
        {
            ReportTextBox.Text = string.Empty;
            StatusText.Text = $"许可审核不可用：{error.Message}";
        }
        finally
        {
            _reviewing = false;
            ReviewButton.IsEnabled = true;
            BrowseButton.IsEnabled = true;
            RequestPathTextBox.IsEnabled = true;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private static string FormatResult(HostClearanceReviewResult result)
    {
        var validation = result.Validation!;
        var text = new StringBuilder();
        Append(text, "会话 ID", result.SessionId);
        Append(text, "审核结果", validation.CanPresentForControllerReview
            ? "可提交管制员复核（未发出许可）"
            : "拒绝（未发出许可）");
        Append(text, "提示", result.Message);
        if (validation.Failures.Count > 0)
            Append(text, "失败项", string.Join("、", validation.Failures));
        Append(text, "证据快照 ID", validation.EvidenceSnapshotId);

        var evidence = result.Evidence;
        if (evidence is null)
        {
            text.AppendLine();
            text.AppendLine("未返回证据快照。");
            return text.ToString();
        }

        text.AppendLine();
        text.AppendLine("证据快照：");
        Append(text, "  会话/呼号/机场", $"{evidence.SessionId} / {evidence.Callsign} / {evidence.AirportId}");
        Append(text, "  当前席位/阶段", $"{evidence.ActiveStation} / {evidence.CurrentFlightPhase}");
        Append(text, "  证据观测时间(UTC)", evidence.ObservedAtUtc.ToString("O"));
        Append(text, "  活动无线电已验证", evidence.ActiveRadioVerified ? "是" : "否");
        Append(text, "  停机位区", evidence.StandAreaStatus.ToString());
        Append(text, "  地面路线", string.IsNullOrWhiteSpace(evidence.GroundRouteId)
            ? evidence.GroundRouteStatus.ToString()
            : $"{evidence.GroundRouteId} / {evidence.GroundRouteStatus}");
        Append(text, "  跑道穿越", evidence.RunwayCrossingStatus.ToString());
        Append(text, "  跑道/占用", $"{evidence.Runway ?? "未提供"} / {evidence.RunwayOccupancy}");
        Append(text, "  气象", evidence.WeatherStatus.ToString());
        Append(text, "  交通", evidence.TrafficStatus.ToString());
        text.AppendLine();
        text.AppendLine("此结果不构成许可；本窗口未向会话、MSFS 或任何电台发送指令。");
        return text.ToString();
    }

    private static void Append(StringBuilder text, string label, string? value) =>
        text.Append(label).Append('：')
            .AppendLine(string.IsNullOrWhiteSpace(value) ? "未提供" : value);
}
