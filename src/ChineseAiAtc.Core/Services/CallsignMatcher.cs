using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 呼号匹配：精确 / 近似（一位数字差、漏一位、尾号包含）/ 缺失 / 其他呼号。
/// 思路借鉴 LocalTC atc_core/readback/callsign_check.py（AGPL，仅改写逻辑）。
/// </summary>
public static class CallsignMatcher
{
    public static readonly string[] AirlineNamePrefixes =
    {
        "国航", "东航", "南航", "川航", "海航", "厦航", "深航", "山航",
        "春秋", "吉祥", "祥鹏", "奥凯", "西部航空", "山东航空", "上海航空"
    };

    public static CallsignMatchOutcome Compare(string? heard, string? expected)
    {
        string expectedCompact = Compact(expected);
        if (expectedCompact.Length == 0) return CallsignMatchOutcome.Missing;
        string heardCompact = Compact(heard);
        if (heardCompact.Length == 0) return CallsignMatchOutcome.Missing;
        if (string.Equals(heardCompact, expectedCompact, StringComparison.OrdinalIgnoreCase))
            return CallsignMatchOutcome.Correct;

        string expectedDigits = DigitsOf(expectedCompact);
        string heardDigits = DigitsOf(heardCompact);
        if (expectedDigits.Length == 0 || heardDigits.Length == 0)
        {
            return EditDistance(heardCompact, expectedCompact) <= 1
                ? CallsignMatchOutcome.NearMiss
                : CallsignMatchOutcome.Different;
        }

        if (heardDigits.Length < expectedDigits.Length && IsSubsequence(heardDigits, expectedDigits))
            return CallsignMatchOutcome.NearMiss;
        if (string.Equals(heardDigits, expectedDigits, StringComparison.Ordinal))
            return CallsignMatchOutcome.Different;
        if (EditDistance(heardDigits, expectedDigits) == 1)
            return CallsignMatchOutcome.NearMiss;

        return CallsignMatchOutcome.Different;
    }

    public static int EditDistance(string? a, string? b)
    {
        string left = a ?? string.Empty;
        string right = b ?? string.Empty;
        if (left.Length == 0) return right.Length;
        if (right.Length == 0) return left.Length;
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (int j = 0; j <= right.Length; j++) previous[j] = j;
        for (int i = 1; i <= left.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= right.Length; j++)
            {
                int cost = char.ToUpperInvariant(left[i - 1]) == char.ToUpperInvariant(right[j - 1]) ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[right.Length];
    }

    public static string Compact(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (char c in value)
        {
            if (char.IsLetterOrDigit(c)) builder.Append(char.ToUpperInvariant(c));
        }
        return builder.ToString();
    }

    private static string DigitsOf(string compact)
    {
        var builder = new System.Text.StringBuilder(compact.Length);
        foreach (char c in compact)
        {
            if (char.IsDigit(c)) builder.Append(c);
        }
        return builder.ToString();
    }

    private static bool IsSubsequence(string candidate, string full)
    {
        int i = 0;
        foreach (char c in full)
        {
            if (i < candidate.Length && candidate[i] == c) i++;
        }
        return i == candidate.Length;
    }
}
