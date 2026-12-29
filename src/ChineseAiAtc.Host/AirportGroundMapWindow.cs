using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

/// <summary>Separate offline ground-map window. The existing point-map window remains unchanged.</summary>
public sealed class AirportGroundMapWindow : Window
{
    private readonly HostAirportGroundMapWorkspace _workspace;
    private readonly Func<BridgeDiagnosticSnapshot?> _readBridge;
    private readonly AirportGroundMapSurface _surface = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 2) };
    private readonly TextBlock _ownship = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray };
    private readonly TextBox _details = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        AcceptsReturn = true, MinHeight = 110
    };
    private readonly Button _save;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public AirportGroundMapWindow(HostAirportGroundMapWorkspace workspace, Func<BridgeDiagnosticSnapshot?> readBridge)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _readBridge = readBridge ?? throw new ArgumentNullException(nameof(readBridge));
        Title = "2D 机场地面图（离线）";
        Width = 1120;
        Height = 760;
        MinWidth = 760;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var layout = new DockPanel { Margin = new Thickness(16), LastChildFill = true };
        var header = new StackPanel();
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);
        header.Children.Add(new TextBlock
        {
            Text = "导入本地 WGS84 几何 JSON。仅绘制声明可靠的中心线、机坪和机位；未核实真实 MSFS 设施，不是滑行许可。鼠标滚轮缩放，拖动平移。",
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray
        });

        var actions = new WrapPanel { Margin = new(0, 10, 0, 0) };
        actions.Children.Add(MakeButton("导入地面图...", Import));
        _save = MakeButton("另存已校验 JSON...", Save);
        _save.IsEnabled = false;
        actions.Children.Add(_save);
        actions.Children.Add(MakeButton("＋", () => _surface.Zoom(1.25)));
        actions.Children.Add(MakeButton("－", () => _surface.Zoom(0.8)));
        actions.Children.Add(MakeButton("适配全图", _surface.Fit));
        header.Children.Add(actions);

        var layers = new WrapPanel { Margin = new(0, 8, 0, 0) };
        foreach (var layer in Enum.GetValues<AirportMapLayerKind>().Where(l => l != AirportMapLayerKind.Unknown))
        {
            var toggle = new CheckBox { Content = LayerName(layer), IsChecked = true, Margin = new(0, 0, 18, 0) };
            toggle.Checked += (_, _) => _surface.SetLayerVisible(layer, true);
            toggle.Unchecked += (_, _) => _surface.SetLayerVisible(layer, false);
            layers.Children.Add(toggle);
        }
        var ownshipToggle = new CheckBox { Content = "本机（Bridge）", IsChecked = true };
        ownshipToggle.Checked += (_, _) => _surface.SetOwnshipVisible(true);
        ownshipToggle.Unchecked += (_, _) => _surface.SetOwnshipVisible(false);
        layers.Children.Add(ownshipToggle);
        header.Children.Add(layers);
        header.Children.Add(_status);
        header.Children.Add(_ownship);

        var details = new GroupBox
        {
            Header = "图层状态、警告与几何来源（UTC）", Content = _details,
            Height = 158, Margin = new(0, 8, 0, 0)
        };
        DockPanel.SetDock(details, Dock.Bottom);
        layout.Children.Add(details);
        var mapBorder = new Border
        {
            BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1), Child = _surface,
            Margin = new(0, 8, 0, 0), ClipToBounds = true
        };
        layout.Children.Add(mapBorder);
        Content = layout;

        _timer.Tick += (_, _) => RefreshOwnship();
        Loaded += (_, _) => { ApplyState(); _timer.Start(); };
        Closed += (_, _) => _timer.Stop();
    }

    private static Button MakeButton(string text, Action action)
    {
        var button = new Button { Content = text, Padding = new Thickness(12, 4, 12, 4), Margin = new(0, 0, 8, 0) };
        button.Click += (_, _) => action();
        return button;
    }

    private void Import()
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择离线地面图 JSON", Filter = "JSON 文件 (*.json)|*.json", CheckFileExists = true, Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
            return;
        _workspace.LoadFile(dialog.FileName);
        ApplyState();
    }

    private void Save()
    {
        var dialog = new SaveFileDialog
        {
            Title = "另存已校验地面图", Filter = "JSON 文件 (*.json)|*.json",
            DefaultExt = ".json", AddExtension = true, OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            var result = _workspace.SaveFile(dialog.FileName);
            _status.Text = result.Message;
            _status.Foreground = result.Succeeded ? Brushes.DarkGreen : Brushes.Firebrick;
        }
    }

    private void ApplyState()
    {
        var state = _workspace.GetState(_readBridge());
        _status.Text = state.Message;
        _status.Foreground = state.Map?.Status == AirportMapStatus.Accepted ? Brushes.DarkGreen : Brushes.DarkGoldenrod;
        _save.IsEnabled = state.CanSave;
        _surface.SetMap(state.Map);
        _details.Text = BuildDetails(state);
        UpdateOwnship(state.Ownship);
    }

    private void RefreshOwnship() => UpdateOwnship(_workspace.GetState(_readBridge()).Ownship);

    private void UpdateOwnship(GroundMapOwnship ownship)
    {
        _ownship.Text = ownship.Message;
        _surface.SetOwnship(ownship.Position);
    }

    private static string BuildDetails(HostAirportGroundMapState state)
    {
        var text = new StringBuilder();
        if (state.Map is { } map)
        {
            foreach (var layer in map.Layers)
                text.AppendLine($"{LayerName(layer.Layer)}：可绘制 {layer.PlottableCount}/{layer.ImportedCount}"
                    + (layer.HasMissingGeometry ? "；缺少可靠几何（不代表实际不存在）。" : ""));
            foreach (var feature in map.Features)
                text.AppendLine($"{LayerName(feature.Layer)} {feature.Name} | {feature.Source} | {feature.ObservedAtUtc:O}");
        }
        foreach (var issue in state.Issues)
            text.AppendLine($"警告：{issue.Message}");
        return text.Length == 0 ? state.Message : text.ToString();
    }

    internal static string LayerName(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => "跑道中心线",
        AirportMapLayerKind.Taxiways => "滑行道中心线",
        AirportMapLayerKind.Aprons => "机坪",
        AirportMapLayerKind.Stands => "机位",
        _ => "未知"
    };
}

/// <summary>Bounded viewport rendering from validated metric features only. Strokes are symbolic centerlines, not surveyed widths.</summary>
internal sealed class AirportGroundMapSurface : FrameworkElement
{
    private static readonly Brush BackgroundBrush = Frozen("#142231");
    private static readonly Brush ApronBrush = Frozen("#2B4D63");
    private static readonly Brush RunwayBrush = Frozen("#E4E9EE");
    private static readonly Brush TaxiwayBrush = Frozen("#F0C66A");
    private static readonly Brush StandBrush = Frozen("#71D9A6");
    private static readonly Brush OwnshipBrush = Frozen("#66D8FF");

    private readonly HashSet<AirportMapLayerKind> _visible = Enum.GetValues<AirportMapLayerKind>()
        .Where(l => l != AirportMapLayerKind.Unknown).ToHashSet();
    private AirportGroundMap? _map;
    private AirportGroundPoint? _ownship;
    private AirportGroundViewport _view = new(0, 0, 1);
    private bool _autoFit = true;
    private bool _showOwnship = true;
    private Point? _drag;

    public AirportGroundMapSurface()
    {
        ClipToBounds = true;
        Cursor = Cursors.Hand;
        SizeChanged += (_, _) => { if (_autoFit) Fit(); else InvalidateVisual(); };
    }

    public void SetMap(AirportGroundMap? map)
    {
        _map = map;
        _ownship = null;
        Fit();
    }

    public void SetLayerVisible(AirportMapLayerKind layer, bool visible)
    {
        if (visible) _visible.Add(layer);
        else _visible.Remove(layer);
        InvalidateVisual();
    }

    public void SetOwnshipVisible(bool visible)
    {
        _showOwnship = visible;
        InvalidateVisual();
    }

    public void SetOwnship(AirportGroundPoint? position)
    {
        if (_ownship == position)
            return;
        _ownship = position;
        InvalidateVisual();
    }

    public void Fit()
    {
        _autoFit = true;
        if (_map is not null)
            _view = AirportGroundViewport.Fit(_map, ActualWidth, ActualHeight);
        InvalidateVisual();
    }

    public void Zoom(double factor) => ZoomAt(factor, new(ActualWidth / 2, ActualHeight / 2));

    private void ZoomAt(double factor, Point position)
    {
        if (_map is not { Features.Count: > 0 })
            return;
        _autoFit = false;
        _view = _view.ZoomAt(factor, position.X, position.Y, ActualWidth, ActualHeight);
        InvalidateVisual();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        ZoomAt(e.Delta > 0 ? 1.25 : 0.8, e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (_map is { Features.Count: > 0 } && CaptureMouse())
        {
            _drag = e.GetPosition(this);
            e.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag is not { } previous || e.LeftButton != MouseButtonState.Pressed)
            return;
        var current = e.GetPosition(this);
        _view = _view.Pan(current.X - previous.X, current.Y - previous.Y);
        _drag = current;
        _autoFit = false;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_drag is not null)
        {
            _drag = null;
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _drag = null;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth <= 0 || ActualHeight <= 0)
            return;
        dc.DrawRectangle(BackgroundBrush, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (_map is not { Features.Count: > 0 } map)
        {
            DrawLabel(dc, _map is null ? "未导入地面图" : "缺少可靠几何，未绘制设施", new(16, 16), Brushes.White, 16);
            return;
        }

        // Draw areas first, then symbolic lines and stands, then names.
        var features = map.Features.Where(f => f.GeometryReliable && _visible.Contains(f.Layer))
            .OrderBy(f => f.Layer == AirportMapLayerKind.Aprons ? 0 : f.Layer == AirportMapLayerKind.Stands ? 2 : 1).ToArray();
        foreach (var feature in features)
            DrawFeature(dc, feature);
        foreach (var feature in features)
        {
            var p = Screen(feature.Points[feature.Points.Count / 2]);
            if (IsVisiblePoint(p))
                DrawLabel(dc, feature.Name, new(p.X + 6, p.Y - 16), LayerBrush(feature.Layer), 11);
        }

        if (_showOwnship && _ownship is { } position)
        {
            var p = Screen(position);
            if (IsVisiblePoint(p))
            {
                dc.DrawEllipse(OwnshipBrush, new Pen(Brushes.White, 1.5), p, 6, 6);
                dc.DrawEllipse(null, new Pen(OwnshipBrush, 1), p, 10, 10);
                DrawLabel(dc, "本机", new(p.X + 12, p.Y - 10), OwnshipBrush, 13);
            }
            else
                DrawLabel(dc, "本机在当前视口外", new(12, 34), OwnshipBrush, 12);
        }

        if (features.Length == 0)
            DrawLabel(dc, "当前显示图层没有可靠几何", new(12, 56), Brushes.White, 12);
        DrawLabel(dc, "北 ↑", new(12, 8), Brushes.White, 14);
        DrawScale(dc);
    }

    private void DrawFeature(DrawingContext dc, AirportGroundFeature feature)
    {
        var brush = LayerBrush(feature.Layer);
        var points = feature.Points.Select(Screen).ToArray();
        if (feature.Shape == AirportGroundShape.Point)
        {
            dc.DrawEllipse(brush, new Pen(Brushes.White, 0.7), points[0], 3, 3);
            return;
        }

        var area = feature.Shape == AirportGroundShape.Polygon;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(points[0], isFilled: area, isClosed: area);
            context.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: false);
        }
        geometry.Freeze();
        var fill = feature.Layer == AirportMapLayerKind.Aprons ? ApronBrush : null;
        dc.DrawGeometry(area ? fill : null,
            new Pen(brush, feature.Layer == AirportMapLayerKind.Runways ? 2.5 : 1.4), geometry);
    }

    private void DrawScale(DrawingContext dc)
    {
        var meters = _view.ScaleBarMeters;
        var units = meters * _view.UnitsPerMeter;
        var start = new Point(14, Math.Max(22, ActualHeight - 18));
        var end = new Point(start.X + units, start.Y);
        var pen = new Pen(Brushes.White, 1.5);
        dc.DrawLine(pen, start, end);
        dc.DrawLine(pen, new(start.X, start.Y - 4), new(start.X, start.Y + 4));
        dc.DrawLine(pen, new(end.X, end.Y - 4), new(end.X, end.Y + 4));
        var label = meters >= 1000 ? $"{meters / 1000:0.##} km" : $"{meters:0.##} m";
        DrawLabel(dc, label, new(start.X, start.Y - 20), Brushes.White, 11);
    }

    private Point Screen(AirportGroundPoint position)
    {
        var (x, y) = _view.ToScreen(position, ActualWidth, ActualHeight);
        return new(x, y);
    }

    private bool IsVisiblePoint(Point p) => p.X >= 0 && p.Y >= 0 && p.X <= ActualWidth && p.Y <= ActualHeight;

    private void DrawLabel(DrawingContext dc, string text, Point at, Brush brush, double size)
    {
        var formatted = new FormattedText(text, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
            new Typeface("Microsoft YaHei UI"), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip)
        { MaxTextWidth = Math.Max(1, ActualWidth - 16), Trimming = TextTrimming.CharacterEllipsis, MaxLineCount = 1 };
        dc.DrawText(formatted, at);
    }

    private static Brush LayerBrush(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => RunwayBrush,
        AirportMapLayerKind.Taxiways => TaxiwayBrush,
        AirportMapLayerKind.Aprons => Brushes.LightSteelBlue,
        AirportMapLayerKind.Stands => StandBrush,
        _ => Brushes.White
    };

    private static Brush Frozen(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }
}
