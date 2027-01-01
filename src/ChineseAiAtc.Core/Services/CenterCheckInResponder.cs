using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 区调进入检查应答：FAA 风格 roger、ICAO 风格 identified（可带高度）。
/// 报告高度与预期高度相差超过 100 ft 时询问核实。
/// </summary>
public static class CenterCheckInResponder
{
    public const double AltitudeMismatchFeet = 100;

    public static CenterCheckInResult Respond(
        string callsign,
        double reportedAltitudeFeet,
        double? expectedAltitudeFeet,
        CenterCheckInStyle style = CenterCheckInStyle.Icao)
    {
        var callsignText = string.IsNullOrWhiteSpace(callsign) ? "Aircraft" : callsign.Trim();
        var mismatch = expectedAltitudeFeet is { } expected &&
                       Math.Abs(reportedAltitudeFeet - expected) > AltitudeMismatchFeet;
        var reported = FormatThousands(reportedAltitudeFeet);

        if (style == CenterCheckInStyle.Faa)
        {
            var text = mismatch
                ? $"{callsignText}, roger, verify altitude, expected {FormatThousands(expectedAltitudeFeet!.Value)}"
                : $"{callsignText}, roger";
            return new CenterCheckInResult
            {
                Text = text,
                AltitudeMismatch = mismatch,
                ExpectedAltitudeFeet = expectedAltitudeFeet
            };
        }

        var icao = mismatch
            ? $"{callsignText}, identified, check altitude, expected {FormatThousands(expectedAltitudeFeet!.Value)}"
            : $"{callsignText}, identified, {reported}";
        return new CenterCheckInResult
        {
            Text = icao,
            AltitudeMismatch = mismatch,
            ExpectedAltitudeFeet = expectedAltitudeFeet
        };
    }

    private static string FormatThousands(double feet) =>
        Math.Round(feet).ToString("N0", CultureInfo.InvariantCulture);
}
