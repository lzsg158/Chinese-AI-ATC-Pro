using System.Globalization;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 按美式（FAA）与 ICAO 方言渲染话术模板，并在两种方言之间转换固定措辞。
/// 仅做措辞差异，不生成或放宽任何管制许可。
/// </summary>
public sealed class PhraseologyDialectRenderer
{
    private static readonly Dictionary<string, (string Icao, string Faa)> Templates =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["line_up_and_wait"] = ("{0}, line up and wait runway {1}", "{0}, position and hold runway {1}"),
            ["takeoff_clearance"] = ("{0}, runway {1}, cleared for takeoff", "{0}, runway {1}, cleared for takeoff"),
            ["takeoff_clearance_wind"] = ("{0}, runway {1}, wind {2}, cleared for takeoff", "{0}, runway {1}, wind {2}, cleared for takeoff"),
            ["climb_and_maintain"] = ("{0}, climb and maintain {1}", "{0}, climb and maintain {1}"),
            ["descend_and_maintain"] = ("{0}, descend and maintain {1}", "{0}, descend and maintain {1}"),
            ["altimeter"] = ("{0}, QNH {1}", "{0}, altimeter {1}"),
            ["contact"] = ("{0}, contact {1} on {2}", "{0}, contact {1} on {2}"),
            ["standby"] = ("{0}, standby", "{0}, standby"),
            ["say_again"] = ("{0}, say again", "{0}, say again"),
            ["go_around"] = ("{0}, go around, climb {1}", "{0}, go around, climb {1}"),
            ["roger"] = ("{0}, roger", "{0}, roger"),
            ["wind"] = ("{0}, wind {1} at {2}", "{0}, wind {1} at {2}"),
            ["squawk"] = ("{0}, squawk {1}", "{0}, squawk {1}"),
            ["hold_short"] = ("{0}, hold short of runway {1}", "{0}, hold short of runway {1}"),
            ["expected_approach"] = ("{0}, expect {1} approach runway {2}", "{0}, expect {1} approach runway {2}")
        };

    private static readonly (string From, string To)[] IcaoToFaa =
    [
        ("line up and wait", "position and hold"),
        ("QNH", "altimeter")
    ];

    private static readonly (string From, string To)[] FaaToIcao =
    [
        ("position and hold", "line up and wait"),
        ("altimeter", "QNH")
    ];

    public PhraseologyDialectRenderer(PhraseologyDialect dialect = PhraseologyDialect.Icao) => Dialect = dialect;

    public PhraseologyDialect Dialect { get; }

    public static IReadOnlyList<string> Keys { get; } =
        Templates.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray();

    public static bool Supports(string? key) => key is not null && Templates.ContainsKey(key);

    public string Render(string key, params object?[] args) => RenderFor(Dialect, key, args);

    public static string RenderFor(PhraseologyDialect dialect, string key, params object?[] args)
    {
        if (!Templates.TryGetValue(key, out var template))
            throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown phraseology template key.");
        var text = dialect == PhraseologyDialect.Faa ? template.Faa : template.Icao;
        return args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
    }

    /// <summary>把文本中的方言专属措辞改为目标方言。</summary>
    public static string Adapt(string? text, PhraseologyDialect dialect)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
        var pairs = dialect == PhraseologyDialect.Faa ? IcaoToFaa : FaaToIcao;
        var result = text;
        foreach (var (from, to) in pairs)
        {
            result = Regex.Replace(result, Regex.Escape(from), to, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        return result;
    }
}
