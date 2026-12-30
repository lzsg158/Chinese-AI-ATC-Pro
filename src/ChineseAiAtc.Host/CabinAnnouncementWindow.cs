using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// MOD-24 offline cabin announcement console. It shows the automatic phase announcements
/// and provides manual bilingual public-address controls over the shared Global Audio
/// Manager. The simulation buttons move the next segment on/off the offline audio queue;
/// they do not synthesize or play real speech.
/// </summary>
public sealed class CabinAnnouncementWindow : Window
{
    private readonly HostSessionWorkspace _sessions;
    private readonly HostCabinAnnouncementWorkspace _announcements;
    private readonly string _key;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, FontSize = 15 };
    private readonly TextBlock _last = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _segments = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly CheckBox _auto = new() { Content = "自动跟随飞行阶段", IsChecked = true, Margin = new Thickness(0, 8, 0, 0) };
    private readonly ComboBox _language = new() { Width = 110, Margin = new Thickness(6, 0, 0, 0) };
    private readonly TextBox _output = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 160,
        Margin = new Thickness(0, 8, 0, 0)
    };

    public CabinAnnouncementWindow(
        HostSessionWorkspace sessions,
        HostCabinAnnouncementWorkspace announcements,
        string aircraftKey)
    {
        ProductWindowChrome.Apply(this);
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _announcements = announcements ?? throw new ArgumentNullException(nameof(announcements));
        _key = aircraftKey?.Trim() ?? throw new ArgumentNullException(nameof(aircraftKey));
        if (string.IsNullOrWhiteSpace(_key))
            throw new ArgumentException("航空器会话不能为空。", nameof(aircraftKey));

        Title = "客舱广播（离线队列与控制）";
        Width = 820;
        Height = 700;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "离线队列预览：未连接真实语音输出。自动与手动广播都走统一 Global Audio Manager；每段仅在上一段完成后入队。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = System.Windows.Media.Brushes.LightSteelBlue
        });
        panel.Children.Add(_summary);
        panel.Children.Add(_last);
        panel.Children.Add(_segments);
        panel.Children.Add(_auto);
        _auto.Checked += (_, _) => _announcements.SetAutoPhaseEnabled(true);
        _auto.Unchecked += (_, _) => _announcements.SetAutoPhaseEnabled(false);

        var languagePanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        languagePanel.Children.Add(new TextBlock { Text = "广播语言", VerticalAlignment = VerticalAlignment.Center });
        _language.Items.Add("中文");
        _language.Items.Add("英文");
        _language.Items.Add("中英双语");
        _language.SelectedIndex = 2;
        languagePanel.Children.Add(_language);
        panel.Children.Add(languagePanel);

        var manualPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        manualPanel.Children.Add(MakeButton("播报欢迎", (_, _) => Run(() => Format(Start(CabinAnnouncementKind.Welcome)))));
        manualPanel.Children.Add(MakeButton("安全须知", (_, _) => Run(() => Format(Start(CabinAnnouncementKind.SafetyBriefing)))));
        manualPanel.Children.Add(MakeButton("空中服务", (_, _) => Run(() => Format(Start(CabinAnnouncementKind.InFlightService)))));
        manualPanel.Children.Add(MakeButton("到达准备", (_, _) => Run(() => Format(Start(CabinAnnouncementKind.ArrivalPreparation)))));
        panel.Children.Add(manualPanel);

        var controlPanel = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        controlPanel.Children.Add(MakeButton("暂停", (_, _) => Run(() => Format(_announcements.Pause(_key)))));
        controlPanel.Children.Add(MakeButton("继续", (_, _) => Run(() => Format(_announcements.Resume(_key)))));
        controlPanel.Children.Add(MakeButton("重播上一条", (_, _) => Run(() => Format(_announcements.Repeat(_key)))));
        controlPanel.Children.Add(MakeButton("停止", (_, _) => Run(() => Format(_announcements.Stop(_key)))));
        controlPanel.Children.Add(MakeButton("被抢占后中断", (_, _) => Run(() => Format(_announcements.Interrupt(_key)))));
        controlPanel.Children.Add(MakeButton("恢复剩余段落", (_, _) => Run(() => Format(_announcements.ResumeInterrupted(_key)))));
        panel.Children.Add(controlPanel);

        var simulationPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        simulationPanel.Children.Add(MakeButton("模拟开始下一段", (_, _) => Run(SimulateStartNext)));
        simulationPanel.Children.Add(MakeButton("模拟完成当前段", (_, _) => Run(SimulateComplete)));
        panel.Children.Add(simulationPanel);

        panel.Children.Add(_status);
        panel.Children.Add(_output);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
        Refresh();
    }

    private CabinAnnouncementStartResult Start(CabinAnnouncementKind kind) =>
        _announcements.StartManual(_key, kind, SelectedLanguage());

    private CabinAnnouncementLanguage SelectedLanguage() => _language.SelectedIndex switch
    {
        0 => CabinAnnouncementLanguage.Chinese,
        1 => CabinAnnouncementLanguage.English,
        _ => CabinAnnouncementLanguage.Both
    };

    private string SimulateStartNext()
    {
        var result = _announcements.TryStartNextSegment(_key);
        return result.IsAccepted
            ? $"已开始下一段：{result.Request?.RequestId}（{result.Request?.Role}）"
            : $"开始失败：{result.Message}";
    }

    private string SimulateComplete()
    {
        var result = _announcements.CompleteCurrentSegment(_key);
        return result is null
            ? "当前没有属于该机客舱广播的活动段落。"
            : result.IsAccepted
                ? "已模拟完成当前段，正在检查下一段。"
                : $"完成失败：{result.Message}";
    }

    private void Run(Func<string> action)
    {
        try
        {
            var message = action();
            _status.Text = message;
            _output.Text = $"{DateTime.Now:HH:mm:ss} {message}\r\n{_output.Text}";
            if (_output.Text.Length > 6000)
                _output.Text = _output.Text[..6000];
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or NotSupportedException)
        {
            _status.Text = $"操作失败：{error.Message}";
        }

        Refresh();
    }

    private void Refresh()
    {
        var summary = _sessions.GetSummary(_key);
        _announcements.Audio.PruneExpiredPending(DateTimeOffset.UtcNow);
        var snapshot = _announcements.GetSnapshot(_key);
        var run = snapshot.Run;
        var total = run.Segments.Count;
        var index = total > 0 && run.CurrentSegmentIndex >= 0 && run.CurrentSegmentIndex < total
            ? run.CurrentSegmentIndex
            : -1;
        var current = index >= 0 ? run.Segments[index] : null;
        _summary.Text = summary is null
            ? $"{_key}（会话不存在）"
            : $"{summary.Callsign} / {_key}　阶段：{AtcLabels.Phase(summary.CurrentFlightPhase)}　" +
              $"自动：{(_auto.IsChecked == true ? "开" : "关")}　" +
              $"队列：{_announcements.Audio.PendingCount}　播放中：{_announcements.Audio.ActivePlaybacks.Count}\r\n" +
              $"客舱广播：{(run.Kind is { } kind ? KindLabel(kind) : "无")} / {run.Status}" +
              (total > 0 ? $"　进度 {(index >= 0 ? index + 1 : total)}/{total}" + (run.IsPaused ? "（已暂停）" : string.Empty) : string.Empty) +
              (current is null ? string.Empty : $"\r\n当前段：{SpeakerLabel(current.Speaker)} / {LanguageLabel(current.Language)} / {current.Status}：{current.Text}");

        var last = "尚无客舱广播记录。";
        if (snapshot.LastStart is { } start)
            last = $"最近提交：{start.Status} / {start.Message}";
        if (snapshot.LastControl is { } control)
            last += $"\n最近控制：{control.Status} / {control.Message}";
        if (!string.IsNullOrWhiteSpace(_announcements.LastError))
            last += $"\n最近错误：{_announcements.LastError}";
        _last.Text = last;

        _segments.Text = total == 0
            ? "当前没有分段。"
            : string.Join("\r\n", run.Segments.Select(segment =>
                $"{segment.Index + 1}. {SpeakerLabel(segment.Speaker)}/{LanguageLabel(segment.Language)} " +
                $"[{segment.Status}] {segment.Text}"));
    }

    private static string KindLabel(CabinAnnouncementKind kind) => kind switch
    {
        CabinAnnouncementKind.Welcome => "欢迎",
        CabinAnnouncementKind.SafetyBriefing => "安全须知",
        CabinAnnouncementKind.InFlightService => "空中服务",
        CabinAnnouncementKind.ArrivalPreparation => "到达准备",
        _ => kind.ToString()
    };

    private static string SpeakerLabel(CabinAnnouncementSpeaker speaker) =>
        speaker == CabinAnnouncementSpeaker.Purser ? "乘务长" : "乘务员";

    private static string LanguageLabel(AtcPhraseologyLanguage language) =>
        language == AtcPhraseologyLanguage.Chinese ? "中文" : "英文";

    private static string Format(CabinAnnouncementStartResult result) =>
        $"{result.Status}：{result.Message}";

    private static string Format(CabinAnnouncementControlResult result) =>
        $"{result.Status}：{result.Message}";

    private static Button MakeButton(string text, RoutedEventHandler handler)
    {
        var button = new Button
        {
            Content = text,
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(0, 0, 6, 6)
        };
        button.Click += handler;
        return button;
    }
}
