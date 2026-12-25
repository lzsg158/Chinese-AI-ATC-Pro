using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// One Bridge telemetry sample's radio fields. Frequencies are the
/// simulator's active/standby values; missing or malformed fields stay
/// unknown instead of being filled from the catalogue.
/// </summary>
public sealed record BridgeRadioTelemetry
{
    public RadioState Com1 { get; init; } = new() { RadioUnit = RadioUnit.COM1 };
    public RadioState Com2 { get; init; } = new() { RadioUnit = RadioUnit.COM2 };
    public RadioUnit? TransmitRadio { get; init; }
    public DateTimeOffset ObservedAt { get; init; }
    public IReadOnlyList<string> Issues { get; init; } = Array.Empty<string>();

    public bool HasRadioData =>
        Com1.ActiveFrequencyMHz is not null || Com1.StandbyFrequencyMHz is not null
        || Com2.ActiveFrequencyMHz is not null || Com2.StandbyFrequencyMHz is not null
        || TransmitRadio is not null;
}

/// <summary>
/// Parses radio fields from the Bridge telemetry JSON. Radio states are
/// fresh for two seconds, matching the Bridge radio protocol.
/// </summary>
public static class BridgeRadioTelemetryParser
{
    public const int MinimumKhz = 118000;
    public const int MaximumKhz = 136995;

    public static bool TryParse(
        string? telemetryJson,
        DateTimeOffset observedAt,
        out BridgeRadioTelemetry telemetry)
    {
        telemetry = new BridgeRadioTelemetry { ObservedAt = observedAt };
        if (string.IsNullOrWhiteSpace(telemetryJson))
            return false;

        try
        {
            using var document = JsonDocument.Parse(
                telemetryJson, new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;

            var issues = new List<string>();
            var com1Active = Khz(root, "com1Khz", issues);
            var com1Standby = Khz(root, "com1StandbyKhz", issues);
            var com2Active = Khz(root, "com2Khz", issues);
            var com2Standby = Khz(root, "com2StandbyKhz", issues);
            var transmit = ParseTransmit(root, issues);

            RadioState State(
                RadioUnit unit,
                int? active,
                int? standby,
                string activeName,
                string standbyName) => new()
            {
                RadioUnit = unit,
                IsAvailable = active is not null,
                ActiveFrequencyMHz = active is { } a ? a / 1000m : null,
                StandbyFrequencyMHz = standby is { } s ? s / 1000m : null,
                ObservedAt = observedAt,
                Detail = active is null
                    ? $"{activeName} 未提供"
                    : standby is null
                        ? $"{standbyName} 未提供"
                        : null
            };

            telemetry = new BridgeRadioTelemetry
            {
                Com1 = State(
                    RadioUnit.COM1, com1Active, com1Standby,
                    "com1Khz", "com1StandbyKhz"),
                Com2 = State(
                    RadioUnit.COM2, com2Active, com2Standby,
                    "com2Khz", "com2StandbyKhz"),
                TransmitRadio = transmit,
                ObservedAt = observedAt,
                Issues = issues
            };
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static int? Khz(JsonElement root, string name, List<string> issues)
    {
        if (!root.TryGetProperty(name, out var value)
            || value.ValueKind == JsonValueKind.Null)
            return null;

        if (value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var khz)
            || khz < MinimumKhz || khz > MaximumKhz)
        {
            issues.Add($"{name} 无效，已按缺测处理。");
            return null;
        }

        return khz;
    }

    private static RadioUnit? ParseTransmit(JsonElement root, List<string> issues)
    {
        if (!root.TryGetProperty("transmitRadio", out var value)
            || value.ValueKind == JsonValueKind.Null)
            return null;

        if (value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var transmit)
            || transmit is not (1 or 2))
        {
            issues.Add("transmitRadio 无效，已按缺测处理。");
            return null;
        }

        return transmit == 1 ? RadioUnit.COM1 : RadioUnit.COM2;
    }
}
