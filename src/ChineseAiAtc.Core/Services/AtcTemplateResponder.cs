using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 常见意图的确定性英文模板应答（移植 OpenFrequency core/atc_template_responder.py，MIT）。
/// 机场偏好跑道与频率由调用方注入；无数据时按原实现输出 N/A 或缺省值，不猜测。
/// </summary>
public sealed class AtcTemplateResponder
{
    private readonly Func<string, string?> _preferredRunway;
    private readonly Func<string, string, string?> _frequencyFor;

    public AtcTemplateResponder(
        Func<string, string?>? preferredRunway = null,
        Func<string, string, string?>? frequencyFor = null)
    {
        _preferredRunway = preferredRunway ?? (_ => "N/A");
        _frequencyFor = frequencyFor ?? ((_, _) => null);
    }

    public string? Respond(string intent, AtcTemplateContext context, AtcRouterEntities? entities = null)
    {
        string callsign = string.IsNullOrWhiteSpace(context.Callsign) ? "Aircraft" : context.Callsign;
        string role = string.IsNullOrWhiteSpace(context.Role) ? "ATC" : context.Role;
        string airport = (context.CurrentAirport ?? context.Origin ?? "N/A").ToUpperInvariant();

        switch (intent)
        {
            case "say_again":
                return $"{callsign}, say again.";

            case "with_atis":
            {
                string? info = entities?.Atis;
                if (Has(role, "Clearance"))
                {
                    return info is null
                        ? $"{callsign}, clearance on request."
                        : $"{callsign}, information {info} received, clearance on request.";
                }

                if (Has(role, "Ground"))
                {
                    return info is null
                        ? $"{callsign}, roger, taxi request acknowledged."
                        : $"{callsign}, information {info} received, taxi request acknowledged.";
                }

                return Has(role, "Tower") ? $"{callsign}, roger, continue." : $"{callsign}, roger.";
            }

            case "readback_ack":
                return string.Empty;

            case "request_ifr_clearance" when Has(role, "Clearance"):
            {
                string destination = string.IsNullOrWhiteSpace(context.Destination) ? "N/A" : context.Destination!;
                string route = string.IsNullOrWhiteSpace(context.Route) ? "N/A" : context.Route!;
                string sid = route == "N/A"
                    ? "flight planned route"
                    : route.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "flight planned route";
                string squawk = SquawkForCallsign(callsign);
                string runway = _preferredRunway(airport) ?? "N/A";
                return $"{callsign}, cleared to {destination} via {sid}, runway {runway}, squawk {squawk}.";
            }

            case "request_pushback" when Has(role, "Ground"):
                return $"{callsign}, pushback approved, face west.";

            case "request_taxi" when Has(role, "Ground"):
            {
                string runway = _preferredRunway(airport) ?? "N/A";
                string taxiRoute = string.Join(", ", context.GroundTaxiways.Take(8));
                return taxiRoute.Length > 0
                    ? $"{callsign}, taxi to runway {runway} via {taxiRoute}, hold short runway {runway}."
                    : $"{callsign}, taxi to runway {runway}, hold short runway {runway}.";
            }

            case "ready_departure" when Has(role, "Tower"):
            {
                string runway = _preferredRunway(airport) ?? "N/A";
                return $"{callsign}, runway {runway}, line up and wait.";
            }

            case "ready_departure" when Has(role, "Ground"):
            {
                string? tower = _frequencyFor(airport, "Tower");
                return string.IsNullOrWhiteSpace(tower)
                    ? $"{callsign}, contact tower."
                    : $"{callsign}, contact tower on {tower}.";
            }

            case "request_climb":
                return context.CruiseAltitudeFeet > 0
                    ? $"{callsign}, climb and maintain {context.CruiseAltitudeFeet}."
                    : $"{callsign}, climb and maintain flight planned altitude.";

            case "request_descent":
                return Has(role, "Approach")
                    ? $"{callsign}, descend and maintain 5000."
                    : $"{callsign}, descend and maintain flight level 240.";

            case "initial_checkin":
            {
                if (Has(role, "Approach") || Has(role, "Departure") || Has(role, "Center"))
                {
                    return $"{callsign}, radar contact.";
                }

                if (Has(role, "Tower"))
                {
                    string runway = entities?.Runway ?? _preferredRunway(airport) ?? "N/A";
                    return $"{callsign}, continue approach runway {runway}.";
                }

                return null;
            }

            default:
                return null;
        }
    }

    /// <summary>呼号稳定哈希取 4 位八进制应答机编码；0000 回退为 1201（与上游一致）。</summary>
    public static string SquawkForCallsign(string callsign)
    {
        string source = string.IsNullOrEmpty(callsign) ? "Aircraft" : callsign;
        byte[] digest = SHA1.HashData(Encoding.UTF8.GetBytes(source));
        string hex = Convert.ToHexString(digest)[..6];
        int value = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture) % 4096;
        string octal = Convert.ToString(value, 8).PadLeft(4, '0');
        string squawk = octal.Length > 4 ? octal[^4..] : octal;
        return squawk == "0000" ? "1201" : squawk;
    }

    private static bool Has(string role, string word) =>
        role.Contains(word, StringComparison.OrdinalIgnoreCase);
}
