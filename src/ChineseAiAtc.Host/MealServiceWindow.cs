using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// MOD-25 offline meal-service console. It controls the deterministic meal state,
/// the shared audio queue and the per-aircraft Host workspace. It does not synthesize
/// or play real speech and does not talk to MSFS.
/// </summary>
public sealed class MealServiceWindow : Window
{
    private readonly HostSessionWorkspace _sessions;
    private readonly HostMealServiceWorkspace _workspace;
    private readonly string _key;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, FontSize = 15 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _contents = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly CheckBox _auto = new() { Content = "巡航阶段自动开始", IsChecked = true, Margin = new Thickness(0, 8, 0, 0) };
    private readonly ComboBox _language = new() { Width = 110, Margin = new Thickness(6, 0, 0, 0) };
    private readonly TextBox _output = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 170,
        Margin = new Thickness(0, 8, 0, 0)
    };

    public MealServiceWindow(
        HostSessionWorkspace sessions,
        HostMealServiceWorkspace workspace,
        string aircraftKey)
    {
        ProductWindowChrome.Apply(this);
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _key = aircraftKey?.Trim() ?? throw new ArgumentNullException(nameof(aircraftKey));
        if (string.IsNullOrWhiteSpace(_key))
        {
            throw new ArgumentException("航空器会话不能为空。", nameof(aircraftKey));
        }

        Title = "送餐广播（离线状态与队列）";
        Width = 820;
        Height = 760;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "离线控制台：仅记录状态并写入统一 Global Audio Manager 队列，不接真实语音、音频输出或模拟器。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = System.Windows.Media.Brushes.LightSteelBlue
        });
        panel.Children.Add(_summary);

        var autoPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        autoPanel.Children.Add(_auto);
        _auto.Checked += (_, _) => _workspace.SetAutoStartEnabled(true);
        _auto.Unchecked += (_, _) => _workspace.SetAutoStartEnabled(false);
        autoPanel.Children.Add(new TextBlock
        {
            Text = "广播语言",
            Margin = new Thickness(24, 4, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        _language.Items.Add("中文");
        _language.Items.Add("英文");
        _language.SelectedIndex = 0;
        _language.SelectionChanged += (_, _) =>
        {
            if (_language.SelectedIndex is 0 or 1)
            {
                _workspace.SetAutomaticLanguage(SelectedLanguage());
            }
        };
        autoPanel.Children.Add(_language);
        panel.Children.Add(autoPanel);

        var servicePanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        servicePanel.Children.Add(MakeButton("开始送餐", (_, _) => Run(() => Format(
            _workspace.Start(_key, MealServiceStartSource.Manual, SelectedLanguage())))));
        servicePanel.Children.Add(MakeButton("餐食广播", (_, _) => Run(() => Format(
            _workspace.QueueContent(_key, MealServiceContent.Meal, SelectedLanguage())))));
        servicePanel.Children.Add(MakeButton("饮品广播", (_, _) => Run(() => Format(
            _workspace.QueueContent(_key, MealServiceContent.Beverage, SelectedLanguage())))));
        servicePanel.Children.Add(MakeButton("特殊餐广播", (_, _) => Run(() => Format(
            _workspace.QueueContent(_key, MealServiceContent.SpecialMeal, SelectedLanguage())))));
        panel.Children.Add(servicePanel);

        var pausePanel = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        pausePanel.Children.Add(MakeButton("手动暂停", (_, _) => Run(() => Format(
            _workspace.Pause(_key, MealServicePauseReason.Manual, SelectedLanguage())))));
        pausePanel.Children.Add(MakeButton("恢复服务", (_, _) => Run(() => Format(
            _workspace.Resume(_key, SelectedLanguage())))));
        pausePanel.Children.Add(MakeButton("颠簸暂停", (_, _) => Run(() => Format(
            _workspace.SetTurbulence(_key, true, SelectedLanguage())))));
        pausePanel.Children.Add(MakeButton("解除颠簸", (_, _) => Run(() => Format(
            _workspace.SetTurbulence(_key, false, SelectedLanguage())))));
        pausePanel.Children.Add(MakeButton("安全暂停", (_, _) => Run(() => Format(
            _workspace.SetSafetyEvent(_key, true, SelectedLanguage())))));
        pausePanel.Children.Add(MakeButton("解除安全事件", (_, _) => Run(() => Format(
            _workspace.SetSafetyEvent(_key, false, SelectedLanguage())))));
        panel.Children.Add(pausePanel);

        var endPanel = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        endPanel.Children.Add(MakeButton("结束送餐", (_, _) => Run(() => Format(
            _workspace.End(_key, SelectedLanguage())))));
        endPanel.Children.Add(MakeButton("为下一航班重置", (_, _) => Run(() => Format(
            _workspace.ResetForNextFlight(_key)))));
        endPanel.Children.Add(MakeButton("模拟开始下一段音频", (_, _) => Run(SimulateStartNext)));
        endPanel.Children.Add(MakeButton("模拟完成当前播报", (_, _) => Run(SimulateComplete)));
        panel.Children.Add(endPanel);

        panel.Children.Add(_contents);
        panel.Children.Add(_status);
        panel.Children.Add(_output);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
        Refresh();
    }

    private AtcPhraseologyLanguage SelectedLanguage() => _language.SelectedIndex == 1
        ? AtcPhraseologyLanguage.English
        : AtcPhraseologyLanguage.Chinese;

    private string SimulateStartNext()
    {
        var result = _workspace.TryStartNextAudio();
        return result.IsAccepted
            ? $"已开始下一段音频：{result.Request?.RequestId}（{result.Request?.Role}）"
            : $"开始失败：{result.Message}";
    }

    private string SimulateComplete()
    {
        var result = _workspace.CompleteCurrentAudio();
        return result is null
            ? "当前没有可完成的音频。"
            : result.IsAccepted
                ? "已模拟完成当前播报。"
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
            {
                _output.Text = _output.Text[..6000];
            }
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
        _workspace.Audio.PruneExpiredPending(DateTimeOffset.UtcNow);
        var snapshot = _workspace.GetSnapshot(_key);
        var service = snapshot.Service;
        var reasons = service.PauseReasons == MealServicePauseReason.None
            ? "无"
            : string.Join("、", Enum.GetValues<MealServicePauseReason>()
                .Where(reason => reason != MealServicePauseReason.None && service.PauseReasons.HasFlag(reason))
                .Select(MealServiceText.Reason));
        _summary.Text = summary is null
            ? $"{_key}（会话不存在）"
            : $"{summary.Callsign} / {_key}　阶段：{AtcLabels.Phase(summary.CurrentFlightPhase)}　" +
              $"自动开始：{(_auto.IsChecked == true ? "开" : "关")}\r\n" +
              $"送餐状态：{service.Status}　暂停原因：{reasons}　" +
              $"开始来源：{(service.StartSource is { } source ? SourceLabel(source) : "无")}　" +
              $"本次服务：{(string.IsNullOrEmpty(service.ServiceId) ? "无" : service.ServiceId)}\r\n" +
              $"音频队列：待播 {_workspace.Audio.PendingCount}　播放中 {_workspace.Audio.ActivePlaybacks.Count}";

        _contents.Text = "已播报内容：" + (service.AnnouncedContents.Count == 0
            ? "无"
            : string.Join("、", service.AnnouncedContents.Select(ContentLabel))) +
            $"\r\n最近内容：{(service.LastContent is { } last ? ContentLabel(last) : "无")}";

        if (snapshot.LastOperation is { } operation)
        {
            _status.Text = $"{operation.Status}：{operation.Message}";
        }

        if (!string.IsNullOrWhiteSpace(_workspace.LastError))
        {
            _status.Text += $"\n最近错误：{_workspace.LastError}";
        }
    }

    private static string SourceLabel(MealServiceStartSource source) => source == MealServiceStartSource.Automatic
        ? "自动"
        : "手动";

    private static string ContentLabel(MealServiceContent content) => content switch
    {
        MealServiceContent.Meal => "餐食",
        MealServiceContent.Beverage => "饮品",
        MealServiceContent.SpecialMeal => "特殊餐",
        _ => content.ToString()
    };

    private static string Format(MealServiceOperationResult result) =>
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
