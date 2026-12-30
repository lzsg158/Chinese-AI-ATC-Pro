using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class ReplayWindow : Window
{
    private const double TrackWidth = 760;
    private const double TrackHeight = 360;
    private const double TrackPadding = 28;

    private readonly HostReplayWorkspace _workspace;
    private readonly DispatcherTimer _timer;
    private DateTime _lastTickUtc;
    private bool _updatingSlider;

    public ReplayWindow(HostFlightRecordWorkspace records)
    {
        ArgumentNullException.ThrowIfNull(records);
        InitializeComponent();
        _workspace = new HostReplayWorkspace(records);
        DirectoryBox.Text = _workspace.DirectoryPath;
        SpeedCombo.ItemsSource = new[] { 0.25, 0.5, 1.0, 2.0, 4.0, 8.0 };
        SpeedCombo.SelectedIndex = 2;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += Timer_Tick;
        RefreshFlights();
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        base.OnClosed(e);
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshFlights();

    private void FlightCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        LoadButton.IsEnabled = FlightCombo.SelectedItem is FlightOption;

    private void LoadButton_Click(object sender, RoutedEventArgs e)
    {
        if (FlightCombo.SelectedItem is not FlightOption option)
            return;

        _timer.Stop();
        var result = _workspace.LoadFlight(option.FlightId);
        if (!result.Found || result.Error is not null || result.Timeline is null)
        {
            SetReplayControlsEnabled(false);
            StateText.Text = result.Found ? "无法回放" : "未找到航班";
            StateBox.Text = result.Error ?? "未找到该航班的可回放记录。";
            ClearFrame();
            return;
        }

        SetReplayControlsEnabled(true);
        SpeedCombo.SelectedIndex = 2;
        _workspace.SetSpeed(GetSelectedSpeed());
        PositionSlider.Maximum = result.Timeline.Duration.TotalSeconds;
        PositionSlider.Value = 0;
        StatusText.Text = result.Issues.Count == 0
            ? $"已载入 {option.FlightId}：{result.Timeline.Events.Count} 条事件，{result.Timeline.Breakpoints.Count} 个序列断点。"
            : $"已载入 {option.FlightId}：{result.Timeline.Events.Count} 条事件，{result.Timeline.Breakpoints.Count} 个序列断点；文件问题 {result.Issues.Count} 项（详见航班记录窗口）。";
        Render(_workspace.Snapshot());
    }

    private void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_workspace.HasLoadedFlight)
            return;
        _workspace.Play();
        _lastTickUtc = DateTime.UtcNow;
        _timer.Start();
        Render(_workspace.Snapshot());
    }

    private void PauseButton_Click(object sender, RoutedEventArgs e)
    {
        _timer.Stop();
        if (_workspace.HasLoadedFlight)
        {
            _workspace.Pause();
            Render(_workspace.Snapshot());
        }
    }

    private void StartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_workspace.HasLoadedFlight)
        {
            _workspace.SeekToStart();
            Render(_workspace.Snapshot());
        }
    }

    private void EndButton_Click(object sender, RoutedEventArgs e)
    {
        _timer.Stop();
        if (_workspace.HasLoadedFlight)
        {
            _workspace.SeekToEnd();
            Render(_workspace.Snapshot());
        }
    }

    private void SpeedCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_workspace.HasLoadedFlight || !IsInitialized)
            return;
        try
        {
            _workspace.SetSpeed(GetSelectedSpeed());
            Render(_workspace.Snapshot());
        }
        catch (ArgumentOutOfRangeException error)
        {
            StatusText.Text = error.Message;
        }
    }

    private void PositionSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updatingSlider || !_workspace.HasLoadedFlight)
            return;
        if (_workspace.Timeline?.StartUtc is not { } start)
            return;
        _workspace.Seek(start.AddSeconds(Math.Max(0, e.NewValue)));
        Render(_workspace.Snapshot());
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (!_workspace.HasLoadedFlight)
        {
            _timer.Stop();
            return;
        }
        var now = DateTime.UtcNow;
        var elapsed = now - _lastTickUtc;
        _lastTickUtc = now;
        if (elapsed < TimeSpan.Zero)
            elapsed = TimeSpan.Zero;
        try
        {
            _workspace.Advance(elapsed);
            var frame = _workspace.Snapshot();
            Render(frame);
            if (frame.State != FlightPlaybackState.Playing)
                _timer.Stop();
        }
        catch (Exception error) when (error is ArgumentOutOfRangeException
            or InvalidOperationException)
        {
            _timer.Stop();
            StatusText.Text = $"回放推进失败：{error.Message}";
        }
    }

    private double GetSelectedSpeed() =>
        SpeedCombo.SelectedItem is double speed ? speed : 1.0;

    private void RefreshFlights()
    {
        try
        {
            var previous = (FlightCombo.SelectedItem as FlightOption)?.FlightId;
            var options = _workspace.ListFlights()
                .Select(summary => new FlightOption(
                    summary.FlightId,
                    $"{summary.FlightId} · {summary.Callsign} · {summary.EventCount} 条 · {FormatTime(summary.StartUtc)} UTC"))
                .ToList();
            FlightCombo.ItemsSource = options;
            if (options.Count == 0)
            {
                FlightCombo.SelectedIndex = -1;
                LoadButton.IsEnabled = false;
                StatusText.Text = "没有可回放的本地航班记录。";
                return;
            }
            var selected = previous is null
                ? null
                : options.FirstOrDefault(option =>
                    string.Equals(option.FlightId, previous, StringComparison.Ordinal));
            FlightCombo.SelectedItem = selected ?? options[0];
            LoadButton.IsEnabled = true;
            StatusText.Text = $"发现 {options.Count} 个本地航班。";
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            LoadButton.IsEnabled = false;
            StatusText.Text = $"读取航班记录失败：{error.Message}";
        }
    }

    private void SetReplayControlsEnabled(bool enabled)
    {
        PlayButton.IsEnabled = enabled;
        PauseButton.IsEnabled = enabled;
        StartButton.IsEnabled = enabled;
        EndButton.IsEnabled = enabled;
        SpeedCombo.IsEnabled = enabled;
        PositionSlider.IsEnabled = enabled;
    }

    private void ClearFrame()
    {
        StateBox.Text = string.Empty;
        TrackSummary.Text = string.Empty;
        TrackCanvas.Children.Clear();
        TrackGrid.ItemsSource = null;
        MessageGrid.ItemsSource = null;
        EventGrid.ItemsSource = null;
        BreakpointGrid.ItemsSource = null;
        PositionText.Text = string.Empty;
    }

    private void Render(FlightPlaybackFrame frame)
    {
        var timeline = _workspace.Timeline;
        if (timeline is null)
            return;

        if (timeline.StartUtc is { } start)
        {
            _updatingSlider = true;
            PositionSlider.Maximum = Math.Max(0, timeline.Duration.TotalSeconds);
            PositionSlider.Value = Math.Clamp(
                frame.PositionUtc is { } position
                    ? (position - start).TotalSeconds
                    : 0,
                0,
                PositionSlider.Maximum);
            _updatingSlider = false;
        }

        StateText.Text = frame.State switch
        {
            FlightPlaybackState.Playing => "回放中",
            FlightPlaybackState.Paused => "已暂停",
            FlightPlaybackState.Ended => "已到结尾",
            _ => "未载入航班"
        };
        PauseButton.IsEnabled = frame.State == FlightPlaybackState.Playing;
        PositionText.Text =
            $"回放位置：{FormatTime(frame.PositionUtc)}（{frame.AppliedEventCount}/{timeline.Events.Count} 条事件）";

        StateBox.Text = BuildStateText(frame, timeline);
        TrackSummary.Text =
            $"当前已重放 {frame.Track.Count} 个位置点；时间轴共 {timeline.Events.Count} 条记录；" +
            $"序列断点 {frame.Breakpoints.Count} 个；" +
            (frame.ActiveBreakpoint is { } active
                ? $"当前位置处于缺失序列 {active.FromSequence}–{active.ToSequence} 区间。"
                : "当前不在缺失序列区间内。");
        TrackGrid.ItemsSource = frame.Track
            .Select(point => new TrackRow(
                point.Sequence,
                FormatTime(point.TimestampUtc),
                FormatNumber(point.LatitudeDegrees, "0.######"),
                FormatNumber(point.LongitudeDegrees, "0.######"),
                FormatNumber(point.AltitudeFeet, "0.#")))
            .ToList();
        MessageGrid.ItemsSource = frame.Messages
            .Select(message => new MessageRow(
                FormatTime(message.TimestampUtc),
                MessageKindLabel(message.Kind),
                message.Sequence,
                message.Text))
            .ToList();
        EventGrid.ItemsSource = frame.EventLog
            .Select(recordEvent => new EventRow(
                FormatTime(recordEvent.TimestampUtc),
                recordEvent.Sequence,
                AtcLabels.FlightEventType(recordEvent.Type),
                AtcLabels.Phase(recordEvent.Phase),
                DescribeEvent(recordEvent)))
            .ToList();
        BreakpointGrid.ItemsSource = frame.Breakpoints
            .Select(breakpoint => new BreakpointRow(
                breakpoint.FromSequence,
                breakpoint.ToSequence,
                FormatTime(breakpoint.BeforeUtc),
                FormatTime(breakpoint.AfterUtc)))
            .ToList();
        DrawTrack(frame);
    }

    private static string BuildStateText(FlightPlaybackFrame frame, FlightPlaybackTimeline timeline)
    {
        var state = frame.FlightState;
        var builder = new StringBuilder();
        builder.AppendLine($"航班 ID：{timeline.FlightId ?? "缺测"}");
        builder.AppendLine($"呼号：{timeline.Callsign ?? "缺测"}");
        builder.AppendLine($"回放状态：{FrameStateLabel(frame.State)}");
        builder.AppendLine($"当前事件序号：{frame.CurrentEvent?.Sequence.ToString(CultureInfo.InvariantCulture) ?? "无"}");
        builder.AppendLine($"当前事件时间：{FormatTime(frame.CurrentEvent?.TimestampUtc)}");
        builder.AppendLine($"已应用事件：{frame.AppliedEventCount}/{timeline.Events.Count}");
        builder.AppendLine($"飞行阶段：{AtcLabels.Phase(state.Phase)}");
        builder.AppendLine($"高度：{FormatNumber(state.AltitudeFeet, "0.#")} ft");
        builder.AppendLine($"指示空速：{FormatNumber(state.IndicatedAirspeedKnots, "0.#")} kt");
        builder.AppendLine($"地速：{FormatNumber(state.GroundSpeedKnots, "0.#")} kt");
        builder.AppendLine($"航向：{FormatNumber(state.HeadingDegrees, "0.#")}°");
        builder.AppendLine($"垂直速度：{FormatNumber(state.VerticalSpeedFeetPerMinute, "0.#")} fpm");
        builder.AppendLine($"位置：{FormatNumber(state.LatitudeDegrees, "0.######")}, {FormatNumber(state.LongitudeDegrees, "0.######")}");
        builder.AppendLine($"地面状态：{(state.IsOnGround is { } onGround ? (onGround ? "地面" : "空中") : "缺测")}");
        builder.AppendLine($"起飞机场：{state.OriginAirportId ?? "缺测"}");
        builder.AppendLine($"目的地机场：{state.DestinationAirportId ?? "缺测"}");
        builder.AppendLine($"航路：{state.RouteText ?? "缺测"}");
        builder.AppendLine($"下一航点：{state.NextWaypointId ?? "缺测"}");
        builder.AppendLine($"管制席位：{(state.Station is { } station ? AtcLabels.Station(station) : "缺测")}");
        builder.AppendLine($"频率：{FormatNumber(state.FrequencyMHz is { } frequency ? (double)frequency : null, "0.000")} MHz");
        builder.AppendLine($"电台：{(state.RadioUnit is { } radio ? radio.ToString() : "缺测")}");
        builder.AppendLine($"最近指令：{state.LastInstructionText ?? "缺测"}");
        builder.AppendLine($"最近复诵：{state.LastReadbackText ?? "缺测"}");
        builder.AppendLine($"最近复诵状态：{(state.LastReadbackStatus is { } readback ? readback.ToString() : "缺测")}");
        builder.AppendLine($"最近机组事件：{state.LastCrewEventText ?? "缺测"}");
        builder.AppendLine($"最近事件序号：{state.LastSequence?.ToString(CultureInfo.InvariantCulture) ?? "缺测"}");
        builder.Append($"最近事件时间：{FormatTime(state.LastEventUtc)}");
        return builder.ToString();
    }

    private static string DescribeEvent(FlightRecordEvent recordEvent)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(recordEvent.InstructionText))
            parts.Add($"指令：{recordEvent.InstructionText}");
        if (!string.IsNullOrWhiteSpace(recordEvent.ReadbackText))
            parts.Add($"复诵：{recordEvent.ReadbackText}");
        if (!string.IsNullOrWhiteSpace(recordEvent.EventText))
            parts.Add($"事件：{recordEvent.EventText}");
        if (!string.IsNullOrWhiteSpace(recordEvent.CrewEventCode))
            parts.Add($"事件码：{recordEvent.CrewEventCode}");
        if (!string.IsNullOrWhiteSpace(recordEvent.RouteText))
            parts.Add($"航路：{recordEvent.RouteText}");
        if (recordEvent.Station is { } station)
            parts.Add($"席位：{AtcLabels.Station(station)}");
        if (recordEvent.FromStation is { } fromStation)
            parts.Add($"原席位：{AtcLabels.Station(fromStation)}");
        if (recordEvent.ToStation is { } toStation)
            parts.Add($"目标席位：{AtcLabels.Station(toStation)}");
        if (recordEvent.ToFrequencyMHz is { } frequency)
            parts.Add($"目标频率：{frequency.ToString("0.000", CultureInfo.InvariantCulture)} MHz");
        if (!string.IsNullOrWhiteSpace(recordEvent.Note))
            parts.Add(recordEvent.Note);
        return parts.Count == 0
            ? $"高度 {FormatNumber(recordEvent.AltitudeFeet, "0.#")} ft；地速 {FormatNumber(recordEvent.GroundSpeedKnots, "0.#")} kt"
            : string.Join("；", parts);
    }

    private void DrawTrack(FlightPlaybackFrame frame)
    {
        TrackCanvas.Children.Clear();
        if (frame.Track.Count == 0)
            return;

        var minLatitude = frame.Track.Min(point => point.LatitudeDegrees);
        var maxLatitude = frame.Track.Max(point => point.LatitudeDegrees);
        var minLongitude = frame.Track.Min(point => point.LongitudeDegrees);
        var maxLongitude = frame.Track.Max(point => point.LongitudeDegrees);
        var latitudeSpan = Math.Max(maxLatitude - minLatitude, 0.0001);
        var longitudeSpan = Math.Max(maxLongitude - minLongitude, 0.0001);
        var innerWidth = TrackWidth - TrackPadding * 2;
        var innerHeight = TrackHeight - TrackPadding * 2;

        Point Project(FlightPlaybackTrackPoint point) => new(
            TrackPadding + (point.LongitudeDegrees - minLongitude) / longitudeSpan * innerWidth,
            TrackHeight - TrackPadding - (point.LatitudeDegrees - minLatitude) / latitudeSpan * innerHeight);

        if (frame.Track.Count >= 2)
        {
            var line = new Polyline
            {
                Stroke = new SolidColorBrush(Color.FromRgb(35, 100, 170)),
                StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Round
            };
            foreach (var point in frame.Track)
                line.Points.Add(Project(point));
            TrackCanvas.Children.Add(line);
        }

        var current = frame.Track[^1];
        var currentPoint = Project(current);
        var marker = new Ellipse
        {
            Width = 10,
            Height = 10,
            Fill = new SolidColorBrush(Color.FromRgb(20, 140, 80)),
            Stroke = Brushes.White,
            StrokeThickness = 2
        };
        Canvas.SetLeft(marker, currentPoint.X - 5);
        Canvas.SetTop(marker, currentPoint.Y - 5);
        TrackCanvas.Children.Add(marker);
    }

    private static string FrameStateLabel(FlightPlaybackState state) => state switch
    {
        FlightPlaybackState.Playing => "播放中",
        FlightPlaybackState.Paused => "已暂停",
        FlightPlaybackState.Ended => "已到结尾",
        _ => state.ToString()
    };

    private static string MessageKindLabel(FlightPlaybackTextKind kind) => kind switch
    {
        FlightPlaybackTextKind.Instruction => "管制指令",
        FlightPlaybackTextKind.Readback => "复诵",
        FlightPlaybackTextKind.Crew => "机组事件",
        FlightPlaybackTextKind.Note => "备注",
        _ => kind.ToString()
    };

    private static string FormatTime(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "—";

    private static string FormatNumber(double? value, string format) =>
        value?.ToString(format, CultureInfo.InvariantCulture) ?? "缺测";

    private sealed record FlightOption(string FlightId, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record TrackRow(long Sequence, string Time, string Latitude, string Longitude, string Altitude);

    private sealed record MessageRow(string Time, string Kind, long Sequence, string Text);

    private sealed record EventRow(string Time, long Sequence, string Type, string Phase, string Summary);

    private sealed record BreakpointRow(long From, long To, string Before, string After);
    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        var visible = AdvancedModeCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        TrackSequenceColumn.Visibility = visible;
        LatitudeColumn.Visibility = visible;
        LongitudeColumn.Visibility = visible;
        TextSequenceColumn.Visibility = visible;
        EventSequenceColumn.Visibility = visible;
        DirectoryPanel.Visibility = visible;
    }

}
