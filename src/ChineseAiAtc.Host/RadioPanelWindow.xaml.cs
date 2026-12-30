using System.IO;
using System.Windows;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class RadioPanelWindow : Window
{
    private readonly HostRadioPanelWorkspace _radios;
    private readonly HostSessionWorkspace _sessions;
    private readonly LiveAirportBridgeSupervisor? _bridgeSupervisor;
    private readonly DispatcherTimer _timer;
    private readonly Action<string>? _handoffLog;
    private bool _refreshing;
    private bool _startingHandoff;
    private RadioUnit? _selectedTransmit;
    private RadioPanelShortcutAnalysis? _shortcutPreview;

    public RadioPanelWindow(
        HostRadioPanelWorkspace radios,
        HostSessionWorkspace sessions,
        string? preferredAircraftKey = null,
        LiveAirportBridgeSupervisor? bridgeSupervisor = null,
        Action<string>? handoffLog = null)
    {
        InitializeComponent();
        _radios = radios;
        _sessions = sessions;
        _bridgeSupervisor = bridgeSupervisor;
        _handoffLog = handoffLog;

        _refreshing = true;
        PttKeyBox.Text = radios.Shortcuts.PttKey;
        ReadbackKeyBox.Text = radios.Shortcuts.ReadbackKey;
        FrequencyTransferKeyBox.Text = radios.Shortcuts.FrequencyTransferKey;
        ShortcutStatusText.Text = radios.ShortcutLoadStatus;

        var choices = sessions.Sessions
            .Select(summary => new AircraftChoice(
                summary.AircraftKey, $"{summary.Callsign}（{summary.AircraftKey}）"))
            .ToList();
        if (choices.Count == 0)
            choices.Add(new AircraftChoice(string.Empty, "（无会话）"));
        AircraftCombo.ItemsSource = choices;
        AircraftCombo.SelectedItem =
            choices.FirstOrDefault(choice => choice.Key == preferredAircraftKey) ?? choices[0];
        TransmitCombo.SelectedIndex = 0;
        _refreshing = false;

        RefreshPanel();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += Timer_Tick;
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
    }

    private void Timer_Tick(object? sender, EventArgs e) => RefreshPanel();

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshPanel();

    private async void TuneButton_Click(object sender, RoutedEventArgs e)
    {
        if (_sessions.RadioHandoffs?.OwnsRadio == true)
        {
            TuneStatusText.Text = "V2 已接管无线电控制，禁止直调活动频率。";
            return;
        }
        TuneStatusText.Text = "正在等待 Bridge 校验调谐请求…";
        if (_bridgeSupervisor?.CurrentSession is not LiveAirportBridgeHost host)
        {
            TuneStatusText.Text = "未连接 Bridge 会话，无法发出调谐请求。";
            return;
        }
        var unit = TuneUnitCombo.SelectedIndex == 1 ? RadioUnit.COM2 : RadioUnit.COM1;
        if (!HostRadioTuneRequestBuilder.TryBuild(
                _radios.LatestTelemetry, unit, TuneTargetBox.Text, DateTimeOffset.UtcNow,
                out var request, out var message))
        {
            TuneStatusText.Text = message;
            return;
        }

        TuneButton.IsEnabled = false;
        try
        {
            var result = await host.TuneActiveFrequencyAsync(
                request!.Unit, request.ExpectedKhz, request.TargetKhz);
            TuneStatusText.Text = result.Accepted
                ? $"Bridge 已接受 {request.Unit} 调谐到 {request.TargetKhz / 1000m:0.000} MHz（id {result.Id}，代次 {result.Generation}）。"
                : $"Bridge 拒绝 {request.Unit} 调谐：{result.Reason}";
            RefreshPanel();
        }
        catch (Exception error) when (error is IOException or InvalidOperationException
            or ObjectDisposedException or TimeoutException or OperationCanceledException)
        {
            TuneStatusText.Text = $"调谐请求未完成：{error.Message}";
        }
        finally
        {
            TuneButton.IsEnabled = true;
        }
    }

    private async void BeginHandoffButton_Click(object sender, RoutedEventArgs e)
    {
        if (_startingHandoff || _sessions.RadioHandoffs is not { } workspace
            || AircraftCombo.SelectedItem is not AircraftChoice { Key.Length: > 0 } selected) return;
        _startingHandoff = true;
        AircraftCombo.IsEnabled = false;
        BeginHandoffButton.IsEnabled = false;
        CancelHandoffButton.IsEnabled = true;
        HandoffPhraseText.Text = "";
        try
        {
            var result = await workspace.BeginAsync(selected.Key);
            HandoffStatusText.Text = result.Describe();
            if (result.NewPhraseology is { } phrase)
            {
                HandoffPhraseText.Text = phrase + " 请返回主窗口选中同一会话完整复诵（可用 ICAO 呼号或原话术呼号）。";
                _handoffLog?.Invoke($"移交话术（未播报）：{phrase}");
            }
            else _handoffLog?.Invoke(result.Describe());
        }
        finally { _startingHandoff = false; AircraftCombo.IsEnabled = true; RefreshPanel(); }
    }

    private void CancelHandoffButton_Click(object sender, RoutedEventArgs e)
    {
        if (AircraftCombo.SelectedItem is AircraftChoice { Key.Length: > 0 } selected)
            _sessions.RadioHandoffs?.Cancel(selected.Key);
        HandoffPhraseText.Text = "";
        RefreshPanel();
    }

    private void AircraftCombo_SelectionChanged(object sender, EventArgs e)
    {
        if (!_refreshing) RefreshPanel();
    }

    private void TransmitCombo_SelectionChanged(object sender, EventArgs e)
    {
        _selectedTransmit = TransmitCombo.SelectedIndex switch
        {
            1 => RadioUnit.COM1,
            2 => RadioUnit.COM2,
            _ => null
        };
        if (!_refreshing) RefreshPanel();
    }

    private void SaveShortcutsButton_Click(object sender, RoutedEventArgs e)
    {
        var settings = new HostRadioPanelShortcutSettings
        {
            PttKey = PttKeyBox.Text.Trim(),
            ReadbackKey = ReadbackKeyBox.Text.Trim(),
            FrequencyTransferKey = FrequencyTransferKeyBox.Text.Trim()
        };
        if (_radios.TrySaveShortcuts(settings, out var message))
        {
            ShortcutStatusText.Text = message;
            _shortcutPreview = null;
            RefreshPanel();
        }
        else
        {
            ShortcutStatusText.Text = message;
            _shortcutPreview = HostRadioPanelShortcutSettings.Analyze(settings);
            RenderShortcutAnalysis(_shortcutPreview);
        }
    }

    private void RefreshPanel()
    {
        if (_refreshing) return;
        var selected = AircraftCombo.SelectedItem as AircraftChoice;
        var summary = selected is { Key.Length: > 0 }
            ? _sessions.GetSummary(selected.Key)
            : null;
        var view = _radios.Build(
            selected?.Key ?? string.Empty, summary, _selectedTransmit, DateTimeOffset.UtcNow);
        Render(view);
        var handoff = _sessions.RadioHandoffs?.GetStatus(selected?.Key);
        HandoffStatusText.Text = handoff?.Describe() ?? "尚未接入真实 COM/控制器，移交不可用。";
        BeginHandoffButton.IsEnabled = !_startingHandoff && handoff is not null
            && handoff.Stage is HostHandoffStage.Ready or HostHandoffStage.Failed
                or HostHandoffStage.Cancelled or HostHandoffStage.Completed;
        CancelHandoffButton.IsEnabled = _startingHandoff || handoff?.Stage is HostHandoffStage.AwaitingReadback
            or HostHandoffStage.Authorized or HostHandoffStage.VerifyingStandby or HostHandoffStage.VerifyingActivation;
        if (handoff?.Stage is HostHandoffStage.Cancelled or HostHandoffStage.Failed
            or HostHandoffStage.Completed or HostHandoffStage.Unavailable)
            HandoffPhraseText.Text = "";
        if (_sessions.RadioHandoffs?.OwnsRadio == true) TuneButton.IsEnabled = false;
    }

    private void Render(RadioPanelView view)
    {
        RadioDevicesText.Text = view.Devices.Count == 0
            ? "未观察到无线电数据（缺测）。"
            : string.Join(Environment.NewLine, view.Devices.Select(DescribeDevice));

        var lines = new List<string>
        {
            $"航空器会话：{(view.HasSession ? $"{view.Callsign}（{view.AircraftKey}）" : "未选择会话")}",
            $"当前席位：{FormatStation(view.ActiveStation)}",
            $"预期下一席位：{FormatStation(view.ExpectedNextStation)}",
            $"待转频交接席位：{FormatStation(view.PendingHandoffStation)}",
            $"联系状态：{view.ContactStatus} — {view.ContactText}",
            $"等待复诵：{(view.HasPendingReadback ? "是" : "否")}",
            $"模拟器发射选择：{view.SimulatorTransmitRadio?.ToString() ?? "未提供"}",
            $"面板判定发射电台：{view.SelectedTransmitRadio?.ToString() ?? "未选择"}",
            $"发射说明：{view.TransmitSummary}",
            $"无线电数据时间：{view.RadiosObservedAt?.ToLocalTime().ToString("HH:mm:ss") ?? "缺测"}"
        };
        SessionText.Text = string.Join(Environment.NewLine, lines);
        ResultText.Text = view.SendResultText;

        RenderShortcutAnalysis(_shortcutPreview ?? view.Shortcuts);

        IssuesText.Text = view.Issues.Count == 0
            ? "未发现需要处理的问题。"
            : string.Join(Environment.NewLine, view.Issues.Select(issue => "• " + issue));
        // Key errors stay visible in ordinary mode; only analysis detail is advanced.
        KeyIssuesText.Text = view.Issues.Count == 0
            ? "关键错误：无。"
            : "关键错误：" + string.Join("；", view.Issues);
    }

    private void RenderShortcutAnalysis(RadioPanelShortcutAnalysis analysis)
    {
        var shortcutLines = analysis.Bindings
            .Select(binding =>
                $"{RadioPanelShortcutAnalyzer.ActionLabel(binding.Action)}：{binding.Key}")
            .ToList();
        if (analysis.Conflicts.Count > 0)
        {
            shortcutLines.Add("发现快捷键冲突：");
            shortcutLines.AddRange(analysis.Conflicts.Select(conflict => "• " + conflict.Message));
        }
        else if (analysis.Issues.Count > 0)
        {
            shortcutLines.Add("快捷键无效：");
            shortcutLines.AddRange(analysis.Issues.Select(issue => "• " + issue));
        }
        else
        {
            shortcutLines.Add("快捷键冲突检查：未发现冲突。");
        }
        ShortcutAnalysisText.Text = string.Join(Environment.NewLine, shortcutLines);
    }

    private static string DescribeDevice(RadioPanelDeviceView device)
    {
        var transmit = string.IsNullOrWhiteSpace(device.TransmitText)
            ? string.Empty
            : $"｜{device.TransmitText}";
        return $"{device.UnitLabel}：{device.StatusText}｜主频 {device.ActiveText}｜备用 {device.StandbyText}{transmit}";
    }

    private static string FormatStation(AtcStation? station) =>
        station?.ToString() ?? "—";

    private sealed record AircraftChoice(string Key, string Display)
    {
        public override string ToString() => Display;
    }
    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        var visible = AdvancedModeCheckBox.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
        ShortcutAnalysisPanel.Visibility = visible;
    }

}
