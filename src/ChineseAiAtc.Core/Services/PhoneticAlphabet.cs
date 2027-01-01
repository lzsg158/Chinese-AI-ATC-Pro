using System.Text;

namespace ChineseAiAtc.Core.Services;

/// <summary>
///  NATO 音标字母表的拼写与反解析（移植自 StormATC Domain/Phraseology/PhoneticAlphabet.cs，MIT）。
/// </summary>
public static class PhoneticAlphabet
{
    private static readonly string[] Letters =
    [
        "Alfa", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel", "India",
        "Juliett", "Kilo", "Lima", "Mike", "November", "Oscar", "Papa", "Quebec", "Romeo",
        "Sierra", "Tango", "Uniform", "Victor", "Whiskey", "Xray", "Yankee", "Zulu",
    ];

    private static readonly Dictionary<string, char> WordToLetter = new(StringComparer.OrdinalIgnoreCase)
    {
        ["alfa"] = 'A', ["alpha"] = 'A',
        ["bravo"] = 'B',
        ["charlie"] = 'C',
        ["delta"] = 'D',
        ["echo"] = 'E',
        ["foxtrot"] = 'F', ["fox"] = 'F',
        ["golf"] = 'G',
        ["hotel"] = 'H',
        ["india"] = 'I',
        ["juliett"] = 'J', ["juliet"] = 'J',
        ["kilo"] = 'K',
        ["lima"] = 'L',
        ["mike"] = 'M',
        ["november"] = 'N',
        ["oscar"] = 'O',
        ["papa"] = 'P',
        ["quebec"] = 'Q',
        ["romeo"] = 'R',
        ["sierra"] = 'S',
        ["tango"] = 'T',
        ["uniform"] = 'U',
        ["victor"] = 'V',
        ["whiskey"] = 'W', ["whisky"] = 'W',
        ["xray"] = 'X', ["x-ray"] = 'X',
        ["yankee"] = 'Y',
        ["zulu"] = 'Z',
    };

    private static readonly Dictionary<string, string> NamedTaxiwaySegments = new(StringComparer.OrdinalIgnoreCase)
    {
        ["apron"] = "apron",
        ["ramp"] = "ramp",
        ["taxilane"] = "taxilane",
        ["inner"] = "inner",
        ["outer"] = "outer",
    };

    public static string ForLetter(char letter)
    {
        char upper = char.ToUpperInvariant(letter);
        return upper is >= 'A' and <= 'Z'
            ? Letters[upper - 'A']
            : letter.ToString();
    }

    public static string SpellOut(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var parts = new List<string>(value.Length);
        foreach (char c in value)
        {
            if (char.IsLetter(c))
            {
                parts.Add(ForLetter(c));
            }
            else if (char.IsDigit(c))
            {
                parts.Add(SpokenNumbers.DigitsIndividually(c.ToString()));
            }
        }

        return string.Join(' ', parts);
    }

    public static string ExtractLetters(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var builder = new StringBuilder();
        foreach (string token in SpokenNumbers.Tokenize(text))
        {
            if (WordToLetter.TryGetValue(token, out char letter))
            {
                builder.Append(letter);
            }
            else if (token.Length == 1 && char.IsLetter(token[0]))
            {
                builder.Append(char.ToUpperInvariant(token[0]));
            }
        }

        return builder.ToString();
    }

    public static IReadOnlyList<string> ExtractTaxiwayIdentifiers(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string[] tokens = SpokenNumbers.Tokenize(text);
        var identifiers = new List<string>();

        for (int index = 0; index < tokens.Length; index++)
        {
            string token = tokens[index];

            if (NamedTaxiwaySegments.TryGetValue(token, out string? namedSegment))
            {
                identifiers.Add(namedSegment);
                continue;
            }

            if (IsCompactTaxiwayIdentifier(token))
            {
                identifiers.Add(token.ToUpperInvariant());
                continue;
            }

            bool isLetter =
                WordToLetter.TryGetValue(token, out char letter)
                || (token.Length == 1
                    && char.IsLetter(token[0])
                    && AssignUppercase(token[0], out letter));

            if (!isLetter)
            {
                continue;
            }

            var identifier = new StringBuilder().Append(letter);
            int digitIndex = index + 1;
            while (digitIndex < tokens.Length
                && identifier.Length <= 2
                && TryGetDigit(tokens[digitIndex], out char digit))
            {
                identifier.Append(digit);
                digitIndex++;
            }

            identifiers.Add(identifier.ToString());
            index = digitIndex - 1;
        }

        return identifiers;

        static bool AssignUppercase(char value, out char upper)
        {
            upper = char.ToUpperInvariant(value);
            return true;
        }

        static bool TryGetDigit(string token, out char digit)
        {
            string folded = SpokenNumbers.FoldDigitWords(token);
            if (folded.Length == 1 && char.IsDigit(folded[0]))
            {
                digit = folded[0];
                return true;
            }

            digit = default;
            return false;
        }

        static bool IsCompactTaxiwayIdentifier(string token) =>
            token.Length is >= 2 and <= 4
            && token.All(char.IsLetterOrDigit)
            && token.Any(char.IsLetter)
            && token.Any(char.IsDigit);
    }

    public static bool TryGetLetter(string word, out char letter) =>
        WordToLetter.TryGetValue(word, out letter);
}
