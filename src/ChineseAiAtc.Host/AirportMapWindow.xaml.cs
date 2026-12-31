using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

/// <summary>
/// Airport map window. On open it automatically loads the currently
/// identified airport's facility geometry from the simulator through
/// <see cref="HostAirportFacilityGeometryService"/> (Bridge
/// --airport-facility, the PC-01 by-ident path) and draws the 2D ground
/// map: runways, taxiways, stands, ownship and the taxi-route overlay.
/// No operator-imported JSON is required; the manual request file remains
/// available in the collapsed advanced/diagnostics section only.
///
/// Ownship telemetry and the taxi-route overlay are supplied by optional
/// providers. When a provider is not wired the window says so honestly
/// instead of inventing a position or a route; the overlay drawn here is
/// a map-window model only, never in-game rendering and never a taxi
/// clearance.
/// </summary>
public partial class AirportMapWindow : Window
{
    private readonly HostAirportMapWorkspace _workspace;
    private readonly Func<HostCurrentAirportObservation?>? _currentAirportProvider;
    private readonly Func<BridgeDiagnosticSnapshot?>? _ownshipProvider;
    private readonly Func<TaxiRouteOverlay?>? _taxiRouteOverlayProvider;
    private readonly HostAirportFacilityGeometryService _geometryService;
    private readonly DispatcherTimer _overlayTimer =
        new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly CancellationTokenSource _windowLifetime = new();

    private HostAirportFacilityGeometryResult? _autoResult;
    private AirportGroundMap? _groundMap;
    private AirportGroundViewport? _viewport;
    private AirportMapViewResult? _manualMap;
    private bool _manualMode;
    private bool _loading;
    private bool _suppressLayerEvents;
    private bool _initialized;
    private bool _closed;
    private string? _attemptedIdent;
    private DateTimeOffset _retryAfter = DateTimeOffset.MaxValue;
    private Point? _dragStart;

    public AirportMapWindow(
        HostAirportMapWorkspace workspace,
        Func<HostCurrentAirportObservation?>? currentAirportProvider = null,
        Func<BridgeDiagnosticSnapshot?>? ownshipProvider = null,
        Func<TaxiRouteOverlay?>? taxiRouteOverlayProvider = null,
        HostAirportFacilityGeometryService? geometryService = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        InitializeComponent();
        _workspace = workspace;
        _currentAirportProvider = currentAirportProvider;
        _ownshipProvider = ownshipProvider;
        _taxiRouteOverlayProvider = taxiRouteOverlayProvider;
        _geometryService = geometryService ?? new HostAirportFacilityGeometryService(
            HostAirportFacilityGeometryService.ResolveDefaultBridgePath);
        StatusText.Text = "正在读取当前机场设施几何…";
        OwnshipStatusText.Text = _ownshipProvider is null
            ? "本机未显示：主窗口尚未传入本机遥测。"
            : "本机：等待新鲜遥测。";
        MapHost.SizeChanged += (_, _) => RedrawAll(fitIfNeeded: true);
        MapCanvas.MouseWheel += MapCanvas_MouseWheel;
        MapCanvas.MouseLeftButtonDown += MapCanvas_MouseLeftButtonDown;
        MapCanvas.MouseMove += MapCanvas_MouseMove;
        MapCanvas.MouseLeftButtonUp += MapCanvas_MouseLeftButtonUp;
        _overlayTimer.Tick += async (_, _) =>
        {
            if (_closed || _manualMode) return;
            try
            {
                // The current airport can arrive after the map is opened.
                // Reload on identity change or after the bounded retry interval for a failed query.
                var currentIdent = CurrentIdent();
                if (!_loading && (!string.Equals(currentIdent, _attemptedIdent,
                        StringComparison.OrdinalIgnoreCase)
                    || (currentIdent is not null && DateTimeOffset.UtcNow >= _retryAfter)))
                    await LoadAutoAsync();
                else
                    DrawOverlay();
            }
            catch (Exception error)
            {
                ReportMapError(error);
            }
        };
        Loaded += async (_, _) =>
        {
            if (_closed || _overlayTimer.IsEnabled) return;
            _overlayTimer.Start();
            await LoadAutoAsync();
        };
        Closed += (_, _) =>
        {
            _closed = true;
            _overlayTimer.Stop();
            _windowLifetime.Cancel();
            _windowLifetime.Dispose();
        };
        _initialized = true;
    }

    private async void RetryButton_Click(object sender, RoutedEventArgs e) =>
        await LoadAutoAsync();

    /// <summary>
    /// Automatic load: current identified airport -> Bridge facility
    /// geometry -> 2D ground map. Every failure path shows the reason and
    /// a retry button; nothing is drawn from invented data.
    /// </summary>
    private async Task LoadAutoAsync()
    {
        if (!_initialized || _closed || _loading) return;
        _loading = true;
        _retryAfter = DateTimeOffset.MaxValue;
        _manualMode = false;
        _manualMap = null;
        _autoResult = null;
        _groundMap = null;
        _viewport = null;
        _dragStart = null;
        MapCanvas.Children.Clear();
        DrawOverlay();
        RetryButton.IsEnabled = false;
        EmptyRetryButton.IsEnabled = false;
        var token = _windowLifetime.Token;
        try
        {
            var current = _currentAirportProvider?.Invoke();
            var ident = IdentOf(current);
            _attemptedIdent = ident;
            AirportTitleText.Text = AirportTitle(current);
            if (ident is null)
            {
                ShowEmptyState(current is { CanLoadFacilityMap: true }
                    ? "已识别机场，但缺少模拟器设施标识，无法读取设施几何。"
                    : "等待主窗口自动识别当前机场，识别后将自动加载地图。"
                        + (string.IsNullOrWhiteSpace(current?.Message) ? "" : $"（{current.Message}）"));
                return;
            }

            EmptyStatePanel.Visibility = Visibility.Collapsed;
            StatusText.Text = $"正在从模拟器读取 {ident} 的设施几何（跑道、滑行道、机位）…";
            DetailsTextBox.Text = StatusText.Text;
            var result = await _geometryService.LoadAsync(ident, token);
            if (token.IsCancellationRequested || _closed || _manualMode) return;
            // Never publish geometry for an airport that is no longer current.
            if (!string.Equals(ident, CurrentIdent(), StringComparison.OrdinalIgnoreCase))
            {
                ShowEmptyState("当前机场已改变，等待自动重新加载。");
                return;
            }

            _autoResult = result;
            if (!result.Succeeded || result.Map is null)
            {
                _retryAfter = DateTimeOffset.UtcNow.AddSeconds(15);
                ShowEmptyState(result.Message);
                return;
            }

            _groundMap = result.Map;
            StatusText.Text = result.Message;
            DetailsTextBox.Text = BuildAutoDetails(result);
            RedrawAll(fitIfNeeded: true);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Window closed while loading; nothing to report.
        }
        catch (Exception error)
        {
            _retryAfter = DateTimeOffset.UtcNow.AddSeconds(15);
            ReportMapError(error);
        }
        finally
        {
            _loading = false;
            if (!_closed)
            {
                RetryButton.IsEnabled = true;
                EmptyRetryButton.IsEnabled = true;
            }
        }
    }

    private static string? IdentOf(HostCurrentAirportObservation? current) =>
        current is { CanLoadFacilityMap: true } && !string.IsNullOrWhiteSpace(current.MatchedIcao)
            ? current.MatchedIcao.Trim().ToUpperInvariant() : null;

    private string? CurrentIdent() => IdentOf(_currentAirportProvider?.Invoke());

    private static string AirportTitle(HostCurrentAirportObservation? current) =>
        IdentOf(current) is { } ident ? $"{ident} {current!.AirportName ?? current.MatchedFacilityName ?? "机场"}"
            : "机场地图";

    private void ReportMapError(Exception error)
    {
        HostFeatureDiagnostics.Record("机场地图绘制", error);
        if (!_closed)
        {
            _manualMode = false;
            _manualMap = null;
            ShowEmptyState($"机场地图加载或绘制失败（{error.GetType().Name}）：{error.Message}");
        }
    }

    private void ShowEmptyState(string reason)
    {
        _groundMap = null;
        _viewport = null;
        StatusText.Text = reason;
        EmptyStateText.Text = reason;
        EmptyStatePanel.Visibility = Visibility.Visible;
        DetailsTextBox.Text = reason;
        MapCanvas.Children.Clear();
        OverlayCanvas.Children.Clear();
        RouteHudPanel.Visibility = Visibility.Collapsed;
        OwnshipStatusText.Text = "本机未显示：等待机场设施几何。";
    }

    private void FitButton_Click(object sender, RoutedEventArgs e)
    {
        _viewport = null;
        RedrawAll(fitIfNeeded: true);
    }

    private void ZoomInButton_Click(object sender, RoutedEventArgs e) => ZoomBy(1.3);
    private void ZoomOutButton_Click(object sender, RoutedEventArgs e) => ZoomBy(1 / 1.3);

    private void ZoomBy(double factor)
    {
        if (_manualMode || _groundMap is null || _viewport is null) return;
        _viewport = _viewport.ZoomAt(factor, MapHost.ActualWidth / 2,
            MapHost.ActualHeight / 2, MapHost.ActualWidth, MapHost.ActualHeight);
        RedrawAll(fitIfNeeded: false);
    }

    private void MapCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_manualMode || _groundMap is null || _viewport is null) return;
        var position = e.GetPosition(MapCanvas);
        _viewport = _viewport.ZoomAt(e.Delta > 0 ? 1.2 : 1 / 1.2,
            position.X, position.Y, MapHost.ActualWidth, MapHost.ActualHeight);
        RedrawAll(fitIfNeeded: false);
        e.Handled = true;
    }

    private void MapCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_manualMode || _groundMap is null) return;
        _dragStart = e.GetPosition(MapCanvas);
        MapCanvas.CaptureMouse();
    }

    private void MapCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is not { } start || _viewport is null
            || e.LeftButton != MouseButtonState.Pressed)
            return;
        var position = e.GetPosition(MapCanvas);
        _viewport = _viewport.Pan(position.X - start.X, position.Y - start.Y);
        _dragStart = position;
        RedrawAll(fitIfNeeded: false);
    }

    private void MapCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _dragStart = null;
        MapCanvas.ReleaseMouseCapture();
    }

    private void LayerCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_initialized || _closed || _suppressLayerEvents) return;
        RedrawAll(fitIfNeeded: false);
    }

    private bool LayerVisible(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => RunwayLayerCheckBox.IsChecked == true,
        AirportMapLayerKind.Taxiways => TaxiwayLayerCheckBox.IsChecked == true,
        AirportMapLayerKind.Aprons => ApronLayerCheckBox.IsChecked == true,
        AirportMapLayerKind.Stands => StandLayerCheckBox.IsChecked == true,
        _ => false
    };

    private void RedrawAll(bool fitIfNeeded)
    {
        if (!_initialized || _closed) return;
        try
        {
            if (_manualMode)
            {
                DrawManualMap();
                return;
            }
            DrawGroundMap(fitIfNeeded);
            DrawOverlay();
        }
        catch (Exception error)
        {
            ReportMapError(error);
        }
    }

    private void DrawGroundMap(bool fitIfNeeded)
    {
        MapCanvas.Children.Clear();
        if (_groundMap is null) return;
        var width = MapHost.ActualWidth;
        var height = MapHost.ActualHeight;
        if (width < 50 || height < 50) return;
        if (_viewport is null && fitIfNeeded)
            _viewport = AirportGroundViewport.Fit(_groundMap, width, height);
        if (_viewport is not { } viewport) return;
        var scale = viewport.UnitsPerMeter;

        Point Screen(AirportGroundPoint point)
        {
            var (x, y) = viewport.ToScreen(point, width, height);
            return new Point(x, y);
        }

        // Aprons have no facility geometry; taxiways under runways/stands.
        foreach (var feature in _groundMap.Features
                     .Where(f => f.Layer == AirportMapLayerKind.Taxiways
                                 && LayerVisible(f.Layer))
                     .OrderBy(f => f.Shape == AirportGroundShape.Point ? 1 : 0))
        {
            if (feature.Shape == AirportGroundShape.Polyline && feature.Points.Count >= 2)
            {
                var closed = feature.FeatureId.StartsWith(
                    "taxipath-closed-", StringComparison.Ordinal);
                double declared = 0;
                var hasWidth = _autoResult?.FeatureWidthsMeters.TryGetValue(
                    feature.FeatureId, out declared) == true;
                // Unknown width is a fixed-pixel centreline, not a 15 m road.
                var stroke = hasWidth ? Math.Clamp(declared * scale, 1, 16) : 1.5;
                var line = new Polyline
                {
                    Points = new PointCollection(feature.Points.Select(Screen)),
                    Stroke = closed
                        ? new SolidColorBrush(Color.FromRgb(0x8A, 0x5A, 0x5A))
                        : new SolidColorBrush(Color.FromRgb(0xC9, 0xA2, 0x27)),
                    StrokeThickness = stroke,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    ToolTip = hasWidth ? feature.Name : feature.Name + "（宽度未知，仅中心线）"
                };
                if (closed)
                    line.StrokeDashArray = new DoubleCollection { 4, 3 };
                MapCanvas.Children.Add(line);
                AddTaxiwayLabel(feature, Screen, scale);
            }
            else if (feature.Shape == AirportGroundShape.Point && feature.Points.Count == 1)
            {
                // Hold-short marker.
                var centre = Screen(feature.Points[0]);
                var marker = new Ellipse
                {
                    Width = 8, Height = 8,
                    Fill = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                    Stroke = Brushes.White, StrokeThickness = 1,
                    ToolTip = feature.Name
                };
                Canvas.SetLeft(marker, centre.X - 4);
                Canvas.SetTop(marker, centre.Y - 4);
                MapCanvas.Children.Add(marker);
            }
        }

        foreach (var feature in _groundMap.Features
                     .Where(f => f.Layer == AirportMapLayerKind.Runways
                                 && LayerVisible(f.Layer)))
        {
            var polygon = new Polygon
            {
                Points = new PointCollection(feature.Points.Select(Screen)),
                Fill = new SolidColorBrush(Color.FromRgb(0x3A, 0x46, 0x56)),
                Stroke = new SolidColorBrush(Color.FromRgb(0x8F, 0xA3, 0xB8)),
                StrokeThickness = 1.2,
                ToolTip = feature.Name
            };
            MapCanvas.Children.Add(polygon);
            if (feature.Points.Count > 0)
            {
                var centre = Screen(new AirportGroundPoint(
                    feature.Points.Average(p => p.EastMeters),
                    feature.Points.Average(p => p.NorthMeters)));
                AddLabel(feature.Name, centre, Brushes.White, 13, bold: true);
            }
        }

        foreach (var feature in _groundMap.Features
                     .Where(f => f.Layer == AirportMapLayerKind.Stands
                                 && LayerVisible(f.Layer)
                                 && f.Points.Count == 1))
        {
            var centre = Screen(feature.Points[0]);
            double declared = 0;
            var hasDiameter = _autoResult?.FeatureWidthsMeters.TryGetValue(
                feature.FeatureId, out declared) == true;
            // A point without radius is a fixed-size symbol, not a stand of assumed size.
            var diameter = hasDiameter ? Math.Clamp(declared * scale, 3, 22) : 6;
            var marker = new Ellipse
            {
                Width = diameter, Height = diameter,
                Fill = hasDiameter ? new SolidColorBrush(Color.FromArgb(0xCC, 0x2E, 0x7D, 0x6B)) : Brushes.Transparent,
                Stroke = new SolidColorBrush(Color.FromRgb(0x7F, 0xD3, 0xB0)),
                StrokeThickness = 1,
                ToolTip = hasDiameter ? feature.Name : feature.Name + "（尺寸未知，仅点位）"
            };
            Canvas.SetLeft(marker, centre.X - diameter / 2);
            Canvas.SetTop(marker, centre.Y - diameter / 2);
            MapCanvas.Children.Add(marker);
            if (scale >= 0.12)
                AddLabel(feature.Name,
                    new Point(centre.X + diameter / 2 + 2, centre.Y),
                    new SolidColorBrush(Color.FromRgb(0xB7, 0xF0, 0xC0)), 10,
                    bold: false, centreVertically: true);
        }

        DrawNorthAndScale(viewport, width, height);
    }

    private void AddTaxiwayLabel(
        AirportGroundFeature feature,
        Func<AirportGroundPoint, Point> screen, double scale)
    {
        if (feature.Name is "滑行道" || feature.Points.Count < 2 || scale < 0.08)
            return;
        var from = screen(feature.Points[0]);
        var to = screen(feature.Points[^1]);
        var length = Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2));
        if (length < 46) return;
        AddLabel(feature.Name,
            new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2),
            new SolidColorBrush(Color.FromRgb(0xF2, 0xD5, 0x7E)), 11,
            bold: true, centreBoth: true);
    }

    private void AddLabel(
        string text, Point position, Brush foreground, double fontSize, bool bold,
        bool centreVertically = false, bool centreBoth = false)
    {
        var label = new TextBlock
        {
            Text = text, FontSize = fontSize, Foreground = foreground,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            IsHitTestVisible = false
        };
        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(label, centreBoth
            ? position.X - label.DesiredSize.Width / 2 : position.X);
        Canvas.SetTop(label, centreBoth || centreVertically
            ? position.Y - label.DesiredSize.Height / 2 : position.Y);
        MapCanvas.Children.Add(label);
    }

    private void DrawNorthAndScale(
        AirportGroundViewport viewport, double width, double height)
    {
        var north = new TextBlock
        {
            Text = "N ↑", FontSize = 13, FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White, IsHitTestVisible = false
        };
        Canvas.SetLeft(north, width - 44);
        Canvas.SetTop(north, 10);
        MapCanvas.Children.Add(north);

        var barMeters = viewport.ScaleBarMeters;
        var barWidth = barMeters * viewport.UnitsPerMeter;
        var bar = new Line
        {
            X1 = 14, X2 = 14 + barWidth, Y1 = height - 18, Y2 = height - 18,
            Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false
        };
        MapCanvas.Children.Add(bar);
        var barLabel = new TextBlock
        {
            Text = barMeters >= 1000
                ? $"{barMeters / 1000:0.#} km" : $"{barMeters:0} m",
            FontSize = 11, Foreground = Brushes.White, IsHitTestVisible = false
        };
        Canvas.SetLeft(barLabel, 14);
        Canvas.SetTop(barLabel, height - 38);
        MapCanvas.Children.Add(barLabel);
    }

    /// <summary>
    /// Taxi-route overlay + ownship, refreshed on a timer so the base
    /// geometry is not redrawn. Both are honest when not wired.
    /// </summary>
    private void DrawOverlay()
    {
        OverlayCanvas.Children.Clear();
        RouteHudPanel.Visibility = Visibility.Collapsed;
        if (_manualMode || _groundMap is null || _viewport is not { } viewport)
            return;
        var width = MapHost.ActualWidth;
        var height = MapHost.ActualHeight;
        if (width < 50 || height < 50) return;

        Point Screen(AirportGroundPoint point)
        {
            var (x, y) = viewport.ToScreen(point, width, height);
            return new Point(x, y);
        }

        if (RouteLayerCheckBox.IsChecked == true
            && _taxiRouteOverlayProvider?.Invoke() is { IsAccepted: true } overlay
            && overlay.RoutePoints.Count >= 2)
        {
            var route = new Polyline
            {
                Points = new PointCollection(overlay.RoutePoints.Select(Screen)),
                Stroke = new SolidColorBrush(Color.FromRgb(0x2E, 0xE6, 0x6B)),
                StrokeThickness = 4,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            OverlayCanvas.Children.Add(route);
            foreach (var arrow in overlay.Arrows)
            {
                var from = Screen(arrow.From);
                var tip = Screen(arrow.Tip);
                OverlayCanvas.Children.Add(new Line
                {
                    X1 = from.X, Y1 = from.Y, X2 = tip.X, Y2 = tip.Y,
                    Stroke = Brushes.White, StrokeThickness = 2
                });
            }

            foreach (var marker in overlay.HoldMarkers)
            {
                var centre = Screen(marker.Point);
                var hold = new Ellipse
                {
                    Width = 12, Height = 12,
                    Fill = new SolidColorBrush(Color.FromRgb(0xE6, 0x3E, 0x3E)),
                    Stroke = Brushes.White, StrokeThickness = 1.5
                };
                Canvas.SetLeft(hold, centre.X - 6);
                Canvas.SetTop(hold, centre.Y - 6);
                OverlayCanvas.Children.Add(hold);
            }

            if (overlay.HudLines.Count > 0)
            {
                RouteHudText.Text = string.Join(Environment.NewLine, overlay.HudLines);
                RouteHudPanel.Visibility = Visibility.Visible;
            }
        }

        if (OwnshipLayerCheckBox.IsChecked != true)
        {
            OwnshipStatusText.Text = "本机未显示：本机位置图层已关闭。";
            return;
        }

        if (_ownshipProvider is null)
        {
            OwnshipStatusText.Text = "本机未显示：主窗口尚未传入本机遥测。";
            return;
        }

        if (!HostAirportFacilityGeometryService.TryProjectOwnship(
                _ownshipProvider.Invoke(), _groundMap.Reference,
                out var ownship, out var message))
        {
            OwnshipStatusText.Text = message;
            return;
        }

        OwnshipStatusText.Text = message;
        var centrePoint = Screen(ownship);
        var halo = new Ellipse
        {
            Width = 26, Height = 26,
            Fill = new SolidColorBrush(Color.FromArgb(0x55, 0x1E, 0x88, 0xFF)),
            Stroke = new SolidColorBrush(Color.FromRgb(0x1E, 0x88, 0xFF)),
            StrokeThickness = 1.5
        };
        Canvas.SetLeft(halo, centrePoint.X - 13);
        Canvas.SetTop(halo, centrePoint.Y - 13);
        OverlayCanvas.Children.Add(halo);
        var dot = new Ellipse
        {
            Width = 10, Height = 10, Fill = Brushes.White,
            Stroke = new SolidColorBrush(Color.FromRgb(0x1E, 0x88, 0xFF)),
            StrokeThickness = 2
        };
        Canvas.SetLeft(dot, centrePoint.X - 5);
        Canvas.SetTop(dot, centrePoint.Y - 5);
        OverlayCanvas.Children.Add(dot);
        var label = new TextBlock
        {
            Text = "本机", FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White
        };
        Canvas.SetLeft(label, centrePoint.X + 16);
        Canvas.SetTop(label, centrePoint.Y - 8);
        OverlayCanvas.Children.Add(label);
    }

    private string BuildAutoDetails(HostAirportFacilityGeometryResult result)
    {
        var map = result.Map!;
        var text = new StringBuilder();
        text.AppendLine(result.Message);
        text.AppendLine($"数据来源：{HostAirportFacilityGeometryService.GeometrySource}；" +
                        "坐标系为机场参考点切平面（东/北，米），上方为北。");
        text.AppendLine("设施宽度或机位尺寸缺失时只绘制固定像素中心线/点位符号，不代表设施的实际尺寸。");
        text.AppendLine("图层：");
        foreach (var layer in map.Layers)
            text.AppendLine($"  - {LayerName(layer.Layer)}：导入 {layer.ImportedCount}，" +
                            $"可绘制 {layer.PlottableCount}");
        text.AppendLine($"问题与边界（{map.Issues.Count}）：");
        foreach (var issue in map.Issues)
            text.AppendLine($"  - {issue.Code}：{issue.Message}");
        text.AppendLine(_ownshipProvider is null
            ? "本机位置：主窗口尚未传入本机遥测，未显示。"
            : "本机位置：由 Bridge 新鲜遥测投影，过期或暂停即隐藏。");
        text.AppendLine(_taxiRouteOverlayProvider is null
            ? "滑行路线叠加：主窗口尚未传入路线数据，未显示。"
            : "滑行路线叠加：地图窗口离线叠加，非游戏内显示，也不是滑行许可。");
        return text.ToString();
    }

    // ---- Advanced/diagnostics: manual request file (previous behaviour) ----

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择机场地图请求 JSON",
            Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true)
            RequestPathTextBox.Text = dialog.FileName;
    }

    private void RenderButton_Click(object sender, RoutedEventArgs e)
    {
        DateTimeOffset? evaluationTime = null;
        var timeText = EvaluationTimeTextBox.Text.Trim();
        if (timeText.Length > 0)
        {
            if (!DateTimeOffset.TryParse(timeText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed))
            {
                StatusText.Text = "评估时间格式无效；请使用 UTC 时间，例如 2026-12-26T00:00:00Z。";
                return;
            }
            evaluationTime = parsed.ToUniversalTime();
        }

        var result = _workspace.PreviewFile(RequestPathTextBox.Text, evaluationTime);
        if (!result.Succeeded || result.Map is null)
        {
            _manualMap = null;
            _manualMode = false;
            StatusText.Text = result.Message;
            DetailsTextBox.Text = result.Message;
            return;
        }

        _manualMode = true;
        _manualMap = result.Map;
        EmptyStatePanel.Visibility = Visibility.Collapsed;
        AirportTitleText.Text = "机场地图（手工请求文件）";
        ApplyManualLayerVisibility();
        DrawManualMap();
        StatusText.Text = result.Message;
    }

    private void ApplyManualLayerVisibility()
    {
        if (_manualMap is null) return;
        _suppressLayerEvents = true;
        try
        {
            foreach (var layer in _manualMap.Layers)
            {
                var checkBox = CheckBoxFor(layer.Layer);
                if (checkBox is not null)
                    checkBox.IsChecked = layer.Visible;
            }
        }
        finally
        {
            _suppressLayerEvents = false;
        }
    }

    private CheckBox? CheckBoxFor(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => RunwayLayerCheckBox,
        AirportMapLayerKind.Taxiways => TaxiwayLayerCheckBox,
        AirportMapLayerKind.Aprons => ApronLayerCheckBox,
        AirportMapLayerKind.Stands => StandLayerCheckBox,
        _ => null
    };

    private void DrawManualMap()
    {
        if (_manualMap is null) return;
        MapCanvas.Children.Clear();
        OverlayCanvas.Children.Clear();
        RouteHudPanel.Visibility = Visibility.Collapsed;
        var width = Math.Max(400, MapHost.ActualWidth);
        var height = Math.Max(300, MapHost.ActualHeight);
        var all = _manualMap.Layers.SelectMany(l => l.Features).ToArray();
        var plottable = all.Where(f => f.EastMm is not null && f.NorthMm is not null).ToArray();
        if (plottable.Length == 0)
        {
            DetailsTextBox.Text = BuildManualDetails(_manualMap, all, plottable);
            return;
        }

        var minX = plottable.Min(f => f.EastMm!.Value);
        var maxX = plottable.Max(f => f.EastMm!.Value);
        var minY = plottable.Min(f => f.NorthMm!.Value);
        var maxY = plottable.Max(f => f.NorthMm!.Value);
        var rangeX = Math.Max(1.0, maxX - minX);
        var rangeY = Math.Max(1.0, maxY - minY);
        const double pad = 90;
        double pxPerMm;
        if (_manualMap.ZoomLevel is { } zoom)
        {
            pxPerMm = 0.0003 * Math.Pow(2, zoom - 15);
        }
        else
        {
            pxPerMm = Math.Min((width - 2 * pad) / rangeX, (height - 2 * pad) / rangeY);
            if (!double.IsFinite(pxPerMm) || pxPerMm <= 0)
                pxPerMm = 0.0005;
        }

        var centreX = (minX + maxX) / 2.0;
        var centreY = (minY + maxY) / 2.0;
        foreach (var layer in _manualMap.Layers)
        {
            var checkBox = CheckBoxFor(layer.Layer);
            if (checkBox is null || checkBox.IsChecked != true)
                continue;
            foreach (var feature in layer.Features)
            {
                if (feature.EastMm is { } east && feature.NorthMm is { } north)
                {
                    var x = width / 2 + (east - centreX) * pxPerMm;
                    var y = height / 2 - (north - centreY) * pxPerMm;
                    DrawManualFeature(feature, x, y);
                }
            }
        }

        DetailsTextBox.Text = BuildManualDetails(_manualMap, all, plottable);
    }

    private void DrawManualFeature(AirportMapFeatureRecord feature, double x, double y)
    {
        var fill = LayerBrush(feature.Layer);
        var marker = new Ellipse
        {
            Width = 10, Height = 10, Fill = fill,
            Stroke = Brushes.White, StrokeThickness = 1,
            ToolTip = BuildFeatureTooltip(feature)
        };
        Canvas.SetLeft(marker, x - 5);
        Canvas.SetTop(marker, y - 5);
        MapCanvas.Children.Add(marker);

        var label = new TextBlock
        {
            Text = DisplayName(feature), FontSize = 11, Foreground = fill,
            ToolTip = BuildFeatureTooltip(feature)
        };
        Canvas.SetLeft(label, x + 8);
        Canvas.SetTop(label, y - 8);
        MapCanvas.Children.Add(label);
    }

    private static string BuildFeatureTooltip(AirportMapFeatureRecord feature) =>
        $"{DisplayName(feature)}" +
        $"\n图层：{LayerName(feature.Layer)}" +
        $"\n东向/北向：{feature.EastMm} / {feature.NorthMm} mm" +
        $"\n来源：{feature.Source}" +
        $"\n观测时间(UTC)：{feature.ObservedAtUtc:O}";

    private static string BuildManualDetails(
        AirportMapViewResult map, IReadOnlyList<AirportMapFeatureRecord> all,
        IReadOnlyList<AirportMapFeatureRecord> plottable)
    {
        var text = new StringBuilder();
        text.AppendLine($"状态：{map.Status}；要素总数 {all.Count}，其中可绘制 {plottable.Count}。");
        text.AppendLine("坐标系：东向/北向（mm）；上方为北；仅离线查看，不是滑行许可。");
        text.AppendLine();
        text.AppendLine("设施宽度或机位尺寸缺失时只绘制固定像素中心线/点位符号，不代表设施的实际尺寸。");
        text.AppendLine("图层：");
        foreach (var layer in map.Layers)
        {
            var reliable = layer.Features.Count(
                f => f.EastMm is not null && f.NorthMm is not null);
            text.Append($"  - {LayerName(layer.Layer)}：{(layer.Visible ? "显示" : "不显示")}，");
            text.AppendLine($"要素 {layer.Features.Count}（可绘制 {reliable}）" +
                            $"{(layer.Note.Length > 0 ? "；" + layer.Note : string.Empty)}");
        }

        var unplotted = all.Where(f => f.EastMm is null || f.NorthMm is null).ToArray();
        text.AppendLine();
        text.AppendLine($"无可靠坐标未绘制（{unplotted.Length}）：");
        if (unplotted.Length == 0)
            text.AppendLine("  （无）");
        else
            foreach (var feature in unplotted)
                text.AppendLine($"  - {DisplayName(feature)}（{LayerName(feature.Layer)}）：" +
                                $"{feature.Source ?? "未标明来源"}");

        text.AppendLine();
        text.AppendLine($"地图问题（{map.Issues.Count}）：");
        if (map.Issues.Count == 0)
            text.AppendLine("  （无）");
        else
            foreach (var issue in map.Issues)
                text.AppendLine($"  - {issue.Code}：{issue.Message}");

        text.AppendLine();
        text.AppendLine("要素清单：");
        foreach (var feature in all)
            text.AppendLine($"  - {DisplayName(feature)} | {LayerName(feature.Layer)} | " +
                $"E={feature.EastMm?.ToString() ?? "缺"} N={feature.NorthMm?.ToString() ?? "缺"} | " +
                $"{feature.Source ?? "未标明来源"} | {feature.ObservedAtUtc:O}");
        return text.ToString();
    }

    private static string DisplayName(AirportMapFeatureRecord feature) =>
        string.IsNullOrWhiteSpace(feature.Name)
            ? (string.IsNullOrWhiteSpace(feature.FeatureId) ? "(未命名)" : feature.FeatureId)
            : feature.Name;

    private static string LayerName(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => "跑道",
        AirportMapLayerKind.Taxiways => "滑行道",
        AirportMapLayerKind.Aprons => "机坪",
        AirportMapLayerKind.Stands => "机位",
        _ => "未知"
    };

    private static Brush LayerBrush(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => Brushes.Firebrick,
        AirportMapLayerKind.Taxiways => Brushes.DarkGoldenrod,
        AirportMapLayerKind.Aprons => Brushes.SteelBlue,
        AirportMapLayerKind.Stands => Brushes.SeaGreen,
        _ => Brushes.Gray
    };

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
