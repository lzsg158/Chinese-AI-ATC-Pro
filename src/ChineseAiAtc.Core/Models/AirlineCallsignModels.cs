namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Seeded Chinese carrier identity. This is a partial library for the carriers already
/// recognized by the Chinese phraseology parser, not the complete national airline list.
/// </summary>
public sealed record AirlineCallsign(
    string ChineseName,
    string ChineseShortName,
    string ChineseRadioCallsign,
    string EnglishName,
    string IcaoCode,
    string IataCode,
    string RadioCallsign);
