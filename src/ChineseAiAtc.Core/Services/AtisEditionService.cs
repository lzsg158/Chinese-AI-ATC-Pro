using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 离场 ATIS 版次管理。移植自 StormATC AtisBroadcastBuilder / AtisBroadcastService（MIT）：
/// 每 30 分钟一个时段编号；运行要素（机场/频率/跑道/风/能见度/温度/修正海压）不变时沿用信息码，
/// 变化时按 A–Z 轮换；相同的模拟器快照不会触发重复合成。
/// </summary>
public sealed class AtisEditionService
{
    public const int EditionMinutes = 30;
    private const int EditionAlphabetSize = 26;

    private string? _airportIcao;
    private string? _lastSignature;
    private int _sequence = -1;
    private AtisBroadcastLoopEdition? _current;

    /// <summary>当前版次；尚未 Update 时为空。</summary>
    public AtisBroadcastLoopEdition? Current => _current;

    /// <summary>返回当前 UTC 时刻所属的 30 分钟时段编号。</summary>
    public static long GetEditionNumber(DateTimeOffset now) =>
        now.ToUniversalTime().UtcDateTime.Ticks
        / TimeSpan.TicksPerMinute
        / EditionMinutes;

    /// <summary>把能见度规整到观测报告常用的增量档位（50/100/1000 米，1 万米封顶）。</summary>
    public static int NormalizeVisibility(int meters)
    {
        int clamped = Math.Clamp(meters, 0, 100_000);
        if (clamped >= 10_000)
            return 10_000;

        int increment = clamped switch
        {
            >= 5_000 => 1_000,
            >= 800 => 100,
            _ => 50
        };

        return (int)Math.Round(
            clamped / (double)increment,
            MidpointRounding.AwayFromZero) * increment;
    }

    /// <summary>规整风向（有风时取整到 10 度）与能见度。</summary>
    public static AtisWeatherInput NormalizeWeather(AtisWeatherInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        int direction = input.WindDirectionDegrees;
        if (input.WindSpeedMetersPerSecond != 0)
        {
            direction = (int)Math.Round(
                direction / 10d,
                MidpointRounding.AwayFromZero) * 10 % 360;
        }

        return input with
        {
            WindDirectionDegrees = direction,
            VisibilityMeters = NormalizeVisibility(input.VisibilityMeters)
        };
    }

    /// <summary>
    /// 构造运行要素签名。不含信息码与观测时间：信息码由签名变化驱动，观测时间/报文时间不触发换码。
    /// </summary>
    public static string BuildOperationalSignature(
        string airportIcao,
        string airportName,
        double? frequencyMHz,
        AtisWeatherInput weather)
    {
        ArgumentNullException.ThrowIfNull(weather);
        AtisWeatherInput w = NormalizeWeather(weather);

        return string.Join(
            '|',
            (airportIcao ?? string.Empty).ToUpperInvariant(),
            airportName ?? string.Empty,
            frequencyMHz.HasValue
                ? frequencyMHz.Value.ToString("000.000", CultureInfo.InvariantCulture)
                : string.Empty,
            w.ActiveRunway ?? string.Empty,
            w.WindSpeedMetersPerSecond == 0
                ? string.Empty
                : w.WindDirectionDegrees.ToString(CultureInfo.InvariantCulture),
            w.WindSpeedMetersPerSecond.ToString(CultureInfo.InvariantCulture),
            w.VisibilityMeters.ToString(CultureInfo.InvariantCulture),
            w.TemperatureCelsius.ToString(CultureInfo.InvariantCulture),
            w.QnhHectopascals.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 用当前天气与机场数据更新 ATIS。相同运行要素返回 Changed=false 且不换信息码；
    /// 机场变化时信息码从 A 重新开始；运行要素变化时按 A–Z 轮换。
    /// </summary>
    public AtisBroadcastLoopUpdate Update(
        AtisWeatherInput weather,
        string airportIcao,
        string airportName,
        double? frequencyMHz,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(weather);
        string icao = (airportIcao ?? string.Empty).Trim().ToUpperInvariant();
        if (icao.Length == 0)
            throw new ArgumentException("机场 ICAO 不能为空。", nameof(airportIcao));

        AtisWeatherInput normalized = NormalizeWeather(weather);
        string signature = BuildOperationalSignature(icao, airportName, frequencyMHz, normalized);
        bool sameAirport = string.Equals(_airportIcao, icao, StringComparison.OrdinalIgnoreCase);

        if (sameAirport
            && _current is not null
            && string.Equals(_lastSignature, signature, StringComparison.Ordinal))
        {
            return new AtisBroadcastLoopUpdate
            {
                Edition = _current,
                Changed = false,
                PreviousInformationCode = _current.InformationCode
            };
        }

        int previousSequence = sameAirport ? _sequence : -1;
        _sequence = (previousSequence + 1) % EditionAlphabetSize;
        char letter = (char)('A' + _sequence);

        AtisTextResult text = AtisTextGenerator.Generate(normalized with { InformationLetter = letter });
        var edition = new AtisBroadcastLoopEdition
        {
            AirportIcao = icao,
            InformationLetter = letter,
            InformationCode = text.LetterWord,
            EditionNumber = GetEditionNumber(now),
            OperationalSignature = signature,
            FrequencyMHz = frequencyMHz,
            Text = text
        };

        string? previousCode = sameAirport ? _current?.InformationCode : null;
        _airportIcao = icao;
        _lastSignature = signature;
        _current = edition;

        return new AtisBroadcastLoopUpdate
        {
            Edition = edition,
            Changed = true,
            PreviousInformationCode = previousCode
        };
    }

    /// <summary>清空当前版次（例如换会话或换航班时调用）。</summary>
    public void Reset()
    {
        _airportIcao = null;
        _lastSignature = null;
        _sequence = -1;
        _current = null;
    }
}
