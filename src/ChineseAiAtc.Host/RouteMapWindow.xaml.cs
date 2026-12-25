using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using WpfPoint = System.Windows.Point;

namespace ChineseAiAtc.Host;

public partial class RouteMapWindow : Window
{
    private readonly Func<RouteMapView> _viewProvider;
    private readonly Func<OwnshipFlightStrip>? _stripProvider;
    private readonly DispatcherTimer _timer;
    private RouteMapView? _lastView;

    public RouteMapWindow(
        Func<RouteMapView> viewProvider,
        Func<OwnshipFlightStrip>? stripProvider = null)
    {
        ArgumentNullException.ThrowIfNull(viewProvider);
        InitializeComponent();
        _viewProvider = viewProvider;
        _stripProvider = stripProvider;
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += (_, _) => RefreshMap();
        Loaded += (_, _) =>
        {
            RefreshMap();
            _timer.Start();
        };
        Closed += (_, _) => _timer.Stop();
        MapCanvas.SizeChanged += (_, _) => Draw(_lastView);
    }

    private void RefreshMap()
    {
        try
        {
            var view = _viewProvider();
            _lastView = view;
            UpdateStrip();
            Draw(view);
        }
        catch (Exception exception)
        {
            IssueText.Text = $"刷新航线地图失败：{exception.Message}";
        }
    }

    private void UpdateStrip()
    {
        if (_stripProvider is null)
        {
            StripText.Text = "自机飞行条：未提供。";
            return;
        }

        var strip = _stripProvider();
        var missing = strip.MissingFields.Count == 0
            ? string.Empty
            : "；缺测：" + string.Join(", ", strip.MissingFields);
        var issues = strip.Issues.Count == 0
            ? string.Empty
            : "；问题：" + string.Join(", ", strip.Issues);
        StripText.Text = "自机飞行条：" + strip.DisplayText + missing + issues;
    }

    private void Draw(RouteMapView? view)
    {
        MapCanvas.Children.Clear();
        if (view is null)
        {
            PlanInfoText.Text = string.Empty;
            ProgressText.Text = "等待航线数据。";
            IssueText.Text = string.Empty;
            return;
        }

        PlanInfoText.Text =
            $"飞行计划：{(view.PlanAvailable ? $"版本 {view.PlanVersion}" : "无已激活计划")}；" +
            $"航点 {view.Waypoints.Count} 个（缺少坐标 " +
            $"{view.Waypoints.Count(w => !w.HasCoordinates)} 个）；计划线 {view.PlannedRoute.Count} 段；" +
            $"实际轨迹 {view.ActualTrack.Count} 段；已核实进度线 {view.VerifiedProgress.Count} 段；" +
            $"轨迹新鲜度：{FreshnessLabel(view.TrackFreshness)}。";
        ProgressText.Text =
            $"航段进度：{ProgressLabel(view.Progress.State)}；" +
            $"已核实到达第 {view.Progress.FromOrdinal?.ToString() ?? "—"} 航点；" +
            $"下一航点第 {view.Progress.ToOrdinal?.ToString() ?? "—"}；" +
            $"{(view.Progress.Verified ? "已核实" : "未核实")}。" +
            (string.IsNullOrWhiteSpace(view.Progress.Message)
                ? string.Empty
                : $" {view.Progress.Message}");
        IssueText.Text = view.Issues.Count == 0
            ? "提示：无。"
            : "提示：" + string.Join(" ", view.Issues.Select(issue =>
                $"[{SeverityLabel(issue.Severity)}] {issue.Message}（{issue.Code}）"));

        var projection = BuildProjection(view);
        if (projection is null)
        {
            ShowMapMessage("暂无可显示的位置数据：无有效计划航点坐标、实际轨迹或自机位置。");
            return;
        }

        foreach (var line in view.PlannedRoute)
        {
            AddLine(line.Points, new SolidColorBrush(Color.FromRgb(0x02, 0x88, 0xD1)),
                2, new DoubleCollection { 6, 4 }, projection.Project);
        }

        foreach (var line in view.ActualTrack)
        {
            AddLine(line.Points, new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32)),
                2, null, projection.Project);
        }

        foreach (var line in view.VerifiedProgress)
        {
            AddLine(line.Points, new SolidColorBrush(Color.FromRgb(0xF5, 0x7F, 0x17)),
                3, new DoubleCollection { 3, 2 }, projection.Project);
        }

        var waypointBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55));
        foreach (var waypoint in view.Waypoints)
        {
            if (waypoint.LatitudeDegrees is not double latitude
                || waypoint.LongitudeDegrees is not double longitude)
                continue;

            var point = projection.Project(latitude, longitude);
            var dot = new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = Brushes.White,
                Stroke = waypointBrush,
                StrokeThickness = 1.2
            };
            Canvas.SetLeft(dot, point.X - 3);
            Canvas.SetTop(dot, point.Y - 3);
            MapCanvas.Children.Add(dot);

            var label = new TextBlock
            {
                Text = $"{waypoint.Ordinal} {waypoint.Identifier}",
                FontSize = 11,
                Foreground = waypointBrush
            };
            Canvas.SetLeft(label, point.X + 5);
            Canvas.SetTop(label, point.Y - 16);
            MapCanvas.Children.Add(label);
        }

        if (view.Ownship is { } ownship)
        {
            var point = projection.Project(
                ownship.LatitudeDegrees, ownship.LongitudeDegrees);
            var color = view.OwnshipStale
                ? Color.FromRgb(0xE6, 0x51, 0x00)
                : Color.FromRgb(0xD3, 0x2F, 0x2F);
            var halo = new Ellipse
            {
                Width = 18,
                Height = 18,
                Stroke = new SolidColorBrush(color),
                StrokeThickness = 2,
                Fill = view.OwnshipStale
                    ? Brushes.Transparent
                    : new SolidColorBrush(Color.FromArgb(0x40, 0xD3, 0x2F, 0x2F))
            };
            Canvas.SetLeft(halo, point.X - 9);
            Canvas.SetTop(halo, point.Y - 9);
            MapCanvas.Children.Add(halo);

            var core = new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = new SolidColorBrush(color)
            };
            Canvas.SetLeft(core, point.X - 4);
            Canvas.SetTop(core, point.Y - 4);
            MapCanvas.Children.Add(core);

            var label = new TextBlock
            {
                Text = view.OwnshipStale ? "自机（位置失效）" : "自机",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(color)
            };
            Canvas.SetLeft(label, point.X + 12);
            Canvas.SetTop(label, point.Y - 20);
            MapCanvas.Children.Add(label);
        }
    }

    private void AddLine(
        IReadOnlyList<RouteMapPoint> points,
        Brush brush,
        double thickness,
        DoubleCollection? dash,
        Func<double, double, WpfPoint> project)
    {
        if (points.Count < 2)
            return;

        var line = new Polyline
        {
            Stroke = brush,
            StrokeThickness = thickness,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        if (dash is not null)
            line.StrokeDashArray = dash;

        foreach (var point in points)
            line.Points.Add(project(point.LatitudeDegrees, point.LongitudeDegrees));

        MapCanvas.Children.Add(line);
    }

    private void ShowMapMessage(string message)
    {
        var label = new TextBlock
        {
            Text = message,
            Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)),
            FontSize = 14,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = Math.Max(200, MapCanvas.ActualWidth - 32)
        };
        Canvas.SetLeft(label, 16);
        Canvas.SetTop(label, 16);
        MapCanvas.Children.Add(label);
    }

    private MapProjection? BuildProjection(RouteMapView view)
    {
        var points = new List<RouteMapPoint>();
        points.AddRange(view.PlannedRoute.SelectMany(line => line.Points));
        points.AddRange(view.ActualTrack.SelectMany(line => line.Points));
        points.AddRange(view.VerifiedProgress.SelectMany(line => line.Points));
        foreach (var waypoint in view.Waypoints)
        {
            if (waypoint.LatitudeDegrees is double latitude
                && waypoint.LongitudeDegrees is double longitude)
            {
                points.Add(new RouteMapPoint
                {
                    LatitudeDegrees = latitude,
                    LongitudeDegrees = longitude
                });
            }
        }

        if (view.Ownship is not null)
            points.Add(view.Ownship);
        if (points.Count == 0)
            return null;

        var width = MapCanvas.ActualWidth;
        var height = MapCanvas.ActualHeight;
        if (width < 40 || height < 40)
            return null;

        var minLatitude = points.Min(point => point.LatitudeDegrees);
        var maxLatitude = points.Max(point => point.LatitudeDegrees);
        var minLongitude = points.Min(point => point.LongitudeDegrees);
        var maxLongitude = points.Max(point => point.LongitudeDegrees);

        if (maxLatitude - minLatitude < 0.01)
        {
            var center = (maxLatitude + minLatitude) / 2;
            minLatitude = center - 0.005;
            maxLatitude = center + 0.005;
        }

        if (maxLongitude - minLongitude < 0.01)
        {
            var center = (maxLongitude + minLongitude) / 2;
            minLongitude = center - 0.005;
            maxLongitude = center + 0.005;
        }

        var middleLatitude = (minLatitude + maxLatitude) / 2;
        var cosine = Math.Max(0.05, Math.Cos(middleLatitude * Math.PI / 180d));
        var projectedWidth = (maxLongitude - minLongitude) * cosine;
        var projectedHeight = maxLatitude - minLatitude;
        var scale = Math.Min(
            (width - 80) / projectedWidth,
            (height - 80) / projectedHeight);
        if (!double.IsFinite(scale) || scale <= 0)
            return null;

        var offsetX = (width - projectedWidth * scale) / 2;
        var offsetY = (height - projectedHeight * scale) / 2;

        return new MapProjection(
            latitude => offsetY + (maxLatitude - latitude) * scale,
            longitude => offsetX + (longitude - minLongitude) * cosine * scale);
    }

    private static string ProgressLabel(RouteMapProgressState state) => state switch
    {
        RouteMapProgressState.NotStarted => "尚未开始",
        RouteMapProgressState.InProgress => "进行中",
        RouteMapProgressState.Completed => "已完成",
        _ => "不明"
    };

    private static string FreshnessLabel(FlightTrackFreshness freshness) =>
        freshness switch
        {
            FlightTrackFreshness.Fresh => "新鲜",
            FlightTrackFreshness.Stale => "已过期",
            _ => "无"
        };

    private static string SeverityLabel(RouteMapIssueSeverity severity) =>
        severity switch
        {
            RouteMapIssueSeverity.Error => "错误",
            RouteMapIssueSeverity.Info => "提示",
            _ => "警告"
        };

    private sealed record MapProjection(
        Func<double, double> ProjectLatitude,
        Func<double, double> ProjectLongitude)
    {
        public WpfPoint Project(double latitude, double longitude) =>
            new(ProjectLongitude(longitude), ProjectLatitude(latitude));
    }
}
