using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 第一阶段采用确定性规则识别常见中文/英文无线电意图和结构化报告字段。
/// AI/NLU 只能提供候选内容；冲突或越界字段会被标记为不可信，不会静默采信其中一个值。
/// </summary>
public sealed class AtcIntentParser
{
    private const string EnglishNumberWord =
        @"(?:zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred|thousand)";

    private const string NumberToken =
        @"(?:[0-9０-９]{1,3}(?:,[0-9０-９]{3})+|[0-9０-９]{1,6}|[零〇洞一幺二两三四五六七八九十百千万]{1,8}|"
        + EnglishNumberWord + @"(?:[ -]" + EnglishNumberWord + @"){0,5})";

    private static readonly Regex AltitudeRegex = new(
        @"(?:下降至(?:高度)?|下降到(?:高度)?|报告高度|保持高度|高度|海拔|REPORT\s+ALTITUDE|MAINTAIN(?:\s+ALTITUDE)?|ALTITUDE)\s*(?<value>" + NumberToken + @")\s*(?<unit>公尺|米|英尺|尺|feet|ft)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FlightLevelRegex = new(
        @"(?<![A-Z0-9])(?:FL|FLIGHT\s*LEVEL)\s*(?<value>\d{2,3})(?!\d)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ChineseFlightLevelRegex = new(
        @"飞行高度层\s*(?<value>" + NumberToken + @")",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SpeedRegex = new(
        @"(?:报告速度|地速|空速|速度|GROUND\s*SPEED|AIRSPEED|SPEED)\s*(?<value>" + NumberToken + @")\s*(?<unit>公里每小时|公里/小时|千米每小时|KM/H|KPH|节|KTS?|KNOTS?)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HeadingRegex = new(
        @"(?:报告磁航向|报告航向|磁航向|航向|REPORT(?:ING)?\s+HEADING|MAGNETIC\s+HEADING|HEADING)\s*(?<value>" + NumberToken + @")\s*(?:度|DEGREES?)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private const string RunwaySuffixPattern = @"左|右|中|LEFT|RIGHT|CENT(?:ER|RE)|L|R|C";

    private static readonly Regex RunwayRegex = new(
        @"(?:(?:跑道|RUNWAY)\s*(?<number>" + NumberToken + @")\s*(?<suffix>" + RunwaySuffixPattern + @")?\s*(?:号)?|(?<number2>" + NumberToken + @")\s*(?<suffix2>" + RunwaySuffixPattern + @")?\s*(?:号)?\s*跑道)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ChineseAirlineCallsignRegex = BuildChineseAirlineCallsignRegex();

    private static Regex BuildChineseAirlineCallsignRegex()
    {
        var names = AirlineCallsignCatalog.Entries
            .SelectMany(entry => new[]
            {
                entry.ChineseName,
                entry.ChineseShortName,
                entry.ChineseRadioCallsign
            })
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(name => name.Length)
            .Select(Regex.Escape)
            .ToArray();
        var pattern =
            @"(?<callsign>(?<airline>" + string.Join("|", names)
            + @")\s*(?:\d{3,4}[A-Z]?|[零洞幺一二三四五六七八九]{3,4}))(?![A-Z0-9])";
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
    }

    private static readonly Regex LatinCallsignRegex = new(
        @"\b(?<callsign>(?<prefix>[A-Z]{2,3})\s?\d{1,4}[A-Z]?)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex EnglishAirlineCallsignRegex = BuildEnglishAirlineCallsignRegex();

    private static Regex BuildEnglishAirlineCallsignRegex()
    {
        var names = AirlineCallsignCatalog.Entries
            .SelectMany(entry => entry.RadioAliases.Prepend(entry.RadioCallsign))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(name => Regex.Escape(name).Replace(@"\ ", @"\s+"))
            .OrderByDescending(name => name.Length)
            .ToArray();
        var pattern =
            @"\b(?<callsign>(?<airline>" + string.Join("|", names)
            + @")\s*(?:\d{1,4}[A-Z]?|(?:zero|one|two|three|four|five|six|seven|eight|nine)(?:[ -](?:zero|one|two|three|four|five|six|seven|eight|nine)){2,3}))\b";
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
    }

    private static readonly Regex RouteRegex = new(
        @"(?:航路|航线|经由|\bROUTE\b)\s*[:：]?\s*(?<value>.+?)(?=\s*[,;.]|\s*(?:报告高度|保持高度|高度|海拔|报告磁航向|报告航向|磁航向|航向|速度|空速|地速|跑道|申请|请求|首次联系|联系)|\s+\b(?:REPORT\s+ALTITUDE|MAINTAIN(?:\s+ALTITUDE)?|ALTITUDE|REPORT(?:ING)?\s+HEADING|MAGNETIC\s+HEADING|HEADING|SPEED|GROUND\s+SPEED|AIRSPEED|RUNWAY|REQUEST\s+(?:PUSHBACK|TAXI|TAKEOFF|TAKE-OFF|LANDING)|READY\s+FOR\s+(?:DEPARTURE|TAKEOFF|TAKE-OFF)|GO\s+AROUND|GO-AROUND|CHECKING\s+IN|CHECK\s+IN|INITIAL\s+CONTACT)\b|$)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ClearanceStationRegex = new(
        @"\b(?:DEL|DELIVERY|CLEARANCE(?:\s+DELIVERY)?)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex GroundStationRegex = new(
        @"\b(?:GND|GROUND)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ApronStationRegex = new(
        @"\bAPRON\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TowerStationRegex = new(
        @"\b(?:TWR|TOWER)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DepartureStationRegex = new(
        @"\b(?:DEP|DEPARTURE)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ApproachStationRegex = new(
        @"\b(?:APP|APPROACH)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CenterStationRegex = new(
        @"\b(?:ACC|CENTER|CENTRE)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public AtcRequest Parse(string text, AircraftSnapshot? aircraft = null)
    {
        var raw = text ?? string.Empty;
        var normalized = Normalize(raw);
        var untrustedFields = new List<AtcParsedField>();

        var station = DetectStation(normalized);
        var intent = DetectIntent(normalized, out var confidence, out var intentUntrusted);
        if (intentUntrusted)
            untrustedFields.Add(AtcParsedField.Intent);

        var messageCallsign = FindCallsign(normalized, out var callsignUntrusted, out var reportedAirline);
        if (callsignUntrusted)
            untrustedFields.Add(AtcParsedField.Callsign);

        var callsign = messageCallsign;
        if (callsign is null && !callsignUntrusted)
        {
            var fallback = aircraft?.Callsign?.Trim();
            callsign = string.IsNullOrWhiteSpace(fallback) || fallback == "未知呼号"
                ? "未知呼号"
                : fallback;
        }

        var altitude = ParseAltitudeFeet(normalized, out var altitudeUntrusted);
        if (altitudeUntrusted)
            untrustedFields.Add(AtcParsedField.Altitude);

        var speed = ParseSpeedKnots(normalized, out var speedUntrusted);
        if (speedUntrusted)
            untrustedFields.Add(AtcParsedField.Speed);

        var heading = ParseUniqueNumber(HeadingRegex, normalized, 0, 359, out var headingUntrusted);
        if (headingUntrusted)
            untrustedFields.Add(AtcParsedField.Heading);

        var runway = ParseRunway(normalized, out var runwayUntrusted);
        if (runwayUntrusted)
            untrustedFields.Add(AtcParsedField.Runway);

        var route = ParseRoute(normalized, out var routeUntrusted);
        if (routeUntrusted)
            untrustedFields.Add(AtcParsedField.Route);

        return new AtcRequest
        {
            RawText = raw,
            Callsign = callsign ?? "未知呼号",
            ReportedAirline = reportedAirline,
            Station = station,
            Intent = intent,
            ReportedAltitudeFeet = altitude,
            ReportedSpeedKnots = speed,
            ReportedHeadingDegrees = heading,
            ReportedRunway = runway,
            ReportedRoute = route,
            UntrustedFields = untrustedFields.AsReadOnly(),
            Confidence = confidence
        };
    }

    private static string Normalize(string value) =>
        Regex.Replace(
            value.Trim()
                .Replace('，', ',')
                .Replace('。', '.')
                .Replace('；', ';')
                .Replace('：', ':'),
            @"\s+",
            " ");

    private static AtcStation DetectStation(string text)
    {
        if (text.Contains("放行", StringComparison.Ordinal) || ClearanceStationRegex.IsMatch(text))
            return AtcStation.ClearanceDelivery;
        if (text.Contains("机坪", StringComparison.Ordinal) || ApronStationRegex.IsMatch(text))
            return AtcStation.Apron;
        if (text.Contains("地面", StringComparison.Ordinal) || GroundStationRegex.IsMatch(text))
            return AtcStation.Ground;
        if (text.Contains("塔台", StringComparison.Ordinal) || TowerStationRegex.IsMatch(text))
            return AtcStation.Tower;
        if (text.Contains("离场", StringComparison.Ordinal) || DepartureStationRegex.IsMatch(text))
            return AtcStation.Departure;
        if (text.Contains("进近", StringComparison.Ordinal) || ApproachStationRegex.IsMatch(text))
            return AtcStation.Approach;
        if (text.Contains("区调", StringComparison.Ordinal)
            || text.Contains("区域管制", StringComparison.Ordinal)
            || CenterStationRegex.IsMatch(text))
            return AtcStation.Center;

        return AtcStation.Unknown;
    }

    private static AtcIntent DetectIntent(
        string text, out double confidence, out bool untrusted)
    {
        // Conflicting action requests are not silently resolved by priority:
        // they enter the untrusted/clarification path with Unknown intent.
        var actions = new List<(AtcIntent Intent, double Confidence)>();
        if (ContainsAny(text, "申请放行", "请求放行", "申请IFR放行", "请求IFR放行",
            "申请仪表飞行放行", "申请航路放行", "请求航路放行",
            "request ifr clearance", "request clearance", "ifr clearance request"))
        {
            if (ContainsAny(text, "不申请", "不请求", "取消放行", "不要放行", "no clearance", "cancel clearance",
                "not requesting", "do not request", "don't request"))
            {
                confidence = 0.10;
                untrusted = true;
                return AtcIntent.Unknown;
            }
            actions.Add((AtcIntent.RequestDepartureClearance, 0.96));
        }
        if (ContainsAny(text, "复飞", "go around", "go-around"))
            actions.Add((AtcIntent.GoAround, 0.98));
        if (ContainsAny(
            text,
            "推出开车", "申请推出", "请求推出", "推出", "开车",
            "request pushback", "request push back", "pushback request",
            "request engine start"))
            actions.Add((AtcIntent.RequestPushback, 0.95));
        if (ContainsAny(text, "申请滑行", "请求滑行", "滑行申请", "滑行请求", "request taxi", "taxi request", "request taxiing")
            || (text.Contains("滑行", StringComparison.Ordinal) && !text.Contains("滑行道", StringComparison.Ordinal)))
            actions.Add((AtcIntent.RequestTaxi, 0.93));
        if (ContainsAny(
            text,
            "申请着陆", "请求着陆", "申请落地", "请求落地", "着陆申请", "进近申请",
            "request landing", "request to land", "landing request"))
            actions.Add((AtcIntent.RequestLanding, 0.94));
        if (ContainsAny(
            text,
            "准备起飞", "准备好起飞", "起飞准备好", "ready for departure",
            "ready for takeoff", "ready for take-off"))
            actions.Add((AtcIntent.ReadyForDeparture, 0.94));
        if (ContainsAny(
            text,
            "申请起飞", "请求起飞", "可以起飞吗", "起飞许可",
            "request takeoff", "request take-off", "request to take off", "takeoff request"))
            actions.Add((AtcIntent.RequestTakeoff, 0.95));

        var distinctActions = actions
            .GroupBy(action => action.Intent)
            .Select(group => group.First())
            .ToArray();
        if (distinctActions.Length > 1)
        {
            untrusted = true;
            confidence = 0.30;
            return AtcIntent.Unknown;
        }
        untrusted = false;
        if (distinctActions.Length == 1)
            return Set(distinctActions[0].Intent, distinctActions[0].Confidence, out confidence);

        if (ContainsAny(text, "报告高度", "保持高度", "高度", "海拔", "report altitude", "altitude", "flight level"))
            return Set(AtcIntent.ReportAltitude, 0.88, out confidence);

        if (ContainsAny(text, "报告速度", "速度", "空速", "地速", "report speed", "speed", "airspeed", "ground speed"))
            return Set(AtcIntent.ReportSpeed, 0.88, out confidence);

        if (ContainsAny(
            text,
            "报告航向", "报告磁航向", "磁航向", "航向",
            "report heading", "reporting heading", "magnetic heading", "heading"))
            return Set(AtcIntent.ReportHeading, 0.88, out confidence);

        if (ContainsAny(
            text,
            "建立联系", "首次联系", "呼叫", "在频率上",
            "check in", "checking in", "check-in", "initial contact", "establish contact"))
            return Set(AtcIntent.CheckIn, 0.82, out confidence);

        confidence = 0.10;
        return AtcIntent.Unknown;
    }

    private static AtcIntent Set(AtcIntent intent, double value, out double confidence)
    {
        confidence = value;
        return intent;
    }

    private static bool ContainsAny(string text, params string[] phrases) =>
        phrases.Any(phrase => text.Contains(phrase, StringComparison.OrdinalIgnoreCase));

    private static string? FindCallsign(
        string text, out bool untrusted, out string? reportedAirline)
    {
        var candidates = new List<(string Callsign, string? Airline)>();

        foreach (Match match in ChineseAirlineCallsignRegex.Matches(text))
        {
            candidates.Add((
                NormalizeCallsign(match.Groups["callsign"].Value),
                AirlineCallsignCatalog.FindByChineseAlias(match.Groups["airline"].Value)?.ChineseName));
        }

        var englishMatches = EnglishAirlineCallsignRegex.Matches(text)
            .Cast<Match>()
            .ToArray();
        foreach (var match in englishMatches)
        {
            var airline = AirlineCallsignCatalog
                .FindByRadioCallsign(match.Groups["airline"].Value)?.ChineseName;
            candidates.Add((NormalizeCallsign(match.Groups["callsign"].Value), airline));
        }

        foreach (Match match in Regex.Matches(text, @"(?<![A-Z0-9])N[1-9][0-9]{0,4}[A-Z]{0,2}(?![A-Z0-9])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            if (match.Value.Length <= 6)
                candidates.Add((match.Value.ToUpperInvariant(), null));
        }

        foreach (Match match in LatinCallsignRegex.Matches(text))
        {
            if (englishMatches.Any(english => Overlaps(english, match)))
                continue;

            var prefix = match.Groups["prefix"].Value;
            var airline = prefix.Length == 3
                ? AirlineCallsignCatalog.FindByIcaoCode(prefix)?.ChineseName
                : null;
            candidates.Add((NormalizeCallsign(match.Groups["callsign"].Value), airline));
        }

        var distinct = candidates
            .Select(candidate => candidate.Callsign)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        untrusted = distinct.Length > 1;
        if (distinct.Length != 1)
        {
            reportedAirline = null;
            return null;
        }

        var airlines = candidates
            .Where(candidate => string.Equals(
                candidate.Callsign, distinct[0], StringComparison.OrdinalIgnoreCase))
            .Select(candidate => candidate.Airline)
            .Where(airline => airline is not null)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        reportedAirline = airlines.Length == 1 ? airlines[0] : null;
        return distinct[0];
    }

    private static bool Overlaps(Match first, Match second)
    {
        var firstEnd = first.Index + first.Length;
        var secondEnd = second.Index + second.Length;
        return first.Index < secondEnd && second.Index < firstEnd;
    }

    private static string NormalizeCallsign(string value)
    {
        var normalized = Regex.Replace(
            value.Trim(), @"\s+", " ").ToUpperInvariant();
        foreach (var (word, digit) in EnglishDigitWords)
        {
            normalized = Regex.Replace(
                normalized, $@"\b{word}\b", digit,
                RegexOptions.IgnoreCase);
        }
        var compact = normalized.Replace(" ", string.Empty, StringComparison.Ordinal);
        // Only a trailing spoken-digit run is a flight number; airline names
        // such as 四川 keep their characters.
        var start = compact.Length;
        while (start > 0 && compact[start - 1] > 127
            && TryGetChineseDigit(compact[start - 1], out _))
            start--;
        if (compact.Length - start is < 3 or > 4)
            return compact;
        var builder = new System.Text.StringBuilder(compact[..start]);
        foreach (var character in compact[start..])
        {
            TryGetChineseDigit(character, out var digit);
            builder.Append((char)('0' + digit));
        }
        return builder.ToString();
    }

    private static readonly (string Word, string Digit)[] EnglishDigitWords =
    [
        ("ZERO", "0"), ("ONE", "1"), ("TWO", "2"), ("THREE", "3"),
        ("FOUR", "4"), ("FIVE", "5"), ("SIX", "6"), ("SEVEN", "7"),
        ("EIGHT", "8"), ("NINE", "9")
    ];

    private static int? ParseUniqueNumber(
        Regex regex,
        string text,
        int minimum,
        int maximum,
        out bool untrusted)
    {
        var matches = regex.Matches(text);
        if (matches.Count == 0)
        {
            untrusted = false;
            return null;
        }

        var values = new List<int>();
        var hasInvalidValue = false;
        foreach (Match match in matches)
        {
            if (!TryParseSpokenNumber(match.Groups["value"].Value, out var value)
                || value < minimum
                || value > maximum)
            {
                hasInvalidValue = true;
                continue;
            }

            values.Add(value);
        }

        var distinct = values.Distinct().ToArray();
        untrusted = hasInvalidValue || distinct.Length > 1;
        if (untrusted || distinct.Length != 1)
            return null;

        return distinct[0];
    }

    private static int? ParseSpeedKnots(string text, out bool untrusted)
    {
        var matches = SpeedRegex.Matches(text);
        if (matches.Count == 0)
        {
            untrusted = false;
            return null;
        }
        var values = new List<int>();
        var hasInvalidValue = false;
        foreach (Match match in matches)
        {
            if (!TryParseSpokenNumber(match.Groups["value"].Value, out var value))
            {
                hasInvalidValue = true;
                continue;
            }
            var unit = match.Groups["unit"].Value.ToUpperInvariant();
            var knots = unit is "公里每小时" or "公里/小时" or "千米每小时"
                    or "KM/H" or "KPH"
                ? (int)Math.Round(value / 1.852)
                : value;
            if (knots is < 0 or > 999)
            {
                hasInvalidValue = true;
                continue;
            }
            values.Add(knots);
        }
        var distinct = values.Distinct().ToArray();
        untrusted = hasInvalidValue || distinct.Length > 1;
        return untrusted || distinct.Length != 1 ? null : distinct[0];
    }

    private static int? ParseAltitudeFeet(string text, out bool untrusted)
    {
        var values = new List<int>();
        var candidateCount = 0;
        var hasInvalidValue = false;

        foreach (Match match in AltitudeRegex.Matches(text))
        {
            candidateCount++;
            if (!TryParseSpokenNumber(match.Groups["value"].Value, out var value))
            {
                hasInvalidValue = true;
                continue;
            }

            var unit = match.Groups["unit"].Value.ToLowerInvariant();
            var feet = unit is "米" or "公尺"
                ? (int)Math.Round(value * 3.28084)
                : value;

            if (feet is < 0 or > 100000)
            {
                hasInvalidValue = true;
                continue;
            }

            values.Add(feet);
        }

        foreach (Match match in FlightLevelRegex.Matches(text))
        {
            candidateCount++;
            if (!int.TryParse(match.Groups["value"].Value, out var flightLevel)
                || flightLevel is < 0 or > 999)
            {
                hasInvalidValue = true;
                continue;
            }

            values.Add(flightLevel * 100);
        }

        foreach (Match match in ChineseFlightLevelRegex.Matches(text))
        {
            candidateCount++;
            if (!TryParseSpokenNumber(match.Groups["value"].Value, out var flightLevel)
                || flightLevel is < 0 or > 999)
            {
                hasInvalidValue = true;
                continue;
            }

            values.Add(flightLevel * 100);
        }

        if (candidateCount == 0)
        {
            untrusted = false;
            return null;
        }

        var distinct = values.Distinct().ToArray();
        untrusted = hasInvalidValue || distinct.Length > 1;
        if (untrusted || distinct.Length != 1)
            return null;

        return distinct[0];
    }

    private static string? ParseRunway(string text, out bool untrusted)
    {
        var matches = RunwayRegex.Matches(text);
        if (matches.Count == 0)
        {
            untrusted = false;
            return null;
        }

        var values = new List<string>();
        var hasInvalidValue = false;
        foreach (Match match in matches)
        {
            var rawNumber = match.Groups["number"].Success
                ? match.Groups["number"].Value
                : match.Groups["number2"].Value;
            var rawSuffix = match.Groups["suffix"].Success
                ? match.Groups["suffix"].Value
                : match.Groups["suffix2"].Value;

            if (!TryParseSpokenNumber(rawNumber, out var runwayNumber)
                || runwayNumber is < 1 or > 36)
            {
                hasInvalidValue = true;
                continue;
            }

            var suffix = rawSuffix.ToUpperInvariant() switch
            {
                "左" or "L" or "LEFT" => "L",
                "右" or "R" or "RIGHT" => "R",
                "中" or "C" or "CENTER" or "CENTRE" => "C",
                _ => string.Empty
            };

            values.Add($"{runwayNumber:00}{suffix}");
        }

        var distinct = values.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        untrusted = hasInvalidValue || distinct.Length > 1;
        if (untrusted || distinct.Length != 1)
            return null;

        return distinct[0];
    }

    private static string? ParseRoute(string text, out bool untrusted)
    {
        var matches = RouteRegex.Matches(text);
        var values = matches
            .Select(match => Regex.Replace(match.Groups["value"].Value.Trim(), @"\s+", " "))
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        untrusted = matches.Count > 0 && values.Length != 1 || values.Length > 1;
        return values.Length == 1 && !untrusted ? values[0] : null;
    }

    private static bool TryParseSpokenNumber(string value, out int result)
    {
        result = 0;
        var normalized = value.Replace(",", string.Empty, StringComparison.Ordinal)
            .Replace("，", string.Empty, StringComparison.Ordinal)
            .Trim();

        if (normalized.Length == 0)
            return false;

        if (normalized.Any(character => character is >= 'a' and <= 'z'
                or >= 'A' and <= 'Z'))
            return TryParseEnglishSpokenNumber(normalized, out result);

        var characters = normalized.Select(character =>
        {
            if (character is >= '０' and <= '９')
                return (char)('0' + character - '０');
            return character;
        }).ToArray();

        if (characters.All(character => TryGetChineseDigit(character, out _)))
        {
            long digits = 0;
            foreach (var character in characters)
            {
                TryGetChineseDigit(character, out var digit);
                digits = digits * 10 + digit;
                if (digits > int.MaxValue)
                    return false;
            }

            result = (int)digits;
            return true;
        }

        long total = 0;
        long section = 0;
        var current = 0;
        foreach (var character in characters)
        {
            if (TryGetChineseDigit(character, out var digit))
            {
                current = digit;
                continue;
            }

            switch (character)
            {
                case '十':
                    section += (current == 0 ? 1 : current) * 10L;
                    current = 0;
                    break;
                case '百':
                    section += (current == 0 ? 1 : current) * 100L;
                    current = 0;
                    break;
                case '千':
                    section += (current == 0 ? 1 : current) * 1000L;
                    current = 0;
                    break;
                case '万':
                    section += current;
                    total += section * 10000L;
                    section = 0;
                    current = 0;
                    break;
                default:
                    return false;
            }
        }

        var parsed = total + section + current;
        if (parsed > int.MaxValue)
            return false;

        result = (int)parsed;
        return true;
    }

    private static bool TryParseEnglishSpokenNumber(string value, out int result)
    {
        result = 0;
        var words = value.ToLowerInvariant()
            .Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return false;

        var digitWords = new Dictionary<string, int>
        {
            ["zero"] = 0, ["one"] = 1, ["two"] = 2, ["three"] = 3,
            ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7,
            ["eight"] = 8, ["nine"] = 9
        };
        // Digit-by-digit reading, e.g. "two seven zero" -> 270.
        if (words.Length > 1 && words.All(digitWords.ContainsKey))
        {
            long digits = 0;
            foreach (var word in words)
                digits = digits * 10 + digitWords[word];
            if (digits > int.MaxValue)
                return false;
            result = (int)digits;
            return true;
        }

        var small = new Dictionary<string, int>(digitWords)
        {
            ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13,
            ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16,
            ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19,
            ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50,
            ["sixty"] = 60, ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90
        };
        long total = 0;
        long section = 0;
        var digitRun = new List<int>();
        long FlushDigitRun()
        {
            if (digitRun.Count == 0)
                return section;
            // "one zero thousand" is digit-by-digit before the scale word.
            long value = digitRun.Count == 1
                ? section + digitRun[0]
                : digitRun.Aggregate(0L, (acc, digit) => acc * 10 + digit);
            digitRun.Clear();
            return value;
        }
        foreach (var word in words)
        {
            if (digitWords.TryGetValue(word, out var digit))
            {
                digitRun.Add(digit);
                continue;
            }
            if (small.TryGetValue(word, out var number))
            {
                section = FlushDigitRun() + number;
                continue;
            }
            switch (word)
            {
                case "hundred":
                    section = FlushDigitRun();
                    section = (section == 0 ? 1 : section) * 100;
                    break;
                case "thousand":
                    section = FlushDigitRun();
                    total += (section == 0 ? 1 : section) * 1000;
                    section = 0;
                    break;
                default:
                    return false;
            }
        }
        var parsed = total + FlushDigitRun();
        if (parsed > int.MaxValue)
            return false;
        result = (int)parsed;
        return true;
    }

    private static bool TryGetChineseDigit(char character, out int digit)
    {
        digit = character switch
        {
            '0' or '零' or '〇' or '洞' => 0,
            '1' or '一' or '幺' => 1,
            '2' or '二' or '两' => 2,
            '3' or '三' => 3,
            '4' or '四' => 4,
            '5' or '五' => 5,
            '6' or '六' => 6,
            '7' or '七' => 7,
            '8' or '八' => 8,
            '9' or '九' => 9,
            _ => -1
        };

        return digit >= 0;
    }
}
