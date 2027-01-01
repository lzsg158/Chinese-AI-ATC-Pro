using System.Globalization;
using System.Text;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 航空英文数字读法与反解析（移植自 StormATC Domain/Phraseology/SpokenNumbers.cs，MIT）。
/// 出站：把数字转成管制语音文本；入站：把语音转写里的数字单词折回数字。
/// </summary>
public static class SpokenNumbers
{
    private static readonly string[] DigitWords =
    [
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
    ];

    private static readonly Dictionary<string, string> DigitWordLookup = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zero"] = "0", ["oh"] = "0", ["o"] = "0", ["nought"] = "0", ["naught"] = "0",
        ["one"] = "1", ["won"] = "1",
        ["two"] = "2", ["to"] = "2", ["too"] = "2",
        ["three"] = "3", ["tree"] = "3",
        ["four"] = "4", ["fower"] = "4", ["for"] = "4",
        ["five"] = "5", ["fife"] = "5",
        ["six"] = "6",
        ["seven"] = "7",
        ["eight"] = "8", ["ait"] = "8", ["ate"] = "8",
        ["nine"] = "9", ["niner"] = "9",
    };

    private static readonly Dictionary<string, int> TeenAndTensLookup = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13,
        ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16, ["seventeen"] = 17,
        ["eighteen"] = 18, ["nineteen"] = 19, ["twenty"] = 20, ["thirty"] = 30,
        ["forty"] = 40, ["fourty"] = 40, ["fifty"] = 50, ["sixty"] = 60,
        ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90,
    };

    private const int MaximumFeetInThousands = 60;

    public static string DigitsIndividually(string digits)
    {
        ArgumentNullException.ThrowIfNull(digits);

        var parts = new List<string>(digits.Length);
        foreach (char c in digits)
        {
            if (char.IsDigit(c))
            {
                parts.Add(DigitWords[c - '0']);
            }
            else if (char.IsLetter(c))
            {
                parts.Add(PhoneticAlphabet.ForLetter(c));
            }
            else if (c == '.')
            {
                parts.Add("decimal");
            }
        }

        return string.Join(' ', parts);
    }

    public static string DigitsIndividually(int value, int width) =>
        DigitsIndividually(Math.Abs(value).ToString(CultureInfo.InvariantCulture).PadLeft(width, '0'));

    public static string Altitude(int feet)
    {
        int absolute = Math.Abs(feet);
        if (absolute == 0)
        {
            return "zero";
        }

        int thousands = absolute / 1000;
        int remainder = absolute % 1000;
        int hundreds = remainder / 100;
        int leftover = remainder % 100;

        var parts = new List<string>(4);

        if (thousands > 0)
        {
            parts.Add(thousands < 10
                ? DigitWords[thousands]
                : DigitsIndividually(thousands.ToString(CultureInfo.InvariantCulture)));
            parts.Add("thousand");
        }

        if (hundreds > 0)
        {
            parts.Add(DigitWords[hundreds]);
            parts.Add("hundred");
        }

        if (leftover > 0)
        {
            parts.Add(DigitsIndividually(leftover.ToString(CultureInfo.InvariantCulture)));
        }

        return string.Join(' ', parts);
    }

    public static string FlightLevel(int level) =>
        $"flight level {DigitsIndividually(level, 3)}";

    public static string Frequency(decimal megahertz)
    {
        decimal rounded = Math.Round(megahertz, 3, MidpointRounding.AwayFromZero);
        int whole = (int)Math.Truncate(rounded);
        decimal fractionalPart = rounded - whole;

        string fractionDigits = ((int)Math.Round(fractionalPart * 1000m, MidpointRounding.AwayFromZero))
            .ToString(CultureInfo.InvariantCulture)
            .PadLeft(3, '0')
            .TrimEnd('0');

        string wholeSpoken = DigitsIndividually(whole.ToString(CultureInfo.InvariantCulture));

        return fractionDigits.Length == 0
            ? wholeSpoken
            : $"{wholeSpoken} decimal {DigitsIndividually(fractionDigits)}";
    }

    public static string FoldDigitWords(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string[] tokens = Tokenize(text);
        if (tokens.Length == 0)
        {
            return text;
        }

        var mapped = new string?[tokens.Length];
        var isAmbiguous = new bool[tokens.Length];

        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            if (DigitWordLookup.TryGetValue(token, out string? digit))
            {
                mapped[i] = digit;
                isAmbiguous[i] = IsHomophone(token);
            }
        }

        var builder = new StringBuilder(text.Length);
        for (int i = 0; i < tokens.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(' ');
            }

            bool neighbourIsDigit =
                (i > 0 && mapped[i - 1] is not null && !isAmbiguous[i - 1])
                || (i + 1 < tokens.Length && mapped[i + 1] is not null && !isAmbiguous[i + 1]);

            builder.Append(mapped[i] is not null && (!isAmbiguous[i] || neighbourIsDigit)
                ? mapped[i]
                : tokens[i]);
        }

        return builder.ToString();
    }

    public static int? ParseSpokenAltitude(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string[] tokens = Tokenize(text);

        for (int index = 0; index + 1 < tokens.Length; index++)
        {
            string high = tokens[index];
            string low = tokens[index + 1];

            if (high.Length is >= 1 and <= 2
                && low.Length == 3
                && high.All(char.IsDigit)
                && low.All(char.IsDigit)
                && int.TryParse(high + low, NumberStyles.Integer, CultureInfo.InvariantCulture, out int grouped)
                && grouped is >= 100 and <= 60_000)
            {
                return grouped;
            }
        }

        var digitRun = new List<int>(4);
        int wordValue = 0;
        int total = 0;
        bool sawScale = false;

        foreach (string token in tokens)
        {
            if (DigitWordLookup.TryGetValue(token, out string? digitText) && !IsHomophone(token))
            {
                digitRun.Add(int.Parse(digitText, CultureInfo.InvariantCulture));
            }
            else if (TeenAndTensLookup.TryGetValue(token, out int tens))
            {
                wordValue += tens;
            }
            else if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int literal))
            {
                if (literal >= 100)
                {
                    return literal;
                }

                if (literal <= 9)
                {
                    digitRun.Add(literal);
                }
                else
                {
                    wordValue += literal;
                }
            }
            else if (token.Equals("thousand", StringComparison.OrdinalIgnoreCase))
            {
                total += TakeMultiplier(digitRun, wordValue, MaximumFeetInThousands) * 1000;
                digitRun.Clear();
                wordValue = 0;
                sawScale = true;
            }
            else if (token.Equals("hundred", StringComparison.OrdinalIgnoreCase))
            {
                total += TakeMultiplier(digitRun, wordValue, 99) * 100;
                digitRun.Clear();
                wordValue = 0;
                sawScale = true;
            }
            else
            {
                if (sawScale)
                {
                    return total > 0 ? total : null;
                }

                digitRun.Clear();
                wordValue = 0;
            }
        }

        return sawScale && total > 0 ? total : null;
    }

    private static int TakeMultiplier(List<int> digitRun, int wordValue, int maximum)
    {
        if (wordValue is > 0 && wordValue <= maximum)
        {
            return wordValue;
        }

        for (int length = Math.Min(digitRun.Count, 2); length >= 1; length--)
        {
            int value = 0;
            for (int i = digitRun.Count - length; i < digitRun.Count; i++)
            {
                value = (value * 10) + digitRun[i];
            }

            if (value >= 1 && value <= maximum)
            {
                return value;
            }
        }

        return 1;
    }

    public static string? ParseSpokenDigitRun(string text, int? expectedLength = null)
    {
        ArgumentNullException.ThrowIfNull(text);

        string folded = FoldDigitWords(text);
        var runs = new List<string>();
        var current = new StringBuilder();

        foreach (char c in folded)
        {
            if (char.IsDigit(c))
            {
                current.Append(c);
            }
            else if (c != ' ')
            {
                Flush(runs, current);
            }
        }

        Flush(runs, current);

        if (expectedLength is null)
        {
            return runs.Count > 0 ? runs[0] : null;
        }

        foreach (string run in runs)
        {
            if (run.Length == expectedLength)
            {
                return run;
            }
        }

        return null;

        static void Flush(List<string> target, StringBuilder buffer)
        {
            if (buffer.Length > 0)
            {
                target.Add(buffer.ToString());
                buffer.Clear();
            }
        }
    }

    public static decimal? ParseSpokenFrequency(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string prepared = text
            .Replace("decimal", ".", StringComparison.OrdinalIgnoreCase)
            .Replace("point", ".", StringComparison.OrdinalIgnoreCase)
            .Replace("comma", ".", StringComparison.OrdinalIgnoreCase);

        string folded = FoldDigitWords(prepared);

        var whole = new StringBuilder();
        var fraction = new StringBuilder();
        bool afterSeparator = false;
        bool started = false;

        foreach (char c in folded)
        {
            if (char.IsDigit(c))
            {
                started = true;
                (afterSeparator ? fraction : whole).Append(c);
            }
            else if (c == '.' && started && !afterSeparator)
            {
                afterSeparator = true;
            }
            else if (c != ' ' && started)
            {
                break;
            }
        }

        if (whole.Length is < 2 or > 3)
        {
            return null;
        }

        string combined = fraction.Length > 0
            ? $"{whole}.{fraction}"
            : whole.ToString();

        if (!decimal.TryParse(combined, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value))
        {
            return null;
        }

        return value;
    }

    internal static string[] Tokenize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var tokens = new List<string>();
        var current = new StringBuilder();
        bool? currentIsDigit = null;

        foreach (char c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                bool isDigit = char.IsDigit(c);

                if (current.Length > 0 && currentIsDigit == true && !isDigit)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }

                current.Append(char.ToLowerInvariant(c));
                currentIsDigit = isDigit;
            }
            else
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }

                currentIsDigit = null;

                if (c is '.' or ',')
                {
                    tokens.Add(".");
                }
            }
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return [.. tokens];
    }

    private static bool IsHomophone(string token) => token switch
    {
        "to" or "too" or "for" or "won" or "ate" or "o" or "oh" => true,
        _ => false,
    };
}
