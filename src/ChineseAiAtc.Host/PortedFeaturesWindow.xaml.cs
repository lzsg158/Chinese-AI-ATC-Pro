using System.Globalization;
using System.IO;
using System.Windows;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

/// <summary>
/// 扩展能力窗口：把移植进 Core/Host.Core 的离线规则能力（快捷回复、模板应答、
/// 指令卡与指令监视、ATIS 版次、航班记录/落地点评、OFP XML 导入、复诵评估）
/// 暴露为可操作入口。全部在本地计算，不发出管制指令，也不连接外部服务。
/// </summary>
public partial class PortedFeaturesWindow : Window
{
    private readonly HostDialogueWorkspace _dialogue;
    private readonly HostSessionWorkspace _workspace;
    private readonly HostFlightAutomationCoordinator _automation;
    private readonly HostAtisPlaybackWorkspace _atisEditions;
    private readonly HostFlightPlanCoordinator _flightPlanCoordinator;
    private readonly AtcInstructionMonitor _monitor = new();

    internal PortedFeaturesWindow(
        HostDialogueWorkspace dialogue,
        HostSessionWorkspace workspace,
        HostFlightAutomationCoordinator automation,
        HostAtisPlaybackWorkspace atisEditions,
        HostFlightPlanCoordinator flightPlanCoordinator,
        string? selectedAircraftKey)
    {
        _dialogue = dialogue ?? throw new ArgumentNullException(nameof(dialogue));
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _automation = automation ?? throw new ArgumentNullException(nameof(automation));
        _atisEditions = atisEditions ?? throw new ArgumentNullException(nameof(atisEditions));
        _flightPlanCoordinator = flightPlanCoordinator ??
            throw new ArgumentNullException(nameof(flightPlanCoordinator));
        InitializeComponent();

        QuickRoleCombo.ItemsSource = new[]
            { "Ground", "Tower", "Approach", "Departure", "Center", "Clearance Delivery" };
        QuickRoleCombo.SelectedIndex = 1;
        QuickLanguageCombo.ItemsSource = new[] { "zh", "en", "ja" };
        QuickLanguageCombo.SelectedIndex = 0;
        IntentCombo.ItemsSource = new[]
        {
            "say_again", "with_atis", "readback_ack", "request_ifr_clearance",
            "request_pushback", "request_taxi", "ready_departure",
            "request_climb", "request_descent", "initial_checkin"
        };
        IntentCombo.SelectedIndex = 0;
        MonitorRoleCombo.ItemsSource = new[] { "Ground", "Tower", "Approach", "Departure", "Center" };
        MonitorRoleCombo.SelectedIndex = 1;
        ReadbackStrictnessCombo.ItemsSource = Enum.GetNames<ReadbackStrictness>();
        ReadbackStrictnessCombo.SelectedItem = nameof(ReadbackStrictness.Standard);

        QuickCallsignBox.Text = "CCA1234";
        TemplateCallsignBox.Text = "CCA1234";
        TemplateRoleBox.Text = "Tower";
        TemplateAirportBox.Text = "ZBAA";
        TemplateTaxiwaysBox.Text = "A,B1";
        OfpAircraftKeyBox.Text = selectedAircraftKey ?? string.Empty;
        ReadbackAircraftKeyBox.Text = selectedAircraftKey ?? string.Empty;

        MonitorAltitudeBox.Text = "9000";
        MonitorHeadingBox.Text = "360";
        MonitorSpeedBox.Text = "240";
        MonitorVerticalSpeedBox.Text = "0";
        MonitorComBox.Text = "118.100";

        AtisIcaoBox.Text = "ZBAA";
        AtisAirportNameBox.Text = "北京首都";
        AtisWindDirectionBox.Text = "360";
        AtisWindSpeedBox.Text = "5";
        AtisVisibilityBox.Text = "10000";
        AtisTemperatureBox.Text = "10";
        AtisDewPointBox.Text = "2";
        AtisQnhBox.Text = "1013";
        AtisRunwayBox.Text = "36L";
    }

    private static double ParseDouble(string? text, double fallback) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;

    private static int ParseInt(string? text, int fallback) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;

    private static string? NullIfEmpty(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private void QuickMatchButton_Click(object sender, RoutedEventArgs e)
    {
        var context = new Dictionary<string, string?>
        {
            ["callsign"] = NullIfEmpty(QuickCallsignBox.Text)
        };
        var result = _dialogue.SuggestQuickReply(
            PilotTextBox.Text ?? string.Empty,
            QuickRoleCombo.SelectedItem as string ?? "Tower",
            context,
            QuickLanguageCombo.SelectedItem as string ?? "en");
        QuickResultText.Text = result is null
            ? "未匹配到快捷回复模板（自动匹配只覆盖 acknowledgement 类）。"
            : $"{result.Label}（{result.TemplateId}）：{result.Text}";
    }

    private void TemplateReplyButton_Click(object sender, RoutedEventArgs e)
    {
        var context = new AtcTemplateContext
        {
            Callsign = NullIfEmpty(TemplateCallsignBox.Text) ?? "Aircraft",
            Role = NullIfEmpty(TemplateRoleBox.Text) ?? "ATC",
            CurrentAirport = NullIfEmpty(TemplateAirportBox.Text),
            Destination = NullIfEmpty(TemplateDestinationBox.Text),
            GroundTaxiways = (TemplateTaxiwaysBox.Text ?? string.Empty)
                .Split(new[] { ',', '，', ' ', '、' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(token => token.Trim())
                .Where(token => token.Length > 0)
                .ToArray()
        };
        var reply = _dialogue.SuggestTemplateReply(
            IntentCombo.SelectedItem as string ?? "say_again", context);
        TemplateResultText.Text = string.IsNullOrEmpty(reply)
            ? "该意图在当前上下文没有模板应答。"
            : reply;
    }

    private void ExtractCardsButton_Click(object sender, RoutedEventArgs e)
    {
        var cards = AtcInstructionExtractor.Extract(InstructionTextBox.Text ?? string.Empty);
        InstructionCardsList.ItemsSource = cards
            .Select(card => $"{card.Type} · {card.Value}（{card.Label}）")
            .ToList();
    }

    private void MonitorSetInstructionButton_Click(object sender, RoutedEventArgs e)
    {
        var instruction = InstructionTextBox.Text ?? string.Empty;
        // 回拨 20 秒，使“指令后 12 秒静默”与 8 秒检查间隔在点击时已满足。
        _monitor.UpdateInstruction(instruction, DateTimeOffset.UtcNow.AddSeconds(-20));
        MonitorResultText.Text = $"已设置监视指令（{instruction.Length} 字符）。";
    }

    private void MonitorEvaluateButton_Click(object sender, RoutedEventArgs e)
    {
        var telemetry = new AtcMonitorTelemetry
        {
            IsOnGround = MonitorOnGroundCheckBox.IsChecked == true,
            AltitudeFeet = ParseDouble(MonitorAltitudeBox.Text, 0),
            HeadingDegrees = ParseDouble(MonitorHeadingBox.Text, 0),
            IndicatedAirspeedKnots = ParseDouble(MonitorSpeedBox.Text, 0),
            VerticalSpeedFpm = ParseDouble(MonitorVerticalSpeedBox.Text, 0),
            Com1FrequencyMHz = double.TryParse(MonitorComBox.Text,
                NumberStyles.Float, CultureInfo.InvariantCulture, out var frequency)
                ? frequency
                : null
        };
        var issue = _monitor.Evaluate(telemetry,
            MonitorRoleCombo.SelectedItem as string ?? "Tower", DateTimeOffset.UtcNow);
        MonitorResultText.Text = issue is null
            ? "未发现偏差（可能仍在指令后静默、检查间隔或问题冷却窗口内）。"
            : $"{issue.Type}：{issue.Detail}" +
              (string.IsNullOrEmpty(issue.InstructionText)
                  ? string.Empty
                  : $"（指令：{issue.InstructionText}）");
    }

    private void AtisUpdateButton_Click(object sender, RoutedEventArgs e)
    {
        var icao = (AtisIcaoBox.Text ?? string.Empty).Trim().ToUpperInvariant();
        if (icao.Length == 0)
        {
            AtisResultText.Text = "请输入机场 ICAO。";
            return;
        }
        var weather = new AtisWeatherInput
        {
            Icao = icao,
            AirportName = NullIfEmpty(AtisAirportNameBox.Text) ?? icao,
            WindDirectionDegrees = ParseInt(AtisWindDirectionBox.Text, 0),
            WindSpeedMetersPerSecond = ParseInt(AtisWindSpeedBox.Text, 0),
            VisibilityMeters = ParseInt(AtisVisibilityBox.Text, 10000),
            TemperatureCelsius = ParseInt(AtisTemperatureBox.Text, 0),
            DewPointCelsius = ParseInt(AtisDewPointBox.Text, 0),
            QnhHectopascals = ParseInt(AtisQnhBox.Text, 1013),
            ActiveRunway = (AtisRunwayBox.Text ?? string.Empty).Trim()
        };
        var frequency = double.TryParse(AtisFrequencyBox.Text,
            NumberStyles.Float, CultureInfo.InvariantCulture, out var mhz)
            ? mhz
            : (double?)null;
        var update = _atisEditions.UpdateWeatherEdition(
            weather, icao, weather.AirportName, frequency);
        var edition = update.Edition;
        AtisResultText.Text =
            $"信息 {edition.InformationLetter}（{edition.InformationCode}），版次 {edition.EditionNumber}，" +
            (update.Changed ? "运行要素变化已更新" : "运行要素未变沿用") +
            (update.PreviousInformationCode is null
                ? string.Empty
                : $"，上一信息码 {update.PreviousInformationCode}") + "\n" +
            edition.Text.ChineseText + "\n" +
            edition.Text.EnglishText;
    }

    private void RecorderRefreshButton_Click(object sender, RoutedEventArgs e)
    {
        var report = _automation.RecorderReport;
        if (report is null)
        {
            RecorderResultText.Text =
                "暂无航班报告：需要遥测出现起飞、落地与关车，且时长不少于 60 秒。";
            return;
        }
        RecorderResultText.Text =
            $"{report.ReportId}：时长 {report.DurationMinutes:0.0} 分钟，" +
            $"最大高度 {report.MaxAltitudeFeet:0} ft，最大空速 {report.MaxAirspeedKnots:0} kt，" +
            $"最大垂直速度 {report.MaxVerticalSpeedFpm:0} fpm，" +
            $"接地 G {(report.LandingGNumber?.ToString("0.00", CultureInfo.InvariantCulture) ?? "—")}，" +
            $"弹跳 {report.Bounces} 次，数据点 {report.DataPoints}，乘客反应 {report.Reaction}。";
    }

    private void LandingReviewButton_Click(object sender, RoutedEventArgs e)
    {
        var review = _automation.ReviewLastLanding();
        if (review is null)
        {
            LandingReviewText.Text = "暂无可点评的着陆记录。";
            return;
        }
        LandingReviewText.Text = $"{review.Score}\n{review.Comment}" +
            (review.Issues.Count > 0 ? "\n" + string.Join("\n", review.Issues) : string.Empty);
    }

    private void OfpPickButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "SimBrief OFP XML (*.xml)|*.xml|所有文件 (*.*)|*.*",
            Title = "选择 SimBrief OFP XML"
        };
        if (dialog.ShowDialog(this) == true)
            OfpPathBox.Text = dialog.FileName;
    }

    private void OfpImportButton_Click(object sender, RoutedEventArgs e)
    {
        var key = (OfpAircraftKeyBox.Text ?? string.Empty).Trim();
        if (key.Length == 0)
        {
            OfpResultText.Text = "请先填写航空器键（需在主界面建立会话）。";
            return;
        }
        if (string.IsNullOrWhiteSpace(OfpPathBox.Text))
        {
            OfpResultText.Text = "请先选择 OFP XML 文件。";
            return;
        }
        if (OfpConfirmCheckBox.IsChecked != true)
        {
            OfpResultText.Text = "请先勾选确认已检查文件内容。";
            return;
        }
        string xml;
        try
        {
            xml = File.ReadAllText(OfpPathBox.Text);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            OfpResultText.Text = "读取文件失败：" + error.Message;
            return;
        }
        if (xml.Length > 8_000_000)
        {
            OfpResultText.Text = "文件超过 8,000,000 字符上限，未导入。";
            return;
        }
        var result = _flightPlanCoordinator.ImportOfflineOfpXml(key, xml, userConfirmed: true);
        OfpResultText.Text = result.Message +
            (result.Plan is { } plan
                ? $"\n来源：{plan.SourceDisclosure}；状态 {plan.Status}；航路点 {plan.Navlog.Count} 个"
                : string.Empty);
        if (result.Plan is { } accepted && accepted.Issues.Count > 0)
            OfpResultText.Text += "\n" + string.Join("\n",
                accepted.Issues.Take(5).Select(issue => $"{issue.Code}：{issue.Message}"));
    }

    private void ReadbackEvaluateButton_Click(object sender, RoutedEventArgs e)
    {
        var key = (ReadbackAircraftKeyBox.Text ?? string.Empty).Trim();
        if (key.Length == 0)
        {
            ReadbackResultText.Text = "请先填写航空器键。";
            return;
        }
        var strictness = Enum.TryParse<ReadbackStrictness>(
            ReadbackStrictnessCombo.SelectedItem as string, out var parsed)
            ? parsed
            : ReadbackStrictness.Standard;
        var evaluation = _workspace.EvaluateReadback(key, ReadbackTextBox.Text ?? string.Empty, strictness);
        if (evaluation is null)
        {
            ReadbackResultText.Text = "没有待复诵指令或找不到该会话。";
            return;
        }
        var lines = new List<string>
        {
            $"状态：{evaluation.Status}" +
            (evaluation.NeedsConfirmation ? "（需要飞行员确认）" : string.Empty) +
            $"，置信度 {evaluation.Confidence:0.00}"
        };
        lines.AddRange(evaluation.Items.Select(item =>
            $"{item.Label}：期望「{item.Expected}」，听到「{item.Heard ?? "—"}」→ {item.Outcome}" +
            (item.NeedsConfirmation ? "（近音，需确认）" : string.Empty)));
        if (!string.IsNullOrEmpty(evaluation.CorrectionText))
            lines.Add("纠正：" + evaluation.CorrectionText);
        ReadbackResultText.Text = string.Join("\n", lines);
    }
}
