using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>The same pending instruction and dialogue path as the main window.
/// No UI action can generate a preview clearance or acknowledge device completion.</summary>
public sealed class ReadbackWindow : Window
{
    private readonly HostReadbackWorkspace _readback;
    private readonly HostSpeechWorkspace _speech;
    private readonly Func<string, Task> _submitText;
    private readonly string _key;
    private readonly ComboBox _mode = new();
    private readonly ComboBox _transferMode = new();
    private readonly ComboBox _pttKey = new();
    private readonly HostReadbackTriggerSettingsStore _settingsStore =
        new(HostReadbackTriggerSettingsStore.DefaultFilePath);
    private HostReadbackTriggerSettings _settings = new();
    private readonly TextBox _pilotReadback = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 60 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _output = new() { IsReadOnly = true, AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 220 };

    public ReadbackWindow(HostSessionWorkspace sessions, string aircraftKey,
        HostSpeechWorkspace speech, Func<string, Task> submitText)
    {
        _readback = new(sessions);
        _speech = speech;
        _submitText = submitText;
        _key = aircraftKey;
        Title = "复诵控制台";
        Width = 700;
        Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        foreach (var label in new[] { "自动", "手动点击", "按键" }) _mode.Items.Add(label);
        foreach (var label in new[] { "自动转频", "手动转频" }) _transferMode.Items.Add(label);
        foreach (var key in new[] { "F8", "F9", "F10", "F11", "F12", "RightCtrl", "LeftCtrl" }) _pttKey.Items.Add(key);
        try { _settings = _settingsStore.EnsureLoaded(); }
        catch (Exception error) when (error is InvalidOperationException or IOException or UnauthorizedAccessException)
        { _status.Text = "复诵设置不可用；保留当前会话设置。"; }
        if (!_pttKey.Items.Contains(_settings.PttKey)) _pttKey.Items.Add(_settings.PttKey);
        _pttKey.SelectedItem = _settings.PttKey;
        var snapshot = _readback.GetSnapshot(_key);
        _mode.SelectedIndex = (int)(snapshot?.Mode ?? _settings.Mode);
        _transferMode.SelectedIndex = (int)(snapshot?.FrequencyTransferMode ?? _settings.FrequencyTransferMode);

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "只复诵当前真实发布的待复诵指令；播报必须由设备确认完成。手动语音 PTT 请使用主窗口。"
            + "\n" + HostStartupOptions.GroundHandoffNotice, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(Label("复诵模式"));
        panel.Children.Add(_mode);
        panel.Children.Add(Label("转频方式（独立于复诵模式）"));
        panel.Children.Add(_transferMode);
        panel.Children.Add(Label("本窗口复诵键（全局快捷键待电脑验证）"));
        panel.Children.Add(_pttKey);
        panel.Children.Add(Button("保存设置", (_, _) => ApplySettings()));
        panel.Children.Add(Button("点击复诵", (_, _) => { _speech.TriggerReadback(_key, ReadbackTrigger.ManualClick); Refresh(); }));
        panel.Children.Add(Label("飞行员文字复诵"));
        panel.Children.Add(_pilotReadback);
        panel.Children.Add(Button("提交文字复诵", async (_, _) => { await _submitText(_pilotReadback.Text); Refresh(); }));
        panel.Children.Add(_status);
        panel.Children.Add(Label("当前待复诵及设备状态"));
        panel.Children.Add(_output);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _speech.StatusChanged += OnStatus;
        OnStatus(_speech.Status);
    }

    protected override void OnClosed(EventArgs e)
    {
        _speech.StatusChanged -= OnStatus;
        base.OnClosed(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (!_mode.IsKeyboardFocusWithin && !_pttKey.IsKeyboardFocusWithin
            && Enum.TryParse<Key>(_settings.PttKey, true, out var key) && e.Key == key)
        {
            e.Handled = true;
            if (!e.IsRepeat) _speech.TriggerReadback(_key, ReadbackTrigger.PushToTalk);
            Refresh();
            return;
        }
        base.OnPreviewKeyDown(e);
    }

    private void ApplySettings()
    {
        try
        {
            var mode = (ReadbackMode)_mode.SelectedIndex;
            var transfer = (FrequencyTransferMode)_transferMode.SelectedIndex;
            _readback.ConfigureTransferMode(_key, transfer);
            _readback.ConfigureMode(_key, mode);
            _settings = new() { Mode = mode, FrequencyTransferMode = transfer,
                PttKey = _pttKey.SelectedItem?.ToString() ?? _settings.PttKey };
            _settingsStore.Save(_settings);
            _status.Text = "复诵与转频设置已保存。";
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        { _status.Text = "无法应用或保存复诵设置。"; }
        Refresh();
    }

    private void OnStatus(HostSpeechStatus status)
    {
        _status.Text = status.Message;
        Refresh();
    }

    private void Refresh()
    {
        var snapshot = _readback.GetSnapshot(_key);
        if (snapshot is null) { _output.Text = "会话已失效。"; return; }
        var text = new StringBuilder();
        text.AppendLine("待复诵：" + (snapshot.PendingInstruction is { } pending
            ? $"{pending.Callsign} / {pending.ClearanceScenario} / 跑道 {pending.Runway} / 高度 {pending.AltitudeFeet} / 航向 {pending.HeadingDegrees} / 速度 {pending.SpeedKnots}" : "无"));
        text.AppendLine("待移交席位：" + snapshot.PendingHandoffStation);
        text.AppendLine("复诵文本：" + snapshot.LastDispatch?.Text);
        text.AppendLine("最近核对：" + snapshot.LastVerification?.Status);
        text.AppendLine("纠错：" + snapshot.LastCorrection?.Text);
        text.AppendLine("播报：" + (snapshot.PlaybackStatus?.ToString() ?? "未开始"));
        text.AppendLine(_speech.Status.SpeakingText);
        _output.Text = text.ToString();
    }

    private static TextBlock Label(string text) => new() { Text = text, Margin = new Thickness(0, 8, 0, 2) };
    private static Button Button(string text, RoutedEventHandler handler)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 4, 0, 4), Padding = new Thickness(10, 4, 10, 4) };
        button.Click += handler;
        return button;
    }
}
