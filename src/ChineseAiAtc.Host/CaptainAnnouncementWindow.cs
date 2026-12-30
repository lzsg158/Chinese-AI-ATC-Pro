using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// MOD-23 offline captain announcement console. It exposes automatic phase
/// announcements, manual announcements and pause/resume/repeat/stop controls over
/// the shared audio queue. It does not synthesize speech or connect to real audio.
/// </summary>
public sealed class CaptainAnnouncementWindow : Window
{
    private readonly HostSessionWorkspace _sessions;
    private readonly HostCaptainAnnouncementWorkspace _announcements;
    private readonly string _key;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, FontSize = 15 };
    private readonly TextBlock _last = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly CheckBox _auto = new() { Content = "自动跟随飞行阶段", IsChecked = true, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _delay = new() { Width = 80, MaxLength = 5, Text = "30" };
    private readonly TextBox _diversion = new() { Width = 100, MaxLength = 40, Text = "RJTT" };
    private readonly TextBox _output = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 180,
        Margin = new Thickness(0, 8, 0, 0)
    };

    public CaptainAnnouncementWindow(
        HostSessionWorkspace sessions,
        HostCaptainAnnouncementWorkspace announcements,
        string aircraftKey)
    {
        ProductWindowChrome.Apply(this);
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _announcements = announcements ?? throw new ArgumentNullException(nameof(announcements));
        _key = aircraftKey?.Trim() ?? throw new ArgumentNullException(nameof(aircraftKey));
        if (string.IsNullOrWhiteSpace(_key))
            throw new ArgumentException("航空器会话不能为空。", nameof(aircraftKey));

        Title = "机长广播（离线队列与控制）";
        Width = 760;
        Height = 650;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "离线队列预览：未连接真实语音输出。自动与手动广播都进入统一 Global Audio Manager 队列。登机广播由乘务长频道播出，其余由机长频道播出。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = System.Windows.Media.Brushes.LightSteelBlue
        });
        panel.Children.Add(_summary);
        panel.Children.Add(_last);
        panel.Children.Add(_auto);
        _auto.Checked += (_, _) => _announcements.SetAutoPhaseEnabled(true);
        _auto.Unchecked += (_, _) => _announcements.SetAutoPhaseEnabled(false);

        var phaseButtons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        phaseButtons.Children.Add(MakeButton("播报当前阶段", (_, _) => Run(AnnounceCurrentPhase)));
        phaseButtons.Children.Add(MakeButton("暂停", (_, _) => Run(() => Format(_announcements.Pause(_key)))));
        phaseButtons.Children.Add(MakeButton("继续", (_, _) => Run(() => Format(_announcements.Resume(_key)))));
        phaseButtons.Children.Add(MakeButton("重播上一条", (_, _) => Run(() => Format(_announcements.Repeat(_key)))));
        phaseButtons.Children.Add(MakeButton("停止", (_, _) => Run(() => Format(_announcements.Stop(_key)))));
        panel.Children.Add(phaseButtons);

        var scenarioPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        scenarioPanel.Children.Add(new TextBlock { Text = "延误分钟", VerticalAlignment = VerticalAlignment.Center });
        scenarioPanel.Children.Add(_delay);
        scenarioPanel.Children.Add(MakeButton("播报延误", (_, _) => Run(AnnounceDelay)));
        panel.Children.Add(scenarioPanel);

        var diversionPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        diversionPanel.Children.Add(new TextBlock { Text = "备降机场", VerticalAlignment = VerticalAlignment.Center });
        diversionPanel.Children.Add(_diversion);
        diversionPanel.Children.Add(MakeButton("播报备降", (_, _) => Run(AnnounceDiversion)));
        diversionPanel.Children.Add(MakeButton("播报颠簸", (_, _) => Run(AnnounceTurbulence)));
        diversionPanel.Children.Add(MakeButton("作废全部场景", (_, _) => Run(InvalidateScenarios)));
        panel.Children.Add(diversionPanel);

        panel.Children.Add(_status);
        panel.Children.Add(_output);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
        Refresh();
    }

    private string AnnounceCurrentPhase()
    {
        return Format(_announcements.QueueCurrentPhase(_key));
    }

    private string AnnounceDelay()
    {
        if (!int.TryParse(_delay.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes))
            return "请输入整数延误分钟数（1–1440）。";
        return Format(_announcements.QueueManual(
            _key,
            CaptainAnnouncementKind.Delay,
            new CaptainAnnouncementInput
            {
                Source = CaptainAnnouncementInputSource.PilotOrOperator,
                DelayMinutes = minutes
            }));
    }

    private string AnnounceDiversion() => Format(_announcements.QueueManual(
        _key,
        CaptainAnnouncementKind.Diversion,
        new CaptainAnnouncementInput
        {
            Source = CaptainAnnouncementInputSource.PilotOrOperator,
            DiversionAirport = _diversion.Text
        }));

    private string AnnounceTurbulence() => Format(_announcements.QueueManual(
        _key,
        CaptainAnnouncementKind.Turbulence,
        new CaptainAnnouncementInput
        {
            Source = CaptainAnnouncementInputSource.PilotOrOperator
        }));

    private string InvalidateScenarios()
    {
        var removed = 0;
        removed += _announcements.InvalidateScenario(_key, CaptainAnnouncementKind.Delay);
        removed += _announcements.InvalidateScenario(_key, CaptainAnnouncementKind.Turbulence);
        removed += _announcements.InvalidateScenario(_key, CaptainAnnouncementKind.Diversion);
        return $"已作废 {removed} 条场景广播队列项；再次播报需要重新提供有效输入。";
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
        _summary.Text = summary is null
            ? $"{_key}（会话不存在）"
            : $"{summary.Callsign} / {_key}　阶段：{AtcLabels.Phase(summary.CurrentFlightPhase)}　" +
              $"自动：{(_auto.IsChecked == true ? "开" : "关")}　队列：{_announcements.Audio.PendingCount}　" +
              $"播放中：{_announcements.Audio.ActivePlaybacks.Count}";
        var lastEnqueue = snapshot.LastEnqueue is null
            ? "尚无广播记录。"
            : $"最近广播：{snapshot.LastEnqueue.Kind} / {snapshot.LastEnqueue.Status} / {snapshot.LastEnqueue.Message}";
        var lastControl = snapshot.LastControl is null
            ? string.Empty
            : $"\n最近控制：{snapshot.LastControl.Status} / {snapshot.LastControl.Message}";
        _last.Text = lastEnqueue + lastControl;
    }

    private static string Format(CaptainAnnouncementEnqueueResult result) =>
        $"{result.Status}：{result.Message}";

    private static string Format(CaptainAnnouncementControlResult result) =>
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
