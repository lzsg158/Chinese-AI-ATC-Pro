using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// MOD-21 offline checklist console. It exposes the Core template state machine
/// for manual confirmation; optional automatic reading queues text into the
/// shared Global Audio Manager. It does not synthesize/play audio, read simulator
/// state, call an AI service or confirm items automatically.
/// </summary>
public sealed class CopilotChecklistWindow : Window
{
    private readonly HostCopilotChecklistWorkspace _workspace;
    private readonly HostSessionWorkspace? _sessions;
    private readonly string? _aircraftKey;
    private readonly HostCrewEventRecorder? _crewEvents;
    private readonly ComboBox _aircraftClass = new() { SelectedIndex = 0, Margin = new Thickness(0, 2, 0, 0) };
    private readonly ComboBox _phase = new() { SelectedIndex = 0, Margin = new Thickness(0, 2, 0, 0) };
    private readonly CheckBox _autoRead = new() { Content = "自动读项并加入统一音频队列（不自动确认）", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _title = new() { FontWeight = FontWeights.SemiBold, FontSize = 15, Margin = new Thickness(0, 10, 0, 0) };
    private readonly TextBlock _progress = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBlock _reminder = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBlock _prompt = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBlock _response = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
    private readonly ListBox _items = new()
    {
        Height = 180, Margin = new Thickness(0, 4, 0, 0),
        HorizontalContentAlignment = HorizontalAlignment.Stretch
    };
    private bool _refreshing;

    public CopilotChecklistWindow(
        HostSessionWorkspace? sessions = null,
        string? aircraftKey = null,
        HostCrewEventRecorder? crewEvents = null,
        GlobalAudioManager? audio = null)
    {
        _workspace = new HostCopilotChecklistWorkspace(audio: audio);
        _sessions = sessions;
        _aircraftKey = string.IsNullOrWhiteSpace(aircraftKey) ? null : aircraftKey.Trim();
        _crewEvents = crewEvents;
        Title = "AI 副驾驶检查单（离线）";
        Width = 760;
        Height = 780;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        foreach (var value in Enum.GetValues<ChecklistAircraftClass>())
            _aircraftClass.Items.Add(CopilotChecklistLibrary.GetAircraftClassLabel(value));
        foreach (var value in Enum.GetValues<CopilotChecklistPhase>())
            _phase.Items.Add(CopilotChecklistLibrary.GetPhaseLabel(value));

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "本窗口只操作项目原创的通用检查单模板：可手动读取和逐项确认，不连接机模或模拟器，不合成或播放真实音频，不自动确认。自动读项会把当前项文本加入统一 Global Audio Manager 队列，仍需真实 TTS 适配器播放。4 类机型和 10 个阶段不是任何厂商的特定检查单；真实机模数据、语音和实机验收另行记录。",
            TextWrapping = TextWrapping.Wrap
        });

        panel.Children.Add(Label("机型类别（检查单类别，不代表已识别机模）"));
        panel.Children.Add(_aircraftClass);
        panel.Children.Add(Label("飞行阶段"));
        panel.Children.Add(_phase);

        var nav = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        nav.Children.Add(MakeButton("上一阶段", (_, _) => MovePhase(-1)));
        nav.Children.Add(MakeButton("下一阶段", (_, _) => MovePhase(1)));
        nav.Children.Add(MakeButton("读取当前项", (_, _) => Run(_workspace.ReadCurrent)));
        nav.Children.Add(MakeButton("确认当前项（人工）", (_, _) => ConfirmCurrent()));
        nav.Children.Add(MakeButton("重置当前阶段", (_, _) => Run(_workspace.ResetCurrentPhase)));
        nav.Children.Add(MakeButton("报告复飞", (_, _) => Run(_workspace.ReportGoAround)));
        panel.Children.Add(nav);
        panel.Children.Add(_autoRead);

        panel.Children.Add(_status);
        panel.Children.Add(_title);
        panel.Children.Add(_progress);
        panel.Children.Add(_reminder);
        panel.Children.Add(Label("当前检查项"));
        panel.Children.Add(_prompt);
        panel.Children.Add(Label("期望回答/动作"));
        panel.Children.Add(_response);
        panel.Children.Add(Label("本阶段检查项状态"));
        panel.Children.Add(_items);

        panel.Children.Add(new TextBlock
        {
            Text = "提示：阶段回退会清除该阶段及后续阶段的确认；报告复飞会重置进近和着陆并回到进近阶段；切换机型类别会清空全部确认。切换到进近或着陆且仍有未确认的着陆构型项时，下方会显示提醒。",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Foreground = Brushes.DimGray
        });

        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _aircraftClass.SelectionChanged += (_, _) =>
        {
            if (_refreshing || _aircraftClass.SelectedIndex < 0) return;
            Apply(_workspace.SetAircraftClass((ChecklistAircraftClass)_aircraftClass.SelectedIndex));
        };
        _phase.SelectionChanged += (_, _) =>
        {
            if (_refreshing || _phase.SelectedIndex < 0) return;
            Apply(_workspace.SetPhase((CopilotChecklistPhase)_phase.SelectedIndex));
        };
        _autoRead.Checked += (_, _) => _workspace.AutoReadEnabled = true;
        _autoRead.Unchecked += (_, _) => _workspace.AutoReadEnabled = false;
        _workspace.AutoReadEnabled = _autoRead.IsChecked == true;
        Refresh();
        if (_autoRead.IsChecked == true && audio is not null)
            Run(_workspace.ReadCurrent);
    }

    private static TextBlock Label(string text) =>
        new() { Text = text, Margin = new Thickness(0, 8, 0, 2), FontWeight = FontWeights.SemiBold };

    private static Button MakeButton(string text, RoutedEventHandler handler)
    {
        var button = new Button
        {
            Content = text, Margin = new Thickness(0, 4, 8, 0), Padding = new Thickness(10, 4, 10, 4)
        };
        button.Click += handler;
        return button;
    }

    private void Run(Func<CopilotChecklistActionResult> action)
    {
        try
        {
            Apply(action());
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            _status.Text = "检查单操作失败：" + error.Message;
        }
    }

    private void ConfirmCurrent()
    {
        var before = _workspace.Snapshot();
        var itemId = before.CurrentItemId;
        var result = _workspace.ConfirmCurrent();
        Apply(result);
        if (result.Status is not (CopilotChecklistActionStatus.Confirmed
            or CopilotChecklistActionStatus.PhaseComplete)
            || string.IsNullOrWhiteSpace(itemId)
            || _crewEvents is null
            || _sessions is null
            || _aircraftKey is null)
            return;

        var summary = _sessions.GetSummary(_aircraftKey);
        if (summary is null || !_crewEvents.IsRecordingFlight(summary.SessionId))
            return;

        if (_crewEvents.RecordCopilotChecklist(
                summary.SessionId,
                summary.CurrentFlightPhase,
                itemId,
                result.Message) is null
            && _crewEvents.LastError is not null)
            _status.Text += "（机组事件记录失败：" + _crewEvents.LastError + "）";
    }

    private void MovePhase(int delta)
    {
        var values = Enum.GetValues<CopilotChecklistPhase>();
        var index = (int)_workspace.Snapshot().Phase + delta;
        if (index < 0 || index >= values.Length)
        {
            _status.Text = "已到达检查单阶段边界。";
            return;
        }
        Apply(_workspace.SetPhase(values[index]));
    }

    private void Apply(CopilotChecklistActionResult result)
    {
        Refresh();
        var audioNote = _workspace.LastAudioMessage;
        if (audioNote is null && result.SpokenText is not null)
            audioNote = "（已生成文本；真实 TTS 合成和播放未接入。）";
        _status.Text = result.Message + (audioNote is null ? string.Empty : " " + audioNote);
    }

    private void Refresh()
    {
        _refreshing = true;
        try
        {
            var snapshot = _workspace.Snapshot();
            _aircraftClass.SelectedIndex = (int)snapshot.AircraftClass;
            _phase.SelectedIndex = (int)snapshot.Phase;
            _title.Text = snapshot.Title;
            _status.Text = snapshot.Message;
            var confirmed = snapshot.Items.Count(item => item.Status == CopilotChecklistItemStatus.Confirmed);
            _progress.Text = $"已确认 {confirmed}/{snapshot.Items.Count}" +
                (snapshot.IsPhaseComplete ? "（本阶段完成）" : string.Empty);
            _reminder.Text = snapshot.LandingConfigurationReminder is null
                ? "着陆构型提醒：无待确认项。"
                : snapshot.LandingConfigurationReminder;
            _reminder.Foreground = snapshot.LandingConfigurationReminder is null ? Brushes.DimGray : Brushes.DarkRed;
            _items.ItemsSource = snapshot.Items.Select(item =>
                $"{StatusLabel(item.Status)}{(item.IsCurrent ? "  ← 当前" : string.Empty)}  {item.Definition.Prompt}  → {item.Definition.ExpectedResponse}").ToArray();
            var current = snapshot.Items.FirstOrDefault(item => item.IsCurrent);
            _prompt.Text = current?.Definition.Prompt ?? "本阶段检查项已全部确认。";
            _response.Text = current?.Definition.ExpectedResponse ?? "无";
        }
        finally
        {
            _refreshing = false;
        }
    }

    private static string StatusLabel(CopilotChecklistItemStatus status) => status switch
    {
        CopilotChecklistItemStatus.Confirmed => "已确认",
        CopilotChecklistItemStatus.ReadOut => "已读取",
        _ => "待确认"
    };
}
