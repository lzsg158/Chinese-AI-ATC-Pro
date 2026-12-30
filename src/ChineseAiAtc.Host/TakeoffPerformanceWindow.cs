using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// MOD-22 takeoff-performance console with automatic data reading.
///
/// Automatic path: the aircraft family is identified from the imported flight
/// plan and/or the Bridge telemetry title and typical reference V speeds are
/// prefilled (always labelled unverified — the plan itself carries no
/// V1/VR/V2 or weights, and no performance computation exists yet). Fresh
/// Bridge telemetry is then listened to automatically and fed to the existing
/// callout engine; the Bridge supplies ground speed rather than indicated
/// airspeed and no gear/flap state, which the window states plainly.
///
/// Safety gates are unchanged: prefilled values are never applied or
/// confirmed automatically — the pilot must review them, tick the
/// confirmation box and apply the profile, then explicitly start a takeoff
/// attempt. Manual V-speed and telemetry input remain available in the
/// collapsed advanced section as a fallback. Events are text-only; no audio
/// is played.
///
/// The data providers are optional constructor parameters so the existing
/// parameterless construction keeps working; until the main window passes
/// the flight-plan and Bridge-telemetry providers, the window says so and
/// only the manual fallback is available.
/// </summary>
public sealed class TakeoffPerformanceWindow : Window
{
    private readonly HostTakeoffPerformanceWorkspace _workspace = new();
    private readonly Func<SimBriefPlanResult?>? _flightPlanProvider;
    private readonly Func<BridgeTelemetryObservation?>? _telemetryProvider;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    // Automatic-readout controls.
    private readonly TextBlock _autoSource = MutedText();
    private readonly TextBlock _v1Readout = SpeedReadout("V1");
    private readonly TextBlock _vrReadout = SpeedReadout("VR");
    private readonly TextBlock _v2Readout = SpeedReadout("V2");
    private readonly TextBlock _telemetryReadout = MutedText();
    private readonly CheckBox _confirmed = new()
    {
        Content = "飞行员已核对 V 速度的来源与数值（自动填充为未核对参考值，必须核对；未勾选则不会应用）",
        Margin = new Thickness(0, 10, 0, 0)
    };
    private readonly TextBlock _notice = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly ListBox _events = new() { Height = 150, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _beginButton;
    private readonly Button _processButton;

    // Manual fallback controls (advanced section, collapsed by default).
    private readonly ComboBox _unit = new() { SelectedIndex = 0, Width = 180, Margin = new Thickness(0, 2, 0, 0) };
    private readonly TextBox _v1 = Input("", 90);
    private readonly TextBox _vr = Input("", 90);
    private readonly TextBox _v2 = Input("", 90);
    private readonly TextBox _aircraftLabel = Input("", 220);
    private readonly TextBox _airspeed = Input("0", 90);
    private readonly CheckBox _onGround = new() { Content = "在地面", IsChecked = true, Margin = new Thickness(12, 0, 0, 0) };
    private readonly CheckBox _gearDown = new() { Content = "起落架放下", IsChecked = true, Margin = new Thickness(12, 0, 0, 0) };
    private readonly TextBox _flaps = Input("0", 70);
    private readonly TextBox _verticalSpeed = Input("0", 90);

    // Automatic-fill bookkeeping: remember what we prefilled so a later poll
    // never silently overwrites values the pilot has since edited by hand.
    private string? _lastAutoIdentity;
    private string[]? _lastAutoValues;
    private string? _lastTelemetryKey;
    private string? _lastTelemetryProblem;

    public TakeoffPerformanceWindow(
        Func<SimBriefPlanResult?>? flightPlanProvider = null,
        Func<BridgeTelemetryObservation?>? telemetryProvider = null)
    {
        _flightPlanProvider = flightPlanProvider;
        _telemetryProvider = telemetryProvider;

        Title = "起飞性能播报";
        Width = 860;
        Height = 860;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        if (TryFindResource("ProductMutedText") is Style mutedStyle)
        {
            _autoSource.Style = mutedStyle;
            _telemetryReadout.Style = mutedStyle;
        }
        _notice.Foreground = Brush("ProductWarningBrush", Brushes.Orange);

        _unit.Items.Add("节 (knots)");
        _unit.Items.Add("公里/小时 (km/h)");
        foreach (var box in new[] { _v1, _vr, _v2 })
            box.TextChanged += (_, _) => RefreshSpeedReadouts();

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "自动读取飞行计划/遥测机型并填充参考 V 速度，自动监听 Bridge 遥测触发文字播报。"
                + "自动填充值未核对（计划不含 V 速度与重量），必须核对勾选后才能应用；"
                + "手动输入保留在高级区作兜底。本窗口不播放真实音频。",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12)
        });

        // --- Card 1: automatic reading + callouts ---
        var autoPanel = new StackPanel();
        autoPanel.Children.Add(SectionTitle("自动读取"));
        autoPanel.Children.Add(_autoSource);

        var speeds = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        speeds.Children.Add(_v1Readout);
        speeds.Children.Add(_vrReadout);
        speeds.Children.Add(_v2Readout);
        autoPanel.Children.Add(speeds);

        autoPanel.Children.Add(_confirmed);
        var profileButtons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        profileButtons.Children.Add(MakeButton("应用性能数据", (_, _) => ApplyProfile(), primary: true));
        profileButtons.Children.Add(MakeButton("重新自动填充", (_, _) => PollAutomatic(forceFill: true)));
        profileButtons.Children.Add(MakeButton("结束本次航班", (_, _) => ClearFlight()));
        autoPanel.Children.Add(profileButtons);

        autoPanel.Children.Add(Label("起飞尝试（开始后自动监听遥测触发播报）"));
        var attemptButtons = new WrapPanel();
        _beginButton = MakeButton("开始起飞尝试", (_, _) => BeginAttempt(), primary: true);
        attemptButtons.Children.Add(_beginButton);
        attemptButtons.Children.Add(MakeButton("中止起飞", (_, _) => AbortTakeoff()));
        autoPanel.Children.Add(attemptButtons);

        autoPanel.Children.Add(Label("实时遥测（自动）"));
        autoPanel.Children.Add(_telemetryReadout);
        autoPanel.Children.Add(_notice);
        autoPanel.Children.Add(_status);
        autoPanel.Children.Add(Label("本次起飞尝试的文字播报历史"));
        autoPanel.Children.Add(_events);
        panel.Children.Add(Card(autoPanel));

        // --- Card 2: manual fallback, collapsed ---
        var advancedPanel = new StackPanel();
        advancedPanel.Children.Add(new TextBlock
        {
            Text = "自动来源不可用或数值需修正时在此手动输入。手动遥测与自动遥测走同一套播报规则与安全校验。",
            TextWrapping = TextWrapping.Wrap
        });
        advancedPanel.Children.Add(Label("速度单位"));
        advancedPanel.Children.Add(_unit);
        var manualSpeeds = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        manualSpeeds.Children.Add(Field("V1", _v1));
        manualSpeeds.Children.Add(Field("VR", _vr));
        manualSpeeds.Children.Add(Field("V2", _v2));
        advancedPanel.Children.Add(manualSpeeds);
        advancedPanel.Children.Add(Label("机型标签（可选，仅显示，不用于推断性能）"));
        advancedPanel.Children.Add(_aircraftLabel);

        advancedPanel.Children.Add(Label("遥测输入（手动兜底）"));
        var telemetry = new WrapPanel();
        telemetry.Children.Add(Field("空速（节）", _airspeed));
        telemetry.Children.Add(Field("襟翼（度）", _flaps));
        telemetry.Children.Add(Field("垂直速度（英尺/分钟）", _verticalSpeed));
        telemetry.Children.Add(_onGround);
        telemetry.Children.Add(_gearDown);
        advancedPanel.Children.Add(telemetry);
        _processButton = MakeButton("输入遥测并生成播报", (_, _) => ProcessManualTelemetry());
        advancedPanel.Children.Add(_processButton);

        var advanced = new Expander
        {
            Header = "高级：手动输入（兜底）",
            IsExpanded = false,
            Content = advancedPanel
        };
        if (TryFindResource("ProductAdvancedExpander") is Style expanderStyle)
            advanced.Style = expanderStyle;
        panel.Children.Add(Card(advanced));

        panel.Children.Add(new TextBlock
        {
            Text = "提示：V1/VR 只在地面且达到速度时播报，V2 只在离地后播报；正上升率阈值为 300 英尺/分钟；"
                + "同一尝试内不会重复播报同一项目。自动遥测的速度为地速（Bridge 未提供指示空速），"
                + "且 Bridge 不提供起落架/襟翼状态，自动模式不产生起落架/襟翼播报；"
                + "没有有效性能数据或未开始起飞尝试时不会生成播报。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("ProductMutedTextBrush", Brushes.LightSteelBlue)
        });

        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        _timer.Tick += (_, _) => PollAutomatic(forceFill: false);
        Closed += (_, _) => _timer.Stop();
        RefreshSpeedReadouts();
        PollAutomatic(forceFill: false);
        Refresh();
        _timer.Start();
    }

    // --- Automatic reading ---

    private void PollAutomatic(bool forceFill)
    {
        SimBriefPlanResult? plan = null;
        BridgeTelemetryObservation? telemetry = null;
        string? providerProblem = null;
        try
        {
            plan = _flightPlanProvider?.Invoke();
        }
        catch (Exception error)
        {
            providerProblem = $"读取飞行计划失败：{error.Message}";
        }
        try
        {
            telemetry = _telemetryProvider?.Invoke();
        }
        catch (Exception error)
        {
            providerProblem = $"读取 Bridge 遥测失败：{error.Message}";
        }

        if (_flightPlanProvider is null && _telemetryProvider is null)
        {
            _autoSource.Text = "自动数据源未接线：主窗口尚未传入飞行计划与 Bridge 遥测，"
                + "当前只能在下方高级区手动输入。接线后本窗口会自动填充 V 速度并监听遥测。";
            _telemetryReadout.Text = "无自动遥测来源。";
            return;
        }

        var fill = HostTakeoffPerformanceAutoSource.ResolveAutoFill(plan, telemetry);
        _autoSource.Text = fill.SourceDescription
            + (providerProblem is null ? string.Empty : "；" + providerProblem);

        var identity = string.Join("|",
            plan?.Callsign ?? string.Empty,
            plan?.AircraftType ?? string.Empty,
            fill.AircraftLabel ?? string.Empty,
            fill.HasValues ? "values" : "none");
        if (fill.HasValues && (forceFill || identity != _lastAutoIdentity))
        {
            if (forceFill || FieldsAreUntouched())
            {
                _unit.SelectedIndex = 0; // Reference values are in knots.
                _v1.Text = FormatSpeed(fill.V1Knots);
                _vr.Text = FormatSpeed(fill.VrKnots);
                _v2.Text = FormatSpeed(fill.V2Knots);
                if (!string.IsNullOrWhiteSpace(fill.AircraftLabel))
                    _aircraftLabel.Text = fill.AircraftLabel;
                // Prefill never confirms or applies on the pilot's behalf.
                _confirmed.IsChecked = false;
                _lastAutoValues = [_v1.Text, _vr.Text, _v2.Text];
                _notice.Text = fill.Message;
            }
            else
            {
                _notice.Text = "检测到 V 速度已被手动修改，未用自动值覆盖；"
                    + "如需自动值请点“重新自动填充”。" + fill.Message;
            }
        }
        else if (!fill.HasValues && (forceFill || identity != _lastAutoIdentity))
        {
            _notice.Text = fill.Message;
        }
        _lastAutoIdentity = identity;

        PollTelemetry(telemetry);
    }

    private void PollTelemetry(BridgeTelemetryObservation? telemetry)
    {
        if (_telemetryProvider is null)
        {
            _telemetryReadout.Text = "遥测来源未接线：开始起飞尝试后只能用高级区手动输入遥测。";
            return;
        }

        if (!HostTakeoffPerformanceAutoSource.TryMapTelemetry(telemetry, out var mapped, out var reason)
            || mapped is null)
        {
            if (reason != _lastTelemetryProblem)
            {
                _telemetryReadout.Text = reason;
                _lastTelemetryProblem = reason;
            }
            return;
        }
        _lastTelemetryProblem = null;

        var snapshot = mapped.Snapshot;
        _telemetryReadout.Text =
            $"地速 {mapped.GroundSpeedKnots:0} 节 · {(snapshot.OnGround ? "地面" : "空中")} · "
            + $"垂直速度 {snapshot.VerticalSpeedFeetPerMinute:0} 英尺/分钟"
            + $"（{mapped.SpeedSourceDescription}；起落架/襟翼状态 Bridge 未提供）";

        // Only feed each Bridge sample once, and only during an attempt the
        // pilot explicitly started; the engine's own rules do the rest.
        var key = telemetry is null
            ? null
            : $"{telemetry.ProcessInstance:N}:{telemetry.Generation}:{telemetry.Sequence}";
        if (key is null || key == _lastTelemetryKey)
            return;
        _lastTelemetryKey = key;

        if (!_workspace.Snapshot().IsAttemptActive)
            return;
        try
        {
            _workspace.ProcessTelemetry(snapshot);
        }
        catch (ArgumentException error)
        {
            _notice.Text = "自动遥测被拒绝：" + error.Message;
            return;
        }
        Refresh();
    }

    private bool FieldsAreUntouched()
    {
        var current = new[] { _v1.Text.Trim(), _vr.Text.Trim(), _v2.Text.Trim() };
        if (current.All(text => text.Length == 0))
            return true;
        return _lastAutoValues is not null && current.SequenceEqual(_lastAutoValues);
    }

    // --- Existing manual/business logic, unchanged semantics ---

    private void ApplyProfile()
    {
        if (!TryParseOptional(_v1.Text, out var v1) ||
            !TryParseOptional(_vr.Text, out var vr) ||
            !TryParseOptional(_v2.Text, out var v2))
        {
            _notice.Text = "V1、VR、V2 必须留空或填写有限数字。";
            return;
        }

        var label = _aircraftLabel.Text.Trim();
        _workspace.ApplyProfile(new TakeoffPerformanceProfile
        {
            Unit = _unit.SelectedIndex == 1
                ? TakeoffSpeedUnit.KilometersPerHour
                : TakeoffSpeedUnit.Knots,
            V1 = v1,
            Vr = vr,
            V2 = v2,
            PilotConfirmed = _confirmed.IsChecked == true,
            AircraftLabel = label.Length == 0 ? null : label
        });
        _notice.Text = string.Empty;
        Refresh();
    }

    private void ClearFlight()
    {
        _workspace.ClearFlight();
        _lastTelemetryKey = null;
        Refresh();
    }

    private void BeginAttempt()
    {
        _workspace.BeginTakeoffAttempt();
        // Let the current sample become the attempt baseline on the next poll.
        _lastTelemetryKey = null;
        Refresh();
    }

    private void AbortTakeoff()
    {
        _workspace.AbortTakeoff();
        _lastTelemetryKey = null;
        Refresh();
    }

    private void ProcessManualTelemetry()
    {
        if (!TryParseRequired(_airspeed.Text, out var airspeed) ||
            !TryParseRequired(_verticalSpeed.Text, out var verticalSpeed) ||
            !int.TryParse(_flaps.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var flaps))
        {
            _notice.Text = "空速、襟翼和垂直速度必须是有效数字。";
            return;
        }

        try
        {
            _workspace.ProcessTelemetry(new TakeoffTelemetrySnapshot(
                airspeed, _onGround.IsChecked == true, _gearDown.IsChecked == true,
                flaps, verticalSpeed));
        }
        catch (ArgumentException error)
        {
            _notice.Text = "遥测输入无效：" + error.Message;
            return;
        }

        Refresh();
    }

    private void Refresh()
    {
        var snapshot = _workspace.Snapshot();
        _status.Text = snapshot.Status;
        _events.ItemsSource = snapshot.Events.Select(item => item.Text).ToArray();
        _beginButton.IsEnabled = snapshot.IsProfileValid;
        _processButton.IsEnabled = snapshot.IsAttemptActive;
    }

    private void RefreshSpeedReadouts()
    {
        _v1Readout.Text = $"V1  {Display(_v1.Text)}";
        _vrReadout.Text = $"VR  {Display(_vr.Text)}";
        _v2Readout.Text = $"V2  {Display(_v2.Text)}";

        static string Display(string text) =>
            string.IsNullOrWhiteSpace(text) ? "—" : text.Trim();
    }

    private static string FormatSpeed(double? knots) =>
        knots?.ToString("0", CultureInfo.InvariantCulture) ?? string.Empty;

    private static bool TryParseOptional(string text, out double? value)
    {
        value = null;
        text = text.Trim().Replace('，', '.');
        if (text.Length == 0)
            return true;
        if (!TryParseRequired(text, out var parsed))
            return false;
        value = parsed;
        return true;
    }

    private static bool TryParseRequired(string text, out double value)
    {
        text = text.Trim().Replace('，', '.');
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);
    }

    // --- Code-built dark card UI over ProductTheme resources ---

    private Border Card(UIElement content)
    {
        var border = new Border { Child = content };
        if (TryFindResource("ProductCard") is Style cardStyle)
            border.Style = cardStyle;
        else
        {
            border.Background = Brush("ProductSurfaceBrush", Brushes.DarkSlateBlue);
            border.BorderBrush = Brush("ProductBorderBrush", Brushes.SlateGray);
            border.BorderThickness = new Thickness(1);
            border.CornerRadius = new CornerRadius(14);
            border.Padding = new Thickness(18, 16, 18, 16);
            border.Margin = new Thickness(0, 0, 0, 12);
        }
        return border;
    }

    private TextBlock SectionTitle(string text)
    {
        var block = new TextBlock { Text = text };
        if (TryFindResource("ProductSectionTitle") is Style titleStyle)
            block.Style = titleStyle;
        else
        {
            block.FontSize = 20;
            block.FontWeight = FontWeights.Bold;
            block.Margin = new Thickness(0, 0, 0, 10);
        }
        return block;
    }

    private static TextBlock MutedText() => new()
    {
        TextWrapping = TextWrapping.Wrap
    };

    private static TextBlock SpeedReadout(string name) => new()
    {
        Text = $"{name}  —",
        FontSize = 26,
        FontWeight = FontWeights.Bold,
        Margin = new Thickness(0, 0, 28, 0)
    };

    private Brush Brush(string resourceKey, Brush fallback) =>
        TryFindResource(resourceKey) as Brush ?? fallback;

    private static TextBox Input(string text, double width) => new()
    {
        Text = text, Width = width, Margin = new Thickness(0, 2, 8, 0)
    };

    private static TextBlock Label(string text) =>
        new() { Text = text, Margin = new Thickness(0, 10, 0, 2), FontWeight = FontWeights.SemiBold };

    private static FrameworkElement Field(string label, FrameworkElement input)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        panel.Children.Add(new TextBlock { Text = label });
        panel.Children.Add(input);
        return panel;
    }

    private Button MakeButton(string text, RoutedEventHandler handler, bool primary = false)
    {
        var button = new Button
        {
            Content = text, Margin = new Thickness(0, 4, 8, 0), Padding = new Thickness(10, 4, 10, 4)
        };
        if (primary && TryFindResource("ProductPrimaryButton") is Style primaryStyle)
            button.Style = primaryStyle;
        button.Click += handler;
        return button;
    }
}
