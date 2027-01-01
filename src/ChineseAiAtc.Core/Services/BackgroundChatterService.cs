using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 背景无线电通话生成器：按飞行阶段切换从模板中抽取 ATC/飞行员通话，
/// 用来在没有真实联机流量时填充无线电背景。移植自 OpenFrequency
/// core/chatter_generator.py（MIT）；去掉事件总线与 TTS，改为调用方按需生成。
/// </summary>
public sealed class BackgroundChatterService
{
    public const int BackgroundPriority = 3;

    private static readonly (string From, string To, string Key, bool IsAtc)[] Transitions =
    {
        ("PARKED", "PUSHBACK", "pushback_clearance", true),
        ("PUSHBACK", "TAXIING", "taxi_clearance", true),
        ("PARKED", "TAXIING", "taxi_clearance", true),
        ("TAXIING", "TAKEOFF_ROLL", "takeoff_clearance", true),
        ("TAKEOFF_ROLL", "AIRBORNE", "departure_handoff", true),
        ("AIRBORNE", "APPROACH", "approach_clearance", true),
        ("APPROACH", "LANDING", "landing_clearance", true),
        ("LANDING", "VACATING", "vacate_instruction", true),
        ("LANDING", "TAXIING", "vacate_instruction", true)
    };

    private static readonly string[] GhostPrefixes =
    {
        "November", "Alpha", "Bravo", "Charlie", "Delta", "Kilo", "Mike", "Papa", "Romeo", "Sierra"
    };

    private static readonly Dictionary<string, string> AirlineNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CPA"] = "Cathay", ["CSN"] = "China Southern", ["CCA"] = "Air China", ["CES"] = "China Eastern",
        ["UAL"] = "United", ["AAL"] = "American", ["DAL"] = "Delta", ["SWA"] = "Southwest",
        ["BAW"] = "Speedbird", ["DLH"] = "Lufthansa", ["AFR"] = "Air France", ["JAL"] = "Japan Air",
        ["ANA"] = "All Nippon"
    };

    private static readonly string[] Runways = { "01", "09", "18", "27", "36L", "36R", "09L", "09R" };
    private static readonly string[] Taxiways = { "Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot" };
    private static readonly string[] Winds = { "calm", "270 at 5", "180 at 10", "090 at 8", "360 at 12" };
    private static readonly double[] Frequencies = { 118.1, 119.2, 121.9, 124.5 };
    private static readonly int[] Altitudes = { 3000, 4000, 5000, 6000, 10000, 15000 };
    private static readonly string[] AltitudeDiffs = { "same altitude", "1000 above", "500 below" };
    private static readonly Regex SlotRegex = new(@"\{(\w+)\}", RegexOptions.Compiled);

    private readonly Dictionary<string, List<string>> _templates;
    private readonly Random _random;

    public BackgroundChatterService(string? templatesJson = null, Random? random = null)
    {
        _templates = Parse(templatesJson ?? ReadEmbeddedTemplates());
        _random = random ?? new Random();
    }

    public bool Enabled { get; set; } = true;

    public int TemplateCategoryCount => _templates.Count;

    public bool HasCategory(string key) => _templates.ContainsKey(key);

    /// <summary>按状态切换生成一条通话；没有匹配的切换返回 null。</summary>
    public ChatterLine? Generate(
        string? callsign,
        string? oldState,
        string? newState,
        IReadOnlyDictionary<string, string>? context = null)
    {
        if (!Enabled)
        {
            return null;
        }

        string from = NormalizeState(oldState);
        string to = NormalizeState(newState);
        string? key = null;
        bool isAtc = true;
        foreach (var item in Transitions)
        {
            if (item.From == from && item.To == to)
            {
                key = item.Key;
                isAtc = item.IsAtc;
                break;
            }
        }

        if (key is null || !_templates.TryGetValue(key, out var templates) || templates.Count == 0)
        {
            return null;
        }

        string spoken = string.IsNullOrWhiteSpace(callsign) || callsign.Trim().Equals("N/A", StringComparison.OrdinalIgnoreCase)
            ? GenerateGhostCallsign()
            : FormatCallsign(callsign.Trim());
        var slots = BuildSlots(spoken);
        if (context is not null)
        {
            foreach (var pair in context)
            {
                slots[pair.Key] = pair.Value;
            }
        }

        string template = templates[_random.Next(templates.Count)];
        string text = SlotRegex.Replace(template, match =>
            slots.TryGetValue(match.Groups[1].Value, out var value) ? value : match.Value);

        return new ChatterLine
        {
            Text = text,
            IsAtc = isAtc,
            Callsign = spoken,
            NewState = to
        };
    }

    public IReadOnlyList<string> AvailableTransitions() =>
        Transitions.Select(t => $"{t.From}->{t.To}:{t.Key}").ToArray();

    public static string NormalizeState(string? state)
    {
        string value = (state ?? string.Empty).Trim().ToUpperInvariant();
        return value.Replace(' ', '_').Replace('-', '_');
    }

    private Dictionary<string, string> BuildSlots(string spokenCallsign) => new()
    {
        ["callsign"] = spokenCallsign,
        ["rwy"] = Pick(Runways),
        ["taxiway"] = Pick(Taxiways),
        ["wind"] = Pick(Winds),
        ["freq"] = Pick(Frequencies).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
        ["hdg"] = (_random.Next(1, 37) * 10).ToString("000"),
        ["alt"] = Pick(Altitudes).ToString(),
        ["oclock"] = _random.Next(1, 13).ToString(),
        ["distance"] = _random.Next(2, 11).ToString(),
        ["alt_diff"] = Pick(AltitudeDiffs)
    };

    private T Pick<T>(T[] values) => values[_random.Next(values.Length)];

    private string GenerateGhostCallsign()
    {
        string prefix = GhostPrefixes[_random.Next(GhostPrefixes.Length)];
        return $"{prefix} {_random.Next(0, 10)}{_random.Next(0, 10)}{_random.Next(0, 10)}";
    }

    private static string FormatCallsign(string callsign)
    {
        if (callsign.Length > 3 && AirlineNames.TryGetValue(callsign[..3], out var airline))
        {
            return $"{airline} {callsign[3..]}";
        }

        return callsign;
    }

    private static Dictionary<string, List<string>> Parse(string json)
    {
        var templates = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return templates;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                var list = new List<string>();
                foreach (var item in property.Value.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } text)
                    {
                        list.Add(text);
                    }
                }

                if (list.Count > 0)
                {
                    templates[property.Name] = list;
                }
            }
        }
        catch (JsonException)
        {
            // 坏模板当空表处理，不抛给调用方。
        }

        return templates;
    }

    private static string ReadEmbeddedTemplates()
    {
        Assembly assembly = typeof(BackgroundChatterService).Assembly;
        string? name = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("chatter-templates.json", StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            return "{}";
        }

        using Stream stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
