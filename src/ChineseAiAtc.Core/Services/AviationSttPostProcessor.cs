using System.Text.RegularExpressions;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 航空 STT 后处理器。移植自 OpenFrequency 的 stt_post_processor（MIT）：
/// 1) 航司呼叫名规范化；2) 常见航空术语误识别修正；
/// 3) 中文数字读法（洞幺两三四五六拐八九）转阿拉伯数字；
/// 4) NATO 字母与数字序列在呼号语境中合并（"Bravo Alpha seven" → "BA7"）。
/// </summary>
public static class AviationSttPostProcessor
{
    private static readonly Dictionary<string, string> AirlineTelephony =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["air china"] = "Air China",
            ["airchina"] = "Air China",
            ["china air"] = "Air China",
            ["chinese air"] = "Air China",
            ["国航"] = "Air China",
            ["中国国际航空"] = "Air China",
            ["china eastern"] = "China Eastern",
            ["china east"] = "China Eastern",
            ["东航"] = "China Eastern",
            ["东方"] = "China Eastern",
            ["中国东方"] = "China Eastern",
            ["china southern"] = "China Southern",
            ["china south"] = "China Southern",
            ["南航"] = "China Southern",
            ["南方"] = "China Southern",
            ["xiamen air"] = "Xiamen Air",
            ["amoy"] = "Xiamen Air",
            ["厦航"] = "Xiamen Air",
            ["厦门航空"] = "Xiamen Air",
            ["shenzhen airlines"] = "Shenzhen Air",
            ["shenzhen air"] = "Shenzhen Air",
            ["深航"] = "Shenzhen Air",
            ["深圳航空"] = "Shenzhen Air",
            ["sichuan airlines"] = "Sichuan Air",
            ["sichuan air"] = "Sichuan Air",
            ["川航"] = "Sichuan Air",
            ["四川航空"] = "Sichuan Air",
            ["hainan airlines"] = "Hainan Air",
            ["hainan air"] = "Hainan Air",
            ["海航"] = "Hainan Air",
            ["海南航空"] = "Hainan Air",
            ["shandong airlines"] = "Shandong Airlines",
            ["山东航空"] = "Shandong Airlines",
            ["chengdu airlines"] = "Chengdu Airlines",
            ["成都航空"] = "Chengdu Airlines",
            ["chongqing airlines"] = "Chongqing Air",
            ["重庆航空"] = "Chongqing Air",
            ["loong air"] = "Loong Air",
            ["lucky air"] = "Lucky Air",
            ["west air"] = "West Air",
            ["西部航空"] = "West Air",
            ["juneyao air"] = "Juneyao Air",
            ["吉祥航空"] = "Juneyao Air",
            ["spring airlines"] = "Spring Airlines",
            ["春秋航空"] = "Spring Airlines",
            ["shanghai air"] = "Shanghai Air",
            ["上海航空"] = "Shanghai Air",
            ["cathay pacific"] = "Cathay Pacific",
            ["cathay"] = "Cathay Pacific",
            ["国泰"] = "Cathay Pacific",
            ["hong kong airlines"] = "Hong Kong Airlines",
            ["hong kong express"] = "HK Express",
            ["hk express"] = "HK Express",
            ["eva air"] = "EVA Air",
            ["长荣航空"] = "EVA Air",
            ["china airlines"] = "China Airlines",
            ["中华航空"] = "China Airlines",
            ["mandarin airlines"] = "Mandarin Airlines",
            ["uni air"] = "Uni Air",
            ["air macau"] = "Air Macau",
            ["澳门航空"] = "Air Macau",
            ["korean air"] = "Korean Air",
            ["asiana"] = "Asiana",
            ["air busan"] = "Air Busan",
            ["jeju air"] = "Jeju Air",
            ["jin air"] = "Jin Air",
            ["japan air"] = "Japan Air",
            ["japan airlines"] = "Japan Air",
            ["jal"] = "Japan Air",
            ["all nippon"] = "All Nippon",
            ["ana"] = "All Nippon",
            ["peach"] = "Peach Aviation",
            ["skymark"] = "Skymark",
            ["air do"] = "Air Do",
            ["starflyer"] = "Starflyer",
            ["singapore airlines"] = "Singapore Airlines",
            ["singapore air"] = "Singapore Airlines",
            ["scoot"] = "Scoot",
            ["silkair"] = "SilkAir",
            ["thai airways"] = "Thai Airways",
            ["vietnam airlines"] = "Vietnam Airlines",
            ["vietjet"] = "VietJet Air",
            ["bamboo airways"] = "Bamboo Airways",
            ["garuda"] = "Garuda",
            ["lion air"] = "Lion Air",
            ["batik air"] = "Batik Air",
            ["citilink"] = "Citilink",
            ["airasia"] = "AirAsia",
            ["air asia"] = "AirAsia",
            ["malaysia airlines"] = "Malaysia Airlines",
            ["philippine airlines"] = "Philippine Airlines",
            ["cebu pacific"] = "Cebu Pacific",
            ["emirates"] = "Emirates",
            ["etihad"] = "Etihad",
            ["qatar airways"] = "Qatar Airways",
            ["gulf air"] = "Gulf Air",
            ["air arabia"] = "Air Arabia",
            ["flydubai"] = "Flydubai",
            ["oman air"] = "Oman Air",
            ["saudia"] = "Saudia",
            ["kuwait airways"] = "Kuwait Airways",
            ["air india"] = "Air India",
            ["indigo"] = "IndiGo",
            ["spicejet"] = "SpiceJet",
            ["vistara"] = "Vistara",
            ["pia"] = "PIA",
            ["srilankan"] = "SriLankan Airlines",
            ["lufthansa"] = "Lufthansa",
            ["british airways"] = "British Airways",
            ["speedbird"] = "British Airways",
            ["air france"] = "Air France",
            ["klm"] = "KLM",
            ["swiss"] = "Swiss",
            ["austrian"] = "Austrian",
            ["iberia"] = "Iberia",
            ["finnair"] = "Finnair",
            ["sas"] = "Scandinavian",
            ["turkish airlines"] = "Turkish Airlines",
            ["aeroflot"] = "Aeroflot",
            ["ryanair"] = "Ryanair",
            ["easyjet"] = "easyJet",
            ["wizz air"] = "Wizz Air",
            ["vueling"] = "Vueling",
            ["tap air"] = "TAP Air Portugal",
            ["lot polish"] = "LOT Polish",
            ["united"] = "United",
            ["united airlines"] = "United",
            ["delta"] = "Delta",
            ["delta airlines"] = "Delta",
            ["american"] = "American",
            ["american airlines"] = "American",
            ["southwest"] = "Southwest",
            ["alaska"] = "Alaska",
            ["jetblue"] = "JetBlue",
            ["spirit"] = "Spirit",
            ["frontier"] = "Frontier",
            ["air canada"] = "Air Canada",
            ["westjet"] = "WestJet",
            ["aeromexico"] = "Aeromexico",
            ["latam"] = "LATAM",
            ["gol"] = "GOL",
            ["avianca"] = "Avianca",
            ["qantas"] = "Qantas",
            ["jetstar"] = "Jetstar",
            ["virgin australia"] = "Virgin Australia"
        };

    private static readonly (Regex Pattern, string Replacement)[] AviationCorrections =
    {
        (new Regex(@"\bcleard\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "cleared"),
        (new Regex(@"\bclearence\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "clearance"),
        (new Regex(@"\bsquak\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "squawk"),
        (new Regex(@"\bsquack\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "squawk"),
        (new Regex(@"\bpush\s+back\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "pushback"),
        (new Regex(@"\bhold\s+in\s+short\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "holding short"),
        (new Regex(@"\bholdin\s+short\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "holding short"),
        (new Regex(@"\bgo\s+round\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "go around"),
        (new Regex(@"\bgoaround\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "go around"),
        (new Regex(@"\bfight\s+level\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "flight level"),
        (new Regex(@"\bflight\s+lever\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "flight level"),
        (new Regex(@"\bready\s+to\s+cop\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "ready to copy"),
        (new Regex(@"\bline\s+up\s+and\s+wait\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "line up and wait"),
        (new Regex(@"\bils\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "ILS"),
        (new Regex(@"\bifr\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "IFR"),
        (new Regex(@"\bvfr\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "VFR"),
        (new Regex(@"\bsid\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "SID"),
        (new Regex(@"\bstar\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "STAR"),
        (new Regex(@"\bmayday\s+mayday\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "MAYDAY MAYDAY"),
        (new Regex(@"\bpan\s*pan\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "PAN PAN"),
        (new Regex(@"\bniner\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "9")
    };

    private static readonly Dictionary<char, char> ZhDigits = new()
    {
        ['洞'] = '0', ['幺'] = '1', ['两'] = '2', ['三'] = '3', ['四'] = '4',
        ['五'] = '5', ['六'] = '6', ['拐'] = '7', ['八'] = '8', ['九'] = '9'
    };

    private static readonly Dictionary<string, string> Nato = new(StringComparer.OrdinalIgnoreCase)
    {
        ["alpha"] = "A", ["alfa"] = "A", ["bravo"] = "B", ["charlie"] = "C", ["delta"] = "D",
        ["echo"] = "E", ["foxtrot"] = "F", ["golf"] = "G", ["hotel"] = "H", ["india"] = "I",
        ["juliet"] = "J", ["juliett"] = "J", ["kilo"] = "K", ["lima"] = "L", ["mike"] = "M",
        ["november"] = "N", ["oscar"] = "O", ["papa"] = "P", ["quebec"] = "Q", ["romeo"] = "R",
        ["sierra"] = "S", ["tango"] = "T", ["uniform"] = "U", ["victor"] = "V", ["whiskey"] = "W",
        ["x-ray"] = "X", ["xray"] = "X", ["yankee"] = "Y", ["zulu"] = "Z",
        ["zero"] = "0", ["one"] = "1", ["two"] = "2", ["three"] = "3", ["four"] = "4",
        ["five"] = "5", ["six"] = "6", ["seven"] = "7", ["eight"] = "8", ["niner"] = "9", ["nine"] = "9"
    };

    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

    private static readonly Regex ZhDigitRegex = new("[洞幺两三四五六拐八九]", RegexOptions.Compiled);

    private static readonly Regex AirlineRegex = BuildAirlineRegex();

    /// <summary>对 STT 原始文本做航空领域修正，返回修正后的文本。</summary>
    public static string Correct(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string working = WhitespaceRegex.Replace(text, " ").Trim();

        working = AirlineRegex.Replace(
            working,
            match => ContainsCjk(match.Value)
                ? match.Value
                : AirlineTelephony.TryGetValue(match.Value, out string? canonical) ? canonical : match.Value);

        foreach ((Regex pattern, string replacement) in AviationCorrections)
        {
            working = pattern.Replace(working, replacement);
        }

        working = ZhDigitRegex.Replace(working, match => ZhDigits[match.Value[0]].ToString());

        working = CollapseNatoCallsign(working);
        return working;
    }

    /// <summary>
    /// 生成 Whisper 后端可用的热词/初始提示串（逗号分隔）。
    /// </summary>
    public static string BuildWhisperHotwords(
        string? callsign = null,
        string? origin = null,
        string? destination = null,
        string? alternate = null)
    {
        var phrases = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string trimmed = value.Trim();
            if (seen.Add(trimmed))
            {
                phrases.Add(trimmed);
            }
        }

        Add(callsign);
        if (!string.IsNullOrWhiteSpace(callsign) && callsign.Any(char.IsDigit))
        {
            Add(string.Join(' ', callsign.ToCharArray()));
        }

        Add(origin);
        Add(destination);
        Add(alternate);

        string[] coreVocabulary =
        {
            "cleared for takeoff", "cleared to land", "cleared for the ILS",
            "cleared for approach", "line up and wait", "go around", "hold short",
            "continue taxi", "cross runway", "climb and maintain", "descend and maintain",
            "maintain flight level", "flight level", "altitude", "transition level",
            "direct to", "fly heading", "turn left heading", "turn right heading",
            "resume own navigation", "reduce speed", "knots", "contact", "frequency",
            "squawk", "ident", "transponder", "QNH", "QFE", "altimeter", "wind",
            "visibility", "wilco", "roger", "affirm", "negative", "unable",
            "say again", "stand by", "radar contact", "MAYDAY", "PAN PAN"
        };

        foreach (string phrase in coreVocabulary)
        {
            Add(phrase);
        }

        foreach (string letter in new[]
                 {
                     "Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel",
                     "India", "Juliet", "Kilo", "Lima", "Mike", "November", "Oscar", "Papa",
                     "Quebec", "Romeo", "Sierra", "Tango", "Uniform", "Victor", "Whiskey",
                     "X-ray", "Yankee", "Zulu", "niner"
                 })
        {
            Add(letter);
        }

        string[] topAirlines =
        {
            "Air China", "China Eastern", "China Southern", "Xiamen Air", "Sichuan Air",
            "Hainan Air", "Shenzhen Air", "Cathay Pacific", "Korean Air", "Asiana",
            "Japan Air", "All Nippon", "Singapore Airlines", "Thai Airways",
            "Malaysia Airlines", "Emirates", "Etihad", "Qatar Airways", "Lufthansa",
            "British Airways", "Air France", "KLM", "United", "Delta", "American",
            "Qantas", "Air New Zealand"
        };

        foreach (string airline in topAirlines)
        {
            Add(airline);
        }

        string[] chineseTerms =
        {
            "复诵正确", "收到", "明白", "否定", "稍等", "请重复",
            "可以起飞", "可以落地", "复飞", "进跑道等待",
            "爬升", "下降", "保持高度", "飞航向",
            "联系", "更换频率", "气压拨正", "应答机",
            "雷达接触", "跑道", "滑行", "等待"
        };

        foreach (string term in chineseTerms)
        {
            Add(term);
        }

        return string.Join(", ", phrases);
    }

    private static bool ContainsCjk(string text)
    {
        foreach (char c in text)
        {
            if (c >= 0x4E00)
            {
                return true;
            }
        }

        return false;
    }

    private static Regex BuildAirlineRegex()
    {
        var keys = AirlineTelephony.Keys
            .OrderByDescending(k => k.Length)
            .Select(Regex.Escape);
        return new Regex(
            @"(?<![A-Za-z])(?:" + string.Join("|", keys) + @")(?![A-Za-z])",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string CollapseNatoCallsign(string text)
    {
        string[] tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var result = new List<string>(tokens.Length);
        var buffer = new List<string>();

        void Flush()
        {
            if (buffer.Count >= 2)
            {
                result.Add(string.Concat(buffer));
            }
            else
            {
                result.AddRange(buffer);
            }

            buffer.Clear();
        }

        foreach (string token in tokens)
        {
            string stripped = token.TrimEnd(',', '.', ':', ';');
            if (Nato.TryGetValue(stripped, out string? mapped))
            {
                buffer.Add(mapped);
                continue;
            }

            if (stripped.Length == 1 && char.IsDigit(stripped[0]))
            {
                buffer.Add(stripped);
                continue;
            }

            Flush();
            result.Add(token);
        }

        Flush();
        return string.Join(' ', result);
    }
}
