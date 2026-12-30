using System.Windows;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

public partial class AtisPlaybackWindow : Window
{
    private readonly AtisInformationManager _atis = new();
    private readonly HostAtisPlaybackWorkspace _playback;
    private readonly HostAtisWeatherLinkage _linkage;
    private readonly LiveAirportBridgeSupervisor? _supervisor;
    private readonly DispatcherTimer _timer;

    public AtisPlaybackWindow(GlobalAudioManager audio,
        LiveAirportBridgeSupervisor? supervisor = null)
    {
        InitializeComponent();
        _supervisor = supervisor;
        _linkage = new HostAtisWeatherLinkage(_atis);
        _playback = new HostAtisPlaybackWorkspace(_atis, audio);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += (_, _) => AutoRefresh();
        Closed += (_, _) => _timer.Stop();
        _timer.Start(); AutoRefresh();
        RefreshEdition("等待机场观测自动联动，或手动载入快照。");
        RefreshAudit();
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 ATIS 快照 JSON",
            Filter = "ATIS 快照 JSON (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
            SnapshotPathTextBox.Text = dialog.FileName;
    }

    private void LoadButton_Click(object sender, RoutedEventArgs e)
    {
        if (!HostAtisSnapshotJson.TryReadFile(
                SnapshotPathTextBox.Text, out var snapshot, out var message))
        {
            StatusText.Text = message;
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var result = _atis.Sample(snapshot, now);
        var issues = result.Issues.Count == 0
            ? string.Empty
            : "；问题：" + string.Join("；", result.Issues.Select(issue =>
                $"{issue.Code}（{issue.Message}）"));
        var outcome = result.Outcome switch
        {
            AtisSampleOutcome.IssuedNewEdition => $"已发布新版次 {result.Edition?.Code}",
            AtisSampleOutcome.Unchanged => "内容未变化，沿用现有版次",
            _ => "快照被拒绝，未生成新版次"
        };
        StatusText.Text = $"{message} {outcome}{issues}";
        RefreshEdition();
    }

    private void ManualButton_Click(object sender, RoutedEventArgs e) =>
        ShowResult(_playback.RequestManual(SelectedLanguage()));

    private void AutomaticButton_Click(object sender, RoutedEventArgs e) =>
        ShowResult(_playback.RequestAutomatic(SelectedLanguage()));

    private AtcPhraseologyLanguage SelectedLanguage() =>
        LanguageCombo.SelectedIndex == 1
            ? AtcPhraseologyLanguage.English
            : AtcPhraseologyLanguage.Chinese;

    private void ShowResult(HostAtisPlaybackEntryResult result)
    {
        ResultText.Text =
            $"结果：{result.CoreResult.Status}；适配器：{result.Outcome}；" +
            $"真实播放：{(result.ActuallyPlayed ? "是" : "否")}；{result.Message}";
        RefreshEdition();
        RefreshAudit();
    }

    private void RefreshEdition(string? emptyMessage = null)
    {
        var now = DateTimeOffset.UtcNow;
        var current = _atis.Current;
        if (current is null)
        {
            EditionTextBox.Text = emptyMessage ?? "当前没有可播报的 ATIS 版次。";
            return;
        }

        var status = current.StatusAt(now, isLatest: true);
        var issues = current.Issues.Count == 0
            ? string.Empty
            : Environment.NewLine + "问题：" + string.Join("；",
                current.Issues.Select(issue => $"{issue.Code}（{issue.Message}）"));
        EditionTextBox.Text =
            $"机场：{current.AirportId}  序号：{current.Sequence}  情报代码：{current.Code}" +
            $"（{current.CodeWord}）  状态：{status}" +
            $"{Environment.NewLine}有效期：{current.ValidFrom:u} — {current.ValidUntil:u}" +
            $"{Environment.NewLine}{Environment.NewLine}{current.TextZh}" +
            $"{Environment.NewLine}{Environment.NewLine}{current.TextEn}{issues}";
    }

    private void RefreshAudit()
    {
        AuditList.ItemsSource = _playback.AuditEvents
            .Select(item => $"{item.Timestamp:HH:mm:ss} [{item.Kind}] {item.Message}")
            .ToArray();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        SnapshotPanel.Visibility = AdvancedModeCheckBox.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void AutoRefresh()
    {
        try {
            StatusText.Text = _linkage.Refresh(
                _supervisor?.LatestWeather, _supervisor?.LatestMetar,
                DateTimeOffset.UtcNow);
            RefreshEdition();
        } catch (Exception e) when (e is ObjectDisposedException or InvalidOperationException) {
            StatusText.Text = "Bridge 已关闭，ATIS 自动联动暂停，不沿用过期情报。";
        }
    }
}
