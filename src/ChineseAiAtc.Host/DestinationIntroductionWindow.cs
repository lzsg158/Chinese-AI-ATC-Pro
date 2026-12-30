using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// MOD-26 offline destination introduction console. It shows the pre-approach window,
/// the once-per-flight flag and the queued/active script over the shared audio manager.
/// The buttons simulate queue start/completion only; no TTS or cabin audio is claimed.
/// </summary>
public sealed class DestinationIntroductionWindow : Window
{
    private readonly HostSessionWorkspace _sessions;
    private readonly HostDestinationIntroductionWorkspace _introductions;
    private readonly string _key;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, FontSize = 15 };
    private readonly TextBlock _script = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _log = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 130,
        Margin = new Thickness(0, 8, 0, 0)
    };

    public DestinationIntroductionWindow(
        HostSessionWorkspace sessions,
        HostDestinationIntroductionWorkspace introductions,
        string aircraftKey)
    {
        ProductWindowChrome.Apply(this);
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _introductions = introductions ?? throw new ArgumentNullException(nameof(introductions));
        _key = aircraftKey?.Trim() ?? throw new ArgumentNullException(nameof(aircraftKey));
        if (string.IsNullOrWhiteSpace(_key))
            throw new ArgumentException("航空器会话不能为空。", nameof(aircraftKey));

        Title = "目的地介绍（下线窗口与统一音频队列）";
        Width = 780;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "仅在已确认的下降阶段、进近之前播放；进入进近即撤销剩余播报。"
                + "每航班只播一次，更改目的地、复飞或重连都不重置已播标记。"
                + "本窗口只演示统一音频队列，不连接真实语音输出。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = System.Windows.Media.Brushes.LightSteelBlue
        });
        panel.Children.Add(_summary);
        panel.Children.Add(_script);

        var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        buttons.Children.Add(MakeButton("模拟开始下一段音频", (_, _) => Run(SimulateStartNext)));
        buttons.Children.Add(MakeButton("模拟完成当前播报", (_, _) => Run(SimulateComplete)));
        buttons.Children.Add(MakeButton("刷新", (_, _) => Refresh()));
        panel.Children.Add(buttons);

        panel.Children.Add(_status);
        panel.Children.Add(_log);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
        Refresh();
    }

    private string SimulateStartNext()
    {
        var result = _introductions.TryStartNextAudio(_key);
        return result is null
            ? "当前没有待播音频。"
            : $"{result.Status}：{result.Message}";
    }

    private string SimulateComplete()
    {
        var result = _introductions.CompleteCurrentAudio(_key);
        return result is null
            ? "当前没有该机正在播放的目的地介绍。"
            : $"{result.Status}：{result.Message}";
    }

    private void Run(Func<string> action)
    {
        try
        {
            var message = action();
            _status.Text = message;
            _log.AppendText($"{DateTime.Now:HH:mm:ss} {message}{Environment.NewLine}");
            _log.ScrollToEnd();
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or NotSupportedException)
        {
            _status.Text = $"操作失败：{error.Message}";
        }
        Refresh();
    }

    private void Refresh()
    {
        var session = _sessions.GetSummary(_key);
        var host = _introductions.GetSnapshot(_key);
        var snapshot = host.Introduction;
        if (session is null)
        {
            _summary.Text = $"{_key}（会话不存在）";
            _script.Text = string.Empty;
            return;
        }

        _summary.Text =
            $"{session.Callsign} / {_key}　阶段：{AtcLabels.Phase(session.CurrentFlightPhase)}\r\n" +
            $"计划目的地：{session.ActiveFlightPlanDestination ?? "—"}　" +
            $"有效窗口：{(snapshot.IsWindowOpen ? "是" : "否")}　" +
            $"本航班已播：{(snapshot.IsIntroduced ? "是" : "否")}\r\n" +
            $"待播请求：{snapshot.PendingRequestId ?? "—"}　" +
            $"播放中：{snapshot.ActiveRequestId ?? "—"}\r\n" +
            $"统一音频队列：{_introductions.Audio.PendingCount}　" +
            $"活动播放：{_introductions.Audio.ActivePlaybacks.Count}";
        if (snapshot.CityName is null)
        {
            _script.Text = "该目的地没有项目内置文案，系统会跳过。";
        }
        else
        {
            var landmarks = snapshot.Landmarks.Count == 0
                ? "（无，通用到港文案不包含景点）"
                : string.Join("、", snapshot.Landmarks);
            _script.Text =
                $"目的地：{snapshot.DestinationIcao ?? "—"} / {snapshot.CityName}\r\n" +
                $"机场：{snapshot.AirportName ?? "—"}　记录：{snapshot.AirportRecordId ?? "—"}\r\n" +
                $"地标：{landmarks}\r\n" +
                $"中文：{snapshot.ChineseText}\r\n" +
                $"英文：{snapshot.EnglishText}\r\n" +
                $"最近状态：{snapshot.LastResult?.Status} / {snapshot.LastResult?.Message}";
        }
        if (!string.IsNullOrWhiteSpace(host.ErrorMessage))
            _script.Text += $"\r\n最近错误：{host.ErrorMessage}";
    }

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
