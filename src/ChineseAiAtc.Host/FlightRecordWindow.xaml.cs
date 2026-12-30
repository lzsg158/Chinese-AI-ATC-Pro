using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

public partial class FlightRecordWindow : Window
{
    private static readonly IReadOnlyList<EventTypeOption> EventTypes =
    [
        new(null, "全部类型"),
        new(FlightRecordEventType.FlightStarted, AtcLabels.FlightEventType(FlightRecordEventType.FlightStarted)),
        new(FlightRecordEventType.StatusObserved, AtcLabels.FlightEventType(FlightRecordEventType.StatusObserved)),
        new(FlightRecordEventType.PhaseChanged, AtcLabels.FlightEventType(FlightRecordEventType.PhaseChanged)),
        new(FlightRecordEventType.RouteObserved, AtcLabels.FlightEventType(FlightRecordEventType.RouteObserved)),
        new(FlightRecordEventType.ControllerEvent, AtcLabels.FlightEventType(FlightRecordEventType.ControllerEvent)),
        new(FlightRecordEventType.ReadbackEvent, AtcLabels.FlightEventType(FlightRecordEventType.ReadbackEvent)),
        new(FlightRecordEventType.FrequencyChanged, AtcLabels.FlightEventType(FlightRecordEventType.FrequencyChanged)),
        new(FlightRecordEventType.FlightEnded, AtcLabels.FlightEventType(FlightRecordEventType.FlightEnded)),
        new(FlightRecordEventType.CopilotEvent, AtcLabels.FlightEventType(FlightRecordEventType.CopilotEvent)),
        new(FlightRecordEventType.CabinEvent, AtcLabels.FlightEventType(FlightRecordEventType.CabinEvent))
    ];

    private readonly HostFlightRecordWorkspace _workspace;

    public FlightRecordWindow(HostFlightRecordWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        InitializeComponent();
        _workspace = workspace;
        DirectoryBox.Text = workspace.DirectoryPath;
        TypeFilterCombo.ItemsSource = EventTypes;
        TypeFilterCombo.SelectedIndex = 0;
        Search();
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Search();

    private void SearchButton_Click(object sender, RoutedEventArgs e) => Search();

    private void FlightCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        ExportButton.IsEnabled = FlightCombo.SelectedItem is FlightOption;

    private void Search()
    {
        try
        {
            var result = _workspace.Search(BuildQuery());
            EventGrid.ItemsSource = result.Events
                .Select(recordEvent => new FlightRecordRow(recordEvent, Describe(recordEvent)))
                .ToList();
            IssueGrid.ItemsSource = result.Issues;

            var previousFlight = (FlightCombo.SelectedItem as FlightOption)?.FlightId;
            var flights = result.Events
                .Select(recordEvent => recordEvent.FlightId)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(flightId => flightId, StringComparer.Ordinal)
                .Select(flightId =>
                {
                    var count = result.Events.Count(recordEvent =>
                        string.Equals(recordEvent.FlightId, flightId, StringComparison.Ordinal));
                    return new FlightOption(flightId, $"{flightId}  ·  {count} 条事件");
                })
                .ToList();
            FlightCombo.ItemsSource = flights;
            var selected = flights.FirstOrDefault(option =>
                string.Equals(option.FlightId, previousFlight, StringComparison.Ordinal));
            FlightCombo.SelectedItem = selected ?? flights.FirstOrDefault();

            StatusText.Text = result.Events.Count == 0
                ? $"查询完成：没有找到事件；扫描 {result.FilesScanned} 个文件，{result.Issues.Count} 条说明。"
                : $"查询完成：{result.Events.Count} 条事件，来自 {result.FilesScanned} 个文件；" +
                  $"{result.Issues.Count} 个问题，重复 {result.DuplicateCount} 条。";
        }
        catch (Exception ex) when (IsExpectedException(ex))
        {
            EventGrid.ItemsSource = null;
            IssueGrid.ItemsSource = null;
            FlightCombo.ItemsSource = null;
            StatusText.Text = "查询失败：" + ex.Message;
            MessageBox.Show(this, ex.Message, "航班记录查询失败",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private FlightRecordQuery BuildQuery()
    {
        var selectedType = (TypeFilterCombo.SelectedItem as EventTypeOption)?.Type;
        return new FlightRecordQuery
        {
            FlightId = NullIfBlank(FlightIdFilterBox.Text),
            Callsign = NullIfBlank(CallsignFilterBox.Text),
            Types = selectedType is { } type ? [type] : null
        };
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (FlightCombo.SelectedItem is not FlightOption option)
            return;

        var dialog = new SaveFileDialog
        {
            Title = "导出航班记录",
            Filter = "JSON 文件 (*.json)|*.json",
            DefaultExt = ".json",
            FileName = SafeFileName(option.FlightId) + ".json",
            AddExtension = true
        };
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!string.IsNullOrWhiteSpace(documents))
            dialog.InitialDirectory = documents;
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var result = _workspace.ExportFlight(option.FlightId, dialog.FileName, overwrite: true);
            if (!result.Found)
            {
                StatusText.Text = "未找到所选航班：" + option.FlightId;
                return;
            }

            var uniqueIssues = result.Issues
                .Select(issue => $"{issue.FileName}:{issue.LineNumber} {issue.Code}")
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            StatusText.Text = $"已导出 {result.FlightId}：{result.EventCount} 条事件，" +
                $"{result.Gaps.Count} 个序列缺口，重复 {result.DuplicateCount} 条" +
                (uniqueIssues.Length == 0 ? "。" : $"；问题：{string.Join("、", uniqueIssues)}。");
        }
        catch (Exception ex) when (IsExpectedException(ex))
        {
            StatusText.Text = "导出失败：" + ex.Message;
            MessageBox.Show(this, ex.Message, "航班记录导出失败",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RetentionButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryReadRetentionPolicy(out var policy, out var error))
        {
            MessageBox.Show(this, error, "清理规则无效", MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var confirmation = MessageBox.Show(this,
            "将按填写的规则删除记录目录中的 JSONL 文件，删除后无法恢复。\n\n" +
            "本窗口目前无法识别正在写入的活动记录文件；请先停止录制或确认当前没有活动记录，再执行清理。\n\n继续？",
            "确认清理航班记录", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes)
            return;

        try
        {
            var result = _workspace.ApplyRetention(policy);
            Search();
            StatusText.Text = $"清理完成：删除 {result.DeletedFiles.Count} 个文件，" +
                $"保留 {result.KeptFiles.Count} 个，跳过活动文件 {result.SkippedActiveFiles.Count} 个，" +
                $"释放 {result.BytesFreed} 字节，失败 {result.Failures.Count} 个。" +
                (result.Failures.Count == 0
                    ? string.Empty
                    : " 失败：" + string.Join("、",
                        result.Failures.Select(failure => $"{failure.FileName}（{failure.Error}）")));
        }
        catch (Exception ex) when (IsExpectedException(ex))
        {
            StatusText.Text = "清理失败：" + ex.Message;
            MessageBox.Show(this, ex.Message, "航班记录清理失败",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool TryReadRetentionPolicy(
        out FlightRecordRetentionPolicy policy,
        out string error)
    {
        policy = new FlightRecordRetentionPolicy();
        error = string.Empty;

        int? maxFiles = null;
        if (!string.IsNullOrWhiteSpace(MaxFilesBox.Text))
        {
            if (!int.TryParse(MaxFilesBox.Text.Trim(), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out var parsedFiles)
                || parsedFiles <= 0)
            {
                error = "“保留最新”必须是大于 0 的整数。";
                return false;
            }
            maxFiles = parsedFiles;
        }

        TimeSpan? maxAge = null;
        if (!string.IsNullOrWhiteSpace(MaxAgeDaysBox.Text))
        {
            if (!double.TryParse(MaxAgeDaysBox.Text.Trim(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var days)
                || !double.IsFinite(days)
                || days <= 0
                || days > TimeSpan.MaxValue.TotalDays)
            {
                error = "“最老”必须是大于 0 的天数。";
                return false;
            }
            maxAge = TimeSpan.FromDays(days);
        }

        long? maxTotalBytes = null;
        if (!string.IsNullOrWhiteSpace(MaxTotalMbBox.Text))
        {
            if (!double.TryParse(MaxTotalMbBox.Text.Trim(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var megabytes)
                || !double.IsFinite(megabytes)
                || megabytes <= 0
                || megabytes > long.MaxValue / (1024d * 1024d))
            {
                error = "“总大小”必须是大于 0 的 MB 数值。";
                return false;
            }
            maxTotalBytes = (long)Math.Ceiling(megabytes * 1024d * 1024d);
        }

        if (maxFiles is null && maxAge is null && maxTotalBytes is null)
        {
            error = "至少填写一个清理规则。";
            return false;
        }

        policy = new FlightRecordRetentionPolicy
        {
            MaxFiles = maxFiles,
            MaxAge = maxAge,
            MaxTotalBytes = maxTotalBytes
        };
        return true;
    }

    private static string? NullIfBlank(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string SafeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = value.Select(character =>
            invalid.Contains(character) ? '_' : character).ToArray();
        var result = new string(chars).Trim();
        return string.IsNullOrEmpty(result) ? "flight" : result;
    }

    private static string Describe(FlightRecordEvent recordEvent)
    {
        var parts = new List<string>();
        if (recordEvent.Station is { } station)
            parts.Add("席位：" + AtcLabels.Station(station));
        if (!string.IsNullOrWhiteSpace(recordEvent.InstructionText))
            parts.Add("指令：" + recordEvent.InstructionText);
        if (!string.IsNullOrWhiteSpace(recordEvent.ReadbackText))
            parts.Add("复诵：" + recordEvent.ReadbackText);
        if (!string.IsNullOrWhiteSpace(recordEvent.EventText))
            parts.Add(recordEvent.EventText!);
        if (!string.IsNullOrWhiteSpace(recordEvent.RouteText))
            parts.Add("航线：" + recordEvent.RouteText);
        if (recordEvent.FromFrequencyMHz is { } from || recordEvent.ToFrequencyMHz is { } to)
        {
            parts.Add($"频率：{FormatFrequency(recordEvent.FromFrequencyMHz)} → {FormatFrequency(recordEvent.ToFrequencyMHz)}");
        }
        if (!string.IsNullOrWhiteSpace(recordEvent.Note))
            parts.Add("备注：" + recordEvent.Note);
        return parts.Count == 0 ? "—" : string.Join("；", parts);
    }

    private static string FormatFrequency(decimal? value) =>
        value is { } frequency
            ? frequency.ToString("0.000", CultureInfo.InvariantCulture) + " MHz"
            : "—";

    private static bool IsExpectedException(Exception exception) =>
        exception is ArgumentException
            or IOException
            or UnauthorizedAccessException
            or InvalidOperationException
            or NotSupportedException
            or System.Security.SecurityException
            or JsonException;

    private sealed record EventTypeOption(FlightRecordEventType? Type, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed record FlightOption(string FlightId, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record FlightRecordRow(FlightRecordEvent Event, string Summary);
    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        var visible = AdvancedModeCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        RecordSequenceColumn.Visibility = visible;
        RecordFlightIdColumn.Visibility = visible;
        RecordCodeColumn.Visibility = visible;
        DirectoryPanel.Visibility = visible;
    }

}
