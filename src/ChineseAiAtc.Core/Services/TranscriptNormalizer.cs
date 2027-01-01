using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// STT 文本规整器。行为移植自 StormATC 的 TranscriptNormalizer（MIT）：
/// 显示文本修复粘连词、解析文本小写化并去除填充词与标点、修正常见航空误识别。
/// 归一化是有损的，原始文本始终保留在 <see cref="TranscriptNormalizationResult.Original"/>。
/// </summary>
public static class TranscriptNormalizer
{
    private static readonly (string Pattern, string Replacement)[] EnglishSubstitutions =
    {
        ("squak", "squawk"),
        ("squack", "squawk"),
        ("squad", "squawk"),
        ("swak", "squawk"),
        ("hold in short", "holding short"),
        ("holdin short", "holding short"),
        ("push back", "pushback"),
        ("taxy", "taxi"),
        ("taxing", "taxiing"),
        ("run way", "runway"),
        ("fight level", "flight level"),
        ("flight lever", "flight level"),
        ("ready to cop", "ready to copy"),
        ("clearence", "clearance"),
        ("clarence", "clearance"),
        ("i f r", "ifr"),
        ("v f r", "vfr"),
        ("i l s", "ils"),
        ("may day", "mayday"),
        ("pan pan", "panpan"),
        ("go round", "go around"),
        ("goaround", "go around"),
        ("wilco", "will comply"),
        ("decimal point", "decimal")
    };

    // 中文航空通话的保守替换表：只修正高频、低歧义的误识别。
    private static readonly (Regex Pattern, string Replacement, string Rule)[] ChineseSubstitutions =
    {
        (new Regex(@"跑到(?=\s*\d{1,2}\s*(?:L|R|C|左|右|中)?(?:[，,。.、；;\s]|$))", RegexOptions.Compiled),
            "跑道", "zh:跑到→跑道"),
        (new Regex("话行", RegexOptions.Compiled), "滑行", "zh:话行→滑行"),
        (new Regex("复送", RegexOptions.Compiled), "复诵", "zh:复送→复诵"),
        (new Regex("复颂", RegexOptions.Compiled), "复诵", "zh:复颂→复诵"),
        (new Regex("启飞", RegexOptions.Compiled), "起飞", "zh:启飞→起飞"),
        (new Regex("应达机", RegexOptions.Compiled), "应答机", "zh:应达机→应答机"),
        (new Regex("应答几", RegexOptions.Compiled), "应答机", "zh:应答几→应答机"),
        (new Regex("跑到外等(?!待)", RegexOptions.Compiled), "跑道外等待", "zh:跑到外等→跑道外等待")
    };

    private static readonly HashSet<string> FillerTokens =
        new(StringComparer.Ordinal) { "um", "uh", "erm", "ah", "eh" };

    private static readonly Regex ChineseFillerRegex =
        new("[嗯呃额]+", RegexOptions.Compiled);

    private static readonly Regex WhitespaceRegex =
        new(@"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex LowerOrDigitToCapitalizedWordRegex =
        new(@"(?<=[\p{Ll}\d])(?=\p{Lu}\p{Ll})", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private const string AviationWordList =
        @"runways?|climbs?|climbing|descends?|descending|maintains?|maintaining|squawks?|headings?|" +
        @"frequenc(?:y|ies)|flightlevel|level|departure|approach|ground|tower|center|centre|" +
        @"alpha|alfa|bravo|charlie|delta|echo|foxtrot|golf|hotel|india|juliett?|kilo|lima|mike|" +
        @"november|oscar|papa|quebec|romeo|sierra|tango|uniform|victor|whiskey|xray|yankee|zulu";

    private static readonly Regex AviationWordBeforeDigitsRegex =
        new(@"\b(" + AviationWordList + @")(?=\d)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex DigitsBeforeAviationWordRegex =
        new(@"(?<=\d)(?=(?:" + AviationWordList + @"))",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ArabicNumberRegex =
        new(@"\d+(?:\.\d+)?", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex RepeatedWhitespaceInPunctuationRegex =
        new(@"\s+([,.;:!?])", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// 返回整理后的显示文本：全半角统一、修复粘连的英文词/数字、规范空格。
    /// 中文不强行插入空格。
    /// </summary>
    public static string FormatForDisplay(string? transcript)
    {
        if (string.IsNullOrEmpty(transcript))
        {
            return string.Empty;
        }

        // 全角字母、数字、标点转半角（中文汉字保持不变）。
        string working = transcript.Normalize(NormalizationForm.FormKC);

        working = LowerOrDigitToCapitalizedWordRegex.Replace(working, " ");
        working = AviationWordBeforeDigitsRegex.Replace(working, "$1 ");
        working = DigitsBeforeAviationWordRegex.Replace(working, " ");
        working = WhitespaceRegex.Replace(working, " ").Trim();
        working = RepeatedWhitespaceInPunctuationRegex.Replace(working, "$1");
        return working;
    }

    /// <summary>返回交由解析器使用的归一化文本。</summary>
    public static string Normalize(string transcript) => NormalizeDetailed(transcript).NormalizedText;

    /// <summary>完整规整，附带生效规则列表。</summary>
    public static TranscriptNormalizationResult NormalizeDetailed(string transcript)
    {
        ArgumentNullException.ThrowIfNull(transcript);

        if (transcript.Length == 0)
        {
            return new TranscriptNormalizationResult { Original = transcript };
        }

        var applied = new List<string>();
        string display = FormatForDisplay(transcript);
        string working = display.ToLowerInvariant();

        // 仅保留字母（含汉字）、数字、空格，以及位于数字之间的 . 和 ,（频率小数点、千分位）。
        var cleaned = new StringBuilder(working.Length);
        for (int index = 0; index < working.Length; index++)
        {
            char c = working[index];
            bool betweenDigits =
                index > 0
                && index + 1 < working.Length
                && char.IsDigit(working[index - 1])
                && char.IsDigit(working[index + 1]);

            if (char.IsLetterOrDigit(c) || c == ' ')
            {
                cleaned.Append(c);
            }
            else if ((c == '.' || c == ',') && betweenDigits)
            {
                cleaned.Append(c);
            }
            else
            {
                cleaned.Append(' ');
            }
        }

        working = WhitespaceRegex.Replace(cleaned.ToString(), " ").Trim();

        // 英文航空术语替换。
        foreach ((string pattern, string replacement) in EnglishSubstitutions)
        {
            if (working.Contains(pattern, StringComparison.Ordinal))
            {
                working = working.Replace(pattern, replacement, StringComparison.Ordinal);
                applied.Add("en:" + pattern + "→" + replacement);
            }
        }

        // 中文航空术语替换。
        foreach ((Regex pattern, string replacement, string rule) in ChineseSubstitutions)
        {
            string before = working;
            working = pattern.Replace(working, replacement);
            if (!string.Equals(before, working, StringComparison.Ordinal))
            {
                applied.Add(rule);
            }
        }

        // 去掉中文语气填充字。
        string beforeFillers = working;
        working = ChineseFillerRegex.Replace(working, string.Empty);
        if (!string.Equals(beforeFillers, working, StringComparison.Ordinal))
        {
            applied.Add("zh:去掉语气词");
        }

        // 去掉英文填充词。
        if (working.IndexOf(' ') >= 0)
        {
            var tokens = working.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(t => !FillerTokens.Contains(t))
                .ToArray();
            string joined = string.Join(' ', tokens);
            if (!string.Equals(joined, working, StringComparison.Ordinal))
            {
                applied.Add("en:去掉填充词");
                working = joined;
            }
        }

        working = WhitespaceRegex.Replace(working, " ").Trim();

        return new TranscriptNormalizationResult
        {
            Original = transcript,
            DisplayText = display,
            NormalizedText = working,
            AppliedRules = applied,
            ChangedMeaningfully = DiffersMeaningfully(transcript, working)
        };
    }

    /// <summary>比较原始文本与归一化文本在字母数字层面是否不同（忽略大小写、空格与标点）。</summary>
    public static bool DiffersMeaningfully(string original, string normalized)
    {
        return !string.Equals(Compact(original), Compact(normalized), StringComparison.OrdinalIgnoreCase);

        static string Compact(string value)
        {
            var builder = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c))
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }
    }

    /// <summary>从文本中提取阿拉伯数字令牌（含小数），用于数值校验或诊断。</summary>
    public static IReadOnlyList<string> ExtractNumericTokens(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Array.Empty<string>();
        }

        return ArabicNumberRegex.Matches(text).Select(m => m.Value).ToArray();
    }
}
