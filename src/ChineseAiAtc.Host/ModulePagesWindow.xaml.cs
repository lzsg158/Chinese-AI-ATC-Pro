using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host;

public enum ModulePageAction
{
    ManualRoute,
    RoutePreview,
    Coverage,
    ExternalTraffic,
    CaptainAnnouncement,
    Checklist,
    SpeechSettings,
    Readback,
    FlightRecords,
    Replay,
    Diagnostics,
    Account,
    CloudBackup,
    Pushback,
    TerminalAnnouncement
}

public partial class ModulePagesWindow : Window
{
    public ModulePagesWindow(IReadOnlyList<ModulePageDescriptor> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);

        InitializeComponent();
        PageList.ItemsSource = pages;
        PageList.SelectedIndex = pages.Count > 0 ? 0 : -1;
        if (pages.Count == 0)
        {
            PageTitleText.Text = "没有可用功能页。";
            PageHintText.Text = "内置功能页目录为空。";
        }
    }

    public ModulePageAction? SelectedAction { get; private set; }

    private void PageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PageList.SelectedItem is not ModulePageDescriptor page)
            return;

        PageTitleText.Text = page.Title;
        PageSummaryText.Text = page.Summary;
        PageAvailabilityText.Text = $"状态：{AvailabilityLabel(page.Availability)} — {page.AvailabilityText}";
        PageHintText.Text = page.Id switch
        {
            ModulePageId.AirportAndRadar =>
                "机场地图与雷达渲染尚未接通；当前可打开覆盖面板与外部航班入口。",
            ModulePageId.AccountAndUpdate =>
                "账户窗口已接入（离线参考服务）；自动更新流程仍需 Windows/MSVC 与发布服务验证。",
            ModulePageId.Voice =>
                "语音设置与控制入口可打开；真实 STT/TTS 与 COM 音频仍需电脑验证。",
            _ => "以下动作会关闭本页并打开对应的现有桌面入口。"
        };
        PageStatusText.Text = string.Empty;
        ActionPanel.Children.Clear();

        foreach (var (label, action) in ActionsFor(page.Id))
        {
            var button = new Button
            {
                Content = label,
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(0, 0, 8, 0),
                Tag = action
            };
            button.Click += (_, _) =>
            {
                SelectedAction = action;
                Close();
            };
            ActionPanel.Children.Add(button);
        }
    }

    private static string AvailabilityLabel(ModulePageAvailability availability) => availability switch
    {
        ModulePageAvailability.Available => "可用",
        ModulePageAvailability.Partial => "部分可用",
        _ => "不可用"
    };

    private static IReadOnlyList<(string Label, ModulePageAction Action)> ActionsFor(ModulePageId page) =>
        page switch
        {
            ModulePageId.FlightPlanAndNavigation =>
            [
                ("手动计划...", ModulePageAction.ManualRoute),
                ("航线预览...", ModulePageAction.RoutePreview),
                ("自动推出...", ModulePageAction.Pushback)
            ],
            ModulePageId.AirportAndRadar =>
            [
                ("覆盖面板...", ModulePageAction.Coverage),
                ("外部航班...", ModulePageAction.ExternalTraffic)
            ],
            ModulePageId.CrewAndCabin =>
            [
                ("机长广播...", ModulePageAction.CaptainAnnouncement),
                ("候机楼/登机广播...", ModulePageAction.TerminalAnnouncement),
                ("检查单...", ModulePageAction.Checklist)
            ],
            ModulePageId.Voice =>
            [
                ("语音设置...", ModulePageAction.SpeechSettings),
                ("复诵控制...", ModulePageAction.Readback)
            ],
            ModulePageId.RecordsAndReplay =>
            [
                ("航班记录...", ModulePageAction.FlightRecords),
                ("航班回放...", ModulePageAction.Replay),
                ("云备份目录...", ModulePageAction.CloudBackup)
            ],
            ModulePageId.AccountAndUpdate =>
            [
                ("账户（离线参考）...", ModulePageAction.Account)
            ],
            ModulePageId.Diagnostics =>
            [
                ("一键诊断...", ModulePageAction.Diagnostics)
            ],
            _ => []
        };
}
