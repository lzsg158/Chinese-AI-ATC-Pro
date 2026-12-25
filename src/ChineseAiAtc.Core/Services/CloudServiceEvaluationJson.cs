using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// JSON reader/writer for the monthly cloud-service cost evaluation record (R16.10).
/// </summary>
public static class CloudServiceEvaluationJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static CloudServiceEvaluation Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<CloudServiceEvaluation>(json, Options)
            ?? throw new JsonException("云服务成本评估 JSON 为空或无法解析。");
    }

    public static string Serialize(CloudServiceEvaluation evaluation)
    {
        ArgumentNullException.ThrowIfNull(evaluation);
        return JsonSerializer.Serialize(evaluation, Options);
    }
}
