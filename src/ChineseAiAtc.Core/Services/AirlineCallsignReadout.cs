using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic text readout for recognized airline callsigns. It is not TTS and does not
/// verify provider pronunciation. Chinese short names are the product's existing aliases;
/// official Chinese telephony verification and suffix-letter pronunciation remain pending.
/// </summary>
public static class AirlineCallsignReadout
{
    private const string ChineseDigits = "洞幺两三四五六七八九";

    private static readonly string[] EnglishDigits =
    [
        "zero", "one", "two", "three", "four",
        "five", "six", "seven", "eight", "nine"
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
            || airline is null
            || flightNumber.Any(char.IsLetter))
            return false;

        readout = language switch
        {
            AtcPhraseologyLanguage.Chinese =>
                airline.ChineseShortName + ReadChineseDigits(flightNumber),
            AtcPhraseologyLanguage.English =>
                airline.RadioCallsign + " " + ReadEnglishDigits(flightNumber),
            _ => string.Empty
        };
        return readout.Length > 0;
    }

    private static string ReadChineseDigits(string flightNumber) =>
        string.Concat(flightNumber.Select(digit => ChineseDigits[digit - '0']));

    private static string ReadEnglishDigits(string flightNumber) =>
        string.Join(" ", flightNumber.Select(digit => EnglishDigits[digit - '0']));
}
