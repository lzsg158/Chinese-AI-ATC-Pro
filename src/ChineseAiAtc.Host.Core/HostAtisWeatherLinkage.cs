using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// PC-11 auto-linkage: Bridge airport METAR observation -> ATIS edition.
/// Only usable (available/partially-missing), in-date airport observations
/// publish; expired/unverified/remote/unavailable never extend or invent an
/// edition. Revision advances only when content changes (manager rule).
/// </summary>
public sealed class HostAtisWeatherLinkage
{
    private readonly AtisInformationManager _atis;
    private readonly HostWeatherWorkspace _weather = new();
    public HostAtisWeatherLinkage(AtisInformationManager atis) =>
        _atis = atis ?? throw new ArgumentNullException(nameof(atis));

    public string Refresh(BridgeWeatherObservation? ambient,
        BridgeMetarObservation? metar, DateTimeOffset now)
    {
        var snap = _weather.Build(ambient, metar, now);
        var obs = snap.AirportObservation;
        if (!obs.IsUsableForAtis || string.IsNullOrWhiteSpace(obs.AirportId))
            return $"ATIS自动联动：机场观测{HostWeatherWorkspace.StatusText(obs.Status)}，未发布新版次，不沿用过期情报。";
        var validUntil = obs.ObservedAt.AddMinutes(60);
        if (validUntil <= now)
            return "ATIS自动联动：观测已过期，未发布新版次。";
        var result = _atis.Sample(new AtisSnapshot
        {
            AirportId = obs.AirportId,
            AirportNameZh = obs.AirportId,
            AirportNameEn = obs.AirportId,
            ObservedAt = obs.ObservedAt,
            ValidFrom = obs.ObservedAt,
            ValidUntil = validUntil,
            Weather = new AtisWeatherSnapshot
            {
                WindDirectionDegrees = obs.WindDirectionDegreesTrue,
                WindSpeedKnots = obs.WindSpeedKnots,
                GustKnots = obs.GustKnots,
                VisibilityMeters = obs.VisibilityMeters,
                TemperatureCelsius = obs.TemperatureCelsius,
                DewPointCelsius = obs.DewPointCelsius,
                QnhHectopascals = obs.QnhHectopascals
            }
        }, now);
        return result.Outcome switch
        {
            AtisSampleOutcome.IssuedNewEdition => $"ATIS自动联动：已发布新版次 {result.Edition?.Code}（{obs.AirportId}）。",
            AtisSampleOutcome.Unchanged => "ATIS自动联动：观测未变化，沿用现有版次。",
            _ => $"ATIS自动联动：观测被拒绝（{string.Join(",", result.Issues.Select(i => i.Code))}），未生成新版次。"
        };
    }
}
