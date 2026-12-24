using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>MOD-15 offline entry. The current Bridge TITLE may be read automatically,
/// while add-on classification, licence confirmation and capabilities are explicit
/// operator declarations. Nothing is inferred from the title and no protected API
/// or flight-plan activation is performed.</summary>
public sealed class AircraftCompatibilityWindow : Window
{
    private static readonly AircraftCapability[] Capabilities =
    [
        AircraftCapability.Fms, AircraftCapability.Radio, AircraftCapability.Autopilot,
        AircraftCapability.Flaps, AircraftCapability.Gear, AircraftCapability.StateDetection
    ];

    private static readonly string[] CapabilityLabels =
        ["FMS", "电台", "自动驾驶", "襟翼", "起落架", "状态检测"];

    private static readonly string[] CategoryLabels =
        ["未知", "默认", "付费", "修改版", "免费"];

    private static readonly string[] StateLabels = ["未知", "可用", "不可用"];

    private readonly HostFlightPlanCoordinator _coordinator;
    private readonly string _key;
    private readonly LiveAirportBridgeSupervisor? _bridge;
    private readonly DispatcherTimer _identityTimer;
    private string? _identityKey;
    private readonly TextBox _aircraftType = new() { MaxLength = 128 };
    private readonly ComboBox _category = new() { SelectedIndex = 0 };
    private readonly CheckBox _paidLicence = new() { Content = "付费机模授权已由用户确认（不绕过保护）" };
    private readonly CheckBox _modifiedVerified = new() { Content = "修改版兼容性已独立核实" };
    private readonly Dictionary<AircraftCapability, ComboBox> _specific = [];
    private readonly Dictionary<AircraftCapability, ComboBox> _generic = [];
    private readonly TextBlock _identity = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _output = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 220
    };

    public AircraftCompatibilityWindow(HostFlightPlanCoordinator coordinator,
        string aircraftKey, LiveAirportBridgeSupervisor? bridgeSupervisor)
    {
        _coordinator = coordinator;
        _key = aircraftKey;
        _bridge = bridgeSupervisor;
        Title = "机模兼容检查（手动声明）";
        Width = 760;
        Height = 700;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        foreach (var label in CategoryLabels) _category.Items.Add(label);

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "从当前 Bridge 遥测读取的是机模标题，不是付费/修改版分类或能力证据。其余内容需要操作员明确声明；未知能力将降级，基础 ATC 继续。",
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new TextBlock { Text = "当前航空器会话：" + aircraftKey, Margin = new Thickness(0, 8, 0, 0) });

        var readButton = new Button { Content = "读取当前机模标题", Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(10, 4, 10, 4) };
        readButton.Click += (_, _) => ReadIdentity();
        panel.Children.Add(readButton);
        panel.Children.Add(_identity);

        panel.Children.Add(new TextBlock { Text = "机模类型/名称（自动读取或手动输入）", Margin = new Thickness(0, 8, 0, 0) });
        panel.Children.Add(_aircraftType);
        panel.Children.Add(new TextBlock { Text = "机模分类", Margin = new Thickness(0, 8, 0, 0) });
        panel.Children.Add(_category);
        panel.Children.Add(_paidLicence);
        panel.Children.Add(_modifiedVerified);

        panel.Children.Add(new TextBlock
        {
            Text = "能力声明：专用接口（受保护机模接口）与通用接口（已核实的通用模拟器接口）分开确认。",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0)
        });
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.Children.Add(Cell("能力", 0, 0));
        grid.Children.Add(Cell("专用接口", 0, 1));
        grid.Children.Add(Cell("通用接口", 0, 2));
        for (var i = 0; i < Capabilities.Length; i++)
        {
            var capability = Capabilities[i];
            grid.RowDefinitions.Add(new RowDefinition());
            grid.Children.Add(Cell(CapabilityLabels[i], i + 1, 0));
            var specific = MakeStateCombo();
            var generic = MakeStateCombo();
            _specific[capability] = specific;
            _generic[capability] = generic;
            grid.Children.Add(specific);
            grid.Children.Add(generic);
            Grid.SetRow(specific, i + 1); Grid.SetColumn(specific, 1);
            Grid.SetRow(generic, i + 1); Grid.SetColumn(generic, 2);
        }
        panel.Children.Add(grid);

        var check = new Button { Content = "检查兼容性", Margin = new Thickness(0, 10, 0, 8), Padding = new Thickness(10, 4, 10, 4) };
        check.Click += (_, _) => Check();
        panel.Children.Add(check);
        panel.Children.Add(new TextBlock
        {
            Text = "仅本地声明与降级检查；不自动探测机模能力，不访问受保护接口，不激活飞行计划，不改变当前管制阶段。",
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(_output);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        ReadIdentity();
        _identityTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _identityTimer.Tick += (_, _) => ReadIdentity();
        _identityTimer.Start();
        Closed += (_, _) => _identityTimer.Stop();
    }

    private static TextBlock Cell(string text, int row, int column)
    {
        var cell = new TextBlock { Text = text, Margin = new Thickness(0, 3, 8, 3) };
        Grid.SetRow(cell, row); Grid.SetColumn(cell, column);
        return cell;
    }

    private static ComboBox MakeStateCombo()
    {
        var combo = new ComboBox { SelectedIndex = 0, Margin = new Thickness(0, 2, 8, 2) };
        foreach (var label in StateLabels) combo.Items.Add(label);
        return combo;
    }

    private void ReadIdentity()
    {
        var identity = BridgeAircraftIdentityReader.Read(_bridge?.LatestTelemetry);
        if (identity.SourceKey == _identityKey)
        {
            _identity.Text = identity.Message;
            return;
        }
        var hadIdentity = _identityKey is not null;
        _identityKey = identity.SourceKey;
        _identity.Text = identity.Message;
        _aircraftType.Text = identity.IsAvailable ? identity.Title ?? string.Empty : string.Empty;
        if (!hadIdentity)
            return;
        ResetDeclarations(identity.IsAvailable
            ? "机模身份或 Bridge 连接代次已变化；旧的分类、授权、能力声明和检查结果已清除，请重新确认。"
            : "当前没有可用的机模身份（遥测缺失、过期或格式非法）；旧声明和检查结果已清除，不沿用。");
    }

    private void ResetDeclarations(string message)
    {
        _category.SelectedIndex = 0;
        _paidLicence.IsChecked = false;
        _modifiedVerified.IsChecked = false;
        foreach (var combo in _specific.Values) combo.SelectedIndex = 0;
        foreach (var combo in _generic.Values) combo.SelectedIndex = 0;
        _output.Text = message;
    }

    private static Dictionary<AircraftCapability, AircraftCapabilityState> BuildStates(
        IReadOnlyDictionary<AircraftCapability, ComboBox> combos)
    {
        var states = new Dictionary<AircraftCapability, AircraftCapabilityState>();
        foreach (var (capability, combo) in combos)
        {
            if (combo.SelectedIndex == 1)
                states[capability] = AircraftCapabilityState.Available;
            else if (combo.SelectedIndex == 2)
                states[capability] = AircraftCapabilityState.Unavailable;
        }
        return states;
    }

    private void Check()
    {
        var category = _category.SelectedIndex switch
        {
            1 => AircraftAddonCategory.Default,
            2 => AircraftAddonCategory.Paid,
            3 => AircraftAddonCategory.Modified,
            4 => AircraftAddonCategory.Freeware,
            _ => AircraftAddonCategory.Unknown
        };
        var profile = new AircraftCapabilityProfile
        {
            AircraftType = string.IsNullOrWhiteSpace(_aircraftType.Text) ? null : _aircraftType.Text.Trim(),
            Category = category,
            PaidLicenceConfirmed = _paidLicence.IsChecked == true,
            ModifiedCompatibilityVerified = _modifiedVerified.IsChecked == true,
            Capabilities = BuildStates(_specific),
            GenericCapabilities = BuildStates(_generic)
        };
        var result = _coordinator.CheckAircraft(_key, profile);
        var aircraft = result.Aircraft;
        if (aircraft is null)
        {
            _output.Text = $"检查被拒绝：{result.Message}";
            return;
        }
        var available = aircraft.EffectiveCapabilities.Where(p => p.Value == AircraftCapabilityState.Available)
            .Select(p => CapabilityTitle(p.Key));
        var unavailable = aircraft.UnavailableCapabilities.Select(CapabilityTitle);
        var issues = aircraft.Issues.Count == 0
            ? "无"
            : string.Join("\n", aircraft.Issues.Select(i => $"- {i.Message}"));
        _output.Text = $"结果：{aircraft.Status}（{result.Status}）\n消息：{aircraft.Message}\n"
            + $"基础 ATC 继续：{(aircraft.AtcContinues ? "是" : "否")}\n"
            + $"已确认可用能力：{string.Join("、", available.DefaultIfEmpty("无"))}\n"
            + $"不可用/未确认能力：{string.Join("、", unavailable.DefaultIfEmpty("无"))}\n"
            + $"问题：\n{issues}\n"
            + "说明：这只是本地声明下的兼容性判定，不代表真实机模探测、付费授权取得、修改版核实或实机控制已通过。";
    }

    private static string CapabilityTitle(AircraftCapability capability) => capability switch
    {
        AircraftCapability.Fms => "FMS",
        AircraftCapability.Radio => "电台",
        AircraftCapability.Autopilot => "自动驾驶",
        AircraftCapability.Flaps => "襟翼",
        AircraftCapability.Gear => "起落架",
        AircraftCapability.StateDetection => "状态检测",
        _ => capability.ToString()
    };
}
