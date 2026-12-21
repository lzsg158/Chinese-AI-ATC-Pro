using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class MainWindow : Window
{
    private static readonly AtcStation[] StationValues =
    [
        AtcStation.ClearanceDelivery,
        AtcStation.Apron,
        AtcStation.Ground,
        AtcStation.Tower,
        AtcStation.Departure,
        AtcStation.Approach,
        AtcStation.Center
    ];

    private static readonly string[] StationLabels =
    [
        "放行",
        "机坪",
        "地面",
        "塔台",
        "离场",
        "进近",
        "区域管制"
    ];

    private readonly HostSessionWorkspace _workspace = new();

    public MainWindow()
    {
        InitializeComponent();
        StationCombo.ItemsSource = StationLabels;
        StationCombo.SelectedIndex = 0;
        SessionGrid.ItemsSource = _workspace.Sessions;
        AppendLog("Host 开发预览已启动；当前未连接 MSFS 2024，所有会话均需手动添加。");
    }

    private void AddAircraftButton_Click(object sender, RoutedEventArgs e)
    {
        var key = AircraftKeyBox.Text.Trim();
        var callsign = CallsignBox.Text.Trim();
        if (key.Length == 0 || callsign.Length == 0)
        {
            StatusText.Text = "请输入航空器键和呼号。";
            return;
        }

        if (StationCombo.SelectedIndex < 0 || StationCombo.SelectedIndex >= StationValues.Length)
        {
            StatusText.Text = "请选择有效的初始管制席位。";
            return;
        }

        try
        {
            var result = _workspace.AddAircraft(key, callsign, StationValues[StationCombo.SelectedIndex]);
            if (!result.IsRegistered)
            {
                StatusText.Text = result.Message;
                AppendLog($"注册失败：{result.Message}");
                return;
            }

            StatusText.Text = $"已注册离线会话 {result.AircraftKey}。";
            AppendLog($"新建离线会话：{result.AircraftKey} / {callsign} / {StationLabels[StationCombo.SelectedIndex]}");
            AircraftKeyBox.Clear();
            CallsignBox.Clear();
            SelectSession(result.AircraftKey);
            AircraftKeyBox.Focus();
        }
        catch (ArgumentException error)
        {
            StatusText.Text = $"输入无效：{error.Message}";
        }
    }

    private void RemoveButton_Click(object sender, RoutedEventArgs e)
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择一个会话。";
            return;
        }

        if (_workspace.RemoveAircraft(selected.AircraftKey))
        {
            AppendLog($"已移除会话：{selected.AircraftKey} / {selected.Callsign}");
            StatusText.Text = $"已移除会话 {selected.AircraftKey}。";
            MessageInput.Clear();
        }
        else
        {
            StatusText.Text = "会话不存在或已被移除。";
        }
    }

    private void SendByKeyButton_Click(object sender, RoutedEventArgs e)
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择目标会话。";
            return;
        }

        SubmitMessage(selected.AircraftKey, byCallsign: false);
    }

    private void SendByCallsignButton_Click(object sender, RoutedEventArgs e) =>
        SubmitMessage(null, byCallsign: true);

    private void SubmitMessage(string? selectedAircraftKey, bool byCallsign)
    {
        var message = MessageInput.Text;
        if (string.IsNullOrWhiteSpace(message))
        {
            StatusText.Text = "请输入通话内容。";
            MessageInput.Focus();
            return;
        }

        AtcPilotMessageRoutingResult result;
        try
        {
            result = byCallsign
                ? _workspace.SendPilotMessageByCallsign(message)
                : _workspace.SendPilotMessageByAircraftKey(selectedAircraftKey!, message);
        }
        catch (ArgumentException error)
        {
            StatusText.Text = $"无法发送：{error.Message}";
            return;
        }

        var routeLabel = byCallsign ? "按呼号" : selectedAircraftKey ?? "未指定";
        AppendLog($"飞行员（{routeLabel}）：{message}");
        if (result.IsProcessed)
        {
            AppendLog($"管制（{result.AircraftKey}）：{result.Response!.Text}");
            StatusText.Text = $"已处理；目标会话 {result.AircraftKey}。";
            MessageInput.Clear();
        }
        else
        {
            var matches = result.MatchingAircraftKeys.Count == 0
                ? string.Empty
                : $" 匹配会话：{string.Join("、", result.MatchingAircraftKeys)}。";
            AppendLog($"路由 {result.Status}：{result.Message}{matches}");
            StatusText.Text = $"{result.Status}：{result.Message}{matches}";
        }

        SelectSession(result.AircraftKey ?? selectedAircraftKey);
    }

    private void ClearLogButton_Click(object sender, RoutedEventArgs e) =>
        LogBox.Clear();

    private void SessionGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        UpdateSelectedSession();

    private void SelectSession(string? aircraftKey)
    {
        var item = aircraftKey is null
            ? null
            : SessionGrid.Items.Cast<AtcSessionSummary>()
                .FirstOrDefault(summary => summary.AircraftKey == aircraftKey);
        SessionGrid.SelectedItem = item;
        if (item is not null)
            SessionGrid.ScrollIntoView(item);
        UpdateSelectedSession();
    }

    private void UpdateSelectedSession()
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            SelectedSessionText.Text = "未选择会话。";
            SendByKeyButton.IsEnabled = false;
            RemoveButton.IsEnabled = false;
            return;
        }

        var lastReply = string.IsNullOrWhiteSpace(selected.LastControllerResponse)
            ? "（无）"
            : selected.LastControllerResponse;
        SelectedSessionText.Text =
            $"航空器键 {selected.AircraftKey} ｜ 呼号 {selected.Callsign} ｜ 席位 {AtcLabels.Station(selected.ActiveStation)}" +
            $" ｜ 阶段 {AtcLabels.Phase(selected.CurrentFlightPhase)} ｜ 通话次数 {selected.HistoryCount}\n" +
            $"最近管制回复：{lastReply}";
        SendByKeyButton.IsEnabled = true;
        RemoveButton.IsEnabled = true;
    }

    private void AppendLog(string text)
    {
        LogBox.AppendText($"[{DateTimeOffset.Now:HH:mm:ss}] {text}{Environment.NewLine}");
        LogBox.ScrollToEnd();
    }
}
