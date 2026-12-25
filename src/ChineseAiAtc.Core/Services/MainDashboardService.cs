using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Builds the fixed main dashboard snapshot (R16.05). It only composes values
/// already produced by the session, radio and takeover paths; it never fills
/// missing telemetry, invents a login or marks an unavailable page as ready.
/// </summary>
public static class MainDashboardService
{
    public static IReadOnlyList<ModulePageDescriptor> Pages { get; } =
    [
        new ModulePageDescriptor
        {
            Id = ModulePageId.FlightPlanAndNavigation,
            Title = "计划与导航",
            Summary = "手动航线、SimBrief 导入、航线预览、天气与航线地图入口。",
            Availability = ModulePageAvailability.Available,
            AvailabilityText = "可用：桌面入口已提供；真实账号与导航数据另属验证项。"
        },
        new ModulePageDescriptor
        {
            Id = ModulePageId.AirportAndRadar,
            Title = "机场与雷达",
            Summary = "覆盖面板与外部航班/交通入口；机场地图与雷达渲染尚未接通。",
            Availability = ModulePageAvailability.Partial,
            AvailabilityText = "部分可用：覆盖与交通入口已提供；机场地图/雷达渲染未接。"
        },
        new ModulePageDescriptor
        {
            Id = ModulePageId.CrewAndCabin,
            Title = "机组与客舱",
            Summary = "机长/客舱/送餐/目的地广播、检查单、性能播报与飞行事件入口。",
            Availability = ModulePageAvailability.Available,
            AvailabilityText = "可用：桌面入口已提供；真实播报与音频未验证。"
        },
        new ModulePageDescriptor
        {
            Id = ModulePageId.Voice,
            Title = "语音",
            Summary = "语音设置、语音合成设置、音频设置/控制台与复诵控制入口。",
            Availability = ModulePageAvailability.Partial,
            AvailabilityText = "部分可用：设置与控制台已提供；真实 STT/TTS 与 COM 音频未验证。"
        },
        new ModulePageDescriptor
        {
            Id = ModulePageId.RecordsAndReplay,
            Title = "记录与回放",
            Summary = "航班记录、通话历史、航班回放与着陆分析入口。",
            Availability = ModulePageAvailability.Available,
            AvailabilityText = "可用：本地记录与回放入口已提供；真实飞行接入另属验证项。"
        },
        new ModulePageDescriptor
        {
            Id = ModulePageId.AccountAndUpdate,
            Title = "账户与更新",
            Summary = "离线账号边界与更新设计；Host 账户/更新窗口尚未接入，离线不强制登录。",
            Availability = ModulePageAvailability.Partial,
            AvailabilityText = "部分可用：离线账号边界已实现；账户与更新页面尚未接入。"
        },
        new ModulePageDescriptor
        {
            Id = ModulePageId.Diagnostics,
            Title = "诊断",
            Summary = "一键诊断与本地 JSON/Markdown 报告导出。",
            Availability = ModulePageAvailability.Available,
            AvailabilityText = "可用：离线诊断与导出入口已提供。"
        }
    ];

    public static DashboardView Build(DashboardRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var issues = new List<string>();
        var session = request.Session;

        var connectionText = request.Connection switch
        {
            DashboardConnectionState.Connected => "连接：Bridge 已连接。",
            DashboardConnectionState.WaitingForTelemetry => "连接：已连接，等待有效遥测。",
            _ => "连接：未连接。"
        };
        if (!string.IsNullOrWhiteSpace(request.ConnectionDetail))
            connectionText += " " + request.ConnectionDetail.Trim();
        if (request.TrafficTargetCount > 0)
            connectionText += $"；交通目标 {request.TrafficTargetCount} 架。";

        string stationText;
        if (session is null)
        {
            stationText = "当前席位：未选择会话。";
        }
        else
        {
            stationText = $"当前席位：{session.Callsign} / {StationLabel(session.ActiveStation)}。";
            if (session.ExpectedNextStation is { } next)
                stationText += $" 下一席位 {StationLabel(next)}。";
            if (session.PendingHandoffStation is { } pending)
                stationText += $" 等待转至 {StationLabel(pending)}。";
            if (session.ActiveStation == AtcStation.Unknown)
                issues.Add("会话尚未指定当前席位。");
        }

        string exchangeText;
        if (session is null)
        {
            exchangeText = "收发：无活动会话。";
        }
        else
        {
            var last = string.IsNullOrWhiteSpace(session.LastControllerResponse)
                ? "暂无管制回复"
                : $"最近回复：{session.LastControllerResponse.Trim()}";
            exchangeText = $"收发：{last}；通话 {session.HistoryCount} 次。";
            if (session.HasPendingReadback)
                exchangeText += " 等待复诵确认。";
        }

        string radioText;
        if (session is null)
        {
            radioText = "电台：无活动会话。";
        }
        else if (request.Radio is null)
        {
            radioText = "电台：尚未读取无线电快照。";
            issues.Add("尚未读取无线电快照。");
        }
        else
        {
            var radio = request.Radio;
            radioText = $"电台：{radio.ContactText}";
            if (!string.IsNullOrWhiteSpace(radio.TransmitSummary))
                radioText += $" {radio.TransmitSummary.Trim()}";
            if (!string.IsNullOrWhiteSpace(radio.SendResultText))
                radioText += $" {radio.SendResultText.Trim()}";
            if (radio.Issues.Count > 0)
                issues.AddRange(radio.Issues);

            if (radio.Devices.Count == 0)
                issues.Add("未提供 COM1/COM2 电台状态。");
            if (radio.ContactStatus == RadioPanelContactStatus.AwaitingRadioConfirmation)
                issues.Add("等待无线电确认转频。");
        }

        string takeoverText;
        if (session is null)
        {
            takeoverText = "接管：未选择会话。";
        }
        else if (request.TakeoverActive is null)
        {
            takeoverText = "接管：状态未知。";
            issues.Add("接管状态未知。");
        }
        else
        {
            takeoverText = request.TakeoverActive.Value
                ? "接管：飞行员已接管，自动功能暂停。"
                : "接管：未接管，自动功能可使用。";
        }

        return new DashboardView
        {
            ConnectionText = connectionText,
            StationText = stationText,
            ExchangeText = exchangeText,
            RadioText = radioText,
            TakeoverText = takeoverText,
            Issues = Distinct(issues),
            Pages = Pages
        };
    }

    private static IReadOnlyList<string> Distinct(IEnumerable<string> issues) =>
        issues.Where(issue => !string.IsNullOrWhiteSpace(issue))
            .Select(issue => issue.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private static string StationLabel(AtcStation station) => station switch
    {
        AtcStation.ClearanceDelivery => "放行",
        AtcStation.Ground => "地面",
        AtcStation.Apron => "机坪",
        AtcStation.Tower => "塔台",
        AtcStation.Departure => "离场",
        AtcStation.Approach => "进近",
        AtcStation.Center => "区域管制",
        _ => "未知"
    };
}
