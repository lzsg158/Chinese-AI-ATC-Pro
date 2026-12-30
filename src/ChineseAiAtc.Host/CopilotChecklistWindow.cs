using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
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
    private readonly LiveAirportBridgeSupervisor? _bridge;
    private readonly HostChecklistAircraftLinkWorkspace? _linkWorkspace;
    private readonly HostChecklistAircraftLinkTracker? _linkTracker;
    private readonly DispatcherTimer? _linkTimer;
    private readonly TextBlock _identityText = new() { Text = "机模身份尚未读取。", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
    private readonly TextBlock _linkStatus = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), Foreground = Brushes.LightSteelBlue };
    private string? _currentAircraftTitle;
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
        GlobalAudioManager? audio = null,
        LiveAirportBridgeSupervisor? bridge = null,
        HostChecklistAircraftLinkWorkspace? links = null,
        HostCopilotChecklistWorkspace? workspace = null)
    {
        ProductWindowChrome.Apply(this);
        _workspace = workspace ?? new HostCopilotChecklistWorkspace(audio: audio);
        _sessions = sessions;
        _aircraftKey = string.IsNullOrWhiteSpace(aircraftKey) ? null : aircraftKey.Trim();
        _crewEvents = crewEvents;
        _bridge = bridge;
        try
        {
            _linkWorkspace = links ?? new HostChecklistAircraftLinkWorkspace(HostChecklistAircraftLinkWorkspace.DefaultFilePath);
            _linkWorkspace.Load();
            _linkTracker = new HostChecklistAircraftLinkTracker(_linkWorkspace);
            _linkStatus.Text = _linkWorkspace.LoadStatus;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or InvalidOperationException or SecurityException or System.Text.Json.JsonException)
        {
            _linkWorkspace = null;
            _linkTracker = null;
            _linkStatus.Text = "机模联动存储不可用：" + error.Message;
        }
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

        panel.Children.Add(Label("机模联动（操作员声明，不根据标题猜测）"));
        panel.Children.Add(_identityText);
        panel.Children.Add(_linkStatus);
        var linkNav = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        linkNav.Children.Add(MakeButton("绑定当前机模标题到所选类别", (_, _) => BindCurrentAircraftLink()));
        linkNav.Children.Add(MakeButton("解除当前机模联动", (_, _) => UnbindCurrentAircraftLink()));
        panel.Children.Add(linkNav);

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
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Foreground = Brushes.LightSteelBlue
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
        if (_linkTracker is not null)
        {
            // Poll only the current Bridge telemetry identity; an expired or malformed
            // sample is treated as unavailable and never reused as a previous aircraft.
            _linkTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _linkTimer.Tick += (_, _) => PollAircraftIdentity();
            _linkTimer.Start();
            Closed += (_, _) => _linkTimer?.Stop();
            PollAircraftIdentity();
        }
    }

    private void PollAircraftIdentity()
    {
        if (_linkTracker is null || _linkWorkspace is null)
            return;

        var identity = BridgeAircraftIdentityReader.Read(_bridge?.LatestTelemetry);
        var update = _linkTracker.Observe(identity);
        _identityText.Text = update.Message;
        _currentAircraftTitle = update.IsAvailable ? update.Title : null;
        if (!update.IdentityChanged)
            return;

        if (update.IsFirstObservation)
        {
            if (update.IsAvailable
                && update.LinkedClass is { } initialClass
                && (ChecklistAircraftClass)_aircraftClass.SelectedIndex != initialClass)
                Apply(_workspace.SetAircraftClass(initialClass));
            return;
        }

        // An identity change (or loss) invalidates all confirmations. If the operator
        // linked the new title, apply that class; otherwise keep the current class
        // but require manual re-confirmation. Never infer a class from the title.
        Apply(update.IsAvailable && update.LinkedClass is { } linkedClass
            ? _workspace.RevalidateForAircraftChange(linkedClass)
            : _workspace.RevalidateForAircraftChange(null));
        _linkStatus.Text = _linkWorkspace.LoadStatus;
    }

    private void BindCurrentAircraftLink()
    {
        if (_linkWorkspace is null)
        {
            _linkStatus.Text = "机模联动存储不可用，无法绑定。";
            return;
        }
        if (_currentAircraftTitle is null)
        {
            _linkStatus.Text = "当前没有可用机模标题，无法绑定；请等待有效 Bridge 遥测（不猜测机型）。";
            return;
        }
        var selected = (ChecklistAircraftClass)_aircraftClass.SelectedIndex;
        try
        {
            _linkWorkspace.Bind(_currentAircraftTitle, selected);
            _linkStatus.Text = _linkWorkspace.LoadStatus;
            if (_workspace.Snapshot().AircraftClass != selected)
                Apply(_workspace.SetAircraftClass(selected));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or IOException or UnauthorizedAccessException or SecurityException)
        {
            _linkStatus.Text = "绑定失败：" + error.Message;
        }
    }

    private void UnbindCurrentAircraftLink()
    {
        if (_linkWorkspace is null)
        {
            _linkStatus.Text = "机模联动存储不可用，无法解除。";
            return;
        }
        if (_currentAircraftTitle is null)
        {
            _linkStatus.Text = "当前没有可用机模标题，无法解除联动（不猜测机型）。";
            return;
        }
        try
        {
            var removed = _linkWorkspace.Unbind(_currentAircraftTitle);
            _linkStatus.Text = removed
                ? _linkWorkspace.LoadStatus
                : "当前机模没有已保存的检查单联动。";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            _linkStatus.Text = "解除联动失败：" + error.Message;
        }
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
            _reminder.Foreground = snapshot.LandingConfigurationReminder is null ? Brushes.LightSteelBlue : Brushes.LightCoral;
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
