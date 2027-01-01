using System.Text;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 读音与写法一致性检查（参考 LocalTC / WilcoATC 对“说的和写的一致”的要求）：
/// 书面中的数字（跑道号、频率、应答机、航向、呼号后缀等）应在口语中按位完整读出。
/// 高度类写法（feet/ft/米/高度指令语境）交由 Altitude 解析器校验，不在按位检查范围内。
/// </summary>
public sealed class SpokenWrittenConsistencyChecker
{
    private static readonly Regex WrittenNumberRegex = new(@"\d+(?:\.\d+)?", RegexOptions.Compiled);

    private static readonly Regex AltitudeSuffix = new(@"^\s*(feet|foot|ft|米|m\b)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly string[] AltitudeContextWords =
        ["altitude", "climb", "descend", "maintain", "flight level", "fl ", "passing", "leaving", "高度", "爬升", "下降", "保持", "过"];

    public SpokenWrittenReport Check(string? written, string? spoken)
    {
        var writtenText = written ?? string.Empty;
        var spokenText = spoken ?? string.Empty;
        var stream = ExtractSpokenDigitStream(spokenText);
        var mismatches = new List<SpokenWrittenMismatch>();

        foreach (Match match in WrittenNumberRegex.Matches(writtenText))
        {
            if (IsAltitudeContext(writtenText, match)) continue;
            var token = match.Value;
            var digits = TokenToDigits(token);
            if (digits.Length == 0) continue;
            if (!stream.Contains(digits, StringComparison.Ordinal))
            {
                mismatches.Add(new SpokenWrittenMismatch(
                    "number_not_spoken",
                    token,
                    spokenText,
                    $"书面数字 {token} 未在口语中按位读全（期望数字串 {digits}）。"));
            }
        }

        return new SpokenWrittenReport(mismatches.Count == 0, mismatches);
    }

    private static bool IsAltitudeContext(string text, Match match)
    {
        var after = match.Index + match.Length;
        if (after < text.Length && AltitudeSuffix.IsMatch(text[after..])) return true;

        var beforeStart = Math.Max(0, match.Index - 24);
        var before = text[beforeStart..match.Index].ToLowerInvariant();
        foreach (var word in AltitudeContextWords)
        {
            if (before.Contains(word, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    public static string TokenToDigits(string token)
    {
        var parts = token.Split('.');
        var builder = new StringBuilder();
        builder.Append(parts[0]);
        if (parts.Length > 1) builder.Append(parts[1]);
        return builder.ToString();
    }

    /// <summary>把口语中的数字（阿拉伯数字、中文数字、英文数字词）按出现顺序拼成数字串。</summary>
    public static string ExtractSpokenDigitStream(string? spoken)
    {
        if (string.IsNullOrWhiteSpace(spoken)) return string.Empty;
        var builder = new StringBuilder();
        var i = 0;
        while (i < spoken.Length)
        {
            var c = spoken[i];
            if (c is >= '0' and <= '9')
            {
                builder.Append(c);
                i++;
                continue;
            }

            var zh = ChineseDigit(c);
            if (zh != '\0')
            {
                builder.Append(zh);
                i++;
                continue;
            }

            if (char.IsLetter(c))
            {
                var start = i;
                while (i < spoken.Length && char.IsLetter(spoken[i])) i++;
                var word = spoken[start..i].ToLowerInvariant();
                var digit = EnglishDigitWord(word);
                if (digit != '\0') builder.Append(digit);
                continue;
            }

            i++;
        }
        return builder.ToString();
    }

    private static char ChineseDigit(char c) => c switch
    {
        '零' or '〇' or '洞' => '0',
        '一' or '幺' => '1',
        '二' or '两' => '2',
        '三' => '3',
        '四' => '4',
        '五' => '5',
        '六' => '6',
        '七' or '拐' => '7',
        '八' => '8',
        '九' => '9',
        _ => '\0'
    };

    private static char EnglishDigitWord(string word) => word switch
    {
        "zero" or "oh" or "nought" or "naught" => '0',
        "one" => '1',
        "two" => '2',
        "three" or "tree" => '3',
        "four" or "fower" => '4',
        "five" or "fife" => '5',
        "six" => '6',
        "seven" => '7',
        "eight" or "ate" => '8',
        "nine" or "niner" => '9',
        _ => '\0'
    };
}
