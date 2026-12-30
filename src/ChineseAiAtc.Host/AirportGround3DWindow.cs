using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

/// <summary>New optional 3D viewer. The existing 2D surface remains mounted as the fallback.</summary>
public sealed class AirportGround3DWindow : Window
{
    private readonly HostAirportGround3DWorkspace _workspace;
    private readonly Func<BridgeDiagnosticSnapshot?> _readBridge;
    private readonly AirportGroundMapSurface _twoD = new();
    private readonly Grid _views = new() { ClipToBounds = true };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new(0, 6, 0, 2) };
    private readonly TextBlock _ownship = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightSteelBlue };
    private readonly TextBox _details = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };
    private readonly TextBox _runway = DimensionBox();
    private readonly TextBox _taxiway = DimensionBox();
    private readonly TextBox _stand = DimensionBox();
    private readonly TextBox _thickness = DimensionBox();
    private readonly WrapPanel _cameraControls = new() { Margin = new(0, 5, 0, 0) };
    private readonly CheckBox _mouse = new() { Content = "3D 鼠标操作", IsChecked = true, Margin = new(8, 5, 0, 0) };
    private readonly Dictionary<AirportMapLayerKind, CheckBox> _layers = [];
    private readonly CheckBox _ownshipToggle = new() { Content = "本机（Bridge）", IsChecked = true };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Button _save;
    private AirportGround3DSurface? _threeD;
    private AirportGroundMap? _lastMap;
    private bool _suppressDimensionEvents;
    private bool _dimensionDirty;
    private bool _handlingFailure;
    private readonly LiveGroundMapLoader? _live;
    private bool _closed;

    public AirportGround3DWindow(HostAirportGround3DWorkspace workspace, Func<BridgeDiagnosticSnapshot?> readBridge,
        Func<HostCurrentAirportObservation?>? currentAirport = null,
        HostAirportFacilityGeometryService? geometryService = null)
    {
        ProductWindowChrome.Apply(this);
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _readBridge = readBridge ?? throw new ArgumentNullException(nameof(readBridge));
        Title = "3D 机场地面图（2D 备用）";
        Width = 1200;
        Height = 850;
        MinWidth = 820;
        MinHeight = 680;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new DockPanel { Margin = new(16), LastChildFill = true };
        var header = new StackPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        header.Children.Add(new TextBlock
        {
            Text = "自动读取当前机场设施，3D 使用模拟器跑道边界及滑行道/机位尺寸；立体厚度仅为显示效果，不代表真实高度或滑行许可。",
            Foreground = Brushes.LightSteelBlue, TextWrapping = TextWrapping.Wrap
        });

        var commands = new WrapPanel { Margin = new(0, 8, 0, 0) };
        if (currentAirport is not null && geometryService is not null)
            commands.Children.Add(Button("重新加载当前机场", () => _ = _live?.RefreshAsync(force: true)));
        commands.Children.Add(Button("导入地面图...", Import));
        _save = Button("另存 JSON...", Save);
        commands.Children.Add(_save);
        commands.Children.Add(Button("3D / 重试", () => Switch(AirportGroundViewMode.ThreeD)));
        commands.Children.Add(Button("2D", () => Switch(AirportGroundViewMode.TwoD)));
        commands.Children.Add(Button("＋", () => { if (Active3D is { } view) view.Zoom(.8); else _twoD.Zoom(1.25); }));
        commands.Children.Add(Button("－", () => { if (Active3D is { } view) view.Zoom(1.25); else _twoD.Zoom(.8); }));
        commands.Children.Add(Button("重置/适配", () => { if (Active3D is { } view) view.Reset(); else _twoD.Fit(); }));
        header.Children.Add(commands);

        var dimensions = new WrapPanel { Margin = new(0, 8, 0, 0) };
        AddDimension(dimensions, "跑道带宽 m", _runway);
        AddDimension(dimensions, "滑行道带宽 m", _taxiway);
        AddDimension(dimensions, "点机位边长 m", _stand);
        AddDimension(dimensions, "显示厚度 m", _thickness);
        dimensions.Children.Add(Button("应用尺寸", ApplyDimensions));
        header.Children.Add(dimensions);
        header.Children.Add(new TextBlock
        {
            Text = "留空＝未知；前三项采用同层统一显示尺寸（0.05–500 m），厚度（0.05–50 m）仅用于向地图平面下方挤出。多边形沿导入边界，不需要宽度。换图或修改输入会清除旧 3D。",
            Foreground = Brushes.LightSteelBlue, TextWrapping = TextWrapping.Wrap
        });

        _cameraControls.Children.Add(Button("俯视", () => Active3D?.Top()));
        _cameraControls.Children.Add(Button("功能视角", () => Active3D?.Operational()));
        _cameraControls.Children.Add(Button("左转", () => Active3D?.Orbit(-15, 0)));
        _cameraControls.Children.Add(Button("右转", () => Active3D?.Orbit(15, 0)));
        _cameraControls.Children.Add(Button("抬高", () => Active3D?.Orbit(0, 10)));
        _cameraControls.Children.Add(Button("降低", () => Active3D?.Orbit(0, -10)));
        _cameraControls.Children.Add(Button("←", () => Active3D?.Pan(-55, 0)));
        _cameraControls.Children.Add(Button("→", () => Active3D?.Pan(55, 0)));
        _cameraControls.Children.Add(Button("↑", () => Active3D?.Pan(0, -55)));
        _cameraControls.Children.Add(Button("↓", () => Active3D?.Pan(0, 55)));
        _cameraControls.Children.Add(_mouse);
        header.Children.Add(_cameraControls);
        header.Children.Add(new TextBlock
        {
            Text = "左键拖动旋转，右键拖动平移，滚轮缩放；可关闭 3D 鼠标操作并使用按钮。",
            Foreground = Brushes.LightSteelBlue, TextWrapping = TextWrapping.Wrap
        });

        var layerBar = new WrapPanel { Margin = new(0, 5, 0, 0) };
        foreach (var layer in Enum.GetValues<AirportMapLayerKind>().Where(l => l != AirportMapLayerKind.Unknown))
        {
            var toggle = new CheckBox { Content = AirportGroundMapWindow.LayerName(layer), IsChecked = true, Margin = new(0, 0, 16, 0) };
            toggle.Checked += (_, _) => SetLayer(layer, true);
            toggle.Unchecked += (_, _) => SetLayer(layer, false);
            _layers.Add(layer, toggle);
            layerBar.Children.Add(toggle);
        }
        _ownshipToggle.Checked += (_, _) => SetOwnshipVisible(true);
        _ownshipToggle.Unchecked += (_, _) => SetOwnshipVisible(false);
        layerBar.Children.Add(_ownshipToggle);
        header.Children.Add(layerBar);
        header.Children.Add(_status);
        header.Children.Add(_ownship);

        var details = new GroupBox
        {
            Header = "图层、3D 尺寸来源与警告", Content = _details, Height = 132, Margin = new(0, 8, 0, 0)
        };
        DockPanel.SetDock(details, Dock.Bottom);
        root.Children.Add(details);
        _views.Children.Add(_twoD);
        root.Children.Add(new Border
        {
            BorderBrush = Brushes.SlateGray, BorderThickness = new(1),
            Child = _views, Margin = new(0, 8, 0, 0), ClipToBounds = true
        });
        Content = root;

        foreach (var box in new[] { _runway, _taxiway, _stand, _thickness })
            box.TextChanged += (_, _) => DimensionsEdited();
        _mouse.Checked += (_, _) => { if (_threeD is { } view) view.MouseControlsEnabled = true; };
        _mouse.Unchecked += (_, _) => { if (_threeD is { } view) view.MouseControlsEnabled = false; };
        if (currentAirport is not null && geometryService is not null)
            _live = new LiveGroundMapLoader(currentAirport, geometryService, result =>
            {
                Title = result.Ident is { } ident ? $"3D 机场地面图 — {ident}" : "3D 机场地面图（2D 备用）";
                _workspace.LoadLiveGeometry(result);
                _suppressDimensionEvents = true;
                foreach (var box in new[] { _runway, _taxiway, _stand }) box.Clear();
                _thickness.Text = result.Succeeded
                    ? HostAirportGround3DWorkspace.LiveVisualThicknessMeters.ToString(CultureInfo.InvariantCulture) : "";
                _suppressDimensionEvents = false;
                _dimensionDirty = false;
                ApplyState();
            });
        Loaded += async (_, _) =>
        {
            try
            {
                ApplyState();
                _timer.Start();
                if (_live is not null) await _live.RefreshAsync(force: true);
            }
            catch (Exception error) { ReportError(error); }
        };
        Closed += (_, _) => { _closed = true; _timer.Stop(); _live?.Dispose(); };
        _timer.Tick += async (_, _) =>
        {
            try
            {
                if (_live is not null) await _live.RefreshAsync();
                if (!_closed) RefreshOwnship();
            }
            catch (Exception error) { ReportError(error); }
        };
    }

    private AirportGround3DSurface? Active3D => _threeD is { Visibility: Visibility.Visible } view ? view : null;

    private static TextBox DimensionBox() => new() { Width = 63, Margin = new(0, 0, 12, 0), MaxLength = 20 };

    private static void AddDimension(WrapPanel panel, string label, TextBox box)
    {
        panel.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 4, 0) });
        panel.Children.Add(box);
    }

    private static Button Button(string label, Action action)
    {
        var button = new Button { Content = label, Padding = new(9, 3, 9, 3), Margin = new(0, 0, 6, 3) };
        button.Click += (_, _) => action();
        return button;
    }

    private void Import()
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择同一 2D 地面图 JSON", Filter = "JSON 文件 (*.json)|*.json", CheckFileExists = true, Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
            return;
        _live?.PauseForImport();
        _workspace.LoadFile(dialog.FileName);
        _suppressDimensionEvents = true;
        foreach (var box in new[] { _runway, _taxiway, _stand, _thickness })
            box.Clear();
        _suppressDimensionEvents = false;
        _dimensionDirty = false;
        ApplyState();
    }

    private void Save()
    {
        var dialog = new SaveFileDialog
        {
            Title = "另存原地面图", Filter = "JSON 文件 (*.json)|*.json", DefaultExt = ".json",
            AddExtension = true, OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) == true)
            _status.Text = _workspace.SaveFile(dialog.FileName).Message;
    }

    private void DimensionsEdited()
    {
        if (_suppressDimensionEvents || _dimensionDirty)
            return;
        _dimensionDirty = true;
        _workspace.ClearDimensions();
        ApplyState();
    }

    private void ApplyDimensions()
    {
        _dimensionDirty = false;
        _workspace.ApplyDimensions(_runway.Text, _taxiway.Text, _stand.Text, _thickness.Text);
        _workspace.RequestMode(AirportGroundViewMode.ThreeD);
        ApplyState();
    }

    private void Switch(AirportGroundViewMode mode)
    {
        _workspace.RequestMode(mode);
        ApplyState();
    }

    private void ApplyState()
    {
        var state = _workspace.GetState(_readBridge());
        if (!ReferenceEquals(_lastMap, state.GroundMap.Map))
        {
            _lastMap = state.GroundMap.Map;
            _twoD.SetMap(_lastMap);
        }
        _save.IsEnabled = state.GroundMap.CanSave;

        if (state.EffectiveMode == AirportGroundViewMode.ThreeD)
        {
            try
            {
                if (_threeD is null)
                {
                    var view = new AirportGround3DSurface { MouseControlsEnabled = _mouse.IsChecked == true };
                    view.RenderFailed += HandleRenderFailure;
                    _threeD = view;
                    _views.Children.Add(view);
                }
                var active = _threeD;
                if (active is null)
                    return;
                active.SetScene(state.Scene);
                // A synchronous callback might already have disposed the failed viewport.
                if (!ReferenceEquals(active, _threeD))
                    return;
                foreach (var pair in _layers)
                {
                    active.SetLayerVisible(pair.Key, pair.Value.IsChecked == true);
                    if (!ReferenceEquals(active, _threeD))
                        return;
                }
                active.SetOwnshipVisible(_ownshipToggle.IsChecked == true);
                if (!ReferenceEquals(active, _threeD))
                    return;
                active.Visibility = Visibility.Visible;
                _twoD.Visibility = Visibility.Collapsed;
            }
            catch (Exception)
            {
                HandleRenderFailure();
                return;
            }
        }
        else
        {
            if (_threeD is not null)
            {
                // Do not keep the previous 3D meshes/marker alive on a new or failed map.
                _threeD.RenderFailed -= HandleRenderFailure;
                _views.Children.Remove(_threeD);
                _threeD = null;
            }
            _twoD.Visibility = Visibility.Visible;
        }

        _cameraControls.IsEnabled = state.EffectiveMode == AirportGroundViewMode.ThreeD;
        _status.Foreground = state.FallbackReason is null ? Brushes.LightGreen : Brushes.Khaki;
        _status.Text = state.FallbackReason is { } reason
            ? $"当前 2D（自动回退）：{reason}" + (state.GroundMap.Map is null ? " " + state.GroundMap.Message : "")
            : state.EffectiveMode == AirportGroundViewMode.ThreeD
                ? $"当前 3D（显示网格 {state.Scene.Meshes.Count} 个）：" + state.GroundMap.Message
                    + (state.Scene.Issues.Count > 0 || state.GroundMap.Issues.Count > 0 ? "；部分数据缺失，请查看警告。" : "")
                : "当前 2D：" + state.GroundMap.Message;
        _details.Text = Details(state);
        UpdateOwnship(state);
    }

    private void HandleRenderFailure()
    {
        if (_handlingFailure)
            return;
        _handlingFailure = true;
        try
        {
            _workspace.Report3DRenderFailure();
            if (_threeD is { } failed)
            {
                failed.RenderFailed -= HandleRenderFailure;
                _views.Children.Remove(failed);
                _threeD = null;
            }
            ApplyState();
        }
        finally { _handlingFailure = false; }
    }

    private void ReportError(Exception error)
    {
        HostFeatureDiagnostics.Record("3D 机场地面图", error);
        if (_closed) return;
        _status.Text = "3D 地面图暂不可用；已记录诊断。";
        try { HandleRenderFailure(); } catch (Exception fallbackError)
        {
            HostFeatureDiagnostics.Record("3D 地面图回退", fallbackError);
        }
    }

    private void RefreshOwnship() => UpdateOwnship(_workspace.GetState(_readBridge()));

    private void UpdateOwnship(HostAirportGround3DState state)
    {
        _ownship.Text = state.GroundMap.Ownship.Message + (state.EffectiveMode == AirportGroundViewMode.ThreeD
            ? " 3D 仅以固定屏幕符号标注平面位置，不推断高度。" : "");
        _twoD.SetOwnship(state.GroundMap.Ownship.Position);
        Active3D?.SetOwnship(state.OwnshipMarker);
    }

    private void SetLayer(AirportMapLayerKind layer, bool visible)
    {
        _twoD.SetLayerVisible(layer, visible);
        Active3D?.SetLayerVisible(layer, visible);
    }

    private void SetOwnshipVisible(bool visible)
    {
        _twoD.SetOwnshipVisible(visible);
        Active3D?.SetOwnshipVisible(visible);
    }

    private static string Details(HostAirportGround3DState state)
    {
        var text = new StringBuilder();
        if (state.GroundMap.Map is { } map)
        {
            foreach (var layer in map.Layers)
                text.AppendLine($"{AirportGroundMapWindow.LayerName(layer.Layer)}：2D {layer.PlottableCount}/{layer.ImportedCount}，3D {state.Scene.Meshes.Count(m => m.Layer == layer.Layer)} 个。");
            foreach (var feature in map.Features)
                text.AppendLine($"2D {feature.Name} | {feature.Source} | {feature.ObservedAtUtc:O}");
        }
        foreach (var mesh in state.Scene.Meshes)
            text.AppendLine($"3D {mesh.Name} | {mesh.DimensionSource} | 宽/边长 {mesh.AppliedWidthMeters?.ToString("0.###", CultureInfo.InvariantCulture) ?? "导入边界"} | 厚度 {mesh.VisualThicknessMeters.ToString("0.###", CultureInfo.InvariantCulture)} m");
        foreach (var issue in state.GroundMap.Issues.Concat(state.Scene.Issues))
            text.AppendLine($"警告：{issue.Message}");
        if (state.FallbackReason is { } reason)
            text.AppendLine(reason);
        return text.Length > 0 ? text.ToString() : state.GroundMap.Message;
    }
}
