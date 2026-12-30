using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// MOD-22 offline takeoff-performance console. It only scores pilot-entered V speeds against
/// manually supplied telemetry and renders text. It does not read MSFS/COM telemetry, infer
/// performance values, or play audio.
/// </summary>
public sealed class TakeoffPerformanceWindow : Window
{
    private readonly HostTakeoffPerformanceWorkspace _workspace = new();
    private readonly ComboBox _unit = new() { SelectedIndex = 0, Width = 180, Margin = new Thickness(0, 2, 0, 0) };
    private readonly TextBox _v1 = Input("", 90);
    private readonly TextBox _vr = Input("", 90);
    private readonly TextBox _v2 = Input("", 90);
    private readonly TextBox _aircraftLabel = Input("", 220);
    private readonly CheckBox _confirmed = new()
    {
        Content = "飞行员已核对 V 速度的来源与数值（未勾选则不会应用）",
        Margin = new Thickness(0, 8, 0, 0)
    };
    private readonly TextBox _airspeed = Input("0", 90);
    private readonly CheckBox _onGround = new() { Content = "在地面", IsChecked = true, Margin = new Thickness(12, 0, 0, 0) };
    private readonly CheckBox _gearDown = new() { Content = "起落架放下", IsChecked = true, Margin = new Thickness(12, 0, 0, 0) };
    private readonly TextBox _flaps = Input("0", 70);
    private readonly TextBox _verticalSpeed = Input("0", 90);
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly ListBox _events = new() { Height = 150, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _beginButton;
    private readonly Button _processButton;

    public TakeoffPerformanceWindow()
    {
        Title = "起飞性能播报（离线）";
        Width = 860;
        Height = 840;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _unit.Items.Add("节 (knots)");
        _unit.Items.Add("公里/小时 (km/h)");

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "本窗口只接受飞行员手动输入的性能数据与遥测，用确定性规则生成文字播报。不读取 MSFS/COM，不推断 V 速度，不播放真实音频；未填写 V 值会跳过对应播报。结束本次航班会清除性能数据，下一次必须重新输入。",
            TextWrapping = TextWrapping.Wrap
        });

        panel.Children.Add(Label("性能数据（飞行员输入）"));
        panel.Children.Add(Label("速度单位"));
        panel.Children.Add(_unit);
        var speeds = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        speeds.Children.Add(Field("V1", _v1));
        speeds.Children.Add(Field("VR", _vr));
        speeds.Children.Add(Field("V2", _v2));
        panel.Children.Add(speeds);
        panel.Children.Add(Label("机型标签（可选，仅显示，不用于推断性能）"));
        panel.Children.Add(_aircraftLabel);
        panel.Children.Add(_confirmed);

        var profileButtons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        profileButtons.Children.Add(MakeButton("应用性能数据", (_, _) => ApplyProfile()));
        profileButtons.Children.Add(MakeButton("结束本次航班", (_, _) => ClearFlight()));
        panel.Children.Add(profileButtons);

        panel.Children.Add(Label("起飞尝试"));
        var attemptButtons = new WrapPanel();
        _beginButton = MakeButton("开始起飞尝试", (_, _) => BeginAttempt());
        _processButton = MakeButton("输入遥测并生成播报", (_, _) => ProcessTelemetry());
        attemptButtons.Children.Add(_beginButton);
        attemptButtons.Children.Add(MakeButton("中止起飞", (_, _) => AbortTakeoff()));
        attemptButtons.Children.Add(_processButton);
        panel.Children.Add(attemptButtons);

        panel.Children.Add(Label("遥测输入（手动）"));
        var telemetry = new WrapPanel();
        telemetry.Children.Add(Field("空速（节）", _airspeed));
        telemetry.Children.Add(Field("襟翼（度）", _flaps));
        telemetry.Children.Add(Field("垂直速度（英尺/分钟）", _verticalSpeed));
        telemetry.Children.Add(_onGround);
        telemetry.Children.Add(_gearDown);
        panel.Children.Add(telemetry);

        panel.Children.Add(_status);
        panel.Children.Add(Label("本次起飞尝试的文字播报历史"));
        panel.Children.Add(_events);

        panel.Children.Add(new TextBlock
        {
            Text = "提示：V1/VR 只在地面且达到速度时播报，V2 只在离地后播报；正上升率阈值为 300 英尺/分钟；同一尝试内不会重复播报同一项目。没有有效性能数据或未开始起飞尝试时不会生成播报。",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Foreground = Brushes.LightSteelBlue
        });

        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Refresh();
    }

    private static TextBox Input(string text, double width) => new()
    {
        Text = text, Width = width, Margin = new Thickness(0, 2, 8, 0)
    };

    private static TextBlock Label(string text) =>
        new() { Text = text, Margin = new Thickness(0, 8, 0, 2), FontWeight = FontWeights.SemiBold };

    private static FrameworkElement Field(string label, FrameworkElement input)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        panel.Children.Add(new TextBlock { Text = label });
        panel.Children.Add(input);
        return panel;
    }

    private static Button MakeButton(string text, RoutedEventHandler handler)
    {
        var button = new Button
        {
            Content = text, Margin = new Thickness(0, 4, 8, 0), Padding = new Thickness(10, 4, 10, 4)
        };
        button.Click += handler;
        return button;
    }

    private void ApplyProfile()
    {
        if (!TryParseOptional(_v1.Text, out var v1) ||
            !TryParseOptional(_vr.Text, out var vr) ||
            !TryParseOptional(_v2.Text, out var v2))
        {
            _status.Text = "V1、VR、V2 必须留空或填写有限数字。";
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
        Refresh();
    }

    private void ClearFlight()
    {
        _workspace.ClearFlight();
        Refresh();
    }

    private void BeginAttempt()
    {
        _workspace.BeginTakeoffAttempt();
        Refresh();
    }

    private void AbortTakeoff()
    {
        _workspace.AbortTakeoff();
        Refresh();
    }

    private void ProcessTelemetry()
    {
        if (!TryParseRequired(_airspeed.Text, out var airspeed) ||
            !TryParseRequired(_verticalSpeed.Text, out var verticalSpeed) ||
            !int.TryParse(_flaps.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var flaps))
        {
            _status.Text = "空速、襟翼和垂直速度必须是有效数字。";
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
            _status.Text = "遥测输入无效：" + error.Message;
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
}
