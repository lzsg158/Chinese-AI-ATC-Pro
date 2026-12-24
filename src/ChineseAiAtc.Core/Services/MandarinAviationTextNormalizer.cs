using System.Text;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic, offline-only normalization of Mandarin ATC transcript text.
/// It preserves the raw transcript and only rewrites unambiguous aviation digit
/// readouts and full-width digits. It does not perform speech recognition.
/// </summary>
public static class MandarinAviationTextNormalizer
{
    private static readonly IReadOnlyDictionary<char, char> AviationDigits = new Dictionary<char, char>
    {
        ['洞'] = '0',
        ['幺'] = '1',
        ['两'] = '2',
        ['拐'] = '7',
    };

    public static MandarinAviationNormalizationResult Normalize(string? text)
    {
        var raw = text ?? string.Empty;
        var warnings = new List<string>();
        var builder = new StringBuilder(raw.Length);

        foreach (var character in raw)
        {
            if (character >= '０' && character <= '９')
            {
                builder.Append((char)('0' + (character - '０')));
            }
            else if (AviationDigits.TryGetValue(character, out var digit))
            {
                builder.Append(digit);
            }
            else
            {
                builder.Append(character);
            }
        }

        var normalized = NormalizeResidualDigitRuns(builder.ToString());

        if (string.IsNullOrWhiteSpace(raw))
        {
            warnings.Add("TRANSCRIPT_EMPTY");
        }

        if (raw.Any(ChineseDigitMagnitude) && normalized.Any(ChineseDigitMagnitude))
        {
            warnings.Add("NUMERAL_UNIT_REQUIRES_REVIEW");
        }

        var requiresReview = warnings.Count > 0;
        return new MandarinAviationNormalizationResult(
            raw,
            normalized,
            warnings,
            requiresReview);
    }

    private static string NormalizeResidualDigitRuns(string text)
    {
        // A single Chinese numeral can be an ordinary word (e.g. "一旦" or
        // "五边"). Only convert a contiguous run with at least two numeric
        // characters, where the readout is unambiguous ATC data.
        return Regex.Replace(
            text,
            @"[0-9零〇一二三四五六七八九点]+",
            match =>
            {
                var numericCount = 0;
                foreach (var value in match.Value)
                {
                    numericCount += IsStandardChineseDigitOrAscii(value);
                }
                if (numericCount < 2)
                {
                    return match.Value;
                }

                var builder = new StringBuilder(match.Value.Length);
                for (var index = 0; index < match.Value.Length; index++)
                {
                    var character = match.Value[index];
                    if (character >= '0' && character <= '9')
                    {
                        builder.Append(character);
                    }
                    else if (character == '点'
                        && index > 0
                        && IsNumericCharacter(match.Value[index - 1])
                        && index + 1 < match.Value.Length
                        && IsNumericCharacter(match.Value[index + 1]))
                    {
                        builder.Append('.');
                    }
                    else
                    {
                        builder.Append(ToAsciiDigit(character));
                    }
                }

                return builder.ToString();
            },
            RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
    }

    private static int IsStandardChineseDigitOrAscii(char character)
        => (character is >= '0' and <= '9') || IsStandardChineseDigit(character) ? 1 : 0;

    private static bool IsNumericCharacter(char character)
        => (character is >= '0' and <= '9') || IsStandardChineseDigit(character);

    private static bool IsStandardChineseDigit(char character)
        => character is '零' or '〇' or '一' or '二' or '三' or '四' or '五' or '六' or '七' or '八' or '九';

    private static char ToAsciiDigit(char character)
        => character switch
        {
            '零' or '〇' => '0',
            '一' => '1',
            '二' => '2',
            '三' => '3',
            '四' => '4',
            '五' => '5',
            '六' => '6',
            '七' => '7',
            '八' => '8',
            '九' => '9',
            _ => character,
        };

    private static bool ChineseDigitMagnitude(char character)
        => character is '零' or '〇' or '一' or '二' or '三' or '四' or '五' or '六' or '七' or '八' or '九'
            or '十' or '百' or '千' or '万' or '亿';
}
