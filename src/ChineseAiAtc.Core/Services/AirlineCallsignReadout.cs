using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic text readout for recognized airline callsigns. It is not TTS and does not
/// verify provider pronunciation. Chinese readouts use the catalog's Chinese radio callsign,
/// whose official verification remains pending for some carriers. A trailing flight-letter suffix
/// is read with the ICAO English spelling alphabet, while digits use the requested language.
/// </summary>
public static class AirlineCallsignReadout
{
    private const string ChineseDigits = "洞幺两三四五六七八九";

    private static readonly string[] EnglishDigits =
    [
        "zero", "one", "two", "three", "four",
        "five", "six", "seven", "eight", "nine"
    ];

    private static readonly string[] IcaoAlphabet =
    [
        "ALFA", "BRAVO", "CHARLIE", "DELTA", "ECHO", "FOXTROT",
        "GOLF", "HOTEL", "INDIA", "JULIETT", "KILO", "LIMA",
        "MIKE", "NOVEMBER", "OSCAR", "PAPA", "QUEBEC", "ROMEO",
        "SIERRA", "TANGO", "UNIFORM", "VICTOR", "WHISKEY",
        "X-RAY", "YANKEE", "ZULU"
    ];

    public static bool TryRead(
        string? callsign,
        AtcPhraseologyLanguage language,
        out string readout)
    {
        readout = string.Empty;
        if (!Enum.IsDefined(language)
            || !AirlineCallsignCatalog.TryResolveCallsign(
                callsign, out var airline, out var flightNumber)
            || airline is null)
            return false;

        var digits = flightNumber;
        var suffix = string.Empty;
        if (char.IsLetter(digits[^1]))
        {
            suffix = " " + IcaoAlphabet[digits[^1] - 'A'];
            digits = digits[..^1];
        }

        readout = language switch
        {
            AtcPhraseologyLanguage.Chinese =>
                airline.ChineseRadioCallsign + ReadChineseDigits(digits) + suffix,
            AtcPhraseologyLanguage.English =>
                airline.RadioCallsign + " " + ReadEnglishDigits(digits) + suffix,
            _ => string.Empty
        };
        return readout.Length > 0;
    }

    private static string ReadChineseDigits(string flightNumber) =>
        string.Concat(flightNumber.Select(digit => ChineseDigits[digit - '0']));

    private static string ReadEnglishDigits(string flightNumber) =>
        string.Join(" ", flightNumber.Select(digit => EnglishDigits[digit - '0']));
}
