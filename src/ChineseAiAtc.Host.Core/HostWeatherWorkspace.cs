using System.Diagnostics;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-local, read-only view of weather observations for MOD-29 / R14.05–R14.06.
/// It uses Core's existing evidence/freshness adapter and never derives a runway,
/// airport QNH from a local barometer setting, or a missing field.
/// </summary>
public sealed record HostWeatherSnapshot(
    StructuredWeatherObservation LocalAmbient,
    StructuredWeatherObservation AirportObservation,
    string Source,
    string QnhNotice,
    string RunwayNotice)
{
    public string LocalStatusText => HostWeatherWorkspace.StatusText(LocalAmbient.Status);
    public string AirportStatusText => HostWeatherWorkspace.StatusText(AirportObservation.Status);

    public bool HasUsableAirportQnh =>
        AirportObservation.IsUsableForAtis
        && AirportObservation.QnhHectopascals is not null;
}

public sealed class HostWeatherWorkspace
{
    public const string DefaultSource = "MSFS 2024 Bridge";
    public const string QnhNoticeText =
        "机场QNH只来自机场观测；本机环境气压和气压表设定不会当作机场QNH。";
    public const string RunwayNoticeText =
        "本面板不根据风、气压、能见度或天气报文推断或选择跑道。";

    /// <summary>
    /// Builds a read-only view from the latest Bridge ambient sample and parsed METAR.
    /// Timestamp resolution and freshness are delegated to Core; an unresolved report
    /// time is marked unverified and never treated as current.
    /// </summary>
    public HostWeatherSnapshot Build(
        BridgeWeatherObservation? ambient,
        BridgeMetarObservation? metar,
        DateTimeOffset now,
        SimulatorWeatherInputPolicy? policy = null,
        string source = DefaultSource)
    {
        policy ??= SimulatorWeatherInputPolicy.Default;
        var nowUtc = now.ToUniversalTime();

        // Bridge receipt age is part of the observation age; receipt was earlier than now.
        var ambientReceivedAt = nowUtc;
        if (ambient is not null)
        {
            var elapsed = Stopwatch.GetElapsedTime(ambient.ReceivedAtTimestamp);
            if (elapsed > TimeSpan.Zero)
                ambientReceivedAt = nowUtc - elapsed;
        }
        var local = SimulatorWeatherInputAdapter.FromBridgeAmbient(
            ambient, ambientReceivedAt, nowUtc, source, policy);

        StructuredWeatherObservation airport;
        if (metar is null)
        {
            airport = SimulatorWeatherInputAdapter.FromAirportMetar(
                null, nowUtc, nowUtc, source, null, policy);
        }
        else
        {
            var resolution = MetarReportTimestampResolver.Resolve(metar.Observation, nowUtc);
            if (resolution.Success && resolution.ObservationTimeUtc is { } observedAt)
            {
                airport = SimulatorWeatherInputAdapter.FromAirportMetar(
                    metar.Observation, observedAt, nowUtc, source,
                    metar.AirportIdent, policy);
            }
            else
            {
                // Do not guess a month/year or present an unresolved report time as current.
                var unresolved = SimulatorWeatherInputAdapter.FromAirportMetar(
                    metar.Observation, nowUtc, nowUtc, source,
                    metar.AirportIdent, policy);
                airport = unresolved with
                {
                    Status = WeatherObservationStatus.Unverified,
                    QnhHectopascals = null,
                    Issues = unresolved.Issues
                        .Append(new WeatherObservationIssue(
                            "OBSERVATION_TIME_UNRESOLVED",
                            "机场观测时间无法确认，QNH不用于展示或ATIS。"))
                        .ToList()
                };
            }
        }

        return new HostWeatherSnapshot(local, airport, source, QnhNoticeText, RunwayNoticeText);
    }

    public static string StatusText(WeatherObservationStatus status) => status switch
    {
        WeatherObservationStatus.Available => "可用",
        WeatherObservationStatus.PartiallyMissing => "部分缺测",
        WeatherObservationStatus.Expired => "已过期",
        WeatherObservationStatus.RemoteLocation => "异地数据",
        WeatherObservationStatus.Unavailable => "不可用",
        WeatherObservationStatus.Unverified => "未验证",
        _ => "未验证"
    };
}
