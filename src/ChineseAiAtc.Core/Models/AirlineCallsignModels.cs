namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Chinese public-transport carrier identity. ICAO, IATA and voiced radio callsigns are
/// stored separately so IATA two-letter codes are never treated as voice callsigns.
/// <see cref="ChineseShortName"/> is empty when no common abbreviation has been recorded.
/// <see cref="RadioAliases"/> holds corroborated alternative English telephony designators.
/// <see cref="Source"/> records where the callsign identity was cross-checked.
/// </summary>
public sealed record AirlineCallsign(
    string ChineseName,
    string ChineseShortName,
    string ChineseRadioCallsign,
    string EnglishName,
    string IcaoCode,
    string IataCode,
    string RadioCallsign)
{
    public IReadOnlyList<string> RadioAliases { get; init; } = Array.Empty<string>();

    public string Source { get; init; } = string.Empty;
}
