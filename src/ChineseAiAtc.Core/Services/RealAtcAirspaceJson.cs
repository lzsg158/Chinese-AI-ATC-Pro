using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// JSON reader/writer for data/real-atc-airspace.json.
/// </summary>
public static class RealAtcAirspaceJson
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    public static AtcAirspacePlan Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<AtcAirspacePlan>(json, Options)
            ?? throw new JsonException("现实 ATC 管制区划 JSON 为空或无法解析。");
    }

    public static string Serialize(AtcAirspacePlan plan, bool indented = true)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var options = new JsonSerializerOptions(Options) { WriteIndented = indented };
        return JsonSerializer.Serialize(plan, options);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
