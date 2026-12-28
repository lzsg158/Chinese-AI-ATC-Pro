using System.IO;
using System.Windows;
using System.Windows.Threading;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class PushbackWindow : Window
{
    private readonly HostAutoPushbackWorkspace _workspace;
    private readonly DispatcherTimer _timer;
    private readonly List<string> _history = [];
    private bool _initializing;
    private bool _busy;
    private bool _closed;

    public PushbackWindow(HostAutoPushbackWorkspace workspace, string? preferredAircraftKey = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        InitializeComponent();
        _workspace = workspace;
        _initializing = true;
        AutoPushbackCheckBox.IsChecked = workspace.AutoEnabled;
        _initializing = false;
        HistoryList.ItemsSource = _history;
        Render(workspace.Status);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += Timer_Tick;
        _timer.Start();
        Closed += (_, _) =>
        {
            _closed = true;
            _timer.Stop();
        };
    }

    private async void Timer_Tick(object? sender, EventArgs e)
    {
        if (_closed || _busy) return;
        _busy = true;
        try
        {
            var status = await _workspace.ObserveAndAutoStartAsync();
            if (!_closed) Render(status);
        }
        catch (Exception error) when (error is IOException or InvalidOperationException
            or ObjectDisposedException or OperationCanceledException or TimeoutException)
        {
            if (!_closed) MessageText.Text = $"自动推出轮询未完成：{error.Message}";
        }
        finally
        {
            _busy = false;
        }
    }

    private void Render(HostPushbackStatus status)
    {
        StateText.Text = FormatState(status.State);
        MessageText.Text = status.Message;
        var permission = status.ClearanceReadbackVerified ? "已通过" : "未通过/等待";
        var speed = status.GroundSpeedKnots is { } knots ? $"{knots:0.0} 节" : "无";
        var heading = status.HeadingDegrees is { } degrees ? $"{degrees:0}°" : "无";
        DetailText.Text = $"许可复诵：{permission}　遥测：{(status.OnGround ? "地面" : "空中/未知")}　地速：{speed}　航向：{heading}　自动模式：{(status.AutoEnabled ? "已启用" : "关闭")}";
        AutoPushbackCheckBox.IsChecked = status.AutoEnabled;
        StartButton.IsEnabled = status.CanStart;
        StopButton.IsEnabled = status.CanStop;
        var line = $"{status.ObservedAtUtc.ToLocalTime():HH:mm:ss} {FormatState(status.State)}：{status.Message}";
        if (_history.Count == 0 || _history[^1] != line)
        {
            _history.Insert(0, line);
            if (_history.Count > 80) _history.RemoveAt(_history.Count - 1);
            HistoryList.Items.Refresh();
        }
    }

    private static string FormatState(HostPushbackState state) => state switch
    {
        HostPushbackState.Disabled => "未启用",
        HostPushbackState.WaitingForClearance => "等待推出许可复诵",
        HostPushbackState.WaitingForConditions => "等待满足推出条件",
        HostPushbackState.Ready => "条件满足",
        HostPushbackState.Requesting => "正在请求 Bridge",
        HostPushbackState.Started => "已发出 START，等待运动",
        HostPushbackState.Moving => "推出中",
        HostPushbackState.Completed => "已完成",
        HostPushbackState.Failed => "失败/中止",
        HostPushbackState.Stopped => "已停止",
        _ => "未知"
    };

    private void AutoPushbackCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        Render(_workspace.SetAutoEnabled(AutoPushbackCheckBox.IsChecked == true));
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        StartButton.IsEnabled = false;
        try
        {
            Render(await _workspace.StartAsync());
        }
        finally
        {
            _busy = false;
        }
    }

    private async void StopButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (MessageBox.Show(this, "确认向 Bridge 发送一次停止推出指令？\n停止后请人工确认飞机已停稳。",
                "停止推出", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        _busy = true;
        StopButton.IsEnabled = false;
        try
        {
            Render(await _workspace.StopAsync());
        }
        finally
        {
            _busy = false;
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Render(_workspace.Observe());

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
