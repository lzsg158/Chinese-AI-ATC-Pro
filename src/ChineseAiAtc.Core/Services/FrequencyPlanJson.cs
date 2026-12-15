using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// JSON reader/writer for data/frequency-plan.json and its versioned schema.
/// </summary>
public static class FrequencyPlanJson
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    public static FrequencyPlan Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<FrequencyPlan>(json, Options)
            ?? throw new JsonException("频率目录 JSON 为空或无法解析。");
    }

    public static async Task<FrequencyPlan> DeserializeAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return await JsonSerializer.DeserializeAsync<FrequencyPlan>(
            stream,
            Options,
            cancellationToken).ConfigureAwait(false)
            ?? throw new JsonException("频率目录 JSON 为空或无法解析。");
    }

    public static string Serialize(FrequencyPlan plan, bool indented = true)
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
