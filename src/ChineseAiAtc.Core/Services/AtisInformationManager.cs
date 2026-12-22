using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R14.02/R14.03 offline ATIS edition manager for one airport.
///
/// Code rule: editions are numbered by a monotonic sequence starting at 1;
/// the information code is the sequence mapped onto A-Z cyclically
/// (1=A, ..., 26=Z, 27=A, ...). The sequence never skips, so a reused
/// letter is always distinguishable and every change is traceable through
/// <see cref="History"/>. A new edition is issued only when the effective
/// content changes (or a previous edition has expired and valid content is
/// sampled again); resampling identical content keeps the same code.
/// Expired or not-yet-valid snapshots are rejected and never enter the
/// broadcastable state. Missing, conflicting or unverified fields are
/// rendered explicitly as unavailable/unknown in both languages.
///
/// This class is standalone: it does not touch sessions, stations, COM,
/// clearances or flight phase, and it never fetches weather or broadcasts.
/// </summary>
public sealed class AtisInformationManager
{
    private static readonly string[] CodeWords =
    [
        "Alfa", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf",
        "Hotel", "India", "Juliett", "Kilo", "Lima", "Mike", "November",
        "Oscar", "Papa", "Quebec", "Romeo", "Sierra", "Tango", "Uniform",
        "Victor", "Whiskey", "Xray", "Yankee", "Zulu"
    ];

    private readonly object _gate = new();
    private readonly Func<DateTimeOffset> _clock;
    private readonly List<AtisEdition> _history = [];
    private string? _airportId;

    public AtisInformationManager(Func<DateTimeOffset>? clock = null) =>
        _clock = clock ?? (() => DateTimeOffset.UtcNow);

    public AtisEdition? Current
    {
        get { lock (_gate) return _history.Count == 0 ? null : _history[^1]; }
    }

    public IReadOnlyList<AtisEdition> History
    {
        get { lock (_gate) return _history.ToArray(); }
    }

    /// <summary>The latest edition only while it is inside its validity window.</summary>
    public AtisEdition? GetBroadcastable(DateTimeOffset? now = null)
    {
        var at = now ?? _clock();
        var current = Current;
        return current is not null && current.IsValidAt(at) ? current : null;
    }

    public AtisSampleResult Sample(AtisSnapshot? snapshot, DateTimeOffset? now = null)
    {
        var at = now ?? _clock();
        lock (_gate)
        {
            var issues = new List<AtisIssue>();
            AtisSampleResult Reject(string code, string message)
            {
                issues.Add(new AtisIssue(code, message));
                return new AtisSampleResult(AtisSampleOutcome.Rejected, null, issues.AsReadOnly());
            }

            if (snapshot is null)
                return Reject("SNAPSHOT_REQUIRED", "缺少 ATIS 输入快照。");
            if (string.IsNullOrWhiteSpace(snapshot.AirportId)
                || string.IsNullOrWhiteSpace(snapshot.AirportNameZh)
                || string.IsNullOrWhiteSpace(snapshot.AirportNameEn))
                return Reject("AIRPORT_REQUIRED", "机场标识与中英文名称必须由调用方提供，不编造。");
            if (snapshot.ValidUntil <= snapshot.ValidFrom)
                return Reject("VALIDITY_WINDOW_INVALID", "有效期结束时间必须晚于开始时间。");
            if (snapshot.ObservedAt > snapshot.ValidUntil)
                return Reject("OBSERVED_AFTER_VALIDITY", "观测时间晚于有效期结束，输入自相矛盾。");
            if (snapshot.ObservedAt > at.AddMinutes(2))
                return Reject("OBSERVED_IN_FUTURE", "观测时间在未来，不能进入有效播报状态。");
            if (at >= snapshot.ValidUntil)
                return Reject("SNAPSHOT_EXPIRED",
                    "快照已过期，过期内容不能自动进入有效播报状态，未换版。");
            if (at < snapshot.ValidFrom)
                return Reject("SNAPSHOT_NOT_YET_VALID",
                    "快照尚未生效，不能提前进入有效播报状态，未换版。");
            if (_airportId is not null
                && !string.Equals(_airportId, snapshot.AirportId.Trim(), StringComparison.Ordinal))
                return Reject("AIRPORT_MISMATCH",
                    $"本管理器只管理机场 {_airportId}，拒绝混入 {snapshot.AirportId} 的采样。");

            var content = Normalize(snapshot, issues);
            var hash = ComputeHash(content);

            var current = _history.Count == 0 ? null : _history[^1];
            if (current is not null
                && string.Equals(current.ContentHash, hash, StringComparison.Ordinal)
                && current.IsValidAt(at))
            {
                if (current.ValidFrom != snapshot.ValidFrom || current.ValidUntil != snapshot.ValidUntil)
                    issues.Add(new AtisIssue("VALIDITY_NOT_EXTENDED",
                        "内容未变化，不换情报代码；有效期保持原版次，不静默延长。"));
                return new AtisSampleResult(
                    AtisSampleOutcome.Unchanged, current, issues.AsReadOnly());
            }

            if (current is not null
                && string.Equals(current.ContentHash, hash, StringComparison.Ordinal)
                && !current.IsValidAt(at))
            {
                issues.Add(new AtisIssue("REISSUED_AFTER_EXPIRY",
                    "内容与上一版相同，但上一版已不在有效期内，按新版次重新发布并推进情报代码。"));
            }

            var sequence = (_history.Count == 0 ? 0 : _history[^1].Sequence) + 1;
            var codeIndex = (int)((sequence - 1) % 26);
            var edition = new AtisEdition
            {
                Sequence = sequence,
                Code = (char)('A' + codeIndex),
                CodeWord = CodeWords[codeIndex],
                AirportId = snapshot.AirportId.Trim(),
                IssuedAt = at,
                ValidFrom = snapshot.ValidFrom,
                ValidUntil = snapshot.ValidUntil,
                ContentHash = hash,
                TextZh = RenderZh(snapshot, content, sequence, (char)('A' + codeIndex)),
                TextEn = RenderEn(snapshot, content, sequence, CodeWords[codeIndex]),
                Issues = issues.AsReadOnly()
            };
            _airportId ??= edition.AirportId;
            _history.Add(edition);
            return new AtisSampleResult(
                AtisSampleOutcome.IssuedNewEdition, edition, issues.AsReadOnly());
        }
    }

    // ---- Normalization: effective content only, explicit unavailable ----

    private sealed record Content(
        string AirportId, string NameZh, string NameEn,
        string? ArrivalRunway, string? DepartureRunway,
        int? WindDirection, int? WindSpeedKnots, int? GustKnots,
        int? VisibilityMeters,
        string? PhenomenaZh, string? PhenomenaEn,
        string? CloudZh, string? CloudEn,
        int? TemperatureC, int? DewPointC, int? QnhHpa,
        string? NotesZh, string? NotesEn);

    private static Content Normalize(AtisSnapshot snapshot, List<AtisIssue> issues)
    {
        var weather = snapshot.Weather;
        if (weather is null)
            issues.Add(new AtisIssue("WEATHER_MISSING", "未提供气象快照，气象字段全部标为暂无数据。"));

        var windDirection = ValidInt(weather?.WindDirectionDegrees, 0, 359,
            "WIND_DIRECTION_INVALID", "风向", issues);
        if (weather is not null && weather.WindDirectionDegrees is null)
            issues.Add(new AtisIssue("WIND_DIRECTION_MISSING", "风向缺测，标为暂无数据。"));

        var windSpeed = ConvertDual(
            weather?.WindSpeedKnots, weather?.WindSpeedMetersPerSecond,
            ms => ms * 1.943844, tolerance: 1.0, minimum: 0, maximum: 300,
            "WIND_SPEED", "风速", issues);
        var gust = ConvertDual(
            weather?.GustKnots, weather?.GustMetersPerSecond,
            ms => ms * 1.943844, tolerance: 1.0, minimum: 0, maximum: 300,
            "GUST", "阵风", issues);
        if (gust is not null && windSpeed is not null && gust < windSpeed)
        {
            issues.Add(new AtisIssue("GUST_BELOW_WIND_SPEED",
                "阵风小于平均风速，数据矛盾，阵风标为不可用。"));
            gust = null;
        }

        var visibility = ConvertDual(
            weather?.VisibilityMeters, weather?.VisibilityStatuteMiles,
            sm => sm * 1609.344, tolerance: 100, minimum: 0, maximum: 100_000,
            "VISIBILITY", "能见度", issues);

        var temperature = ValidInt(weather?.TemperatureCelsius, -80, 60,
            "TEMPERATURE_INVALID", "温度", issues);
        var dewPoint = ValidInt(weather?.DewPointCelsius, -80, 60,
            "DEW_POINT_INVALID", "露点", issues);
        if (temperature is not null && dewPoint is not null && dewPoint > temperature + 1)
        {
            issues.Add(new AtisIssue("DEW_POINT_ABOVE_TEMPERATURE",
                "露点高于温度，数据矛盾，露点标为不可用。"));
            dewPoint = null;
        }

        var qnh = ConvertDual(
            weather?.QnhHectopascals, weather?.QnhInchesOfMercury,
            inHg => inHg * 33.8639, tolerance: 1.0, minimum: 800, maximum: 1100,
            "QNH", "修正海压", issues);

        return new Content(
            snapshot.AirportId.Trim(),
            Collapse(snapshot.AirportNameZh), Collapse(snapshot.AirportNameEn),
            NormalizeRunway(snapshot.Runways?.ArrivalRunway, snapshot.Runways,
                "ARRIVAL_RUNWAY", "进场跑道", issues),
            NormalizeRunway(snapshot.Runways?.DepartureRunway, snapshot.Runways,
                "DEPARTURE_RUNWAY", "离场跑道", issues),
            windDirection, windSpeed, gust, visibility,
            TextOrIssue(weather?.WeatherPhenomenaZh, weather?.WeatherPhenomenaEn,
                "WEATHER_PHENOMENA", "天气现象", issues, chinese: true),
            TextOrIssue(weather?.WeatherPhenomenaEn, weather?.WeatherPhenomenaZh,
                "WEATHER_PHENOMENA", "天气现象", issues, chinese: false),
            TextOrIssue(weather?.CloudDescriptionZh, weather?.CloudDescriptionEn,
                "CLOUD", "云况", issues, chinese: true),
            TextOrIssue(weather?.CloudDescriptionEn, weather?.CloudDescriptionZh,
                "CLOUD", "云况", issues, chinese: false),
            temperature, dewPoint, qnh,
            TextOrIssue(snapshot.OperationalNotesZh, snapshot.OperationalNotesEn,
                "OPERATIONAL_NOTES", "运行提示", issues, chinese: true, optional: true),
            TextOrIssue(snapshot.OperationalNotesEn, snapshot.OperationalNotesZh,
                "OPERATIONAL_NOTES", "运行提示", issues, chinese: false, optional: true));
    }

    private static int? ValidInt(
        int? value, int minimum, int maximum, string code, string label, List<AtisIssue> issues)
    {
        if (value is null)
            return null;
        if (value < minimum || value > maximum)
        {
            issues.Add(new AtisIssue(code,
                $"{label}值 {value} 超出可识别范围 {minimum}..{maximum}，标为不可用，不编造。"));
            return null;
        }
        return value;
    }

    /// <summary>
    /// Canonical-unit conversion with dual-unit conflict detection. The
    /// first value is already canonical; the second is converted with
    /// <paramref name="convert"/>. Both present but disagreeing beyond
    /// tolerance is a unit conflict: the field becomes unavailable.
    /// </summary>
    private static int? ConvertDual(
        double? canonical, double? alternate, Func<double, double> convert,
        double tolerance, double minimum, double maximum,
        string codePrefix, string label, List<AtisIssue> issues)
    {
        double? FromAlternate() =>
            alternate is null ? null : convert(alternate.Value);

        var a = canonical;
        var b = FromAlternate();
        foreach (var (value, _) in new[] { (a, 0), (b, 1) })
        {
            if (value is not null && (double.IsNaN(value.Value) || double.IsInfinity(value.Value)))
            {
                issues.Add(new AtisIssue(codePrefix + "_INVALID",
                    $"{label}不是有限数值，标为不可用。"));
                return null;
            }
        }
        if (a is not null && b is not null && Math.Abs(a.Value - b.Value) > tolerance)
        {
            issues.Add(new AtisIssue(codePrefix + "_UNIT_CONFLICT",
                $"{label}两种单位换算后不一致（{a.Value:0.#} 与 {b.Value:0.#}），单位冲突，标为不可用，不静默择一。"));
            return null;
        }

        var chosen = a ?? b;
        if (chosen is null)
            return null;
        if (chosen < minimum || chosen > maximum)
        {
            issues.Add(new AtisIssue(codePrefix + "_INVALID",
                $"{label}值 {chosen.Value:0.#} 超出可识别范围 {minimum}..{maximum}，标为不可用，不编造。"));
            return null;
        }
        return (int)Math.Round(chosen.Value, MidpointRounding.AwayFromZero);
    }

    private static string? NormalizeRunway(
        string? runway, AtisRunwayInfo? info, string codePrefix, string label,
        List<AtisIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(runway))
        {
            issues.Add(new AtisIssue(codePrefix + "_MISSING",
                $"{label}未提供，标为未知，不编造。"));
            return null;
        }

        var normalized = runway.Trim().ToUpperInvariant();
        var match = Regex.Match(normalized, @"^(\d{1,2})([LRC])?$");
        if (!match.Success
            || !int.TryParse(match.Groups[1].Value, out var number)
            || number is < 1 or > 36)
        {
            issues.Add(new AtisIssue(codePrefix + "_INVALID",
                $"{label} '{runway}' 格式无效，标为未知。"));
            return null;
        }
        normalized = $"{number:D2}{match.Groups[2].Value}";

        var known = info?.KnownRunways?
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => NormalizeKnown(r))
            .Where(r => r is not null)
            .Cast<string>()
            .ToHashSet(StringComparer.Ordinal);
        if (known is null || known.Count == 0)
        {
            issues.Add(new AtisIssue(codePrefix + "_UNVERIFIED",
                $"{label} {normalized} 未提供已知跑道清单核验，标为未知（未核实），不播报为确定跑道。"));
            return null;
        }
        if (!known.Contains(normalized))
        {
            issues.Add(new AtisIssue(codePrefix + "_UNKNOWN",
                $"{label} {normalized} 不在已知跑道清单中，属未知跑道，标为未知，不编造。"));
            return null;
        }
        return normalized;

        static string? NormalizeKnown(string value)
        {
            var m = Regex.Match(value.Trim().ToUpperInvariant(), @"^(\d{1,2})([LRC])?$");
            return m.Success && int.TryParse(m.Groups[1].Value, out var n) && n is >= 1 and <= 36
                ? $"{n:D2}{m.Groups[2].Value}"
                : null;
        }
    }

    private static string? TextOrIssue(
        string? value, string? counterpart, string codePrefix, string label,
        List<AtisIssue> issues, bool chinese, bool optional = false)
    {
        var text = string.IsNullOrWhiteSpace(value) ? null : Collapse(value);
        if (text is not null)
            return text;
        if (!optional || !string.IsNullOrWhiteSpace(counterpart))
            issues.Add(new AtisIssue(
                codePrefix + (chinese ? "_ZH_MISSING" : "_EN_MISSING"),
                $"{label}{(chinese ? "中文" : "英文")}文本缺失，该语言标为暂无数据，不用另一语言冒充。"));
        return null;
    }

    private static string Collapse(string value) =>
        Regex.Replace(value.Trim(), @"\s+", " ");

    private static string ComputeHash(Content c)
    {
        var fields = new string?[]
        {
            c.AirportId,
            c.NameZh,
            c.NameEn,
            c.ArrivalRunway,
            c.DepartureRunway,
            c.WindDirection?.ToString(CultureInfo.InvariantCulture),
            c.WindSpeedKnots?.ToString(CultureInfo.InvariantCulture),
            c.GustKnots?.ToString(CultureInfo.InvariantCulture),
            c.VisibilityMeters?.ToString(CultureInfo.InvariantCulture),
            c.PhenomenaZh,
            c.PhenomenaEn,
            c.CloudZh,
            c.CloudEn,
            c.TemperatureC?.ToString(CultureInfo.InvariantCulture),
            c.DewPointC?.ToString(CultureInfo.InvariantCulture),
            c.QnhHpa?.ToString(CultureInfo.InvariantCulture),
            c.NotesZh,
            c.NotesEn
        };
        // Length-prefixed fields with an explicit null marker keep delimiters
        // inside caller text from colliding with field boundaries or a literal "-".
        var canonical = string.Join("|", fields.Select(Field));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static string Field(string? value) =>
        value is null ? "N" : $"V{value.Length}:{value}";

    // ---- Project-authored simulation templates, same edition both languages ----

    private static string RenderZh(AtisSnapshot s, Content c, long sequence, char code)
    {
        var wind = c.WindDirection is null && c.WindSpeedKnots is null
            ? "风暂无数据"
            : $"风{(c.WindDirection is null ? "向暂无数据" : $"{c.WindDirection:D3}度")}" +
              $"{(c.WindSpeedKnots is null ? "，风速暂无数据" : $"，{c.WindSpeedKnots}节")}" +
              $"{(c.GustKnots is null ? string.Empty : $"，阵风{c.GustKnots}节")}";
        var parts = new List<string>
        {
            $"模拟通播，{c.NameZh}，情报代码{code}，第{sequence}版",
            $"有效期{Time(s.ValidFrom)}至{Time(s.ValidUntil)}世界时",
            $"进场跑道{c.ArrivalRunway ?? "未知（未核实）"}",
            $"离场跑道{c.DepartureRunway ?? "未知（未核实）"}",
            wind,
            c.VisibilityMeters is null ? "能见度暂无数据" : $"能见度{c.VisibilityMeters}米",
            c.PhenomenaZh is null ? "天气现象暂无数据" : $"天气{c.PhenomenaZh}",
            c.CloudZh is null ? "云况暂无数据" : $"云{c.CloudZh}",
            c.TemperatureC is null ? "温度暂无数据" : $"温度{c.TemperatureC}摄氏度",
            c.DewPointC is null ? "露点暂无数据" : $"露点{c.DewPointC}摄氏度",
            c.QnhHpa is null ? "修正海压暂无数据" : $"修正海压{c.QnhHpa}百帕"
        };
        if (c.NotesZh is not null)
            parts.Add(c.NotesZh);
        parts.Add("以上为模拟信息，请以管制指令为准");
        return string.Join("。", parts) + "。";
    }

    private static string RenderEn(AtisSnapshot s, Content c, long sequence, string codeWord)
    {
        var wind = c.WindDirection is null && c.WindSpeedKnots is null
            ? "wind unavailable"
            : $"wind {(c.WindDirection is null ? "direction unavailable" : $"{c.WindDirection:D3} degrees")}" +
              $"{(c.WindSpeedKnots is null ? ", speed unavailable" : $" at {c.WindSpeedKnots} knots")}" +
              $"{(c.GustKnots is null ? string.Empty : $", gusting {c.GustKnots} knots")}";
        var parts = new List<string>
        {
            $"Simulated information, {c.NameEn}, information {codeWord}, edition {sequence}",
            $"valid {Time(s.ValidFrom)} to {Time(s.ValidUntil)} UTC",
            $"arrival runway {c.ArrivalRunway ?? "unknown (not verified)"}",
            $"departure runway {c.DepartureRunway ?? "unknown (not verified)"}",
            wind,
            c.VisibilityMeters is null ? "visibility unavailable" : $"visibility {c.VisibilityMeters} metres",
            c.PhenomenaEn is null ? "weather phenomena unavailable" : $"weather {c.PhenomenaEn}",
            c.CloudEn is null ? "cloud unavailable" : $"cloud {c.CloudEn}",
            c.TemperatureC is null ? "temperature unavailable" : $"temperature {c.TemperatureC} degrees Celsius",
            c.DewPointC is null ? "dew point unavailable" : $"dew point {c.DewPointC} degrees Celsius",
            c.QnhHpa is null ? "QNH unavailable" : $"QNH {c.QnhHpa} hectopascals"
        };
        if (c.NotesEn is not null)
            parts.Add(c.NotesEn);
        parts.Add("This is simulated information; follow ATC instructions");
        return string.Join(". ", parts) + ".";
    }

    private static string Time(DateTimeOffset value) =>
        value.UtcDateTime.ToString("HH:mm", CultureInfo.InvariantCulture);
}
