using System.Globalization;
using System.IO;
using System.Security;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>Host wiring for the merged flight-plan panels (offline OFP /
/// AIRAC review, manual waypoint draft, multi-source confirmation). All
/// business logic stays in the original workspaces/coordinator.</summary>
public sealed record UnifiedFlightPlanContext(
    Func<HostFlightPlanCoordinator> CoordinatorFactory,
    Func<string?, SimBriefPlanResult?> ActivePlanProvider,
    FrequencyPlan? FrequencyPlan,
    string DataDirectory);

public partial class UnifiedFlightPlanWindow : Window
{
    private sealed record SessionChoice(AtcSessionSummary? Session, string Label)
    {
        public override string ToString() => Label;
    }
    private readonly HostUnifiedFlightPlanWorkspace _workspace;
    private readonly UnifiedFlightPlanContext? _context;
    private string? _panelAircraftKey;
    private bool _panelsBuilt;
    private readonly HostSimBriefSettingsWorkspace? _settings;
    private readonly CancellationTokenSource _cancel = new();
    private bool _initializing = true;
    private bool _closed;
    private bool _reading;
    private bool _manualCheckQueued;
    private ManualFlightPlanInput? _previewedManualInput;

    public UnifiedFlightPlanWindow(HostUnifiedFlightPlanWorkspace workspace, AtcSessionSummary? initialSession,
        string? usernameSettingsPath = null, UnifiedFlightPlanContext? context = null)
    {
        _workspace = workspace;
        _context = context;
        InitializeComponent();
        CatalogStatus.Text = $"机场目录：{workspace.Airports.Count} 条；只使用项目身份，未验证 MSFS 映射。";
        if (workspace.Airports.Count == 0) CatalogStatus.Text = workspace.AirportStatus;
        foreach (var box in new[] { OriginBox, DestinationBox, AlternateBox })
        {
            box.ItemsSource = workspace.Airports;
            box.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(ManualChanged));
            box.SelectionChanged += (_, _) => QueueManualInputCheck();
        }
        try
        {
            _settings = new(usernameSettingsPath ?? HostSimBriefSettingsWorkspace.DefaultFilePath);
            _settings.Load();
            UsernameBox.Text = _settings.Username;
            RememberBox.IsChecked = _settings.HasStoredUsername;
            SimBriefOutput.Text = _settings.LoadStatus;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or SecurityException)
        {
            SimBriefOutput.Text = "本机用户名设置不可用；仍可读取计划。";
        }
        if (workspace.SimBriefDraft is { } simBrief)
        {
            UsernameBox.Text = simBrief.SimBriefUsername ?? string.Empty;
            SimBriefOutput.Text = FormatDraft(simBrief);
        }
        if (workspace.ManualDraft is { } manual)
        {
            var plan = manual.Plan;
            CallsignBox.Text = plan.Callsign ?? string.Empty;
            OriginBox.Text = plan.OriginAirportRecordId ?? string.Empty;
            DestinationBox.Text = plan.DestinationAirportRecordId ?? string.Empty;
            AlternateBox.Text = plan.AlternateAirportRecordId ?? string.Empty;
            OriginIcaoBox.Text = plan.OriginIcao ?? string.Empty;
            DestinationIcaoBox.Text = plan.DestinationIcao ?? string.Empty;
            AltitudeBox.Text = plan.CruiseAltitudeFeet?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            RouteBox.Text = string.Join(" ", plan.RouteTokens);
            // Restored fields are the exact canonical inputs represented by the saved draft.
            _previewedManualInput = new(plan.Callsign ?? string.Empty, plan.OriginAirportRecordId ?? string.Empty,
                plan.DestinationAirportRecordId ?? string.Empty, string.Join(" ", plan.RouteTokens),
                plan.CruiseAltitudeFeet?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                plan.AlternateAirportRecordId ?? string.Empty, plan.OriginIcao ?? string.Empty,
                plan.DestinationIcao ?? string.Empty);
            ManualOutput.Text = FormatDraft(manual);
        }
        else ManualOutput.Text = "输入计划后生成预览；不会自动激活。";
        PopulateSessions(initialSession);
        Activated += (_, _) => { if (!_initializing) PopulateSessions(Target); };
        _initializing = false;
        UpdateTarget();
        Closing += (_, _) =>
        {
            // Do not retain a stale draft if the user edits and immediately closes the window.
            if (_manualCheckQueued) CheckManualInput();
        };
        Closed += (_, _) =>
        {
            _closed = true;
            _cancel.Cancel();
            _ = PersistUsername();
            if (!_reading) _cancel.Dispose();
        };
    }

    private AtcSessionSummary? Target => (SessionCombo.SelectedItem as SessionChoice)?.Session;

    private void PopulateSessions(AtcSessionSummary? initial)
    {
        var choices = new List<SessionChoice> { new(null, "尚未绑定会话（仅保存待用草稿）") };
        choices.AddRange(_workspace.SessionChoices.Select(s =>
            new SessionChoice(s, $"{s.Callsign} · {s.AircraftKey} · {s.ActiveFlightPlanLabel}")));
        SessionCombo.ItemsSource = choices;
        SessionCombo.SelectedItem = choices.FirstOrDefault(c => initial is not null && c.Session is { } session
            && session.AircraftKey == initial.AircraftKey && session.SessionId == initial.SessionId
            && session.Callsign == initial.Callsign) ?? choices[0];
    }

    private void RefreshSessions_Click(object sender, RoutedEventArgs e) => PopulateSessions(Target);
    private void SessionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_initializing) UpdateTarget();
    }

    private void UpdateTarget()
    {
        SessionStatus.Text = Target is { } target
            ? $"确认目标：{target.Callsign}（{target.AircraftKey}）；仅在最终确认时绑定。"
            : "尚未绑定会话：可以读取、预览、保留待用草稿；建立或选择会话后再确认激活。";
        var label = Target is null ? "保存待用" : "确认并设为当前计划";
        SimBriefConfirm.Content = $"SimBrief 计划：{label}";
        ManualConfirm.Content = $"手动计划：{label}";
        SimBriefConfirm.IsEnabled = !_reading && _workspace.SimBriefDraft is not null;
        ManualConfirm.IsEnabled = !_reading && _workspace.ManualDraft is not null;
        ConfirmSummary.Text =
            $"目标会话：{(Target is { } chosen ? $"{chosen.Callsign}（{chosen.AircraftKey}）" : "尚未绑定（仅保存待用草稿）")}。" +
            $"SimBrief 预览：{(_workspace.SimBriefDraft is null ? "无" : "已生成")}；" +
            $"手动预览：{(_workspace.ManualDraft is null ? "无" : "已生成")}。" +
            "下方为多来源核对（SimBrief / 机模 FMS / MSFS 世界导航），差异与降级都会如实显示。";
        RefreshPanels();
    }

    private void GoStep1_Click(object sender, RoutedEventArgs e) => StepTabs.SelectedIndex = 0;
    private void GoStep2_Click(object sender, RoutedEventArgs e) => StepTabs.SelectedIndex = 1;
    private void GoStep3_Click(object sender, RoutedEventArgs e)
    {
        StepTabs.SelectedIndex = 2;
        RefreshPanels(force: true);
    }

    // The former standalone windows live here as embedded panels, rebuilt
    // when the selected aircraft changes so their session binding is exact.
    private void RefreshPanels(bool force = false)
    {
        if (_context is null || _initializing) return;
        var key = Target?.AircraftKey;
        if (_panelsBuilt && !force && key == _panelAircraftKey) return;
        var firstBuild = !_panelsBuilt;
        _panelsBuilt = true;
        _panelAircraftKey = key;
        // Manual waypoint draft is window-memory only and not session
        // bound; build it once, never rebuild or the draft is discarded.
        if (firstBuild)
            ManualAdvancedHost.Content = new ManualRoutePanel(_context.DataDirectory);
        SimBriefAdvancedHost.Content = key is null
            ? new TextBlock
            {
                Text = "先在第 ① 步选择航空器会话，才能导入本机 OFP 或做 AIRAC 复核。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = (System.Windows.Media.Brush)FindResource("ProductMutedTextBrush")
            }
            : new SimBriefImportPanel(_context.CoordinatorFactory(), key);
        ConfirmationHost.Content = new FlightPlanConfirmationPanel(
            key,
            () => _context.ActivePlanProvider(key),
            _context.FrequencyPlan,
            _context.DataDirectory);
    }

    private void UsernameChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing) return;
        ReadConsent.IsChecked = false;
        _workspace.Invalidate(HostUnifiedPlanKind.SimBrief);
        SimBriefOutput.Text = "用户名已修改，请重新读取；当前计划不变。";
        UpdateTarget();
    }

    private void ManualChanged(object sender, TextChangedEventArgs e) => QueueManualInputCheck();

    private void QueueManualInputCheck()
    {
        if (_initializing || _closed || _manualCheckQueued || _workspace.ManualDraft is null) return;
        // Editable ComboBoxes emit routed TextChanged/SelectionChanged notifications as
        // their templates are realized (including when an initially hidden tab is selected).
        // Read the final public values after the current WPF layout/data-binding work.
        _manualCheckQueued = true;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
        {
            _manualCheckQueued = false;
            if (!_closed) CheckManualInput();
        }));
    }

    private bool CheckManualInput()
    {
        if (_workspace.ManualDraft is null) return false;
        if (_previewedManualInput is not null && CurrentManualInput() == _previewedManualInput)
            return true;
        _previewedManualInput = null;
        _workspace.Invalidate(HostUnifiedPlanKind.Manual);
        ManualOutput.Text = "输入已修改，请重新生成预览；当前计划不变。";
        UpdateTarget();
        return false;
    }

    private string? PersistUsername()
    {
        if (_settings is null) return "本机用户名设置不可用。";
        try
        {
            if (RememberBox.IsChecked == true) _settings.SaveUsername(UsernameBox.Text);
            else _settings.Clear();
            return null;
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException
            or InvalidOperationException or SecurityException)
        {
            return "本机用户名未保存；不影响计划读取。";
        }
    }

    private async void Fetch_Click(object sender, RoutedEventArgs e)
    {
        if (_reading) return;
        var consent = ReadConsent.IsChecked == true;
        ReadConsent.IsChecked = false;
        var username = UsernameBox.Text;
        _reading = true;
        PlanTabs.IsEnabled = false;
        SimBriefOutput.Text = "正在读取最新计划...";
        UpdateTarget();
        try
        {
            var result = await _workspace.ReadSimBriefAsync(username, consent, _cancel.Token);
            if (_closed) return;
            SimBriefOutput.Text = _workspace.SimBriefDraft is { } draft
                ? FormatDraft(draft) : FormatFailure(result);
            var settingsMessage = PersistUsername();
            if (settingsMessage is not null) SimBriefOutput.Text += "\n" + settingsMessage;
        }
        finally
        {
            _reading = false;
            if (_closed) _cancel.Dispose();
            else
            {
                PlanTabs.IsEnabled = true;
                UpdateTarget();
            }
        }
    }

    private static string AirportInput(ComboBox box) =>
        box.SelectedItem is HostManualAirportChoice choice && box.Text == choice.DisplayName
            ? choice.Id : box.Text;

    private ManualFlightPlanInput CurrentManualInput() => new(CallsignBox.Text, AirportInput(OriginBox),
        AirportInput(DestinationBox), RouteBox.Text, AltitudeBox.Text, AirportInput(AlternateBox),
        OriginIcaoBox.Text, DestinationIcaoBox.Text);

    private void PreviewManual_Click(object sender, RoutedEventArgs e)
    {
        var input = CurrentManualInput();
        var result = _workspace.PreviewManual(input);
        // Make automatically supplied query hints visible as part of the
        // *same* reviewed draft; do not silently change the active plan.
        if (result.IsAccepted)
        {
            OriginIcaoBox.Text = result.OriginIcao ?? string.Empty;
            DestinationIcaoBox.Text = result.DestinationIcao ?? string.Empty;
        }
        _previewedManualInput = result.IsAccepted ? CurrentManualInput() : null;
        ManualOutput.Text = _workspace.ManualDraft is { } draft ? FormatDraft(draft) : FormatFailure(result);
        UpdateTarget();
    }

    private static string FormatFailure(SimBriefPlanResult result) =>
        $"{result.Message}\n当前计划不变。\n" + string.Join("\n", result.Issues.Select(i => $"{i.Code}：{i.Message}"));

    private string FormatDraft(HostUnifiedPlanDraft draft, string bindingStatus = "尚未绑定会话、未激活。")
    {
        var plan = draft.Plan;
        var points = plan.Navlog.Count > 0
            ? plan.Navlog.Select(p => p.Identifier).ToArray()
            : plan.RouteAnalysis?.Elements.Where(e => e.Point is not null)
                .Select(e => e.Point!.Identifier).ToArray() ?? [];
        var text = new StringBuilder();
        text.AppendLine(draft.Kind == HostUnifiedPlanKind.SimBrief
            ? $"来源：{plan.SourceDisclosure} · 用户名 {draft.SimBriefUsername}"
            : "来源：手动输入");
        text.AppendLine($"读取/预览时间：{draft.PreviewedAtUtc:yyyy-MM-dd HH:mm:ss} UTC");
        text.AppendLine($"呼号：{plan.Callsign}");
        text.AppendLine($"起飞机场：{_workspace.FormatAirport(plan.OriginAirportRecordId, plan.OriginIcao)}");
        text.AppendLine($"目的地机场：{_workspace.FormatAirport(plan.DestinationAirportRecordId, plan.DestinationIcao)}");
        text.AppendLine($"备降机场：{_workspace.FormatAirport(plan.AlternateAirportRecordId, plan.AlternateIcao, showQueryHint: false)}");
        text.AppendLine($"巡航高度：{plan.CruiseAltitudeFeet} ft");
        text.AppendLine($"航路：{string.Join(" ", plan.RouteTokens)}");
        text.AppendLine($"航路点数量：{points.Length}（{(plan.Navlog.Count > 0 ? "OFP 导航日志" : "语法解析")}）");
        text.AppendLine($"航点：{string.Join(" → ", points)}");
        text.AppendLine("导航身份未验证；" + bindingStatus);
        if (plan.Issues.Count == 0) text.AppendLine("解析问题：无");
        else foreach (var issue in plan.Issues) text.AppendLine($"{issue.Code}：{issue.Message}");
        return text.ToString();
    }

    private void ConfirmSimBrief_Click(object sender, RoutedEventArgs e) =>
        Confirm(_workspace.SimBriefDraft, SimBriefOutput);

    private void ConfirmManual_Click(object sender, RoutedEventArgs e)
    {
        // A click may arrive before the deferred input check; never confirm stale values.
        if (CheckManualInput()) Confirm(_workspace.ManualDraft, ManualOutput);
    }

    private void Confirm(HostUnifiedPlanDraft? draft, TextBox output)
    {
        if (draft is null || _reading) return;
        var target = Target;
        var prompt = target is null
            ? "将此预览保留为待用计划？尚未绑定会话，不会激活。"
            : $"确认将此预览设为 {target.Callsign}（{target.AircraftKey}）当前计划？导航身份未验证。";
        if (MessageBox.Show(this, prompt, "确认飞行计划", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        var result = _workspace.Confirm(draft.Kind, draft.Revision, target, true);
        // Never keep the description '未激活' as the final status after actual activation.
        output.Text = result.Status == HostUnifiedPlanConfirmationStatus.Activated
            ? FormatDraft(draft, "已绑定所选会话。") + "\n" + result.Message
            : FormatDraft(draft) + "\n" + result.Message;
        if (result.Status == HostUnifiedPlanConfirmationStatus.Activated)
            PopulateSessions(target);
        UpdateTarget();
    }
}
