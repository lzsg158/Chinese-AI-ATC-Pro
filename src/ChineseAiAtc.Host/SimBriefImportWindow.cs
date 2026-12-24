using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>Explicit user action; no polling, no password or stored username.</summary>
public sealed class SimBriefImportWindow : Window
{
    private readonly HostFlightPlanCoordinator _coordinator;
    private readonly string _key;
    private readonly TextBox _username = new() { MaxLength = 128 };
    private readonly CheckBox _consent = new() { Content = "我授权读取自己的最新 SimBrief 飞行计划" };
    private readonly Button _fetch = new() { Content = "读取最新计划", Margin = new Thickness(0, 8, 0, 8) };
    private readonly TextBox _output = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
        AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 300 };
    private readonly CancellationTokenSource _cancel = new();

    public SimBriefImportWindow(HostFlightPlanCoordinator coordinator, string aircraftKey)
    {
        _coordinator = coordinator; _key = aircraftKey;
        Title = "SimBrief 飞行计划预览"; Width = 640; Height = 540;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "SimBrief 用户名（不需要密码，关闭窗口后不保存）" });
        panel.Children.Add(_username); panel.Children.Add(_consent); panel.Children.Add(_fetch);
        panel.Children.Add(new TextBlock { Text = "仅预览，不激活飞行计划；AIRAC、机场映射和航段需另行核验。",
            TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(_output); Content = panel;
        _fetch.Click += Fetch;
        Closed += (_, _) => { _cancel.Cancel(); _username.Clear(); };
    }

    private static string FormatRoute(SimBriefRouteParseResult? route)
    {
        if (route is null) return "航路解析：未解析（不启用计划）。";
        var status = route.IsSyntaxValid ? "语法通过" : $"存在 {route.Issues.Count} 项问题";
        var legs = route.Legs.Count == 0
            ? "无航段（单点或仅程序）"
            : string.Join("；", route.Legs.Take(12).Select(leg =>
                $"{leg.From.Identifier} → {(leg.IsDirect ? "直飞" : leg.Airway)} → {leg.To.Identifier}"));
        if (route.Legs.Count > 12) legs += $"；…共 {route.Legs.Count} 段";
        return $"航路解析：{status}；{route.Legs.Count} 段；导航身份未验证（未接入可信导航数据）\n航路分段：{legs}";
    }

    private static string FormatNavlog(IReadOnlyList<SimBriefNavlogFix> fixes)
    {
        if (fixes.Count == 0) return "导航日志：未提供可解析点；不推断航路点或坐标。";
        var points = string.Join("；", fixes.Take(6).Select(fix =>
        {
            var coordinates = fix.LatitudeDegrees is { } latitude && fix.LongitudeDegrees is { } longitude
                ? $"{latitude.ToString("0.0000", CultureInfo.InvariantCulture)},{longitude.ToString("0.0000", CultureInfo.InvariantCulture)}"
                : "坐标缺失";
            return $"{fix.Identifier} ({coordinates})";
        }));
        if (fixes.Count > 6) points += $"；…共 {fixes.Count} 点";
        return $"导航日志：{fixes.Count} 点（OFP 原值，未与导航数据库核对）\n{points}";
    }

    private async void Fetch(object sender, RoutedEventArgs e)
    {
        _fetch.IsEnabled = false;
        _output.Text = "正在读取...";
        try
        {
            var r = await _coordinator.FetchSimBriefPlanAsync(_key, _username.Text, _consent.IsChecked == true, _cancel.Token);
            if (_cancel.IsCancellationRequested) return;
            var p = r.Plan;
            var matches = r.AirportMatches;
            var airportText = matches is null ? string.Empty : $"\n机场身份匹配：\n起飞：{matches.Origin.AirportRecordId ?? matches.Origin.Message}\n到达：{matches.Destination.AirportRecordId ?? matches.Destination.Message}\n备降：{matches.Alternate.AirportRecordId ?? matches.Alternate.Message}";
            var routeText = FormatRoute(p?.RouteAnalysis);
            var navlogText = FormatNavlog(p?.Navlog ?? []);
            _output.Text = r.IsAccepted && p?.IsAccepted == true
                ? $"{r.Message}\n预览版本：#{r.PreviewVersion}\n呼号：{p.Callsign}\n机型：{p.AircraftType}\n起飞：{p.OriginIcao}\n目的地：{p.DestinationIcao}\n备降：{p.AlternateIcao ?? "未提供"}\n巡航：{p.CruiseAltitudeFeet} ft\nAIRAC：{p.AiracCycle ?? "未知"}\nSID：{p.Sid ?? "未知"}\nSTAR：{p.Star ?? "未知"}\n航路原文：{string.Join(" ", p.RouteTokens)}\n{routeText}\n{navlogText}\n{string.Join("\n", p.Issues.Select(i => i.Message))}{airportText}"
                : r.Message;
        }
        finally { if (!_cancel.IsCancellationRequested) _fetch.IsEnabled = true; }
    }
}
