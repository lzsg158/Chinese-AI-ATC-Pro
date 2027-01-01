using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 管制员话术最后一道闸门。行为移植自 StormATC 的 PhraseologyValidator（MIT），并适配中文通话：
/// 1) 文本必须包含引擎要求的必需事实；2) 不得包含禁止内容；
/// 3) 出现许可类话术时，批准事实里必须有对应键；4) 文本中的数字必须属于批准值集合。
/// </summary>
public sealed class PhraseologyValidator
{
    private static readonly PhraseologyPermissionRule[] DefaultPermissionRules =
    {
        new()
        {
            Phrase = "cleared for takeoff",
            RequiredFactKeys = new[] { "clearance", "takeoff", "起飞许可" }
        },
        new()
        {
            Phrase = "cleared to take off",
            RequiredFactKeys = new[] { "clearance", "takeoff", "起飞许可" }
        },
        new()
        {
            Phrase = "cleared to land",
            RequiredFactKeys = new[] { "clearance", "landing", "落地许可" }
        },
        new()
        {
            Phrase = "line up and wait",
            RequiredFactKeys = new[] { "clearance", "lineup", "进跑道许可" }
        },
        new()
        {
            Phrase = "cleared for the approach",
            RequiredFactKeys = new[] { "approach", "进近许可" }
        },
        new()
        {
            Phrase = "pushback approved",
            RequiredFactKeys = new[] { "approval", "pushback", "推出许可" }
        },
        new()
        {
            Phrase = "cross runway",
            RequiredFactKeys = new[] { "runwayCrossing", "穿越跑道许可" }
        },
        new()
        {
            Phrase = "cleared to taxi",
            RequiredFactKeys = new[] { "clearance", "taxi", "滑行许可" }
        },
        new()
        {
            Phrase = "可以起飞",
            RequiredFactKeys = new[] { "clearance", "takeoff", "起飞许可" }
        },
        new()
        {
            Phrase = "允许起飞",
            RequiredFactKeys = new[] { "clearance", "takeoff", "起飞许可" }
        },
        new()
        {
            Phrase = "可以落地",
            RequiredFactKeys = new[] { "clearance", "landing", "落地许可" }
        },
        new()
        {
            Phrase = "可以着陆",
            RequiredFactKeys = new[] { "clearance", "landing", "落地许可" }
        },
        new()
        {
            Phrase = "进跑道等待",
            RequiredFactKeys = new[] { "clearance", "lineup", "进跑道许可" }
        },
        new()
        {
            Phrase = "可以进近",
            RequiredFactKeys = new[] { "approach", "进近许可" }
        },
        new()
        {
            Phrase = "批准进近",
            RequiredFactKeys = new[] { "approach", "进近许可" }
        },
        new()
        {
            Phrase = "批准推出",
            RequiredFactKeys = new[] { "approval", "pushback", "推出许可" }
        },
        new()
        {
            Phrase = "可以推出",
            RequiredFactKeys = new[] { "approval", "pushback", "推出许可" }
        },
        new()
        {
            Phrase = "可以穿越跑道",
            RequiredFactKeys = new[] { "runwayCrossing", "穿越跑道许可" }
        },
        new()
        {
            Phrase = "穿越跑道",
            RequiredFactKeys = new[] { "runwayCrossing", "穿越跑道许可" }
        },
        new()
        {
            Phrase = "可以滑行",
            RequiredFactKeys = new[] { "clearance", "taxi", "滑行许可" }
        },
        new()
        {
            Phrase = "允许滑行",
            RequiredFactKeys = new[] { "clearance", "taxi", "滑行许可" }
        }
    };

    private static readonly HashSet<string> MandatoryFactKeys =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "runway", "squawk", "frequency", "holdShortRunway",
            "跑道", "应答机", "频率", "等待点", "等待跑道"
        };

    private static readonly Regex ArabicNumberRegex =
        new(@"\d+(?:\.\d+)?", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex DigitRunRegex =
        new(@"\d+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex DesignatorRegex =
        new(@"^(\d+)([A-Za-z]+)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ChineseNumberRegex =
        new(@"(?<int>[零〇一二三四五六七八九幺两十百千]+)(?:点(?<frac>[零〇一二三四五六七八九幺两]+))?",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex CallsignRegex =
        new(@"(?:[A-Za-z]{2,3}\s*\d{1,4}[A-Za-z]?|" +
            @"(?:国航|东航|南航|川航|海航|厦航|深航|山航|春秋|吉祥|祥鹏|奥凯|西部航空)\s*\d{1,4}[A-Za-z]?)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex WhitespaceRegex =
        new(@"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Dictionary<char, int> ChineseDigitMap = new()
    {
        ['零'] = 0, ['〇'] = 0, ['一'] = 1, ['幺'] = 1, ['二'] = 2, ['两'] = 2,
        ['三'] = 3, ['四'] = 4, ['五'] = 5, ['六'] = 6, ['七'] = 7, ['八'] = 8, ['九'] = 9
    };

    /// <summary>校验生成文本。文本为空直接不通过。</summary>
    public PhraseologyValidationResult Validate(PhraseologyValidationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.SpokenText))
        {
            return PhraseologyValidationResult.Invalid("The generated response was empty.");
        }

        string lowered = NormalizeWhitespace(request.SpokenText).ToLowerInvariant();
        var facts = request.ApprovedFacts ?? new Dictionary<string, string>();
        var problems = new List<string>();

        // 1. 禁止短语（仅字面可检查的条目）。
        foreach (string prohibited in request.ProhibitedPhrases ?? Array.Empty<string>())
        {
            if (!IsLiteralProhibition(prohibited))
            {
                continue;
            }

            string needle = prohibited.Trim().ToLowerInvariant();
            if (needle.Length > 0 && lowered.Contains(needle, StringComparison.Ordinal))
            {
                problems.Add($"Response contains the prohibited phrase '{prohibited}'.");
            }
        }

        // 2. 许可类话术必须有对应批准事实。
        var rules = request.PermissionRules ?? DefaultPermissionRules;
        foreach (PhraseologyPermissionRule rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Phrase))
            {
                continue;
            }

            string phrase = rule.Phrase.Trim().ToLowerInvariant();
            if (!lowered.Contains(phrase, StringComparison.Ordinal))
            {
                continue;
            }

            bool authorized = rule.RequiredFactKeys.Any(key =>
                facts.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value));

            if (!authorized)
            {
                problems.Add($"Response grants '{rule.Phrase}' but the decision did not approve it.");
            }
        }

        // 3. 必需事实必须出现在文本里。
        foreach (KeyValuePair<string, string> fact in facts)
        {
            if (!IsMandatoryFact(fact.Key) || string.IsNullOrWhiteSpace(fact.Value))
            {
                continue;
            }

            if (!ContainsFactValue(lowered, fact.Value))
            {
                problems.Add($"Response omits the required fact '{fact.Key}' ({fact.Value}).");
            }
        }

        // 4. 文本中的数字必须都能对应到批准值。
        problems.AddRange(ValidateNumericValues(request.SpokenText, facts));

        return problems.Count == 0
            ? PhraseologyValidationResult.Valid()
            : PhraseologyValidationResult.Invalid(problems);
    }

    /// <summary>便捷重载。</summary>
    public PhraseologyValidationResult Validate(
        string spokenText,
        IReadOnlyDictionary<string, string> approvedFacts,
        IReadOnlyList<string>? prohibitedPhrases = null,
        IReadOnlyList<PhraseologyPermissionRule>? permissionRules = null) =>
        Validate(new PhraseologyValidationRequest
        {
            SpokenText = spokenText,
            ApprovedFacts = approvedFacts,
            ProhibitedPhrases = prohibitedPhrases ?? Array.Empty<string>(),
            PermissionRules = permissionRules
        });

    /// <summary>提取文本中所有可引起歧义的数字（阿拉伯数字 + 中文读法）。</summary>
    public static IReadOnlyList<string> ExtractSpokenNumbers(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Array.Empty<string>();
        }

        var numbers = new List<string>();

        foreach (Match match in ArabicNumberRegex.Matches(text))
        {
            numbers.Add(CanonicalNumber(match.Value));
        }

        foreach (Match match in ChineseNumberRegex.Matches(text))
        {
            string integerRun = match.Groups["int"].Value;
            string? fractionRun = match.Groups["frac"].Success ? match.Groups["frac"].Value : null;

            bool hasMagnitude = integerRun.IndexOfAny(new[] { '十', '百', '千' }) >= 0;
            bool hasFraction = fractionRun is not null;
            if (integerRun.Length < 2 && !hasMagnitude && !hasFraction)
            {
                continue;
            }

            string? converted = ConvertChineseNumber(integerRun, fractionRun);
            if (converted is not null)
            {
                numbers.Add(CanonicalNumber(converted));
            }
        }

        return numbers;
    }

    private static IReadOnlyList<string> ValidateNumericValues(
        string spokenText,
        IReadOnlyDictionary<string, string> facts)
    {
        var problems = new List<string>();
        var approved = new HashSet<string>(StringComparer.Ordinal);

        foreach (string value in facts.Values)
        {
            foreach (Match match in ArabicNumberRegex.Matches(value))
            {
                approved.Add(CanonicalNumber(match.Value));
            }
        }

        // 呼号中的数字不属于管制许可值，但可能在文本里出现，放行。
        foreach (KeyValuePair<string, string> fact in facts)
        {
            if (!IsCallsignKey(fact.Key))
            {
                continue;
            }

            foreach (Match match in DigitRunRegex.Matches(fact.Value))
            {
                approved.Add(CanonicalNumber(match.Value));
            }
        }

        foreach (Match match in CallsignRegex.Matches(spokenText))
        {
            foreach (Match digit in DigitRunRegex.Matches(match.Value))
            {
                approved.Add(CanonicalNumber(digit.Value));
            }
        }

        var reported = new HashSet<string>(StringComparer.Ordinal);
        foreach (string number in ExtractSpokenNumbers(spokenText))
        {
            if (approved.Contains(number) || !reported.Add(number))
            {
                continue;
            }

            problems.Add($"Response contains the unapproved value '{number}'.");
        }

        return problems;
    }

    private static bool ContainsFactValue(string loweredText, string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            return true;
        }

        string loweredValue = trimmed.ToLowerInvariant();
        if (loweredText.Contains(loweredValue, StringComparison.Ordinal))
        {
            return true;
        }

        // 跑道号等带字母的设计ator：36L → 同时出现 36 与 L/左。
        Match designator = DesignatorRegex.Match(trimmed);
        if (designator.Success)
        {
            string digits = designator.Groups[1].Value;
            string letter = designator.Groups[2].Value.ToLowerInvariant();
            string alt = letter switch
            {
                "l" => "左",
                "r" => "右",
                "c" => "中",
                _ => letter
            };

            bool hasDigits = loweredText.Contains(digits, StringComparison.Ordinal)
                || ExtractSpokenNumbers(loweredText).Any(n => NumericallyEquivalent(n, digits));
            bool hasLetter = loweredText.Contains(letter, StringComparison.Ordinal)
                || loweredText.Contains(alt, StringComparison.Ordinal);

            if (hasDigits && hasLetter)
            {
                return true;
            }
        }

        if (decimal.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            return ExtractSpokenNumbers(loweredText)
                .Any(n => NumericallyEquivalent(n, trimmed));
        }

        return false;
    }

    private static bool IsMandatoryFact(string key) => MandatoryFactKeys.Contains(key);

    private static bool IsCallsignKey(string key) =>
        key.Equals("callsign", StringComparison.OrdinalIgnoreCase)
        || key.Equals("呼号", StringComparison.OrdinalIgnoreCase)
        || key.Equals("航班号", StringComparison.OrdinalIgnoreCase);

    private static bool IsLiteralProhibition(string prohibited)
    {
        if (string.IsNullOrWhiteSpace(prohibited))
        {
            return false;
        }

        string lowered = prohibited.ToLowerInvariant();
        return !lowered.StartsWith("any ", StringComparison.Ordinal)
            && !lowered.Contains(" unless ", StringComparison.Ordinal)
            && !lowered.Contains(" other than ", StringComparison.Ordinal)
            && !lowered.Contains(" not listed", StringComparison.Ordinal)
            && !lowered.Contains("任何", StringComparison.Ordinal)
            && !lowered.Contains("以外", StringComparison.Ordinal)
            && !lowered.Contains("之外", StringComparison.Ordinal);
    }

    private static string? ConvertChineseNumber(string integerRun, string? fractionRun)
    {
        string? integerPart = ConvertChineseInteger(integerRun);
        if (integerPart is null)
        {
            return null;
        }

        if (fractionRun is null)
        {
            return integerPart;
        }

        var fraction = new StringBuilder();
        foreach (char c in fractionRun)
        {
            if (!ChineseDigitMap.TryGetValue(c, out int digit))
            {
                return null;
            }

            fraction.Append(digit.ToString(CultureInfo.InvariantCulture));
        }

        return integerPart + "." + fraction;
    }

    private static string? ConvertChineseInteger(string run)
    {
        if (!run.Any(c => c is '十' or '百' or '千'))
        {
            var digits = new StringBuilder();
            foreach (char c in run)
            {
                if (!ChineseDigitMap.TryGetValue(c, out int digit))
                {
                    return null;
                }

                digits.Append(digit.ToString(CultureInfo.InvariantCulture));
            }

            return digits.Length == 0 ? null : digits.ToString();
        }

        long section = 0;
        long number = 0;

        foreach (char c in run)
        {
            if (ChineseDigitMap.TryGetValue(c, out int digit))
            {
                number = digit;
                continue;
            }

            switch (c)
            {
                case '十':
                    section += (number == 0 ? 1 : number) * 10;
                    number = 0;
                    break;
                case '百':
                    section += (number == 0 ? 1 : number) * 100;
                    number = 0;
                    break;
                case '千':
                    section += (number == 0 ? 1 : number) * 1000;
                    number = 0;
                    break;
                default:
                    return null;
            }
        }

        return (section + number).ToString(CultureInfo.InvariantCulture);
    }

    private static string CanonicalNumber(string token)
    {
        if (decimal.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value))
        {
            return value.ToString("0.############################", CultureInfo.InvariantCulture);
        }

        return token;
    }

    private static bool NumericallyEquivalent(string left, string right) =>
        decimal.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal a)
        && decimal.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal b)
        && a == b;

    private static string NormalizeWhitespace(string value) =>
        WhitespaceRegex.Replace(value, " ").Trim();
}
