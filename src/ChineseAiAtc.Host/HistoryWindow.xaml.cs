using System.IO;
using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

public partial class HistoryWindow : Window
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

    private readonly HostHistoryWorkspace _history;
    private bool _loadingSessions;

    public HistoryWindow(HostHistoryWorkspace history)
    {
        ArgumentNullException.ThrowIfNull(history);
        InitializeComponent();
        _history = history;
        StationFilterCombo.ItemsSource = new[] { "全部席位" }.Concat(StationLabels).ToArray();
        StationFilterCombo.SelectedIndex = 0;
        LoadSessions();
        SearchCalls();
    }

    private void LoadSessions()
    {
        var previous = (SessionCombo.SelectedItem as SessionOption)?.SessionId;
        var options = new List<SessionOption> { new(null, "全部会话") };
        var status = "尚未发现本地历史文件。";
        try
        {
            var sessions = _history.ListSessions();
            foreach (var summary in sessions)
            {
                var shortId = summary.SessionId.Length > 8
                    ? summary.SessionId[..8] + "…"
                    : summary.SessionId;
                options.Add(new SessionOption(
                    summary.SessionId,
                    $"{shortId}  ·  {summary.EventCount} 事件  ·  最后 {summary.LastEventAt.ToLocalTime():yyyy-MM-dd HH:mm}"));
            }
            status = $"共发现 {sessions.Count} 个本地会话。";
        }
        catch (Exception error) when (IsHistoryError(error))
        {
            status = $"读取本地历史目录失败：{error.Message}";
        }

        _loadingSessions = true;
        SessionCombo.ItemsSource = options;
        SessionCombo.SelectedItem = options.FirstOrDefault(option => option.SessionId == previous) ?? options[0];
        _loadingSessions = false;
        ExportButton.IsEnabled = (SessionCombo.SelectedItem as SessionOption)?.SessionId is not null;
        HistoryStatusText.Text = status;
        RefreshReadbacks();
    }

    private void SessionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSessions)
            return;

        ExportButton.IsEnabled = (SessionCombo.SelectedItem as SessionOption)?.SessionId is not null;
        RefreshReadbacks();
    }

    private void RefreshReadbacks()
    {
        if ((SessionCombo.SelectedItem as SessionOption)?.SessionId is not { } sessionId)
        {
            ReadbackGrid.ItemsSource = Array.Empty<AtcSessionEvent>();
            return;
        }

        try
        {
            ReadbackGrid.ItemsSource = _history.ReadReadbackHistory(sessionId);
        }
        catch (Exception error) when (IsHistoryError(error))
        {
            ReadbackGrid.ItemsSource = Array.Empty<AtcSessionEvent>();
            HistoryStatusText.Text = $"读取复诵历史失败：{error.Message}";
        }
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e) => SearchCalls();

    private void ClearFiltersButton_Click(object sender, RoutedEventArgs e)
    {
        CallsignFilterBox.Clear();
        TextFilterBox.Clear();
        FromUtcFilterBox.Clear();
        ToUtcFilterBox.Clear();
        StationFilterCombo.SelectedIndex = 0;
        SearchCalls();
    }

    private void SearchCalls()
    {
        try
        {
            var selectedSession = (SessionCombo.SelectedItem as SessionOption)?.SessionId;
            var callsign = string.IsNullOrWhiteSpace(CallsignFilterBox.Text)
                ? null
                : CallsignFilterBox.Text.Trim();
            var text = string.IsNullOrWhiteSpace(TextFilterBox.Text)
                ? null
                : TextFilterBox.Text.Trim();
            AtcStation? station = StationFilterCombo.SelectedIndex > 0
                ? StationValues[StationFilterCombo.SelectedIndex - 1]
                : null;

            if (!HostHistoryTimeFilter.TryBuildQuery(
                    selectedSession, callsign, text, station,
                    FromUtcFilterBox.Text, ToUtcFilterBox.Text,
                    out var query, out var error))
            {
                // Invalid time input only prompts; history files are untouched
                // and the previous results stay on screen.
                HistoryStatusText.Text = error;
                return;
            }

            var results = _history.SearchCallHistory(query!);
            CallGrid.ItemsSource = results;
            HistoryStatusText.Text = $"找到 {results.Count} 条通话记录。";
        }
        catch (Exception error) when (IsHistoryError(error))
        {
            CallGrid.ItemsSource = Array.Empty<AtcCallHistoryEntry>();
            HistoryStatusText.Text = $"查询通话历史失败：{error.Message}";
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if ((SessionCombo.SelectedItem as SessionOption)?.SessionId is not { } sessionId)
        {
            HistoryStatusText.Text = "请先选择具体会话，再导出完整 JSONL 事件日志。";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "导出 ATC 会话事件日志",
            Filter = "ATC 会话事件日志 (*.jsonl)|*.jsonl|所有文件 (*.*)|*.*",
            DefaultExt = ".jsonl",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = $"atc-history-{sessionId[..8]}.jsonl"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            _history.ExportSession(sessionId, dialog.FileName, overwrite: true);
            HistoryStatusText.Text = $"已导出 {sessionId} 的完整事件日志：{dialog.FileName}";
        }
        catch (Exception error) when (IsHistoryError(error))
        {
            HistoryStatusText.Text = $"导出会话历史失败：{error.Message}";
        }
    }

    private static bool IsHistoryError(Exception error) =>
        error is ArgumentException
            or InvalidDataException
            or IOException
            or UnauthorizedAccessException
            or NotSupportedException;

    private sealed record SessionOption(string? SessionId, string Display);
}
