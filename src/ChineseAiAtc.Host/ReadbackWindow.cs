using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// MOD-18 offline readback console. It exercises the deterministic readback state
/// machine and exposes click/PTT triggers, verification/correction and playback
/// lifecycle. It does not issue clearances, play real audio or tune radios.
/// </summary>
public sealed class ReadbackWindow : Window
{
    private readonly HostSessionWorkspace _sessions;
    private readonly HostReadbackWorkspace _readback;
    private readonly HostCrewEventRecorder? _recorder;
    private readonly string _key;
    private readonly ComboBox _mode = new() { SelectedIndex = 0 };
    private readonly ComboBox _transferMode = new() { SelectedIndex = 0 };
    private readonly ComboBox _pttKey = new();
    private readonly HostReadbackTriggerSettingsStore _settingsStore;
    private HostReadbackTriggerSettings _settings = new();
    private bool _pttHeld;
    private readonly TextBox _callsign = new() { MaxLength = 32 };
    private readonly TextBox _runway = new() { MaxLength = 4 };
    private readonly TextBox _altitude = new() { MaxLength = 6 };
    private readonly TextBox _heading = new() { MaxLength = 3 };
    private readonly TextBox _speed = new() { MaxLength = 3 };
    private readonly TextBox _pilotReadback = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 60 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _output = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 230
    };

    public ReadbackWindow(
        HostSessionWorkspace sessions,
        string aircraftKey,
        HostCrewEventRecorder? recorder = null)
    {
        _sessions = sessions;
        _readback = new HostReadbackWorkspace(sessions);
        _recorder = recorder;
        _key = aircraftKey;
        _settingsStore = new HostReadbackTriggerSettingsStore(HostReadbackTriggerSettingsStore.DefaultFilePath);
        Title = "复诵控制台（离线演示与状态）";
        Width = 760;
        Height = 760;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        foreach (var label in new[] { "自动", "手动点击", "按键或 PTT" }) _mode.Items.Add(label);
        foreach (var label in new[] { "自动转频", "手动转频" }) _transferMode.Items.Add(label);
        foreach (var key in new[] { "F8", "F9", "F10", "F11", "F12", "RightCtrl", "LeftCtrl" }) _pttKey.Items.Add(key);
        try
        {
            _settings = _settingsStore.EnsureLoaded();
            _status.Text = _settingsStore.LoadStatus;
        }
        catch (Exception error) when (error is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _status.Text = "复诵设置不可用，将使用默认值：" + error.Message;
        }
        _mode.SelectedIndex = (int)_settings.Mode;
        _transferMode.SelectedIndex = (int)_settings.FrequencyTransferMode;
        SelectPttKey(_settings.PttKey);

        var summary = _sessions.GetSummary(aircraftKey);
        _callsign.Text = summary?.Callsign ?? string.Empty;
        _runway.Text = "36";
        _altitude.Text = "3000";

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "离线复诵演示：下面的“演示指令”只用于驱动复诵文本、核对与播报状态机，不是管制许可，不会发出许可、调谐电台或播放声音。真实音频输出、全局按键/摇杆 PTT 和实机验收仍需电脑验证。",
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new TextBlock
        {
            Text = "当前航空器：" + aircraftKey + "　呼号：" + (summary?.Callsign ?? "（会话不存在）"),
            Margin = new Thickness(0, 8, 0, 0)
        });

        panel.Children.Add(Label("复诵模式"));
        panel.Children.Add(_mode);
        panel.Children.Add(Label("转频模式（与复诵方式独立；手动模式需另行点击、快捷键或驾驶舱手调授权）"));
        panel.Children.Add(_transferMode);
        panel.Children.Add(Label("演示 PTT 键（仅窗口聚焦时有效；全局键盘/摇杆 PTT 待电脑验证）"));
        panel.Children.Add(_pttKey);
        var applyMode = MakeButton("应用复诵模式、转频模式与 PTT 键");
        applyMode.Click += (_, _) => ApplyModeAndSave();
        panel.Children.Add(applyMode);

        panel.Children.Add(Label("演示指令（呼号必填；至少填写下列一项；不构成运行许可）"));
        panel.Children.Add(Label("呼号"));
        panel.Children.Add(_callsign);
        panel.Children.Add(Label("跑道（如 36 / 09L）"));
        panel.Children.Add(_runway);
        panel.Children.Add(Label("高度（英尺）"));
        panel.Children.Add(_altitude);
        panel.Children.Add(Label("航向（0-359）"));
        panel.Children.Add(_heading);
        panel.Children.Add(Label("速度（节）"));
        panel.Children.Add(_speed);
        var set = MakeButton("设置为本条演示指令");
        set.Click += (_, _) => SetInstruction();
        panel.Children.Add(set);

        var triggerPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        triggerPanel.Children.Add(MakeButton("手动点击触发", (_, _) => Run(() => _readback.Dispatch(_key, ReadbackTrigger.ManualClick))));
        triggerPanel.Children.Add(MakeButton("PTT/按键触发", (_, _) => Run(() => _readback.Dispatch(_key, ReadbackTrigger.PushToTalk))));
        panel.Children.Add(triggerPanel);

        panel.Children.Add(Label("飞行员复诵文本（文字核对，不接收音频）"));
        panel.Children.Add(_pilotReadback);
        var verify = MakeButton("核对复诵");
        verify.Click += (_, _) => Verify();
        panel.Children.Add(verify);

        var playbackPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        playbackPanel.Children.Add(MakeButton("开始播报(状态)", (_, _) => Run(() => _readback.StartPlayback(_key))));
        playbackPanel.Children.Add(MakeButton("完成播报(状态)", (_, _) => Finish(true)));
        playbackPanel.Children.Add(MakeButton("播报失败(状态)", (_, _) => Finish(false)));
        playbackPanel.Children.Add(MakeButton("取消播报(状态)", (_, _) => Cancel()));
        panel.Children.Add(playbackPanel);

        panel.Children.Add(_status);
        panel.Children.Add(Label("当前已记录状态"));
        panel.Children.Add(_output);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        try { _readback.ConfigureMode(_key, _settings.Mode); }
        catch (InvalidOperationException error) { _status.Text = error.Message; }
        Refresh();
    }

    private static TextBlock Label(string text) =>
        new() { Text = text, Margin = new Thickness(0, 8, 0, 2) };

    private static Button MakeButton(string text) =>
        new() { Content = text, Margin = new Thickness(0, 4, 8, 0), Padding = new Thickness(10, 4, 10, 4) };
    private static Button MakeButton(string text, RoutedEventHandler handler)
    {
        var button = MakeButton(text);
        button.Click += handler;
        return button;
    }

    private void SelectPttKey(string key)
    {
        if (!_pttKey.Items.Contains(key)) _pttKey.Items.Add(key);
        _pttKey.SelectedItem = key;
    }

    private void ApplyModeAndSave()
    {
        var mode = (ReadbackMode)_mode.SelectedIndex;
        var transferMode = (FrequencyTransferMode)_transferMode.SelectedIndex;
        var key = _pttKey.SelectedItem?.ToString() ?? _settings.PttKey;
        try
        {
            _readback.ConfigureTransferMode(_key, transferMode);
            var result = _readback.ConfigureMode(_key, mode);
            _settings = new HostReadbackTriggerSettings
            {
                Mode = mode,
                FrequencyTransferMode = transferMode,
                PttKey = key
            };
            _settingsStore.Save(_settings);
            _status.Text = result.Message + " 复诵模式、转频模式与 PTT 键已保存（本地演示设置）。";
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException
            or IOException or UnauthorizedAccessException)
        {
            _status.Text = "应用或保存复诵设置失败：" + error.Message;
        }
        Refresh();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (!e.IsRepeat && !_pttHeld && _settings.Mode == ReadbackMode.PushToTalk
            && !_mode.IsKeyboardFocusWithin && !_pttKey.IsKeyboardFocusWithin
            && TryGetPttKey(out var key) && e.Key == key)
        {
            _pttHeld = true;
            e.Handled = true;
            Run(() => _readback.Dispatch(_key, ReadbackTrigger.PushToTalk));
            return;
        }
        base.OnPreviewKeyDown(e);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        if (TryGetPttKey(out var key) && e.Key == key)
        {
            _pttHeld = false;
            e.Handled = true;
        }
        base.OnPreviewKeyUp(e);
    }

    private bool TryGetPttKey(out Key key)
    {
        var name = _pttKey.SelectedItem?.ToString();
        return Enum.TryParse(name, ignoreCase: true, out key);
    }

    private void SetInstruction()
    {
        try
        {
            var instruction = new ReadbackInstruction
            {
                Id = "host-preview-" + Guid.NewGuid().ToString("N"),
                Callsign = _callsign.Text.Trim(),
                Runway = OptionalText(_runway),
                AltitudeFeet = OptionalInt(_altitude, "高度"),
                HeadingDegrees = OptionalInt(_heading, "航向"),
                SpeedKnots = OptionalInt(_speed, "速度")
            };
            if (instruction.Runway is null && instruction.AltitudeFeet is null
                && instruction.HeadingDegrees is null && instruction.SpeedKnots is null)
            {
                _status.Text = "至少填写跑道、高度、航向或速度之一。";
                return;
            }
            Run(() => _readback.SetPreviewInstruction(_key, instruction));
        }
        catch (FormatException error)
        {
            _status.Text = error.Message;
        }
        catch (ArgumentException error)
        {
            _status.Text = "演示指令无效：" + error.Message;
        }
    }

    private static string? OptionalText(TextBox box) =>
        string.IsNullOrWhiteSpace(box.Text) ? null : box.Text.Trim();

    private static int? OptionalInt(TextBox box, string field)
    {
        if (string.IsNullOrWhiteSpace(box.Text)) return null;
        if (!int.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            throw new FormatException($"{field}必须是整数。");
        return value;
    }

    private void Verify()
    {
        try
        {
            var result = _readback.Verify(_key, _pilotReadback.Text);
            if (_recorder is not null
                && result.Status != ReadbackStatus.NoPendingInstruction
                && _sessions.GetSummary(_key) is { } summary)
            {
                _recorder.RecordReadbackEvent(
                    summary.SessionId,
                    result.InstructionId,
                    _pilotReadback.Text,
                    result.Status,
                    summary.ActiveStation);
            }
            _status.Text = result.Status switch
            {
                ReadbackStatus.Correct => "复诵核对正确，待复诵指令已清除。",
                ReadbackStatus.Incorrect => "复诵核对不通过：存在错误值，未清除待复诵指令。",
                ReadbackStatus.Incomplete => "复诵核对不完整：缺少保护字段，未清除待复诵指令。",
                ReadbackStatus.NoPendingInstruction => "当前没有待复诵指令。",
                _ => "复诵核对已记录。"
            };
            Refresh();
        }
        catch (InvalidOperationException error) { _status.Text = error.Message; }
    }

    private void Finish(bool completed)
    {
        var id = _readback.GetSnapshot(_key)?.ActivePlaybackId;
        if (id is null)
        {
            _status.Text = "当前没有进行中的播报状态，无法完成或标记失败。";
            return;
        }
        Run(() => completed ? _readback.CompletePlayback(_key, id) : _readback.FailPlayback(_key, id));
    }

    private void Cancel()
    {
        var id = _readback.GetSnapshot(_key)?.ActivePlaybackId;
        if (id is null)
        {
            _status.Text = "当前没有进行中的播报状态，无法取消。";
            return;
        }
        Run(() => _readback.CancelPlayback(_key, id));
    }

    private void Run(Func<ReadbackDispatchResult> action)
    {
        try
        {
            var result = action();
            _status.Text = result.Message;
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or ArgumentOutOfRangeException)
        {
            _status.Text = error.Message;
        }
        Refresh();
    }

    private void Run(Func<ReadbackPlaybackResult> action)
    {
        try
        {
            var result = action();
            _status.Text = result.Message;
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or ArgumentOutOfRangeException)
        {
            _status.Text = error.Message;
        }
        Refresh();
    }

    private void Refresh()
    {
        var snapshot = _readback.GetSnapshot(_key);
        if (snapshot is null)
        {
            _output.Text = "航空器会话不存在或已失效。";
            return;
        }
        _mode.SelectedIndex = (int)snapshot.Mode;
        var text = new StringBuilder();
        text.AppendLine("复诵模式：" + ModeLabel(snapshot.Mode));
        text.AppendLine("转频模式：" + TransferModeLabel(snapshot.FrequencyTransferMode)
            + "；待交接席位：" + (snapshot.PendingHandoffStation?.ToString() ?? "无")
            + "；转频授权：" + (snapshot.IsHandoffTransferAuthorized ? "已授权" : "未授权"));
        text.AppendLine("待复诵指令：" + (snapshot.PendingInstruction is { } pending
            ? $"演示 {pending.Callsign} / 跑道 {pending.Runway ?? "未填"} / 高度 {pending.AltitudeFeet?.ToString() ?? "未填"} / 航向 {pending.HeadingDegrees?.ToString() ?? "未填"} / 速度 {pending.SpeedKnots?.ToString() ?? "未填"}"
            : "无"));
        if (snapshot.LastDispatch is { } dispatch)
        {
            text.AppendLine($"最近触发：{DispatchStatusLabel(dispatch.Status)}（{ModeLabel(dispatch.Mode)} / {TriggerLabel(dispatch.Trigger)}）");
            if (!string.IsNullOrWhiteSpace(dispatch.Text)) text.AppendLine("复诵文本：" + dispatch.Text);
        }
        if (snapshot.LastVerification is { } verification)
            text.AppendLine("最近核对：" + VerificationLabel(verification.Status)
                + $"（不匹配 {verification.Mismatches.Count} 项，历史 {snapshot.HistoryCount} 次）");
        if (snapshot.LastCorrection is { } correction)
        {
            text.AppendLine("最近纠错：" + CorrectionLabel(correction.Status));
            if (!string.IsNullOrWhiteSpace(correction.Text)) text.AppendLine(correction.Text);
        }
        text.AppendLine("播报状态：" + (snapshot.PlaybackStatus is { } playback ? PlaybackStatusLabel(playback) : "未开始")
            + (snapshot.ActivePlaybackId is null ? string.Empty : "（进行中 ID " + snapshot.ActivePlaybackId + "）"));
        text.AppendLine("说明：这里只展示状态机结果；“完成播报”不证明真实音频已播放。");
        _output.Text = text.ToString();
    }

    private static string ModeLabel(ReadbackMode? mode) => mode switch
    {
        ReadbackMode.Automatic => "自动",
        ReadbackMode.ManualClick => "手动点击",
        ReadbackMode.PushToTalk => "按键或 PTT",
        _ => "未知"
    };

    private static string TransferModeLabel(FrequencyTransferMode mode) => mode switch
    {
        FrequencyTransferMode.Automatic => "自动转频",
        FrequencyTransferMode.Manual => "手动转频",
        _ => "未知"
    };

    private static string TriggerLabel(ReadbackTrigger? trigger) => trigger switch
    {
        ReadbackTrigger.Automatic => "自动",
        ReadbackTrigger.ManualClick => "手动点击",
        ReadbackTrigger.PushToTalk => "按键或 PTT",
        _ => "无"
    };

    private static string DispatchStatusLabel(ReadbackDispatchStatus status) => status switch
    {
        ReadbackDispatchStatus.ReadyToSpeak => "已生成，可交给语音模块",
        ReadbackDispatchStatus.AwaitingManualAction => "等待手动触发",
        ReadbackDispatchStatus.NoPendingInstruction => "没有待复诵指令",
        ReadbackDispatchStatus.AlreadyDispatched => "已触发过，阻止重复分发",
        ReadbackDispatchStatus.WrongTrigger => "触发方式与当前模式不符",
        _ => status.ToString()
    };

    private static string VerificationLabel(ReadbackStatus status) => status switch
    {
        ReadbackStatus.Correct => "正确",
        ReadbackStatus.Incorrect => "有错误值",
        ReadbackStatus.Incomplete => "不完整",
        ReadbackStatus.NoPendingInstruction => "没有待复诵指令",
        _ => status.ToString()
    };

    private static string CorrectionLabel(ReadbackCorrectionStatus status) => status switch
    {
        ReadbackCorrectionStatus.CorrectionRequired => "需要纠错",
        ReadbackCorrectionStatus.NoCorrectionRequired => "无须纠错",
        ReadbackCorrectionStatus.NoPendingInstruction => "没有待复诵指令",
        ReadbackCorrectionStatus.InvalidVerification => "核对无效",
        _ => status.ToString()
    };

    private static string PlaybackStatusLabel(ReadbackPlaybackStatus status) => status switch
    {
        ReadbackPlaybackStatus.Playing => "进行中",
        ReadbackPlaybackStatus.Completed => "已完成",
        ReadbackPlaybackStatus.Failed => "失败",
        ReadbackPlaybackStatus.Cancelled => "已取消",
        _ => status.ToString()
    };
}
