using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>Operator-supplied AIRAC evidence review for one OFP preview.
/// The project neither verifies the evidence's provenance nor activates the plan;
/// pending substitutions require an explicit pilot confirmation.</summary>
public sealed class AiracReviewWindow : Window
{
    private readonly string _key;
    private readonly HostFlightPlanResult _preview;
    private readonly HostAiracReviewWorkspace _workspace;
    private readonly Button _load = new() { Content = "选择 AIRAC 证据 JSON...", Margin = new Thickness(0, 8, 0, 8) };
    private readonly Button _reset = new() { Content = "清除已确认替代并重新判定", Margin = new Thickness(0, 0, 0, 8), IsEnabled = false };
    private readonly StackPanel _pendingPanel = new();
    private readonly TextBox _output = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 280
    };
    private AiracCompatibilityRequest? _request;

    public AiracReviewWindow(HostFlightPlanCoordinator coordinator, string aircraftKey,
        HostFlightPlanResult preview)
    {
        ProductWindowChrome.Apply(this);
        _key = aircraftKey;
        _preview = preview;
        _workspace = new HostAiracReviewWorkspace(coordinator);
        Title = "AIRAC 兼容复核（操作员提供证据）";
        Width = 760;
        Height = 660;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = "本窗口只使用操作员明确提供的 AIRAC 证据文件，包括 FMS、MSFS、SimBrief 三个来源的周期、逐航点身份与航段核验、可用航点和替代候选。项目没有接入真实导航适配器，不验证这些证据的来源真实性；证据不完整或矛盾时保留原计划。",
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new TextBlock
        {
            Text = "仅做兼容预览，不激活飞行计划，不改变当前管制阶段、不写电台。多候选替代必须由飞行员逐项确认；单一替代会明确说明替了什么。",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0)
        });
        panel.Children.Add(_load);
        panel.Children.Add(_pendingPanel);
        panel.Children.Add(_reset);
        panel.Children.Add(_output);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _load.Click += Load;
        _reset.Click += (_, _) => { if (_request is not null) Render(_workspace.Reset()); };
        _output.Text = "尚未加载 AIRAC 证据；没有证据时不会判定兼容或替换航点。\n请先在上一个窗口读取本机 OFP 或 SimBrief 预览并保留该预览版本。";
    }

    private async void Load(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择操作员提供的 AIRAC 证据 JSON",
            Filter = "AIRAC evidence JSON (*.json)|*.json|所有文件 (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != true) return;
        _load.IsEnabled = false;
        _pendingPanel.Children.Clear();
        _output.Text = "正在读取 AIRAC 证据文件...";
        try
        {
            var path = dialog.FileName;
            var loaded = await Task.Run(() => HostAiracEvidenceFile.Load(path));
            if (!loaded.IsLoaded || loaded.Request is null)
            {
                _request = null;
                _reset.IsEnabled = false;
                _output.Text = loaded.Message;
                return;
            }
            _request = loaded.Request;
            var result = _workspace.Review(_key, _preview, _request);
            Render(result, loaded.Message);
        }
        finally { _load.IsEnabled = true; }
    }

    private void Render(HostFlightPlanResult result, string? evidenceNotice = null)
    {
        var airac = result.Airac;
        if (airac is null)
        {
            _pendingPanel.Children.Clear();
            _reset.IsEnabled = false;
            _output.Text = result.Message;
            return;
        }

        var text = new StringBuilder();
        text.AppendLine("状态：" + StatusLabel(airac.Status));
        text.AppendLine("周期一致：" + (airac.CyclesDiffer ? "否（按逐航点身份和航段证据兼容，不要求升级周期）" : "是"));
        if (airac.AgreedCycle is { } cycle) text.AppendLine("共同周期：" + cycle);
        text.AppendLine(airac.Message);
        if (airac.FinalWaypoints.Count > 0)
            text.AppendLine("判定后航点：" + string.Join(" → ", airac.FinalWaypoints));
        foreach (var announcement in airac.Announcements) text.AppendLine("说明：" + announcement);
        foreach (var issue in airac.Issues) text.AppendLine($"问题 {issue.Code}：{issue.Message}");
        if (airac.PendingConfirmations.Count > 0)
            text.AppendLine("存在待确认替代；必须逐项确认后才能继续兼容判定。");
        else if (result.IsAccepted)
            text.AppendLine("兼容预览通过；计划仍未激活。");
        if (!string.IsNullOrWhiteSpace(evidenceNotice)) text.AppendLine(evidenceNotice);
        _output.Text = text.ToString();

        _pendingPanel.Children.Clear();
        foreach (var pending in airac.PendingConfirmations)
        {
            var button = new Button
            {
                Content = $"确认采用已核验目标 {pending.ResolvedWaypoint}（原航点 {pending.OriginalWaypoint}；候选：{string.Join(", ", pending.Candidates)}）",
                Margin = new Thickness(0, 3, 0, 3), Padding = new Thickness(8, 4, 8, 4),
                Tag = pending
            };
            button.Click += Confirm;
            _pendingPanel.Children.Add(button);
        }
        _reset.IsEnabled = true;
    }

    private void Confirm(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: AiracPendingConfirmation pending }) return;
        Render(_workspace.Confirm(pending.OriginalWaypoint, pending.ResolvedWaypoint));
    }

    private static string StatusLabel(AiracCompatibilityStatus status) => status switch
    {
        AiracCompatibilityStatus.Compatible => "兼容",
        AiracCompatibilityStatus.CycleConflict => "周期冲突，尚未兼容",
        AiracCompatibilityStatus.WaypointConflict => "航点冲突，尚未兼容",
        _ => "拒绝"
    };
}
