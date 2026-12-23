using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class WeatherWindow : Window
{
    private readonly HostWeatherWorkspace _workspace = new();
    private readonly LiveAirportBridgeSupervisor? _supervisor;
    private readonly DispatcherTimer _refreshTimer;

    public WeatherWindow(LiveAirportBridgeSupervisor? supervisor)
    {
        InitializeComponent();
        _supervisor = supervisor;
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _refreshTimer.Tick += (_, _) => Refresh();
        Closed += (_, _) => _refreshTimer.Stop();
        _refreshTimer.Start();
        Refresh();
    }

    private void Refresh()
    {
        var now = DateTimeOffset.UtcNow;
        try
        {
            var snapshot = _workspace.Build(
                _supervisor?.LatestWeather,
                _supervisor?.LatestMetar,
                now);
            SourceStatusText.Text =
                $"数据源：{snapshot.Source}。" +
                (_supervisor is null
                    ? "当前未连接 Bridge，因此只能显示不可用状态。"
                    : "读取 Bridge 最新接收的采样；连接或采样变化会自动反映。");
            LocalTextBox.Text = FormatObservation(snapshot.LocalAmbient, isAirport: false, now);
            AirportTextBox.Text = FormatObservation(snapshot.AirportObservation, isAirport: true, now);
            QnhNoticeText.Text = snapshot.QnhNotice;
            RunwayNoticeText.Text = snapshot.RunwayNotice;
            RefreshStatusText.Text = "只读刷新中；缺失、过期、异地或未验证的观测不会作为可用数据展示。";
        }
        catch (Exception error) when (error is ObjectDisposedException or InvalidOperationException)
        {
            SourceStatusText.Text = "Bridge 已关闭或天气采样不可用。";
            LocalTextBox.Text = FormatObservation(
                _workspace.Build(null, null, now).LocalAmbient, isAirport: false, now);
            AirportTextBox.Text = FormatObservation(
                _workspace.Build(null, null, now).AirportObservation, isAirport: true, now);
            var snapshot = _workspace.Build(null, null, now);
            QnhNoticeText.Text = snapshot.QnhNotice;
            RunwayNoticeText.Text = snapshot.RunwayNotice;
            RefreshStatusText.Text = "读取刷新失败；未使用任何替代气象数据。";
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private static string FormatObservation(
        StructuredWeatherObservation observation, bool isAirport, DateTimeOffset now)
    {
        var text = new StringBuilder();
        Append(text, "状态", HostWeatherWorkspace.StatusText(observation.Status));
        Append(text, "类型", observation.Kind switch
        {
            WeatherObservationKind.LocalAmbient => "本机环境采样",
            WeatherObservationKind.InstrumentSetting => "仪表设定",
            WeatherObservationKind.AirportObservation => "机场观测",
            _ => "未知"
        });
        Append(text, "来源", string.IsNullOrWhiteSpace(observation.Source)
            ? "未标明" : observation.Source);
        if (!string.IsNullOrWhiteSpace(observation.AirportId))
            Append(text, "机场/站", observation.AirportId);
        var timeUnconfirmed = observation.Issues.Any(issue =>
            issue.Code is "OBSERVATION_TIME_UNRESOLVED" or "OBSERVATION_TIME_UNVERIFIED");
        if (timeUnconfirmed)
        {
            Append(text, "观测时间（UTC）", "未确认");
            Append(text, "距现在", "无法计算");
        }
        else
        {
            Append(text, "观测时间（UTC）",
                observation.ObservedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            var age = now - observation.ObservedAt;
            Append(text, "距现在", FormatAge(age));
        }
        if (observation.Kind == WeatherObservationKind.LocalAmbient)
        {
            Append(text, "采样位置", FormatPosition(
                observation.SampleLatitude, observation.SampleLongitude));
            Append(text, "采样范围", observation.SampleScope ?? "未标明");
        }

        if (isAirport)
        {
            if (observation.QnhHectopascals is { } qnh && observation.IsUsableForAtis)
                Append(text, "QNH", $"{qnh.ToString("0.##", CultureInfo.InvariantCulture)} hPa");
            else
                Append(text, "QNH", observation.Status switch
                {
                    WeatherObservationStatus.Expired => "观测已过期，不显示为可用QNH",
                    WeatherObservationStatus.RemoteLocation => "异地观测，不用于目标机场",
                    WeatherObservationStatus.Unverified => "观测未验证，不显示QNH",
                    _ => "缺少机场观测QNH"
                });
        }
        else
        {
            Append(text, "本机环境气压", FormatHpa(observation.AmbientPressureHectopascals));
            Append(text, "气压表设定", FormatHpa(observation.BarometerSettingHectopascals));
            Append(text, "气压表标准", observation.BarometerStandard switch
            {
                true => "是",
                false => "否",
                null => "未标明"
            });
            Append(text, "机场QNH", "本机采样不提供机场QNH");
        }

        Append(text, "风", FormatWind(observation));
        Append(text, "能见度", observation.VisibilityMeters is { } visibility
            ? $"{visibility.ToString("0", CultureInfo.InvariantCulture)} m"
            : "缺测");
        Append(text, "温度", observation.TemperatureCelsius is { } temperature
            ? $"{temperature.ToString(CultureInfo.InvariantCulture)} °C"
            : "缺测");
        Append(text, "露点", observation.DewPointCelsius is { } dewPoint
            ? $"{dewPoint.ToString(CultureInfo.InvariantCulture)} °C"
            : "缺测");
        Append(text, "云况", observation.CloudLayers.Count == 0
            ? "缺测"
            : string.Join("；", observation.CloudLayers.Select(FormatCloud)));
        Append(text, "天气现象", observation.PresentWeatherCodes.Count == 0
            ? "无/缺测"
            : string.Join(" ", observation.PresentWeatherCodes));
        Append(text, "降水率", observation.PrecipitationRateMillimeters is { } rate
            ? $"{rate.ToString("0.##", CultureInfo.InvariantCulture)} mm/h"
            : "缺测");

        if (observation.Issues.Count > 0)
        {
            text.AppendLine();
            text.AppendLine("问题/限制：");
            foreach (var issue in observation.Issues)
                text.AppendLine($"- {issue.Code}：{issue.Message}");
        }

        return text.ToString().TrimEnd();
    }

    private static void Append(StringBuilder text, string label, string value) =>
        text.AppendLine($"{label}：{value}");

    private static string FormatAge(TimeSpan age)
    {
        if (age < TimeSpan.Zero)
            return "时间在未来/未验证";
        if (age.TotalMinutes < 1)
            return $"{Math.Max(0, (int)age.TotalSeconds)} 秒前";
        if (age.TotalHours < 1)
            return $"{(int)age.TotalMinutes} 分钟前";
        return $"{(int)age.TotalHours} 小时 {age.Minutes} 分钟前";
    }

    private static string FormatHpa(double? value) =>
        value is { } hpa
            ? $"{hpa.ToString("0.##", CultureInfo.InvariantCulture)} hPa"
            : "缺测";

    private static string FormatPosition(double? latitude, double? longitude) =>
        latitude is { } lat && longitude is { } lon
            ? $"{lat.ToString("0.#####", CultureInfo.InvariantCulture)}, " +
              lon.ToString("0.#####", CultureInfo.InvariantCulture)
            : "未提供";

    private static string FormatWind(StructuredWeatherObservation observation)
    {
        if (observation.WindSpeedKnots is not { } speed)
            return "缺测";
        var direction = observation.WindDirectionDegreesTrue is { } degrees
            ? $"{degrees.ToString("000", CultureInfo.InvariantCulture)}°"
            : "风向未报";
        var gust = observation.GustKnots is { } gustValue
            ? $"，阵风 {gustValue.ToString("0.#", CultureInfo.InvariantCulture)} kt"
            : string.Empty;
        return $"{direction} {speed.ToString("0.#", CultureInfo.InvariantCulture)} kt{gust}";
    }

    private static string FormatCloud(WeatherCloudLayer layer)
    {
        var height = layer.HeightUnknown || layer.BaseFeet is null
            ? "高度未报"
            : $"{layer.BaseFeet.Value.ToString(CultureInfo.InvariantCulture)} ft";
        var convective = string.IsNullOrWhiteSpace(layer.ConvectiveType)
            ? string.Empty
            : $" {layer.ConvectiveType}";
        return $"{layer.Amount} {height}{convective}";
    }
}
