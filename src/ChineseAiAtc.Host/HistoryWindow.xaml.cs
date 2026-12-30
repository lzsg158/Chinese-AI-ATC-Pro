using System.Globalization;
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
    private readonly Func<IReadOnlyCollection<string>>? _activeSessionIdsProvider;
    private bool _loadingSessions;

    public HistoryWindow(
        HostHistoryWorkspace history,
        Func<IReadOnlyCollection<string>>? activeSessionIdsProvider = null)
    {
        ArgumentNullException.ThrowIfNull(history);
        InitializeComponent();
        _history = history;
        _activeSessionIdsProvider = activeSessionIdsProvider;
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

    private void PreviewRetentionButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBuildRetentionPolicy(out var policy, out var error)
            || !TryGetActiveSessionIds(out var activeSessionIds, out error))
        {
            RetentionStatusText.Text = error;
            return;
        }

        try
        {
            var report = _history.PreviewRetention(policy!, activeSessionIds);
            RetentionGrid.ItemsSource = report.Items;
            RetentionStatusText.Text = DescribeRetention(report);
            HistoryStatusText.Text = report.DirectoryExists
                ? "已生成保留清理预览；尚未删除任何文件。"
                : "本地通话历史目录尚不存在，无需清理。";
        }
        catch (Exception exception) when (IsHistoryError(exception))
        {
            RetentionGrid.ItemsSource = Array.Empty<CallHistoryRetentionItem>();
            RetentionStatusText.Text = $"预览保留清理失败：{exception.Message}";
        }
    }

    private void ExecuteRetentionButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBuildRetentionPolicy(out var policy, out var error)
            || !TryGetActiveSessionIds(out var activeSessionIds, out error))
        {
            RetentionStatusText.Text = error;
            return;
        }

        try
        {
            var preview = _history.PreviewRetention(policy!, activeSessionIds);
            RetentionGrid.ItemsSource = preview.Items;
            if (preview.PlannedDeleteCount == 0)
            {
                RetentionStatusText.Text = DescribeRetention(preview) + " 没有可删除的会话文件。";
                return;
            }

            var confirmation = MessageBox.Show(
                this,
                $"将删除 {preview.PlannedDeleteCount} 个会话文件，预计释放 {FormatBytes(preview.PlannedBytesFreed)}。\n" +
                $"当前活动会话 {activeSessionIds.Count} 个将受到保护。此操作不能撤销，继续吗？",
                "确认清理本地通话历史",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirmation != MessageBoxResult.Yes)
                return;

            var report = _history.ExecuteRetention(policy!, activeSessionIds);
            RetentionGrid.ItemsSource = report.Items;
            RetentionStatusText.Text = DescribeRetention(report);
            LoadSessions();
            SearchCalls();
            HistoryStatusText.Text = "保留清理完成：" + DescribeRetention(report);
        }
        catch (Exception exception) when (IsHistoryError(exception))
        {
            RetentionStatusText.Text = $"执行保留清理失败：{exception.Message}";
        }
    }

    private bool TryBuildRetentionPolicy(out CallHistoryRetentionPolicy? policy, out string error)
    {
        policy = null;
        error = string.Empty;
        if (!TryParseOptionalPositiveInt(RetentionMaxAgeBox.Text, out var maxAgeDays)
            || !TryParseOptionalPositiveInt(RetentionMaxSessionsBox.Text, out var maxSessions)
            || !TryParseOptionalPositiveMb(RetentionMaxSizeBox.Text, out var maxTotalBytes))
        {
            error = "保留规则必须填写正整数，或全部留空。";
            return false;
        }

        policy = new CallHistoryRetentionPolicy
        {
            MaxAgeDays = maxAgeDays,
            MaxSessions = maxSessions,
            MaxTotalBytes = maxTotalBytes
        };
        try
        {
            policy.Validate();
        }
        catch (ArgumentException exception)
        {
            error = exception.Message;
            policy = null;
            return false;
        }
        return true;
    }

    private bool TryGetActiveSessionIds(
        out IReadOnlyCollection<string> activeSessionIds,
        out string error)
    {
        error = string.Empty;
        try
        {
            activeSessionIds = _activeSessionIdsProvider?.Invoke() ?? Array.Empty<string>();
            return true;
        }
        catch (Exception exception)
        {
            activeSessionIds = Array.Empty<string>();
            error = "无法读取当前活动会话，已取消清理：" + exception.Message;
            return false;
        }
    }

    private static bool TryParseOptionalPositiveInt(string? text, out int? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        if (!int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            || parsed <= 0)
            return false;
        value = parsed;
        return true;
    }

    private static bool TryParseOptionalPositiveMb(string? text, out long? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        if (!long.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            || parsed <= 0
            || parsed > long.MaxValue / (1024L * 1024L))
            return false;
        value = parsed * 1024L * 1024L;
        return true;
    }

    private static string DescribeRetention(CallHistoryRetentionReport report)
    {
        var prefix = report.IsPreview ? "预览" : "执行";
        if (!report.DirectoryExists)
            return "本地通话历史目录不存在，未执行清理。";
        return $"{prefix}：保留 {report.RetainedCount} 个，计划删除 {report.PlannedDeleteCount} 个，" +
            $"实际删除 {report.DeletedCount} 个，跳过 {report.SkippedCount} 个，失败 {report.FailedCount} 个；" +
            $"计划释放 {FormatBytes(report.PlannedBytesFreed)}，实际释放 {FormatBytes(report.BytesFreed)}。";
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024L * 1024L)
            return $"{bytes / (1024d * 1024d * 1024d):0.##} GB";
        if (bytes >= 1024L * 1024L)
            return $"{bytes / (1024d * 1024d):0.##} MB";
        if (bytes >= 1024L)
            return $"{bytes / 1024d:0.##} KB";
        return $"{bytes} 字节";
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

    private sealed record SessionOption(string? SessionId, string Display)
    {
        public override string ToString() => Display;
    }
    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        var visible = AdvancedModeCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        HistorySessionColumn.Visibility = visible;
        ReadbackSessionColumn.Visibility = visible;
    }

}
