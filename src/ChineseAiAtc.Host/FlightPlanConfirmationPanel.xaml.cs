using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Services;
using Microsoft.Win32;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class FlightPlanConfirmationPanel : UserControl
{
    private sealed record AirportOption(string? Id, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record DifferenceRow(
        string Field,
        string SourceA,
        string ValueA,
        string SourceB,
        string ValueB,
        bool IsSubstantive,
        string Message);

    private readonly string? _aircraftKey;
    private readonly Func<SimBriefPlanResult?> _planProvider;
    private readonly FrequencyPlan? _frequencyPlan;
    private readonly HostFlightPlanConfirmationWorkspace _workspace;
    private bool _loading = true;
    private string? _lastPlanFingerprint;
    private string? _planError;

    public FlightPlanConfirmationPanel(
        string? aircraftKey,
        Func<SimBriefPlanResult?> planProvider,
        FrequencyPlan? frequencyPlan,
        string? dataDirectory = null)
    {
        InitializeComponent();
        _aircraftKey = string.IsNullOrWhiteSpace(aircraftKey) ? null : aircraftKey.Trim();
        _planProvider = planProvider ?? (() => null);
        _frequencyPlan = frequencyPlan;
        var resolvedDataDirectory = string.IsNullOrWhiteSpace(dataDirectory)
            ? HostCoverageWorkspace.DefaultDataDirectory
            : dataDirectory;

        var airportChoices = HostFlightPlanConfirmationWorkspace.LoadAirports(
            resolvedDataDirectory, frequencyPlan);
        var airportOptions = new List<AirportOption>
        {
            new(null, "未选择（不匹配机场项目编号，按降级显示）")
        };
        airportOptions.AddRange(airportChoices.Select(choice =>
            new AirportOption(choice.Id, choice.DisplayName)));
        OriginCombo.ItemsSource = airportOptions;
        DestinationCombo.ItemsSource = airportOptions.ToList();
        OriginCombo.SelectedIndex = 0;
        DestinationCombo.SelectedIndex = 0;

        var plan = TryReadPlan();
        _workspace = new HostFlightPlanConfirmationWorkspace(
            new HostFlightPlanConfirmationInput
            {
                SessionAircraftKey = _aircraftKey,
                SimBriefPlan = plan,
                FrequencyPlan = frequencyPlan
            });
        _loading = false;
        _lastPlanFingerprint = PlanFingerprint(plan);
        RefreshView();
        // Embedded panel: re-verify when the host window is re-activated
        // and the plan changed underneath us (same rule as the old window).
        Loaded += (_, _) =>
        {
            if (Window.GetWindow(this) is { } host)
                host.Activated += HostActivated;
        };
        Unloaded += (_, _) =>
        {
            if (Window.GetWindow(this) is { } host)
                host.Activated -= HostActivated;
        };
    }

    private void HostActivated(object? sender, EventArgs e)
    {
        var current = TryReadPlan();
        if (PlanFingerprint(current) == _lastPlanFingerprint)
            return; // 计划未变化：保留确认状态，不刷新
        RefreshButton_Click(this, new RoutedEventArgs()); // 计划变化：重新核验
        FooterStatusText.Text = "飞行计划已变化，已重新核验，请重新确认来源。";
    }

    private static string? PlanFingerprint(SimBriefPlanResult? plan) => plan is null ? null
        : string.Join("|", plan.Status, plan.Source, plan.IsAccepted, plan.ActuallyFetchedFromSimBrief,
            plan.AiInvolved,
            plan.Callsign, plan.AircraftType, plan.OriginIcao, plan.DestinationIcao,
            plan.AlternateIcao, plan.OriginAirportRecordId, plan.DestinationAirportRecordId,
            plan.AlternateAirportRecordId, plan.CruiseAltitudeFeet, string.Join(" ", plan.RouteTokens),
            plan.Sid, plan.Star, plan.AiracCycle,
            RouteAnalysisFingerprint(plan.RouteAnalysis),
            string.Join(";", plan.Navlog.Select(f => string.Join(",", f.Identifier, f.Name, f.PointType,
                f.LatitudeDegrees, f.LongitudeDegrees, f.ViaAirway))),
            string.Join(";", plan.Issues.Select(i => i.ToString())));

    // Structured route data: elements, legs, restrictions and procedures all
    // participate so a route-only change also forces re-confirmation.
    private static string RouteAnalysisFingerprint(SimBriefRouteParseResult? route) => route is null ? ""
        : string.Join("|", route.IsSyntaxValid, route.NavigationValidated,
            route.Sid.Kind, route.Sid.Name, route.Sid.IsProvided, route.Sid.IsSyntaxValid,
            route.Star.Kind, route.Star.Name, route.Star.IsProvided, route.Star.IsSyntaxValid,
            string.Join(";", route.Elements.Select(e => string.Join(",", e.Index, e.RawToken, e.Kind,
                e.Point?.Identifier, e.Point?.Kind, e.Point?.LatitudeDegrees, e.Point?.LongitudeDegrees,
                e.Restriction?.RawToken, e.Restriction?.SpeedKnots, e.Restriction?.MachHundredths,
                e.Restriction?.FlightLevel, e.Restriction?.MetricLevelTensOfMeters,
                e.Airway, e.IsRecognized))),
            string.Join(";", route.Legs.Select(l => string.Join(",", l.From.Identifier, l.From.Kind,
                l.From.LatitudeDegrees, l.From.LongitudeDegrees, l.To.Identifier, l.To.Kind,
                l.To.LatitudeDegrees, l.To.LongitudeDegrees, l.Airway, l.IsDirect,
                l.Restriction?.RawToken, l.Restriction?.SpeedKnots, l.Restriction?.MachHundredths,
                l.Restriction?.FlightLevel, l.Restriction?.MetricLevelTensOfMeters))),
            string.Join(";", route.Issues.Select(i => i.ToString())));

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        var plan = TryReadPlan();
        _lastPlanFingerprint = PlanFingerprint(plan);
        _workspace.UpdateInput(_workspace.Input with
        {
            SessionAircraftKey = _aircraftKey,
            SimBriefPlan = plan,
            FrequencyPlan = _frequencyPlan,
            OriginAirportRecordId = (OriginCombo.SelectedItem as AirportOption)?.Id,
            DestinationAirportRecordId = (DestinationCombo.SelectedItem as AirportOption)?.Id
        });
        RefreshView();
    }

    private void AirportCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _workspace is null)
            return;

        _workspace.UpdateInput(_workspace.Input with
        {
            OriginAirportRecordId = (OriginCombo.SelectedItem as AirportOption)?.Id,
            DestinationAirportRecordId = (DestinationCombo.SelectedItem as AirportOption)?.Id
        });
        RefreshView();
    }

    private void SelectSimBriefButton_Click(object sender, RoutedEventArgs e) =>
        SelectSource(FlightPlanNavigationSourceKind.SimBrief);

    private void SelectFmsButton_Click(object sender, RoutedEventArgs e) =>
        SelectSource(FlightPlanNavigationSourceKind.AircraftFms);

    private void SelectMsfsButton_Click(object sender, RoutedEventArgs e) =>
        SelectSource(FlightPlanNavigationSourceKind.MsfsWorldNavigation);

    private void SelectSource(FlightPlanNavigationSourceKind source)
    {
        _workspace.SelectSource(source);
        RefreshView();
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        _workspace.ConfirmSelectedSource();
        RefreshView();
    }

    private void ImportPlnButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 MSFS .pln 飞行计划",
            Filter = "MSFS 飞行计划 (*.pln)|*.pln|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return;

        var imported = new MsfsPlnFlightPlanParser().ParseFile(dialog.FileName);
        if (!imported.IsAccepted || imported.Snapshot is null)
        {
            PlnImportStatusText.Text = $"未能导入：{string.Join("、", imported.Issues)}；{imported.Message}";
            return;
        }

        _workspace.UpdateInput(_workspace.Input with { MsfsWorldNavigation = imported.Snapshot });
        RefreshView();
        PlnImportStatusText.Text = $"已导入 {System.IO.Path.GetFileName(dialog.FileName)}：{imported.Message}";
    }

    private SimBriefPlanResult? TryReadPlan()
    {
        try
        {
            _planError = null;
            return _planProvider();
        }
        catch (Exception error)
        {
            _planError = error.Message;
            return null;
        }
    }

    private void RefreshView()
    {
        var result = _workspace.Result;

        SessionText.Text = _workspace.HasSession
            ? $"当前会话/机模键：{_workspace.Input.SessionAircraftKey}"
            : "当前会话/机模键：未选择会话";
        SimBriefTopText.Text = !_workspace.HasSimBriefPlan
            ? "SimBrief 计划：不存在"
            : _workspace.HasAcceptedSimBriefPlan
                ? "SimBrief 计划：存在，已接受"
                : "SimBrief 计划：存在，未被接受";
        PlanDataStatusText.Text = _frequencyPlan is null
            ? "频率计划：未读取或读取失败，ATC 链路按缺失降级（不阻断）。"
            : $"频率计划：{_frequencyPlan.PlanVersion}（项目原创频率）";
        if (!string.IsNullOrWhiteSpace(_planError))
            PlanDataStatusText.Text += $" 计划读取提示：{_planError}";

        SimBriefSourceText.Text = FormatSourceCard(
            result, FlightPlanNavigationSourceKind.SimBrief);
        FmsSourceText.Text = FormatSourceCard(
            result, FlightPlanNavigationSourceKind.AircraftFms);
        MsfsSourceText.Text = FormatSourceCard(
            result, FlightPlanNavigationSourceKind.MsfsWorldNavigation);

        var simBriefSource = FindSource(result, FlightPlanNavigationSourceKind.SimBrief);
        var fmsSource = FindSource(result, FlightPlanNavigationSourceKind.AircraftFms);
        var msfsSource = FindSource(result, FlightPlanNavigationSourceKind.MsfsWorldNavigation);
        SelectSimBriefButton.IsEnabled = simBriefSource?.IsUsable == true;
        SelectFmsButton.IsEnabled = fmsSource?.IsUsable == true;
        SelectMsfsButton.IsEnabled = msfsSource?.IsUsable == true;
        ConfirmButton.IsEnabled = _workspace.CanConfirmSelectedSource;

        SelectionStatusText.Text = BuildSelectionStatus();
        StatusValueText.Text = _workspace.IsConfirmed
            ? "已确认"
            : result.Status switch
            {
                FlightPlanConfirmationStatus.Degraded => "降级",
                FlightPlanConfirmationStatus.Consistent => "多源一致但待确认",
                FlightPlanConfirmationStatus.Confirmed => "已确认",
                _ => "待确认"
            };
        SummaryText.Text = result.Summary;
        GuidanceText.Text = result.ManualRadarGuidance;
        var degradation = _workspace.IsConfirmed && _workspace.ConfirmedAtcBinding is not null
            ? _workspace.ConfirmedAtcBinding.Status == FlightPlanAtcSource.Degraded
                ? _workspace.ConfirmedAtcBinding.FallbackNote
                : result.DegradationReason
            : result.DegradationReason;
        DegradationText.Text = degradation;
        DegradationText.Visibility = string.IsNullOrWhiteSpace(degradation)
            ? Visibility.Collapsed
            : Visibility.Visible;

        var differences = result.Differences
            .Select(difference => new DifferenceRow(
                difference.Field,
                SourceLabel(difference.SourceA),
                difference.ValueA,
                SourceLabel(difference.SourceB),
                difference.ValueB,
                difference.IsSubstantive,
                difference.Message))
            .ToList();
        DifferencesGrid.ItemsSource = differences;
        var substantiveCount = differences.Count(difference => difference.IsSubstantive);
        DifferencesSummaryText.Text = differences.Count == 0
            ? "未发现差异。"
            : $"共 {differences.Count} 项差异，其中 {substantiveCount} 项为实质差异；存在实质差异时必须显式选择来源并确认。";

        ShowConfirmedContent();
        RefreshFooter();
    }

    private string BuildSelectionStatus()
    {
        if (!string.IsNullOrWhiteSpace(_workspace.Notice))
            return _workspace.Notice;
        if (_workspace.HasSelectedSourceUnavailable)
            return "所选来源不可用：不会自动切换到其他来源，确认按钮不可用。";
        if (_workspace.SelectedSource is { } selected)
            return _workspace.IsConfirmed
                ? $"已确认来源：{SourceLabel(selected)}。"
                : $"已选择来源：{SourceLabel(selected)}（尚未确认，需点击“确认所选来源”）。";
        return "尚未选择来源；选择可用来源并点击“确认所选来源”后，才显示已确认计划和 ATC 链路。";
    }

    private void ShowConfirmedContent()
    {
        var confirmed = _workspace.IsConfirmed;
        UnconfirmedAtcNotice.Visibility = confirmed
            ? Visibility.Collapsed
            : Visibility.Visible;
        ConfirmedPlanGroup.Visibility = confirmed
            ? Visibility.Visible
            : Visibility.Collapsed;
        AtcChainGroup.Visibility = confirmed
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (!confirmed || _workspace.ConfirmedPlan is not { } plan
            || _workspace.ConfirmedAtcBinding is not { } binding)
        {
            ConfirmedPlanText.Text = string.Empty;
            AtcChainText.Text = string.Empty;
            return;
        }

        var planText = new StringBuilder();
        planText.AppendLine($"来源：{plan.SourceLabel}（{plan.SourceId}）");
        planText.AppendLine($"来源披露：{plan.SourceDisclosure}");
        planText.AppendLine($"起降机场（ICAO 原始字段，未验证导航身份）：{plan.OriginIcao ?? "未提供"} → {plan.DestinationIcao ?? "未提供"}");
        planText.AppendLine($"巡航高度：{(plan.CruiseAltitudeFeet.HasValue ? plan.CruiseAltitudeFeet.Value.ToString(CultureInfo.InvariantCulture) + " ft" : "未提供")}");
        planText.AppendLine($"起飞/到达跑道：{plan.DepartureRunway ?? "未提供"} / {plan.ArrivalRunway ?? "未提供"}");
        planText.AppendLine($"AIRAC 周期：{plan.AiracCycle ?? "未提供"}");
        planText.AppendLine($"导航版本：{plan.NavigationVersion ?? "未提供"}");
        planText.AppendLine($"有序航路点（{plan.OrderedWaypoints.Count}）：{(plan.OrderedWaypoints.Count == 0 ? "(无)" : string.Join(" → ", plan.OrderedWaypoints.Select(waypoint => waypoint.Identifier)))}");
        planText.AppendLine($"导航身份已验证：{(plan.NavigationIdentityValidated ? "是" : "否")}");
        planText.AppendLine(_workspace.Result.NavigationVerificationNote);
        ConfirmedPlanText.Text = planText.ToString();

        AtcChainSourceText.Text = binding.Status switch
        {
            FlightPlanAtcSource.FormalPlan => "ATC 链路来源：正式计划",
            FlightPlanAtcSource.BasicFallback => "ATC 链路来源：基础兜底（非完整正式计划、非真实频率）",
            FlightPlanAtcSource.Degraded => "ATC 链路来源：降级（不当作已匹配正式计划，不提供正式链路）",
            _ => "ATC 链路来源：未请求"
        };

        var chainText = new StringBuilder();
        chainText.AppendLine($"机场项目编号：{binding.OriginAirportRecordId ?? "未选择"} → {binding.DestinationAirportRecordId ?? "未选择"}");
        chainText.AppendLine($"说明：{binding.FallbackNote}");
        chainText.AppendLine($"频率说明：{binding.FallbackFrequencyNote}");
        chainText.AppendLine($"是否使用基础兜底：{(binding.UsedBasicFallback ? "是" : "否")}；是否使用正式路线解析：{(binding.UsedFormalRouteResolver ? "是" : "否")}");
        chainText.AppendLine($"席位链路（{binding.Positions.Count}）：");
        foreach (var position in binding.Positions)
        {
            chainText.AppendLine(
                $"  {position.Station} {position.DisplayName} [{position.PositionId}] " +
                $"{position.FrequencyMHz.ToString("0.000", CultureInfo.InvariantCulture)} MHz / " +
                $"{position.SpacingKHz.ToString("0.##", CultureInfo.InvariantCulture)} kHz " +
                $"来源={position.Source}{(position.UsedFallback ? "（基础兜底）" : string.Empty)}" +
                $"{(position.IsCombinedPosition ? " 合并席位" : string.Empty)}" +
                $"{(position.RequiresRetuneFromPrevious ? " 需转频" : string.Empty)}" +
                $"{(position.IssueCode is null ? string.Empty : " 问题=" + position.IssueCode)}" +
                $"{(position.Reason is null ? string.Empty : " " + position.Reason)}");
        }
        chainText.AppendLine($"交接链路（{binding.Handoffs.Count}）：");
        foreach (var handoff in binding.Handoffs)
        {
            chainText.AppendLine(
                $"  {handoff.FromPositionId} → {handoff.ToPositionId} 来源={handoff.Source}" +
                $"{(handoff.UsedFallback ? "（基础兜底）" : string.Empty)}" +
                $"{(handoff.RequiresRetune ? " 需转频" : " 无需转频")}" +
                $" 路线={handoff.HandoffRouteId ?? "—"} 问题={handoff.IssueCode ?? "无"}");
        }
        if (binding.Issues.Count > 0)
        {
            chainText.AppendLine("ATC 问题：");
            foreach (var issue in binding.Issues)
                chainText.AppendLine($"  [{issue.Code}] {issue.Message}");
        }
        AtcChainText.Text = chainText.ToString();
    }

    private void RefreshFooter()
    {
        FooterStatusText.Text = _workspace.IsConfirmed
            ? "已确认结果仅保存在当前面板内存中；关闭飞行计划窗口不保留确认状态。"
            : "未确认结果仅保存在当前面板内存中；关闭飞行计划窗口不保留确认状态。";
    }

    private static FlightPlanSourceSnapshot? FindSource(
        FlightPlanConfirmationResult result,
        FlightPlanNavigationSourceKind kind) =>
        result.Sources.FirstOrDefault(source => source.Source == kind);

    private static string FormatSourceCard(
        FlightPlanConfirmationResult result,
        FlightPlanNavigationSourceKind kind)
    {
        var source = FindSource(result, kind);
        var label = SourceLabel(kind);
        if (source is null)
            return $"状态：未提供\n缺失字段：未提供\n问题码：无\nAIRAC 周期：未提供\n来源披露：{label} 未提供";

        var status = !source.IsProvided
            ? kind == FlightPlanNavigationSourceKind.SimBrief
                ? "未提供"
                : "未提供（适配器未接入）"
            : source.IsUsable
                ? "可用"
                : "部分不可用";
        var missing = source.MissingFields.Count == 0
            ? "无"
            : string.Join("、", source.MissingFields);
        var issueCodes = source.Issues.Select(issue => issue.Code)
            .Concat(result.Issues
                .Where(issue => issue.Source == kind)
                .Select(issue => issue.Code))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var issues = issueCodes.Length == 0 ? "无" : string.Join("、", issueCodes);
        var airac = string.IsNullOrWhiteSpace(source.AiracCycle)
            ? "未提供"
            : source.AiracCycle;
        return
            $"状态：{status}\n" +
            $"缺失字段：{missing}\n" +
            $"问题码：{issues}\n" +
            $"AIRAC 周期：{airac}\n" +
            $"来源披露：{source.SourceDisclosure}";
    }

    private static string SourceLabel(FlightPlanNavigationSourceKind kind) => kind switch
    {
        FlightPlanNavigationSourceKind.SimBrief => "SimBrief",
        FlightPlanNavigationSourceKind.AircraftFms => "机模 FMS",
        FlightPlanNavigationSourceKind.MsfsWorldNavigation => "MSFS 世界导航",
        _ => kind.ToString()
    };
}
