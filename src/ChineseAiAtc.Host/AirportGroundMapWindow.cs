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

/// <summary>
/// Separate offline ground-map window. The existing point-map window remains unchanged.
/// The taxi-route overlay drawn here is a Host map-window model only: it is
/// not rendered inside the game and never makes
/// <see cref="TaxiGuidanceResult.ActuallyDisplayed"/> true.
/// </summary>
public sealed class AirportGroundMapWindow : Window
{
    private readonly HostAirportGroundMapWorkspace _workspace;
    private readonly Func<BridgeDiagnosticSnapshot?> _readBridge;
    private readonly Func<HostCurrentAirportObservation?>? _readAirport;
    private readonly AirportGroundMapSurface _surface = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 2) };
    private readonly TextBlock _ownship = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightSteelBlue };
    private readonly TextBox _details = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        AcceptsReturn = true, MinHeight = 110
    };
    private readonly Button _save;
    private readonly ComboBox _previewStand = new() { Width = 180, DisplayMemberPath = nameof(LocalTcTaxiPreviewNode.Label), Margin = new(0, 0, 8, 0) };
    private readonly ComboBox _previewHold = new() { Width = 180, DisplayMemberPath = nameof(LocalTcTaxiPreviewNode.Label), Margin = new(0, 0, 8, 0) };
    private readonly Button _previewPlan;
    private readonly Button _autoPlan;
    private readonly Button _arrivalPlan;
    private bool _arrivalDisplayed;
    private bool _settingAutoChoice;
    private readonly TextBlock _previewStatus = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Khaki };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly LiveGroundMapLoader? _live;
    private bool _closed;

    public AirportGroundMapWindow(HostAirportGroundMapWorkspace workspace, Func<BridgeDiagnosticSnapshot?> readBridge,
        Func<HostCurrentAirportObservation?>? currentAirport = null,
        HostAirportFacilityGeometryService? geometryService = null)
    {
        ProductWindowChrome.Apply(this);
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _readBridge = readBridge ?? throw new ArgumentNullException(nameof(readBridge));
        _readAirport = currentAirport;
        Title = "机场地面图";
        Width = 1120;
        Height = 760;
        MinWidth = 760;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Microsoft YaHei UI");

        // Product layout: the normal view keeps only the map, route/HUD
        // overlay, necessary controls and always-visible status/errors.
        // Import/export, layer switches and geometry provenance live in
        // the collapsed advanced/diagnostics section below; nothing is
        // removed, and warnings still surface in the status line.
        var layout = new DockPanel { Margin = new Thickness(16), LastChildFill = true };
        var header = new StackPanel();
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);
        header.Children.Add(new TextBlock
        {
            Text = "绿色路线与 HUD 为地图窗口离线叠加，非游戏内显示，也不是滑行许可。鼠标滚轮缩放，拖动平移。",
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightSteelBlue
        });

        var toolbar = new WrapPanel { Margin = new(0, 10, 0, 0) };
        toolbar.Children.Add(MakeButton("＋", () => _surface.Zoom(1.25)));
        toolbar.Children.Add(MakeButton("－", () => _surface.Zoom(0.8)));
        toolbar.Children.Add(MakeButton("适配全图", _surface.Fit));
        if (currentAirport is not null && geometryService is not null)
            toolbar.Children.Add(MakeButton("重新加载当前机场", () => _ = _live?.RefreshAsync(force: true)));
        var ownshipToggle = new CheckBox
        {
            Content = "本机位置", IsChecked = true,
            VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 0, 0)
        };
        ownshipToggle.Checked += (_, _) => _surface.SetOwnshipVisible(true);
        ownshipToggle.Unchecked += (_, _) => _surface.SetOwnshipVisible(false);
        toolbar.Children.Add(ownshipToggle);
        var overlayToggle = new CheckBox
        {
            Content = "滑行路线", IsChecked = true,
            VerticalAlignment = VerticalAlignment.Center, Margin = new(18, 0, 0, 0)
        };
        overlayToggle.Checked += (_, _) => _surface.SetTaxiOverlayVisible(true);
        overlayToggle.Unchecked += (_, _) => _surface.SetTaxiOverlayVisible(false);
        toolbar.Children.Add(overlayToggle);
        header.Children.Add(toolbar);
        var previewBar = new WrapPanel { Margin = new(0, 8, 0, 0) };
        previewBar.Children.Add(new TextBlock { Text = "候选路线：机位", VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 5, 0) });
        previewBar.Children.Add(_previewStand);
        previewBar.Children.Add(new TextBlock { Text = "至等待点", VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 5, 0) });
        previewBar.Children.Add(_previewHold);
        _previewPlan = MakeButton("自动规划", PlanPreview);
        _previewPlan.IsEnabled = false;
        previewBar.Children.Add(_previewPlan);
        _autoPlan = MakeButton("自动选择跑道候选", PlanAutomaticPreview);
        _autoPlan.IsEnabled = false;
        previewBar.Children.Add(_autoPlan);
        _arrivalPlan = MakeButton("到达机位候选", PlanArrivalPreview);
        _arrivalPlan.IsEnabled = false;
        previewBar.Children.Add(_arrivalPlan);
        _previewStand.SelectionChanged += (_, _) => { if (!_settingAutoChoice) ClearPreview(); };
        _previewHold.SelectionChanged += (_, _) => { if (!_settingAutoChoice) ClearPreview(); };
        header.Children.Add(previewBar);
        header.Children.Add(_previewStatus);
        header.Children.Add(_status);
        header.Children.Add(_ownship);

        var advancedContent = new StackPanel { Margin = new(0, 6, 0, 0) };
        var actions = new WrapPanel();
        actions.Children.Add(MakeButton("导入地面图数据...", Import));
        _save = MakeButton("导出已校验数据...", Save);
        _save.IsEnabled = false;
        actions.Children.Add(_save);
        advancedContent.Children.Add(actions);
        var layers = new WrapPanel { Margin = new(0, 8, 0, 0) };
        foreach (var layer in Enum.GetValues<AirportMapLayerKind>().Where(l => l != AirportMapLayerKind.Unknown))
        {
            var toggle = new CheckBox { Content = LayerName(layer), IsChecked = true, Margin = new(0, 0, 18, 0) };
            toggle.Checked += (_, _) => _surface.SetLayerVisible(layer, true);
            toggle.Unchecked += (_, _) => _surface.SetLayerVisible(layer, false);
            layers.Children.Add(toggle);
        }
        advancedContent.Children.Add(layers);
        advancedContent.Children.Add(new GroupBox
        {
            Header = "图层状态、警告与几何来源（UTC）", Content = _details,
            Height = 140, Margin = new(0, 8, 0, 0)
        });
        var advanced = new Expander
        {
            Header = "高级 / 诊断（导入导出、图层与数据来源）",
            IsExpanded = false,
            Content = advancedContent,
            Margin = new(0, 8, 0, 0)
        };
        DockPanel.SetDock(advanced, Dock.Bottom);
        layout.Children.Add(advanced);
        var mapBorder = new Border
        {
            BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1), Child = _surface,
            Margin = new(0, 8, 0, 0), ClipToBounds = true
        };
        layout.Children.Add(mapBorder);
        Content = layout;

        if (currentAirport is not null && geometryService is not null)
            _live = new LiveGroundMapLoader(currentAirport, geometryService, result =>
            {
                Title = result.Ident is { } ident ? $"2D 机场地面图 — {ident}" : "2D 机场地面图";
                _workspace.LoadLiveGeometry(result, _live?.PublishedKey);
                ApplyState();
            }, () => GroundMapLiveKey.Read(_readBridge(), _readAirport?.Invoke()));
        _timer.Tick += async (_, _) =>
        {
            try
            {
                if (_live is not null) await _live.RefreshAsync();
                if (!_closed) RefreshOwnship();
            }
            catch (Exception error) { ReportError(error); }
        };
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
    }

    /// <summary>
    /// Shows a taxi-route overlay built by
    /// <see cref="TaxiRouteOverlayBuilder"/> in this map window, or clears
    /// it when null/rejected. Map-window rendering only: this does not
    /// display anything inside the game and does not change
    /// <see cref="TaxiGuidanceResult.ActuallyDisplayed"/>. Importing a new
    /// ground map clears the overlay, since its origin may differ.
    /// </summary>
    public void SetTaxiOverlay(TaxiRouteOverlay? overlay) => _surface.SetTaxiOverlay(overlay);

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
        _live?.PauseForImport();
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
            _status.Foreground = result.Succeeded ? Brushes.LightGreen : Brushes.LightCoral;
        }
    }

    private void ApplyState()
    {
        var state = _workspace.GetState(_readBridge(), _readAirport?.Invoke());
        _status.Text = state.Message;
        // Errors/warnings stay visible in the normal view, never only
        // inside the collapsed diagnostics section.
        _status.Foreground = state.Map?.Status == AirportMapStatus.Accepted ? Brushes.LightGreen
            : state.Map is null && state.Issues.Count > 0 ? Brushes.LightCoral
            : Brushes.Khaki;
        _save.IsEnabled = state.CanSave;
        _surface.SetMap(state.Map);
        _previewStand.ItemsSource = state.TaxiPreview?.Stands;
        _previewHold.ItemsSource = state.TaxiPreview?.Holds;
        _previewStand.SelectedIndex = -1;
        _previewHold.SelectedIndex = -1;
        ClearPreview();
        _previewStatus.Text = state.TaxiPreview is not null
            ? "选择实际机位和等待点，自动计算黄色虚线候选路线。"
            : "候选路线不可用：需要当前机场完整且开放的模拟器设施、连接机位和等待点。";
        _details.Text = BuildDetails(state);
        UpdateOwnship(state);
    }

    private void ClearPreview()
    {
        _workspace.ClearTaxiPreview();
        _arrivalDisplayed = false;
        _surface.SetTaxiPreview(null);
        _surface.SetTaxiMarks([]);
        _autoPlan.IsEnabled = false;
        _previewPlan.IsEnabled = _previewStand.SelectedItem is LocalTcTaxiPreviewNode
            && _previewHold.SelectedItem is LocalTcTaxiPreviewNode;
        _previewStatus.Text = "候选路线仅供规划参考；未核实单向限制、飞机尺寸、交通及许可。";
    }

    private void PlanPreview()
    {
        ClearPreview();
        if (_previewStand.SelectedItem is not LocalTcTaxiPreviewNode stand
            || _previewHold.SelectedItem is not LocalTcTaxiPreviewNode hold) return;
        var route = _workspace.PlanTaxiPreview(stand.Id, hold.Id);
        if (route is null)
        {
            _previewStatus.Text = "没有不经过其他等待点或跑道的连续候选路线；不连接断开的滑行道。";
            return;
        }
        _surface.SetTaxiPreview(route);
        var names = route.Names.Select(n => string.IsNullOrWhiteSpace(n) ? "未命名路段" : n)
            .Where((n, i) => i == 0 || n != (string.IsNullOrWhiteSpace(route.Names[i - 1]) ? "未命名路段" : route.Names[i - 1]));
        _previewStatus.Text = $"候选路线 {route.LengthMeters:0} 米：{string.Join(" → ", names)}。"
            + "黄色虚线不是滑行许可，方向、飞机尺寸、交通未审核。";
    }

    private void PlanAutomaticPreview()
    {
        ClearPreview();
        if (_previewStand.SelectedItem is not LocalTcTaxiPreviewNode stand) return;
        var result = _workspace.PlanAutomaticTaxiPreview(stand.Id, _readBridge(), _readAirport?.Invoke());
        if (result is null)
        {
            _previewStatus.Text = "没有唯一可核对的地面候选，或本机不在该机位；请保留手动规划。";
            return;
        }
        // Preserve the exact route computed by the automatic ranking; the
        // programmatic selection must not clear that route via SelectionChanged.
        _settingAutoChoice = true;
        try
        {
            _previewHold.SelectedItem = _workspace.GetState().TaxiPreview?.Holds
                .SingleOrDefault(h => h.Id == result.Candidate.Hold);
        }
        finally { _settingAutoChoice = false; }
        _previewPlan.IsEnabled = _previewHold.SelectedItem is LocalTcTaxiPreviewNode;
        _surface.SetTaxiPreview(result.Route);
        _previewStatus.Text = $"地图候选：跑道 {result.Candidate.RunwayEnd}（场景长度 {result.Candidate.RunwayLengthMeters:0} 米）"
            + $"，至等待点 {result.Route.LengthMeters:0} 米；仅按场景开放标记与路线几何排序。"
            + " 未核查风、性能、活动跑道、交通和许可，不能当作起飞跑道指令。";
    }

    private void PlanArrivalPreview()
    {
        ClearPreview();
        var route = _workspace.PlanArrivalPreview(_readBridge(), _readAirport?.Invoke());
        if (route is null)
        {
            _previewStatus.Text = "没有可核对的到达候选：须脱离跑道、位于明确滑行路段，且附近交通完整、新鲜、机位可达。";
            return;
        }
        _arrivalDisplayed = true;
        _surface.SetTaxiPreview(route);
        var stand = _previewStand.Items.OfType<LocalTcTaxiPreviewNode>()
            .SingleOrDefault(s => s.Id == route.Destination);
        _previewStatus.Text = $"到达机位候选：{stand?.Label ?? route.Destination.ToString()}；路线 {route.LengthMeters:0} 米。"
            + "当前枚举未观察到占用，不是实际空闲、尺寸适配或滑行许可证明。";
    }

    private void ReportError(Exception error)
    {
        HostFeatureDiagnostics.Record("2D 机场地面图", error);
        if (_closed) return;
        _status.Text = "机场地面图暂不可用；已记录诊断。";
        _workspace.LoadLiveGeometry(HostAirportFacilityGeometryResult.Failed("map-error", _status.Text));
        _surface.SetMap(null);
        _surface.SetOwnship(null);
        _previewStand.ItemsSource = null;
        _previewHold.ItemsSource = null;
        _arrivalPlan.IsEnabled = false;
        ClearPreview();
    }

    private void RefreshOwnship() => UpdateOwnship(_workspace.GetState(_readBridge(), _readAirport?.Invoke()));

    private void UpdateOwnship(HostAirportGroundMapState state)
    {
        var ownship = state.Ownship;
        _surface.SetOwnship(ownship.Position);
        var surface = state.Surface;
        _arrivalPlan.IsEnabled = state.CanPlanArrival;
        if (_arrivalDisplayed && state.ActiveArrivalPreview is null)
        {
            _arrivalDisplayed = false;
            _surface.SetTaxiPreview(null);
            _previewStatus.Text = "到达候选已撤回：交通或航班位置证据发生变化，请重新规划。";
        }
        // Only auto-fill an empty selection; never override a manual choice,
        // select a different stop or create a clearance.
        if (!_arrivalDisplayed && _previewStand.SelectedItem is null && surface is { Kind: StormTaxiSurfaceKind.Stand, StandIndex: { } standIndex }
            && state.TaxiPreview is { } graph
            && graph.Stands.SingleOrDefault(s => s.Id.Index == standIndex) is { } stand)
            _previewStand.SelectedItem = stand;

        var surfaceText = surface.Kind switch
        {
            StormTaxiSurfaceKind.Stand => $"候选机位：{surface.Label}（距中心 {surface.OffsetMeters:0} 米）",
            StormTaxiSurfaceKind.Taxiway => $"最近滑行道：{surface.Label ?? "名称未知"}（距中心线 {surface.OffsetMeters:0} 米）",
            StormTaxiSurfaceKind.ClosedTaxiway => $"邻近场景标记关闭路段：{surface.Label ?? "名称未知"}",
            StormTaxiSurfaceKind.Runway => $"位置在 {surface.Label} 几何范围内（非占用证据）",
            StormTaxiSurfaceKind.Ambiguous => "地面位置候选有歧义，暂不自动选机位或滑行道。",
            _ => "地面位置未确认"
        };
        _surface.SetTaxiMarks(state.GuidanceMarks);
        _autoPlan.IsEnabled = state.RunwayHoldCandidateCount is >= 1 and <= 32
            && _previewStand.SelectedItem is LocalTcTaxiPreviewNode selected
            && surface.Kind == StormTaxiSurfaceKind.Stand && surface.StandIndex == selected.Id.Index;
        var progress = state.Progress;
        var progressText = progress.Kind switch
        {
            StormTaxiProgressKind.OffRoute => $"偏离候选路线约 {progress.OffsetMeters:0} 米。",
            StormTaxiProgressKind.Ambiguous => "候选路线进度有歧义，暂不提示转向。",
            StormTaxiProgressKind.OnRoute when progress.AtHold => _arrivalDisplayed
                ? "接近所选机位，请自行确认停车条件。" : "接近所选等待点，未获许可不得穿越。",
            StormTaxiProgressKind.OnRoute => $"候选路线剩余 {progress.RemainingMeters:0} 米"
                + (progress.NextTurn is { } turn
                    ? $"；约 {progress.DistanceToNextMeters:0} 米后{(turn == StormTaxiTurnDirection.Left ? "左转" : turn == StormTaxiTurnDirection.Right ? "右转" : "直行")}至 {(!string.IsNullOrWhiteSpace(progress.NextTaxiway) ? progress.NextTaxiway : "未命名路段")}"
                    : _arrivalDisplayed ? "；前方为所选机位" : "；前方为所选等待点")
                + (progress.NearHold ? (_arrivalDisplayed ? "（临近机位）" : "（临近等待点）") : "") + "。仅供地图预览。",
            _ => ""
        };
        _ownship.Text = $"{ownship.Message}\n{surfaceText}"
            + (string.IsNullOrEmpty(progressText) ? "" : $"\n{progressText}");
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

/// <summary>
/// Bounded viewport rendering from validated metric features only. Strokes
/// are symbolic centerlines, not surveyed widths. The taxi-route overlay
/// (green route/arrows, hold markers, HUD) is drawn in this Host window
/// only; it is not in-game rendering and never implies
/// <see cref="TaxiGuidanceResult.ActuallyDisplayed"/>.
/// </summary>
internal sealed class AirportGroundMapSurface : FrameworkElement
{
    private static readonly Brush BackgroundBrush = Frozen("#142231");
    private static readonly Brush ApronBrush = Frozen("#2B4D63");
    private static readonly Brush RunwayBrush = Frozen("#E4E9EE");
    private static readonly Brush TaxiwayBrush = Frozen("#F0C66A");
    private static readonly Brush StandBrush = Frozen("#71D9A6");
    private static readonly Brush OwnshipBrush = Frozen("#66D8FF");
    // Route green matches the main window accent palette (#22C55E).
    private static readonly Brush RouteBrush = Frozen("#22C55E");
    private static readonly Brush RouteUnderlayBrush = Frozen("#0B3D1E");
    private static readonly Brush HoldBrush = Frozen("#F5B301");
    private static readonly Brush RunwayHoldBrush = Frozen("#E5484D");
    private static readonly Brush HudPanelBrush = Frozen("#CC0E2A18");
    private static readonly Brush HudCaptionBrush = Frozen("#9FE8B4");

    private readonly HashSet<AirportMapLayerKind> _visible = Enum.GetValues<AirportMapLayerKind>()
        .Where(l => l != AirportMapLayerKind.Unknown).ToHashSet();
    private AirportGroundMap? _map;
    private AirportGroundPoint? _ownship;
    private TaxiRouteOverlay? _taxiOverlay;
    private LocalTcTaxiRoutePreview? _taxiPreview;
    private IReadOnlyList<LocalTcTaxiMark> _taxiMarks = [];
    private AirportGroundViewport _view = new(0, 0, 1);
    private bool _autoFit = true;
    private bool _showOwnship = true;
    private bool _showTaxiOverlay = true;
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
        // A new map may use a different origin; never keep a stale overlay.
        _taxiOverlay = null;
        _taxiPreview = null;
        _taxiMarks = [];
        Fit();
    }

    /// <summary>
    /// Sets the taxi-route overlay drawn in this map window. Null or a
    /// rejected overlay clears it (fail-closed, no stale route). This is
    /// Host-window rendering only, not in-game display; it does not set
    /// <see cref="TaxiGuidanceResult.ActuallyDisplayed"/>.
    /// </summary>
    public void SetTaxiOverlay(TaxiRouteOverlay? overlay)
    {
        _taxiOverlay = overlay is { IsAccepted: true } ? overlay : null;
        InvalidateVisual();
    }

    public void SetTaxiPreview(LocalTcTaxiRoutePreview? preview)
    {
        _taxiPreview = _map is not null && preview?.Airport == _map.AirportRecordId ? preview : null;
        _taxiMarks = [];
        InvalidateVisual();
    }

    public void SetTaxiMarks(IReadOnlyList<LocalTcTaxiMark> marks)
    {
        _taxiMarks = _taxiPreview is not null ? marks : [];
        InvalidateVisual();
    }

    public void SetTaxiOverlayVisible(bool visible)
    {
        _showTaxiOverlay = visible;
        InvalidateVisual();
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
        var overlay = _showTaxiOverlay ? _taxiOverlay : null;
        if (_map is not { Features.Count: > 0 } map)
        {
            DrawLabel(dc, _map is null ? "未导入地面图" : "缺少可靠几何，未绘制设施", new(16, 16), Brushes.White, 16);
            // Without a map origin the route itself is not drawn; the HUD
            // text still shows so guidance is not silently swallowed.
            if (overlay is not null)
                DrawHud(dc, overlay);
            return;
        }

        // Draw areas first, then symbolic lines and stands, then the
        // taxi overlay, then de-overlapped names.
        var features = map.Features.Where(f => f.GeometryReliable && _visible.Contains(f.Layer))
            .OrderBy(f => f.Layer == AirportMapLayerKind.Aprons ? 0 : f.Layer == AirportMapLayerKind.Stands ? 2 : 1).ToArray();
        foreach (var feature in features)
            DrawFeature(dc, feature);
        if (_showTaxiOverlay && _taxiPreview is { Points.Count: >= 2 } preview)
        {
            var pen = new Pen(Brushes.Gold, 3) { DashStyle = DashStyles.Dash };
            for (var i = 1; i < preview.Points.Count; i++)
                dc.DrawLine(pen, Screen(preview.Points[i - 1]), Screen(preview.Points[i]));
            dc.DrawEllipse(null, new Pen(Brushes.Gold, 2), Screen(preview.Points[^1]), 7, 7);
            foreach (var mark in _taxiMarks)
            {
                var center = Screen(mark.Position);
                if (!IsVisiblePoint(center)) continue;
                var heading = mark.HeadingDegrees * Math.PI / 180;
                // Screen north is up. Fixed-size glyphs are map-only previews;
                // no arrow/stop sign is placed inside the simulator.
                var dx = Math.Sin(heading); var dy = -Math.Cos(heading);
                if (mark.Kind == LocalTcTaxiMarkKind.HoldBar)
                    dc.DrawLine(new Pen(Brushes.Gold, 4), new(center.X - dy * 8, center.Y + dx * 8),
                        new(center.X + dy * 8, center.Y - dx * 8));
                else if (mark.Kind == LocalTcTaxiMarkKind.Parking)
                    dc.DrawEllipse(null, new Pen(Brushes.Gold, 3), center, 10, 10);
                else
                {
                    var penArrow = new Pen(Brushes.Gold, 2);
                    var tip = new Point(center.X + dx * 4, center.Y + dy * 4);
                    dc.DrawLine(penArrow, new(center.X - dx * 3 - dy * 4, center.Y - dy * 3 + dx * 4), tip);
                    dc.DrawLine(penArrow, new(center.X - dx * 3 + dy * 4, center.Y - dy * 3 - dx * 4), tip);
                }
            }
        }
        if (overlay is not null)
            DrawTaxiOverlay(dc, overlay);

        var labels = new List<PendingLabel>();
        for (var i = 0; i < features.Length; i++)
        {
            var feature = features[i];
            if (string.IsNullOrWhiteSpace(feature.Name))
                continue;
            var p = Screen(feature.Points[feature.Points.Count / 2]);
            if (IsVisiblePoint(p))
                labels.Add(new PendingLabel($"feature:{i}", feature.Name,
                    new(p.X + 6, p.Y - 16), LayerBrush(feature.Layer), 11, LayerLabelPriority(feature.Layer)));
        }
        if (overlay is not null)
        {
            foreach (var marker in overlay.HoldMarkers)
            {
                var p = Screen(marker.Point);
                if (IsVisiblePoint(p))
                    labels.Add(new PendingLabel($"hold:{marker.NodeId}", marker.Label,
                        new(p.X + 10, p.Y - 8), HoldBrushFor(marker.Stop), 12, 90));
            }
            var next = overlay.Nodes.FirstOrDefault(n => n.IsNextNode);
            if (next is not null)
            {
                var p = Screen(next.Point);
                if (IsVisiblePoint(p))
                    labels.Add(new PendingLabel($"next:{next.NodeId}",
                        next.TaxiwayName is { } taxiway ? $"下一节点 {taxiway}" : "下一节点",
                        new(p.X + 10, p.Y + 6), RouteBrush, 12, 80));
            }
        }

        var ownshipOffscreen = false;
        if (_showOwnship && _ownship is { } position)
        {
            var p = Screen(position);
            if (IsVisiblePoint(p))
            {
                dc.DrawEllipse(OwnshipBrush, new Pen(Brushes.White, 1.5), p, 6, 6);
                dc.DrawEllipse(null, new Pen(OwnshipBrush, 1), p, 10, 10);
                labels.Add(new PendingLabel("ownship", "本机", new(p.X + 12, p.Y - 10), OwnshipBrush, 13, 100));
            }
            else
                ownshipOffscreen = true;
        }
        DrawDeclutteredLabels(dc, labels);
        if (ownshipOffscreen)
            DrawLabel(dc, "本机在当前视口外", new(12, 34), OwnshipBrush, 12);

        if (features.Length == 0)
            DrawLabel(dc, "当前显示图层没有可靠几何", new(12, 56), Brushes.White, 12);
        DrawLabel(dc, "北 ↑", new(12, 8), Brushes.White, 14);
        DrawScale(dc);
        if (overlay is not null)
            DrawHud(dc, overlay);
    }

    private sealed record PendingLabel(string Id, string Text, Point At, Brush Brush, double Size, int Priority);

    private static int LayerLabelPriority(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => 40,
        AirportMapLayerKind.Taxiways => 30,
        AirportMapLayerKind.Stands => 20,
        AirportMapLayerKind.Aprons => 10,
        _ => 0
    };

    // Dense facility names go through Core declutter (priority + grid);
    // a rejected batch draws no labels rather than an overlapping mess.
    private void DrawDeclutteredLabels(DrawingContext dc, List<PendingLabel> labels)
    {
        if (labels.Count == 0)
            return;
        var formatted = labels.ToDictionary(l => l.Id, l => MakeFormatted(l.Text, l.Brush, l.Size));
        var candidates = labels.Select(l => (GroundMapLabelCandidate?)new GroundMapLabelCandidate
        {
            LabelId = l.Id,
            Text = l.Text,
            X = l.At.X,
            Y = l.At.Y,
            Width = Math.Max(1, formatted[l.Id].Width),
            Height = Math.Max(1, formatted[l.Id].Height),
            Priority = l.Priority
        }).ToArray();
        var result = AirportGroundLabelDeclutter.Select(candidates);
        if (!result.IsAccepted)
            return;
        var byId = labels.ToDictionary(l => l.Id);
        foreach (var visible in result.Visible)
        {
            var label = byId[visible.LabelId!.Trim()];
            dc.DrawText(formatted[label.Id], label.At);
        }
    }

    private void DrawTaxiOverlay(DrawingContext dc, TaxiRouteOverlay overlay)
    {
        var points = overlay.RoutePoints.Select(Screen).ToArray();
        if (points.Length >= 2)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(points[0], isFilled: false, isClosed: false);
                context.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: true);
            }
            geometry.Freeze();
            dc.DrawGeometry(null, new Pen(RouteUnderlayBrush, 6), geometry);
            dc.DrawGeometry(null, new Pen(RouteBrush, 3), geometry);
        }
        foreach (var arrow in overlay.Arrows)
            DrawArrow(dc, Screen(arrow.From), Screen(arrow.Tip), arrow.IsActiveSegment);
        foreach (var node in overlay.Nodes)
        {
            var p = Screen(node.Point);
            if (!IsVisiblePoint(p))
                continue;
            dc.DrawEllipse(RouteBrush, new Pen(Brushes.White, 1), p, 3.5, 3.5);
            if (node.IsNextNode)
                dc.DrawEllipse(null, new Pen(RouteBrush, 1.5), p, 8, 8);
        }
        foreach (var marker in overlay.HoldMarkers)
        {
            var p = Screen(marker.Point);
            if (!IsVisiblePoint(p))
                continue;
            dc.DrawEllipse(HoldBrushFor(marker.Stop), new Pen(Brushes.White, 1.5), p, 7, 7);
            var bar = new Pen(Brushes.Black, 2.5);
            dc.DrawLine(bar, new(p.X - 5, p.Y), new(p.X + 5, p.Y));
        }
    }

    private static void DrawArrow(DrawingContext dc, Point from, Point tip, bool active)
    {
        var dx = tip.X - from.X;
        var dy = tip.Y - from.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1)
            return;
        var ux = dx / length;
        var uy = dy / length;
        dc.DrawLine(new Pen(RouteBrush, active ? 4 : 3), from, tip);
        const double headLength = 11;
        const double headHalfWidth = 5.5;
        var baseX = tip.X - ux * headLength;
        var baseY = tip.Y - uy * headLength;
        var head = new StreamGeometry();
        using (var context = head.Open())
        {
            context.BeginFigure(tip, isFilled: true, isClosed: true);
            context.LineTo(new(baseX - uy * headHalfWidth, baseY + ux * headHalfWidth), true, false);
            context.LineTo(new(baseX + uy * headHalfWidth, baseY - ux * headHalfWidth), true, false);
        }
        head.Freeze();
        dc.DrawGeometry(RouteBrush, null, head);
    }

    private static Brush HoldBrushFor(TaxiStop stop) =>
        stop == TaxiStop.Runway ? RunwayHoldBrush : HoldBrush;

    // HUD panel: guidance sentences verbatim, captioned as map-window
    // offline overlay so it cannot be mistaken for in-game display.
    private void DrawHud(DrawingContext dc, TaxiRouteOverlay overlay)
    {
        var caption = MakeFormatted("滑行引导 HUD（地图窗口离线叠加，非游戏内显示）", HudCaptionBrush, 11);
        var lineBrush = overlay.Deviation == TaxiDeviationState.Deviated ? HoldBrush : Brushes.White;
        var lines = overlay.HudLines.Select(l => MakeFormatted(l, lineBrush, 13)).ToArray();
        var width = Math.Min(ActualWidth - 24,
            Math.Max(caption.Width, lines.Select(l => l.Width).DefaultIfEmpty(0).Max()) + 20);
        if (width <= 40)
            return;
        var height = caption.Height + lines.Sum(l => l.Height) + 18;
        var origin = new Point(ActualWidth - width - 12, 12);
        dc.DrawRoundedRectangle(HudPanelBrush, new Pen(RouteBrush, 1),
            new Rect(origin, new Size(width, height)), 6, 6);
        var y = origin.Y + 8;
        dc.DrawText(caption, new(origin.X + 10, y));
        y += caption.Height + 2;
        foreach (var line in lines)
        {
            dc.DrawText(line, new(origin.X + 10, y));
            y += line.Height;
        }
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

    private void DrawLabel(DrawingContext dc, string text, Point at, Brush brush, double size) =>
        dc.DrawText(MakeFormatted(text, brush, size), at);

    private FormattedText MakeFormatted(string text, Brush brush, double size) =>
        new(text, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
            new Typeface("Microsoft YaHei UI"), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip)
        { MaxTextWidth = Math.Max(1, ActualWidth - 16), Trimming = TextTrimming.CharacterEllipsis, MaxLineCount = 1 };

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
