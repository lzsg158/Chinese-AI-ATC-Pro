using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// Offline control and history console for the shared Global Audio Manager. It exercises
/// logical queue/playback transitions only; real speech synthesis, audio devices and
/// acoustic pause/resume remain future Host/TTS work and computer verification.
/// </summary>
public sealed class AudioPlaybackWindow : Window
{
    private static readonly (AudioRole Role, string Label)[] RoleOptions =
    [
        (AudioRole.AtcController, "管制"),
        (AudioRole.Copilot, "副驾驶"),
        (AudioRole.Captain, "机长"),
        (AudioRole.Purser, "乘务长"),
        (AudioRole.CabinCrew, "乘务员"),
        (AudioRole.SystemAlert, "系统提示"),
        (AudioRole.Atis, "ATIS"),
        (AudioRole.Preview, "试听"),
        (AudioRole.TerminalAnnouncement, "候机楼广播")
    ];

    private static readonly (AudioPriority Priority, string Label)[] PriorityOptions =
    [
        (AudioPriority.Routine, "Routine"),
        (AudioPriority.Normal, "Normal"),
        (AudioPriority.High, "High"),
        (AudioPriority.SafetyCritical, "SafetyCritical")
    ];

    private static readonly (AudioInterruptionPolicy Policy, string Label)[] PolicyOptions =
    [
        (AudioInterruptionPolicy.Cancel, "取消被中断播报"),
        (AudioInterruptionPolicy.Restart, "被中断播报稍后从头重播")
    ];

    private readonly HostAudioPlaybackWorkspace _workspace;
    private readonly ComboBox _role = new();
    private readonly ComboBox _priority = new();
    private readonly ComboBox _policy = new();
    private readonly TextBox _text = new() { Text = "离线音频控制台演示：本段只验证队列与状态，不会产生声音。", MaxLength = 4096 };
    private readonly TextBox _channel = new() { MaxLength = 64 };
    private readonly TextBox _expirySeconds = new() { MaxLength = 4, Text = "0" };
    private readonly TextBox _startChannel = new() { MaxLength = 64 };
    private readonly ComboBox _active = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _activeList = ReadOnlyBox();
    private readonly TextBox _pendingList = ReadOnlyBox();
    private readonly TextBox _historyList = ReadOnlyBox();
    private readonly List<string> _activeIds = [];

    public AudioPlaybackWindow(GlobalAudioManager audio)
        : this(new HostAudioPlaybackWorkspace(audio))
    {
    }

    public AudioPlaybackWindow(HostAudioPlaybackWorkspace workspace)
    {
        ProductWindowChrome.Apply(this);
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        Title = _workspace.IsDeviceManaged ? "音频控制台（设备状态与历史）" : "音频控制台（离线演示与历史）";
        Width = 860;
        Height = 760;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        foreach (var (_, label) in RoleOptions) _role.Items.Add(label);
        foreach (var (_, label) in PriorityOptions) _priority.Items.Add(label);
        foreach (var (_, label) in PolicyOptions) _policy.Items.Add(label);
        _role.SelectedIndex = 7;
        _priority.SelectedIndex = 1;
        _policy.SelectedIndex = 0;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = _workspace.IsDeviceManaged ? "设备接管：只查看真实设备回执、请求取消，不允许手工标记播放完成或注入演示管制。" : "离线音频控制台：只驱动 Global Audio Manager 的队列、优先级抢占、停止确认、暂停/恢复、过期、完成/失败/取消与内存历史，不合成语音、不打开声卡，也不代表真实音频已经播放、停止或暂停。真实 TTS、物理输出、PTT 打断和 Windows 人工验收仍需电脑验证。",
            TextWrapping = TextWrapping.Wrap
        });

        var form = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
        form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
        form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        form.RowDefinitions.Add(new RowDefinition());
        form.RowDefinitions.Add(new RowDefinition());
        form.RowDefinitions.Add(new RowDefinition());
        form.RowDefinitions.Add(new RowDefinition());

        form.Children.Add(Place(new TextBlock { Text = "角色", VerticalAlignment = VerticalAlignment.Center }, 0, 0));
        form.Children.Add(Place(_role, 0, 1));
        form.Children.Add(Place(new TextBlock { Text = "优先级", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) }, 0, 2));
        form.Children.Add(Place(_priority, 0, 3));
        form.Children.Add(Place(new TextBlock { Text = "输出通道", VerticalAlignment = VerticalAlignment.Center }, 1, 0));
        form.Children.Add(Place(_channel, 1, 1));
        form.Children.Add(Place(new TextBlock { Text = "文本", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) }, 1, 2));
        form.Children.Add(Place(_text, 1, 3));
        form.Children.Add(Place(new TextBlock { Text = "中断策略", VerticalAlignment = VerticalAlignment.Center }, 2, 0));
        form.Children.Add(Place(_policy, 2, 1));
        form.Children.Add(Place(new TextBlock { Text = "过期秒（0=不过期）", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) }, 2, 2));
        form.Children.Add(Place(_expirySeconds, 2, 3));
        form.IsEnabled = !_workspace.IsDeviceManaged;
        panel.Children.Add(form);

        var enqueue = MakeButton("入队演示请求");
        enqueue.Click += (_, _) => Enqueue();
        enqueue.IsEnabled = !_workspace.IsDeviceManaged;
        panel.Children.Add(enqueue);

        var startPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        startPanel.Children.Add(new TextBlock { Text = "启动通道（空=默认）", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 6, 0) });
        startPanel.Children.Add(_startChannel);
        _startChannel.Width = 160;
        _startChannel.Margin = new Thickness(0, 4, 8, 0);
        startPanel.Children.Add(MakeButton("开始下一条", (_, _) => Run(() =>
            _workspace.StartNext(string.IsNullOrWhiteSpace(_startChannel.Text) ? null : _startChannel.Text))));
        startPanel.IsEnabled = !_workspace.IsDeviceManaged;
        panel.Children.Add(startPanel);

        panel.Children.Add(Label(_workspace.IsDeviceManaged ? "活动播报（单设备串行）" : "活动播报（选择后操作；不同通道可并行）"));
        panel.Children.Add(_active);

        var activePanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        activePanel.Children.Add(MakeButton("暂停", (_, _) => ActOnActive(_workspace.Pause)));
        activePanel.Children.Add(MakeButton("恢复", (_, _) => ActOnActive(_workspace.Resume)));
        activePanel.Children.Add(MakeButton("完成", (_, _) => ActOnActive(_workspace.Complete)));
        activePanel.Children.Add(MakeButton("失败", (_, _) => ActOnActive(id => _workspace.Fail(id, "控制台模拟输出失败"))));
        activePanel.Children.Add(MakeButton("取消", (_, _) => ActOnActive(_workspace.Cancel)));
        activePanel.Children.Add(MakeButton("确认已停止", (_, _) => ActOnActive(_workspace.ConfirmStopped)));
        activePanel.Children.Add(MakeButton("清除历史", (_, _) =>
        {
            var removed = _workspace.ClearHistory();
            _status.Text = $"已清除 {removed} 条播放历史（仅内存）。";
            Refresh();
        }));
        if (_workspace.IsDeviceManaged)
            foreach (var button in activePanel.Children.OfType<Button>())
                button.IsEnabled = Equals(button.Content, "取消") || Equals(button.Content, "清除历史");
        panel.Children.Add(activePanel);

        panel.Children.Add(_status);
        panel.Children.Add(Label("待播请求"));
        panel.Children.Add(_pendingList);
        panel.Children.Add(Label("活动播报"));
        panel.Children.Add(_activeList);
        panel.Children.Add(Label("播放历史（仅内存，最多 1024 条）"));
        panel.Children.Add(_historyList);

        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Refresh();
    }

    private static TextBlock Label(string text) =>
        new() { Text = text, Margin = new Thickness(0, 10, 0, 2) };

    private static TextBox ReadOnlyBox() => new()
    {
        IsReadOnly = true,
        TextWrapping = TextWrapping.Wrap,
        AcceptsReturn = true,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Height = 126
    };

    private static Button MakeButton(string text) =>
        new() { Content = text, Margin = new Thickness(0, 4, 8, 0), Padding = new Thickness(10, 4, 10, 4) };

    private static Button MakeButton(string text, RoutedEventHandler handler)
    {
        var button = MakeButton(text);
        button.Click += handler;
        return button;
    }

    private static T Place<T>(T element, int row, int column) where T : UIElement
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        if (element is FrameworkElement item)
        {
            item.Margin = new Thickness(column == 0 ? 0 : 6, row == 0 ? 0 : 6, 0, 0);
        }
        return element;
    }

    private static string RoleLabel(AudioRole role) =>
        RoleOptions.FirstOrDefault(option => option.Role == role).Label ?? role.ToString();

    private static string PriorityLabel(AudioPriority priority) =>
        PriorityOptions.FirstOrDefault(option => option.Priority == priority).Label ?? priority.ToString();

    private void Enqueue()
    {
        var role = RoleOptions[Math.Clamp(_role.SelectedIndex, 0, RoleOptions.Length - 1)].Role;
        var priority = PriorityOptions[Math.Clamp(_priority.SelectedIndex, 0, PriorityOptions.Length - 1)].Priority;
        var policy = PolicyOptions[Math.Clamp(_policy.SelectedIndex, 0, PolicyOptions.Length - 1)].Policy;
        DateTimeOffset? expiresAtUtc = null;
        var expiryText = _expirySeconds.Text.Trim();
        if (expiryText.Length > 0)
        {
            if (!int.TryParse(expiryText, out var seconds) || seconds < 0)
            {
                _status.Text = "过期秒数必须是非负整数（0 表示不过期）。";
                return;
            }
            if (seconds > 0)
                expiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(seconds);
        }
        var result = _workspace.EnqueueDemo(role, _text.Text, priority, _channel.Text, policy, expiresAtUtc);
        _status.Text = result.Message;
        Refresh();
    }

    private void ActOnActive(Func<string, AudioPlaybackResult> action)
    {
        var id = _activeIds.Count > 0 && _active.SelectedIndex >= 0
            ? _activeIds[Math.Min(_active.SelectedIndex, _activeIds.Count - 1)]
            : null;
        if (id is null)
        {
            _status.Text = "当前没有活动播报；请先入队并开始下一条。";
            return;
        }
        Run(() => action(id));
    }

    private void Run(Func<AudioPlaybackResult> action)
    {
        try
        {
            var result = action();
            _status.Text = result.Message;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            _status.Text = "操作被拒绝：" + error.Message;
        }
        Refresh();
    }

    private void Refresh()
    {
        var snapshot = _workspace.Snapshot();
        var selectedId = _active.SelectedItem is ActiveChoice selected ? selected.PlaybackId : null;
        _active.Items.Clear();
        _activeIds.Clear();
        foreach (var playback in snapshot.ActivePlaybacks)
        {
            var choice = new ActiveChoice(
                playback.PlaybackId,
                $"{RoleLabel(playback.Request.Role)} | {playback.Request.OutputChannel ?? "默认通道"} | {PlaybackText(playback.Request)}");
            _active.Items.Add(choice);
            _activeIds.Add(playback.PlaybackId);
        }
        if (selectedId is not null && _activeIds.IndexOf(selectedId) is var index && index >= 0)
            _active.SelectedIndex = index;
        else if (_active.Items.Count > 0)
            _active.SelectedIndex = 0;

        _activeList.Text = snapshot.ActivePlaybacks.Count == 0
            ? "（无）"
            : string.Join(Environment.NewLine, snapshot.ActivePlaybacks.Select(playback =>
                $"[{playback.PlaybackId}] {RoleLabel(playback.Request.Role)} | {PriorityLabel(playback.Request.Priority)} | {playback.Request.OutputChannel ?? "默认通道"} | {PlaybackText(playback.Request)}"));

        _pendingList.Text = snapshot.PendingRequests.Count == 0
            ? "（无）"
            : string.Join(Environment.NewLine, snapshot.PendingRequests.Select(request =>
                $"({request.RequestId}) {RoleLabel(request.Role)} | {PriorityLabel(request.Priority)} | {request.OutputChannel ?? "默认通道"} | {request.InterruptionPolicy} | 过期 {request.ExpiresAtUtc?.ToString("HH:mm:ss") ?? "无"} | {PlaybackText(request)}"));

        _historyList.Text = snapshot.History.Count == 0
            ? "（无）"
            : string.Join(Environment.NewLine, snapshot.History.Select(entry =>
                $"{entry.StartedAtUtc:HH:mm:ss}–{entry.EndedAtUtc:HH:mm:ss} {entry.Status} | {RoleLabel(entry.Request.Role)} | {PlaybackText(entry.Request)} | {entry.Message}"));
    }

    private sealed record ActiveChoice(string PlaybackId, string Label)
    {
        public override string ToString() => Label;
    }

    private static string PlaybackText(AudioRequest request) =>
        request.Text.Length <= 60 ? request.Text : request.Text[..60] + "...";
}
