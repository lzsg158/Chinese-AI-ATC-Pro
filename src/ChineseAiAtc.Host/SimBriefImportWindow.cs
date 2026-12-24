using System.Globalization;
using System.IO;
using System.Security;
using System.Windows;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.Win32;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>Explicit user action; no polling or password. A locally stored,
/// revocable SimBrief grant is managed here, and each fetch still requires
/// per-request confirmation.</summary>
public sealed class SimBriefImportWindow : Window
{
    private readonly HostFlightPlanCoordinator _coordinator;
    private readonly string _key;
    private readonly TextBox _username = new() { MaxLength = 128 };
    private readonly CheckBox _remember = new() { Content = "在本机记住 SimBrief 用户名（不保存密码或授权）" };
    private readonly CheckBox _consent = new() { Content = "我确认本次读取自己的最新 SimBrief 飞行计划（每次读取都需勾选）" };
    private readonly CheckBox _offlineConsent = new() { Content = "我确认选择的本机 OFP 文件属于本人" };
    private readonly HostSimBriefSettingsWorkspace? _settings;
    private HostSimBriefAuthorizationWorkspace? _authorizations;
    private readonly TextBlock _authorizationStatus = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _grantAuthorization = new() { Content = "授权当前用户名（30 天）", Margin = new Thickness(0, 6, 8, 6) };
    private readonly Button _revokeAuthorization = new() { Content = "撤销本机授权", Margin = new Thickness(0, 6, 0, 6) };
    private readonly Button _fetch = new() { Content = "读取最新计划", Margin = new Thickness(0, 8, 0, 8) };
    private readonly Button _openOfp = new() { Content = "从本机 OFP XML 预览...", Margin = new Thickness(0, 0, 0, 8) };
    private readonly Button _airacReview = new() { Content = "AIRAC 兼容复核（操作员提供证据）...", Margin = new Thickness(0, 0, 0, 8), IsEnabled = false };
    private readonly CheckBox _activationConfirm = new() { Content = "我明确确认将当前预览作为本会话计划上下文（不是导航验证，不改变频率、席位或管制状态）", Margin = new Thickness(0, 4, 0, 4) };
    private readonly Button _activate = new() { Content = "确认激活当前预览", Margin = new Thickness(0, 0, 0, 8), IsEnabled = false };
    private HostFlightPlanResult? _lastPreview;
    private readonly TextBox _output = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
        AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 300 };
    private readonly CancellationTokenSource _cancel = new();

    public SimBriefImportWindow(HostFlightPlanCoordinator coordinator, string aircraftKey)
    {
        _coordinator = coordinator; _key = aircraftKey;
        Title = "SimBrief 飞行计划预览"; Width = 680; Height = 760;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        try
        {
            _settings = new HostSimBriefSettingsWorkspace(HostSimBriefSettingsWorkspace.DefaultFilePath);
            _settings.Load();
            _username.Text = _settings.Username;
            _remember.IsChecked = _settings.HasStoredUsername;
            _output.Text = _settings.LoadStatus;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or InvalidOperationException or SecurityException)
        {
            _settings = null;
            _output.Text = $"无法读取 SimBrief 账号设置：{error.Message}";
        }
        try
        {
            _authorizations = new HostSimBriefAuthorizationWorkspace(
                HostSimBriefAuthorizationWorkspace.DefaultFilePath);
            _authorizations.Load();
            _authorizationStatus.Text = _authorizations.LoadStatus;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or InvalidOperationException or SecurityException)
        {
            _authorizations = null;
            _authorizationStatus.Text = $"无法读取 SimBrief 授权记录：{error.Message}";
        }
        if (_authorizations is not null) UpdateAuthorizationStatus();
        var authorizationButtons = new StackPanel { Orientation = Orientation.Horizontal };
        authorizationButtons.Children.Add(_grantAuthorization);
        authorizationButtons.Children.Add(_revokeAuthorization);
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "SimBrief 用户名（不需要密码；可勾选后仅在本机保存用户名）" });
        panel.Children.Add(_username);
        panel.Children.Add(_authorizationStatus);
        panel.Children.Add(authorizationButtons);
        panel.Children.Add(_remember); panel.Children.Add(_consent);
        panel.Children.Add(_fetch);
        panel.Children.Add(new TextBlock { Text = "本机 OFP XML（不上传、不联网；仍需确认文件属于本人）", Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(_offlineConsent);
        panel.Children.Add(_openOfp);
        panel.Children.Add(_airacReview);
        panel.Children.Add(_activationConfirm);
        panel.Children.Add(_activate);
        panel.Children.Add(new TextBlock { Text = "预览不改变会话。激活必须再次勾选确认，只把计划绑定为当前会话上下文；导航身份、机场映射和航段仍需另行核验，不改变频率、席位或管制状态。授权记录保存在本机、最多 365 天，可随时撤销；每次读取仍需勾选确认；授权不代表验证账号所有权。",
            TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(_output); Content = panel;
        _fetch.Click += Fetch;
        _openOfp.Click += OpenOfflineOfp;
        _airacReview.Click += OpenAiracReview;
        _activate.Click += ActivatePreview;
        _grantAuthorization.Click += GrantAuthorization;
        _revokeAuthorization.Click += RevokeAuthorization;
        _username.TextChanged += (_, _) => UpdateAuthorizationStatus();
        _remember.Checked += (_, _) => ShowSettingsMessage();
        _remember.Unchecked += (_, _) => ShowSettingsMessage();
        Closed += (_, _) => { _cancel.Cancel(); PersistRememberedUsername(); _username.Clear(); };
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

    private string? PersistRememberedUsername()
    {
        if (_settings is null) return null;
        try
        {
            if (_remember.IsChecked == true)
            {
                if (!string.IsNullOrWhiteSpace(_username.Text))
                    _settings.SaveUsername(_username.Text);
            }
            else
            {
                _settings.Clear();
            }
            return null;
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException or SecurityException)
        {
            return $"SimBrief 用户名设置未保存：{error.Message}";
        }
    }

    private void ShowSettingsMessage()
    {
        var message = PersistRememberedUsername();
        if (message is not null) _output.Text = message;
    }

    private void UpdateAuthorizationStatus()
    {
        if (_authorizations is null) return;
        var authorization = _authorizations.GetAuthorizationFor(_username.Text, DateTimeOffset.UtcNow);
        var state = authorization.State switch
        {
            SimBriefAuthorizationState.Authorized =>
                $"已授权至 {authorization.ExpiresAtUtc:yyyy-MM-dd HH:mm} UTC",
            SimBriefAuthorizationState.Expired =>
                $"已过期（{authorization.ExpiresAtUtc:yyyy-MM-dd HH:mm} UTC），需重新授权",
            SimBriefAuthorizationState.Revoked => "已撤销，需重新授权",
            _ => "未授权"
        };
        var warning = _authorizations.HadLoadWarning ? " 授权文件校验未通过，当前按未授权处理。" : string.Empty;
        _authorizationStatus.Text = $"本机 SimBrief 授权：{state}。授权不代表账号所有权认证。{warning}";
    }

    private void GrantAuthorization(object sender, RoutedEventArgs e)
    {
        if (_authorizations is null)
        {
            _output.Text = "SimBrief 授权文件不可用，未授权。";
            return;
        }
        try
        {
            _authorizations.Grant(_username.Text, DateTimeOffset.UtcNow, TimeSpan.FromDays(30));
            UpdateAuthorizationStatus();
            _output.Text = "已授权当前 SimBrief 用户名 30 天；每次读取仍需勾选本次确认。";
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException or SecurityException)
        {
            _output.Text = $"SimBrief 授权未保存：{error.Message}";
            UpdateAuthorizationStatus();
        }
    }

    private void RevokeAuthorization(object sender, RoutedEventArgs e)
    {
        if (_authorizations is null)
        {
            _output.Text = "SimBrief 授权文件不可用。";
            return;
        }
        try
        {
            var revoked = _authorizations.Revoke(DateTimeOffset.UtcNow);
            UpdateAuthorizationStatus();
            _output.Text = revoked
                ? "已撤销本机 SimBrief 授权；后续读取需重新授权。"
                : "当前没有可撤销的 SimBrief 授权记录。";
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException or SecurityException)
        {
            _output.Text = $"SimBrief 授权未撤销：{error.Message}";
            UpdateAuthorizationStatus();
        }
    }

    private async void OpenOfflineOfp(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择本机保存的 SimBrief OFP XML",
            Filter = "SimBrief OFP XML (*.xml)|*.xml|所有文件 (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != true) return;
        _openOfp.IsEnabled = false;
        _output.Text = "正在解析本机 OFP 文件（未联网）...";
        try
        {
            var r = await Task.Run(() => _coordinator.ImportOfflineOfpFile(
                _key, dialog.FileName, _offlineConsent.IsChecked == true));
            if (_cancel.IsCancellationRequested) return;
            ShowPreview(r);
        }
        finally { if (!_cancel.IsCancellationRequested) _openOfp.IsEnabled = true; }
    }

    private void ShowPreview(HostFlightPlanResult r)
    {
        _lastPreview = r.IsAccepted ? r : null;
        _airacReview.IsEnabled = r.IsAccepted;
        _activate.IsEnabled = r.IsAccepted;
        _activationConfirm.IsChecked = false;
        var p = r.Plan;
        var matches = r.AirportMatches;
        var airportText = matches is null ? string.Empty : $"\n机场身份匹配：\n起飞：{matches.Origin.AirportRecordId ?? matches.Origin.Message}\n到达：{matches.Destination.AirportRecordId ?? matches.Destination.Message}\n备降：{matches.Alternate.AirportRecordId ?? matches.Alternate.Message}";
        var routeText = FormatRoute(p?.RouteAnalysis);
        var navlogText = FormatNavlog(p?.Navlog ?? []);
        _output.Text = r.IsAccepted && p?.IsAccepted == true
            ? $"{r.Message}\n计划来源：{p.SourceDisclosure}\nAI 参与：{(p.AiInvolved ? "是" : "否")}（{p.AiInvolvementDisclosure}）\n预览版本：#{r.PreviewVersion}\n呼号：{p.Callsign}\n机型：{p.AircraftType}\n起飞：{p.OriginIcao}\n目的地：{p.DestinationIcao}\n备降：{p.AlternateIcao ?? "未提供"}\n巡航：{p.CruiseAltitudeFeet} ft\nAIRAC：{p.AiracCycle ?? "未知"}\nSID：{p.Sid ?? "未知"}\nSTAR：{p.Star ?? "未知"}\n航路原文：{string.Join(" ", p.RouteTokens)}\n{routeText}\n{navlogText}\n{string.Join("\n", p.Issues.Select(i => i.Message))}{airportText}"
            : r.Message;
    }

    private void OpenAiracReview(object sender, RoutedEventArgs e)
    {
        if (_lastPreview is not { } preview) return;
        new AiracReviewWindow(_coordinator, _key, preview) { Owner = this }.ShowDialog();
    }

    private void ActivatePreview(object sender, RoutedEventArgs e)
    {
        if (_lastPreview is not { IsAccepted: true } preview)
        {
            _output.Text = "没有可激活的飞行计划预览，请先读取或解析 OFP。";
            return;
        }
        var result = _coordinator.ActivatePreview(_key, preview.PreviewVersion,
            _activationConfirm.IsChecked == true);
        _output.Text = result.Message;
        if (result is { IsAccepted: true })
        {
            _lastPreview = result;
            _activate.IsEnabled = false;
            _activationConfirm.IsChecked = false;
        }
    }

    private async void Fetch(object sender, RoutedEventArgs e)
    {
        _fetch.IsEnabled = false;
        _output.Text = "正在读取...";
        try
        {
            var authorization = _authorizations?.GetAuthorizationFor(_username.Text, DateTimeOffset.UtcNow);
            var r = await _coordinator.FetchSimBriefPlanAsync(_key, _username.Text,
                _consent.IsChecked == true, authorization, _cancel.Token);
            if (_cancel.IsCancellationRequested) return;
            ShowPreview(r);
            UpdateAuthorizationStatus();
            var settingsMessage = PersistRememberedUsername();
            if (settingsMessage is not null) _output.Text += "\n" + settingsMessage;
        }
        finally { if (!_cancel.IsCancellationRequested) _fetch.IsEnabled = true; }
    }
}
