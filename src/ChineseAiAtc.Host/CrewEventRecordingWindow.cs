using System.Collections.Specialized;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace ChineseAiAtc.Host;

/// <summary>
/// MOD-32 offline flight-event recording console. It owns the operator's choice of
/// session, start/stop actions and the two crew-event switches. It does not read
/// simulator state, log audio, call AI or synthesize observed events.
/// </summary>
public sealed class CrewEventRecordingWindow : Window
{
    private readonly ChineseAiAtc.Host.Core.HostSessionWorkspace _sessions;
    private readonly ChineseAiAtc.Host.Core.HostCrewEventRecorder? _recorder;
    private readonly ChineseAiAtc.Host.Core.HostCrewEventSettingsStore? _settingsStore;
    private readonly ComboBox _session = new() { DisplayMemberPath = "Display", Margin = new Thickness(0, 2, 0, 0) };
    private readonly CheckBox _recordChecklists = new()
    {
        Content = "记录副驾驶检查单确认（人工确认时）", Margin = new Thickness(0, 6, 0, 0)
    };
    private readonly CheckBox _recordCabin = new()
    {
        Content = "记录客舱广播开始（开始交付时）", Margin = new Thickness(0, 4, 0, 0)
    };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _counts = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBlock _path = new() { TextWrapping = TextWrapping.Wrap, Foreground = System.Windows.Media.Brushes.LightSteelBlue, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _start = new() { Content = "开始记录", Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 5, 12, 5) };
    private readonly Button _stop = new() { Content = "停止记录", Padding = new Thickness(12, 5, 12, 5) };
    private bool _loading;

    public CrewEventRecordingWindow(
        ChineseAiAtc.Host.Core.HostSessionWorkspace sessions,
        ChineseAiAtc.Host.Core.HostCrewEventRecorder? recorder,
        ChineseAiAtc.Host.Core.HostCrewEventSettingsStore? settingsStore)
    {
        ProductWindowChrome.Apply(this);
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _recorder = recorder;
        _settingsStore = settingsStore;
        Title = "飞行事件记录（离线）";
        Width = 700;
        Height = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "新鲜 Bridge 遥测会自动开始航程记录，主窗口会把已观察到的飞行状态、阶段变化、已激活飞行计划、管制回复、复诵核对与完成交接事件自动写入本次记录；接地时自动做着陆分析，缺测（表速、姿态、构型、跑道几何等）如实标注不补造。副驾驶检查单人工确认和客舱广播开始事件按下方开关记录。记录写入本地 JSONL，不包含音频、密码或模拟器原始数据；在此手动停止后，本飞行不会被自动重启，切换飞行后恢复。关闭本窗口会结束当前记录。",
            TextWrapping = TextWrapping.Wrap
        });

        panel.Children.Add(Label("飞行会话"));
        panel.Children.Add(_session);
        var refresh = new Button
        {
            Content = "刷新会话", Margin = new Thickness(0, 4, 0, 0), Padding = new Thickness(10, 4, 10, 4),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        refresh.Click += (_, _) => RefreshSessions();
        panel.Children.Add(refresh);

        panel.Children.Add(Label("机组事件记录开关（其他飞行事件按已观察值自动记录）"));
        panel.Children.Add(_recordChecklists);
        panel.Children.Add(_recordCabin);
        _recordChecklists.Checked += (_, _) => SaveSettings();
        _recordChecklists.Unchecked += (_, _) => SaveSettings();
        _recordCabin.Checked += (_, _) => SaveSettings();
        _recordCabin.Unchecked += (_, _) => SaveSettings();

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(_start);
        buttons.Children.Add(_stop);
        panel.Children.Add(buttons);
        _start.Click += (_, _) => StartRecording();
        _stop.Click += (_, _) => StopRecording();

        panel.Children.Add(_status);
        panel.Children.Add(_counts);
        panel.Children.Add(_path);
        Content = panel;

        _loading = true;
        try
        {
            if (_recorder is not null)
            {
                _recordChecklists.IsChecked = _recorder.Settings.RecordCopilotChecklistEvents;
                _recordCabin.IsChecked = _recorder.Settings.RecordCabinAnnouncementEvents;
            }
        }
        finally
        {
            _loading = false;
        }

        _path.Text = _recorder is null
            ? "机组事件记录组件不可用；请查看主窗口启动日志。"
            : $"记录目录：{_recorder.DirectoryPath}" +
              (_settingsStore is null ? "（设置仅在本次进程内生效）" : $"；设置文件：{_settingsStore.FilePath}");
        _sessions.Sessions.CollectionChanged += OnSessionsChanged;
        RefreshSessions();
        RefreshButtons();
    }

    protected override void OnClosed(EventArgs e)
    {
        _sessions.Sessions.CollectionChanged -= OnSessionsChanged;
        if (_recorder?.IsRecording == true)
            _recorder.End();
        base.OnClosed(e);
    }

    private void OnSessionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_recorder?.IsRecording ?? true)
            RefreshSessions();
    }

    private void RefreshSessions()
    {
        var selected = _session.SelectedItem as SessionChoice;
        var choices = _sessions.Sessions
            .Select(summary => new SessionChoice(summary))
            .OrderBy(choice => choice.Summary.Callsign, StringComparer.OrdinalIgnoreCase)
            .ThenBy(choice => choice.Summary.SessionId, StringComparer.Ordinal)
            .ToArray();
        _session.ItemsSource = choices;
        _session.SelectedItem = choices.FirstOrDefault(choice =>
            selected is not null && choice.Summary.SessionId == selected.Summary.SessionId);
        if (_session.SelectedItem is null && choices.Length > 0)
            _session.SelectedIndex = 0;
        if (choices.Length == 0 && _recorder?.IsRecording != true)
            _status.Text = "当前没有飞行会话；请先在主窗口添加会话。";
        RefreshButtons();
    }

    private void StartRecording()
    {
        if (_recorder is null)
        {
            _status.Text = "飞行事件记录组件不可用。";
            return;
        }
        if (_session.SelectedItem is not SessionChoice choice)
        {
            _status.Text = "请先选择一个飞行会话。";
            return;
        }

        try
        {
            _recorder.Begin(
                choice.Summary.SessionId,
                choice.Summary.Callsign,
                choice.Summary.CurrentFlightPhase);
            if (choice.Summary.ActiveFlightPlanVersion > 0)
            {
                _recorder.RecordRouteObserved(
                    choice.Summary.SessionId,
                    choice.Summary.ActiveFlightPlanOrigin,
                    choice.Summary.ActiveFlightPlanDestination);
            }
            _status.Text = $"已开始记录：{choice.Summary.Callsign}（会话 {choice.Summary.SessionId}）。";
            _counts.Text = $"已记录事件：{_recorder.Snapshot().Count}";
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            _status.Text = "开始记录失败：" + error.Message;
        }
        RefreshButtons();
    }

    private void StopRecording()
    {
        if (_recorder is null)
            return;
        var flightId = _recorder.ActiveFlightId;
        var count = _recorder.Snapshot().Count;
        _recorder.End();
        _status.Text = $"已停止记录：{flightId}。";
        _counts.Text = $"本次内存记录快照事件数：{count}（文件已按事件逐行写入本地）。";
        RefreshButtons();
    }

    private void SaveSettings()
    {
        if (_loading || _recorder is null)
            return;
        var settings = new ChineseAiAtc.Host.Core.HostCrewEventSettings
        {
            RecordCopilotChecklistEvents = _recordChecklists.IsChecked == true,
            RecordCabinAnnouncementEvents = _recordCabin.IsChecked == true
        };
        _recorder.UpdateSettings(settings);
        if (_settingsStore is null)
            return;

        try
        {
            _settingsStore.Save(settings);
            _status.Text = "记录开关已保存，立即生效。";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or NotSupportedException or InvalidOperationException or ArgumentException
            or System.Security.SecurityException or JsonException)
        {
            _status.Text = "记录开关已在本进程生效，但保存失败：" + error.Message;
        }
    }

    private void RefreshButtons()
    {
        var recording = _recorder?.IsRecording == true;
        _start.IsEnabled = _recorder is not null && !recording && _session.SelectedItem is SessionChoice;
        _stop.IsEnabled = recording;
        _session.IsEnabled = !recording;
        _recordChecklists.IsEnabled = _recorder is not null;
        _recordCabin.IsEnabled = _recorder is not null;
        if (_recorder is null)
        {
            _status.Text = "飞行事件记录组件不可用。";
            _counts.Text = string.Empty;
            return;
        }
        if (recording)
        {
            _status.Text = $"正在记录：{_recorder.ActiveCallsign}（会话 {_recorder.ActiveFlightId}）。";
            _counts.Text = $"已记录事件：{_recorder.Snapshot().Count}" +
                (_recorder.LastError is null ? string.Empty : $"；最近错误：{_recorder.LastError}");
        }
    }

    private static TextBlock Label(string text) =>
        new() { Text = text, Margin = new Thickness(0, 8, 0, 2), FontWeight = FontWeights.SemiBold };

    private sealed class SessionChoice
    {
        public SessionChoice(ChineseAiAtc.Core.Models.AtcSessionSummary summary) => Summary = summary;
        public ChineseAiAtc.Core.Models.AtcSessionSummary Summary { get; }
        public string Display => $"{Summary.Callsign} · {Summary.SessionId} · {Summary.CurrentFlightPhase}";
        public override string ToString() => Display;
    }
}
