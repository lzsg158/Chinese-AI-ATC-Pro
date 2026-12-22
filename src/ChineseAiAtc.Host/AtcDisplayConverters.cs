using System.Globalization;
using System.Windows.Data;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host;

public static class AtcLabels
{
    public static string Station(AtcStation station) => station switch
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

    public static string Phase(FlightPhase phase) => phase switch
    {
        FlightPhase.Parked => "停机",
        FlightPhase.Pushback => "推出",
        FlightPhase.Taxi => "滑行",
        FlightPhase.Takeoff => "起飞",
        FlightPhase.Climb => "爬升",
        FlightPhase.Cruise => "巡航",
        FlightPhase.Descent => "下降",
        FlightPhase.Approach => "进近",
        FlightPhase.Landing => "着陆",
        FlightPhase.GoAround => "复飞",
        _ => "未知"
    };

    public static string EventType(AtcSessionEventType type) => type switch
    {
        AtcSessionEventType.InitialControllerAssigned => "初始席位",
        AtcSessionEventType.PilotMessageReceived => "飞行员通话",
        AtcSessionEventType.ControllerResponseGenerated => "管制回复",
        AtcSessionEventType.ReadbackModeChanged => "复诵模式变化",
        AtcSessionEventType.ReadbackInstructionAssigned => "分配复诵指令",
        AtcSessionEventType.ReadbackAwaitingTrigger => "等待复诵触发",
        AtcSessionEventType.ReadbackDispatched => "复诵已发送",
        AtcSessionEventType.ReadbackDispatchRejected => "复诵发送被拒",
        AtcSessionEventType.ReadbackVerified => "复诵核对",
        AtcSessionEventType.ReadbackCorrectionGenerated => "生成纠错",
        AtcSessionEventType.ReadbackPlaybackStarted => "复诵播报开始",
        AtcSessionEventType.ReadbackPlaybackCompleted => "复诵播报完成",
        AtcSessionEventType.ReadbackPlaybackFailed => "复诵播报失败",
        AtcSessionEventType.ReadbackPlaybackCancelled => "复诵播报取消",
        AtcSessionEventType.FlightPhaseTransitionRejected => "阶段转换拒绝",
        AtcSessionEventType.FlightPhaseChanged => "飞行阶段变化",
        AtcSessionEventType.ControllerHandoffStarted => "席位交接开始",
        AtcSessionEventType.ControllerHandoffRejected => "席位交接拒绝",
        AtcSessionEventType.ControllerHandoffCompleted => "席位交接完成",
        AtcSessionEventType.ControllerHandoffCancelled => "席位交接取消",
        AtcSessionEventType.OperationalClearanceReviewRequested => "许可审核请求",
        AtcSessionEventType.OperationalClearanceReviewCompleted => "许可审核完成",
        AtcSessionEventType.OperationalClearanceReviewCancelled => "许可审核取消",
        _ => type.ToString()
    };

    public static string Persistence(AtcSessionEventJournalPersistenceStatus status) => status switch
    {
        AtcSessionEventJournalPersistenceStatus.Healthy => "正常",
        AtcSessionEventJournalPersistenceStatus.Degraded => "降级",
        AtcSessionEventJournalPersistenceStatus.NotConfigured => "未启用",
        _ => status.ToString()
    };

    public static string Language(AtcPhraseologyLanguage language) => language switch
    {
        AtcPhraseologyLanguage.Chinese => "中文",
        AtcPhraseologyLanguage.English => "English",
        _ => language.ToString()
    };
}

public sealed class StationLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is AtcStation station ? AtcLabels.Station(station) : value?.ToString() ?? string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class FlightPhaseLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is FlightPhase phase ? AtcLabels.Phase(phase) : value?.ToString() ?? string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}


public sealed class SessionEventTypeLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is AtcSessionEventType type ? AtcLabels.EventType(type) : value?.ToString() ?? string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public static class RoutePreviewLabels
{
    public static string Kind(FormalRouteSegmentKind kind) => kind switch
    {
        FormalRouteSegmentKind.AirportDeparture => "机场离场链",
        FormalRouteSegmentKind.Enroute => "区调航段",
        FormalRouteSegmentKind.AirportArrival => "机场进场链",
        _ => "未知"
    };
}

public sealed class RouteSegmentKindLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is FormalRouteSegmentKind kind ? RoutePreviewLabels.Kind(kind) : value?.ToString() ?? string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class BooleanLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? "是" : value is false ? "否" : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class JoinedLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is IEnumerable<string> items ? string.Join("、", items) : value?.ToString() ?? string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
