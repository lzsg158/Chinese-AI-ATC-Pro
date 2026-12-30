using System.IO;
using System.Text;
using System.Windows;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

public partial class LandingAnalysisWindow : Window
{
    private readonly HostLandingAnalysisWorkspace _workspace;

    private bool _closed;
    private bool _loading;

    public LandingAnalysisWindow(HostLandingAnalysisWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        InitializeComponent();
        _workspace = workspace;
        Loaded += async (_, _) => await LoadLatestAsync();
        Closed += (_, _) => _closed = true;
    }

    private async void LatestButton_Click(object sender, RoutedEventArgs e) => await LoadLatestAsync();

    private async Task LoadLatestAsync()
    {
        if (_closed || _loading) return;
        _loading = true;
        LatestButton.IsEnabled = false;
        StatusText.Text = "正在读取最近的着陆记录…";
        try
        {
            var result = await Task.Run(_workspace.AnalyzeLatestRecordedLanding);
            if (!_closed) ApplyResult(result);
        }
        catch (Exception error)
        {
            HostFeatureDiagnostics.Record("最近着陆分析", error);
            if (!_closed) ApplyResult(new HostLandingAnalysisResult { Error = "着陆记录读取失败；已记录诊断。" });
        }
        finally
        {
            _loading = false;
            if (!_closed) LatestButton.IsEnabled = true;
        }
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择着陆分析请求 JSON",
            Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true)
            RequestPathTextBox.Text = dialog.FileName;
    }

    private void AnalyzeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        ApplyResult(_workspace.AnalyzeFile(RequestPathTextBox.Text));
    }

    private void ApplyResult(HostLandingAnalysisResult result)
    {
        if (!result.Succeeded || result.Report is null)
        {
            ReportTextBox.Text = string.Empty;
            StatusText.Text = result.Error ?? "着陆分析失败：未返回报告。";
            return;
        }

        ReportTextBox.Text = FormatReport(result.Report);
        var source = result.Source switch
        {
            "request+flight-record" => "请求文件 + 本机航班记录",
            "latest-flight-record" => "最近本机航班记录",
            _ => "离线请求文件"
        };
        StatusText.Text =
            $"分析完成（{source}）；接地 {result.Report.Touchdowns.Count} 次，复飞 {result.Report.GoArounds.Count} 次，问题 {result.Report.Issues.Count} 项。";
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private static string FormatReport(LandingAnalysisReport report)
    {
        var text = new StringBuilder();
        Append(text, "飞行 ID", report.FlightId);
        Append(text, "呼号", report.Callsign);
        Append(text, "机型", report.AircraftType);
        Append(text, "机场/跑道", $"{report.AirportId} / {report.RunwayDesignator}");
        Append(text, "跑道几何", report.RunwayGeometryAvailable ? "已提供" : "未提供（不计算中线偏差与沿跑道距离）");
        Append(text, "气象", report.Weather.Usable
            ? "可用：" + (report.Weather.Observation?.Source ?? "未标明来源")
            : "不可用：" + (report.Weather.UnavailableReason ?? "未说明"));

        text.AppendLine();
        text.AppendLine("问题与缺测提示：");
        if (report.Issues.Count == 0)
        {
            text.AppendLine("  （无额外问题）");
        }
        else
        {
            foreach (var issue in report.Issues)
                text.AppendLine($"  - {issue.Code}：{issue.Message}");
        }

        text.AppendLine();
        text.AppendLine($"接地记录（{report.Touchdowns.Count} 次）：");
        if (report.Touchdowns.Count == 0)
            text.AppendLine("  未识别到可靠的空中到地面转换，未生成接地指标。");
        foreach (var touchdown in report.Touchdowns)
        {
            text.AppendLine($"第 {touchdown.TouchdownNumber} 次接地（组 {touchdown.GroupNumber}，{KindLabel(touchdown.Kind)}）");
            Append(text, "  接地时间(UTC)", touchdown.TouchdownTimestampUtc.ToString("O"));
            Append(text, "  证据间隔(秒)", touchdown.EvidenceGapSeconds.ToString("0.##"));
            Append(text, "  接地后复飞", touchdown.GoAroundAfterTouchdown ? "是" : "否");
            foreach (var metric in touchdown.Metrics)
                Append(text, "  " + MetricLabel(metric.Kind),
                    metric.Availability == LandingMetricAvailability.Available
                        ? $"{metric.Value?.ToString("0.###")} {metric.Unit}".Trim()
                        : $"缺测（{MissingReasonLabel(metric.MissingReason)}）");
            Append(text, "  评分", touchdown.Scoring.Status == LandingScoringStatus.Unavailable
                ? "不可用：" + (touchdown.Scoring.UnavailableReason ?? "未说明")
                : $"{ScoreStatusLabel(touchdown.Scoring.Status)}；规则集 {touchdown.Scoring.RuleSetId} v{touchdown.Scoring.RuleVersion}；综合分 {touchdown.Scoring.OverallScore?.ToString("0.##") ?? "未给出"}；通过={(touchdown.Scoring.Passed ? "是" : "否")}；安全限制失败={(touchdown.Scoring.SafetyFailed ? "是" : "否")}");
            if (touchdown.Scoring.UnavailableReason is not null
                && touchdown.Scoring.Status != LandingScoringStatus.Unavailable)
                Append(text, "  评分不足原因", touchdown.Scoring.UnavailableReason);
            foreach (var rule in touchdown.Scoring.RuleResults)
                Append(text, "  规则 " + rule.Code,
                    $"{RuleStatusLabel(rule.Status)}；实测 {rule.Value?.ToString("0.###") ?? "缺测"} {rule.Unit}；限值 [{rule.Minimum?.ToString("0.###") ?? "—"}, {rule.Maximum?.ToString("0.###") ?? "—"}]；依据 {(string.IsNullOrWhiteSpace(rule.EvidenceReference) ? "未标明" : rule.EvidenceReference)}");
            text.AppendLine();
        }

        text.AppendLine($"复飞记录（{report.GoArounds.Count} 次）：");
        foreach (var goAround in report.GoArounds)
            text.AppendLine($"  样本 {goAround.SampleIndex}，{goAround.TimestampUtc:O}");
        if (report.GoArounds.Count == 0)
            text.AppendLine("  无");

        return text.ToString();
    }

    private static void Append(StringBuilder text, string label, string? value)
    {
        text.Append(label).Append('：').AppendLine(string.IsNullOrWhiteSpace(value) ? "未提供" : value);
    }

    private static string KindLabel(LandingTouchdownKind kind) => kind switch
    {
        LandingTouchdownKind.Normal => "正常接地",
        LandingTouchdownKind.Bounce => "弹跳",
        LandingTouchdownKind.SubsequentLanding => "再次着陆",
        _ => kind.ToString()
    };

    private static string MetricLabel(LandingMetricKind kind) => kind switch
    {
        LandingMetricKind.VerticalSpeedFpm => "接地垂速",
        LandingMetricKind.GroundSpeedKnots => "地速",
        LandingMetricKind.PitchDegrees => "俯仰",
        LandingMetricKind.RollDegrees => "坡度",
        LandingMetricKind.TouchdownLatitudeDegrees => "接地点纬度",
        LandingMetricKind.TouchdownLongitudeDegrees => "接地点经度",
        LandingMetricKind.AlongRunwayMeters => "沿跑道距离",
        LandingMetricKind.CenterlineDeviationMeters => "中线偏差（右为正）",
        LandingMetricKind.GearDown => "起落架放下",
        LandingMetricKind.FlapsDegrees => "襟翼",
        LandingMetricKind.SpoilersDeployed => "扰流板",
        _ => kind.ToString()
    };

    private static string MissingReasonLabel(LandingMetricMissingReason reason) => reason switch
    {
        LandingMetricMissingReason.None => "无",
        LandingMetricMissingReason.NotObserved => "未观测",
        LandingMetricMissingReason.InvalidValue => "数值无效",
        LandingMetricMissingReason.RunwayGeometryUnavailable => "未提供跑道几何",
        LandingMetricMissingReason.RunwayGeometryInvalid => "跑道几何无效",
        LandingMetricMissingReason.RunwayGeometryMismatch => "跑道几何不匹配",
        _ => reason.ToString()
    };

    private static string ScoreStatusLabel(LandingScoringStatus status) => status switch
    {
        LandingScoringStatus.Unavailable => "不可用",
        LandingScoringStatus.Incomplete => "不完整",
        LandingScoringStatus.Complete => "完整",
        _ => status.ToString()
    };

    private static string RuleStatusLabel(LandingRuleEvaluationStatus status) => status switch
    {
        LandingRuleEvaluationStatus.Passed => "通过",
        LandingRuleEvaluationStatus.Failed => "未通过",
        LandingRuleEvaluationStatus.Missing => "缺测",
        _ => status.ToString()
    };
    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (RequestPanel is null || AdvancedModeCheckBox is null) return;
        RequestPanel.Visibility = AdvancedModeCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

}
