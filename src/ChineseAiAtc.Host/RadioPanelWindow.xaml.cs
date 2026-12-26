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
    private bool _refreshing;
    private RadioUnit? _selectedTransmit;
    private RadioPanelShortcutAnalysis? _shortcutPreview;

    public RadioPanelWindow(
        HostRadioPanelWorkspace radios,
        HostSessionWorkspace sessions,
        string? preferredAircraftKey = null,
        LiveAirportBridgeSupervisor? bridgeSupervisor = null)
    {
        InitializeComponent();
        _radios = radios;
        _sessions = sessions;
        _bridgeSupervisor = bridgeSupervisor;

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

    private sealed record AircraftChoice(string Key, string Display);
}
