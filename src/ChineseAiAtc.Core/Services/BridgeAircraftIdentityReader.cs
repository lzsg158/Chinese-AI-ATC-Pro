using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// MOD-15: reads the current user-aircraft TITLE from Bridge telemetry. It does
/// not classify default/paid/modified add-ons and does not infer capabilities.
/// Stale or malformed telemetry is rejected rather than reused as identity.
/// </summary>
public static class BridgeAircraftIdentityReader
{
    public const int MaxTitleLength = 256;
    public const double MaximumTelemetryAgeSeconds = 6.0;

    public static BridgeAircraftIdentity Read(BridgeTelemetryObservation? telemetry)
    {
        if (telemetry is null)
            return new() { Message = "未收到当前 Bridge 遥测，未识别机模；不沿用旧标题。" };
        var age = telemetry.CurrentAgeSeconds;
        if (!double.IsFinite(age) || age < 0 || age > MaximumTelemetryAgeSeconds)
            return new() { Message = "Bridge 遥测已过期或时间戳异常，未识别机模；不沿用旧标题。" };
        return FromJson(telemetry.Json, telemetry.ProcessInstance, telemetry.Generation);
    }

    public static BridgeAircraftIdentity FromJson(string? telemetryJson,
        Guid processInstance = default, ulong generation = 0)
    {
        if (string.IsNullOrWhiteSpace(telemetryJson) || telemetryJson.Length > 65536)
            return new() { Message = "遥测中没有可读取的机模标题。" };
        try
        {
            using var document = JsonDocument.Parse(telemetryJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("aircraft", out var aircraft)
                || aircraft.ValueKind != JsonValueKind.String)
                return new() { Message = "遥测中没有机模标题字段，未猜测机型。" };
            var title = aircraft.GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(title) || title.Length > MaxTitleLength
                || title.Any(char.IsControl))
                return new() { Message = "机模标题缺失或格式非法，未猜测机型。" };
            return new()
            {
                Title = title,
                ProcessInstance = processInstance,
                Generation = generation,
                Message = "已从当前 Bridge 遥测读取机模标题；付费/修改版分类、授权和能力仍需独立确认。"
            };
        }
        catch (JsonException)
        {
            return new() { Message = "Bridge 遥测格式非法，未识别机模。" };
        }
    }
}
