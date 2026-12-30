using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// 2-10 offline terminal/boarding announcement console. The airport list comes
/// only from the project catalog; flight details are operator input. Queuing
/// adds project-authored text to GlobalAudioManager; real TTS, PA hardware and
/// live flight data remain computer-verification work.
/// </summary>
public sealed class TerminalAnnouncementWindow : Window
{
    private readonly HostTerminalAnnouncementWorkspace _workspace;
    private readonly ComboBox _airport = new() { DisplayMemberPath = "AirportName", MinWidth = 260, Height = 26 };
    private readonly ComboBox _scenario = new() { MinWidth = 160, Height = 26, SelectedIndex = 0 };
    private readonly TextBox _airline = new() { Width = 140, MaxLength = 40 };
    private readonly TextBox _flight = new() { Width = 100, MaxLength = 16 };
    private readonly TextBox _city = new() { Width = 120, MaxLength = 40 };
    private readonly TextBox _otherAirport = new() { Width = 180, MaxLength = 80 };
    private readonly TextBox _gate = new() { Width = 70, MaxLength = 12 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _preview = new()
    {
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), FontSize = 14
    };
    private string _lastRequestId = string.Empty;

    public TerminalAnnouncementWindow(HostTerminalAnnouncementWorkspace workspace)
    {
        ProductWindowChrome.Apply(this);
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _airport.ItemsSource = workspace.Airports;
        if (workspace.Airports.Count > 0)
            _airport.SelectedIndex = 0;
        _scenario.ItemsSource = new[] { "开始登机", "催促登机", "到达" };

        Title = "候机楼与登机广播（离线段）";
        Width = 720;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        MinWidth = 600;
        MinHeight = 440;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "机场来自项目机场目录（按 recordId 使用机场名/城市）。航班号、航空公司、目的地和登机口必须由你填写；缺项时自动退化为不含未确认信息的通用广播，不会编造。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = System.Windows.Media.Brushes.LightSteelBlue
        });
        if (workspace.CatalogError is not null)
        {
            panel.Children.Add(new TextBlock
            {
                Text = $"机场目录读取失败：{workspace.CatalogError}",
                TextWrapping = TextWrapping.Wrap,
                Foreground = System.Windows.Media.Brushes.LightCoral,
                Margin = new Thickness(0, 8, 0, 0)
            });
        }

        var airportPanel = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        airportPanel.Children.Add(new TextBlock { Text = "机场", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        airportPanel.Children.Add(_airport);
        airportPanel.Children.Add(new TextBlock { Text = "  场景", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 6, 0) });
        airportPanel.Children.Add(_scenario);
        panel.Children.Add(airportPanel);

        panel.Children.Add(FieldRow("航空公司", _airline, "航班号", _flight));
        panel.Children.Add(FieldRow("出发/到达城市", _city, "出发/到达机场", _otherAirport));
        panel.Children.Add(FieldRow("登机口", _gate));

        var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        buttons.Children.Add(MakeButton("预览文案", async (_, _) => await PreviewAsync()));
        buttons.Children.Add(MakeButton("加入广播队列", async (_, _) => await QueueAsync()));
        buttons.Children.Add(MakeButton("取消最后一条待播", (_, _) => CancelLast()));
        panel.Children.Add(buttons);

        panel.Children.Add(_status);
        panel.Children.Add(_preview);
        panel.Children.Add(new TextBlock
        {
            Text = "说明：文案为项目原创模板，不代表真实航班、真实机场当前运行或真实广播语音；真实 TTS/音频/候机楼硬件需电脑验证。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = System.Windows.Media.Brushes.LightSteelBlue,
            Margin = new Thickness(0, 12, 0, 0)
        });
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private TerminalAnnouncementScenario Scenario =>
        (TerminalAnnouncementScenario)Math.Clamp(_scenario.SelectedIndex, 0, 2);

    private string? CurrentAirportId => (_airport.SelectedItem as AirportCatalogRecord)?.Id;

    private TerminalAnnouncementBuildResult BuildCurrent() =>
        _workspace.Build(CurrentAirportId, Scenario, _airline.Text, _flight.Text,
            _city.Text, _otherAirport.Text, _gate.Text);

    private Task PreviewAsync()
    {
        var build = BuildCurrent();
        ShowBuild(build, "预览");
        return Task.CompletedTask;
    }

    private Task QueueAsync()
    {
        var result = _workspace.Queue(CurrentAirportId, Scenario, _airline.Text, _flight.Text,
            _city.Text, _otherAirport.Text, _gate.Text);
        ShowBuild(result.Build, result.IsQueued ? "已入队" : "未入队");
        if (result.IsQueued)
        {
            _lastRequestId = result.RequestId;
            _status.Text = $"{result.Message}\n队列编号：{result.RequestId}";
        }
        return Task.CompletedTask;
    }

    private void ShowBuild(TerminalAnnouncementBuildResult build, string prefix)
    {
        _status.Text = build.IsAccepted
            ? $"{prefix}{(build.IsGeneric ? "（通用文案）" : "（完整文案）")}：{(build.MissingFields.Count > 0 ? "缺少字段：" + string.Join("、", build.MissingFields) : "字段完整")}"
            : $"{prefix}失败：{build.Message}（{string.Join("、", build.Issues)}）";
        _preview.Text = build.IsAccepted ? build.Text : string.Empty;
    }

    private void CancelLast()
    {
        if (string.IsNullOrEmpty(_lastRequestId))
        {
            _status.Text = "没有本窗口最近加入的待播广播。";
            return;
        }
        _status.Text = _workspace.Cancel(_lastRequestId)
            ? $"已取消待播广播 {_lastRequestId}。"
            : $"待播广播 {_lastRequestId} 已不在队列中（可能已播报或已取消）。";
    }

    private static UIElement FieldRow(params object[] items)
    {
        var panel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        for (var i = 0; i < items.Length;)
        {
            var label = (string)items[i++];
            panel.Children.Add(new TextBlock
            {
                Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0)
            });
            panel.Children.Add((UIElement)items[i++]);
            panel.Children.Add(new TextBlock { Width = 12 });
        }
        return panel;
    }

    private static Button MakeButton(string text, RoutedEventHandler handler)
    {
        var button = new Button
        {
            Content = text, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 8, 0)
        };
        button.Click += handler;
        return button;
    }
}
