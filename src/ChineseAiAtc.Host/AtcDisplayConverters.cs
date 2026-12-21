using System.Globalization;
using System.Windows.Data;
using ChineseAiAtc.Core.Models;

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
