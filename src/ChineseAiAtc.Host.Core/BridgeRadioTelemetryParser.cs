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

    public static bool TryParseV2(
        string? telemetryJson,
        DateTimeOffset observedAt,
        out BridgeRadioV2Telemetry telemetry)
    {
        var empty = new BridgeRadioV2UnitTelemetry(RadioUnit.COM1, null, null, null, null, null, null, null, null);
        telemetry = new BridgeRadioV2Telemetry(null, null, null, null, empty,
            empty with { Unit = RadioUnit.COM2 }, observedAt, Array.Empty<string>());
        if (string.IsNullOrWhiteSpace(telemetryJson))
            return false;

        try
        {
            using var document = JsonDocument.Parse(
                telemetryJson, new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;
            if (root.TryGetProperty("type", out var type)
                && (type.ValueKind != JsonValueKind.String || type.GetString() != "telemetry"))
                return false;

            var issues = new List<string>();
            BridgeRadioV2UnitTelemetry Unit(string index) => new(
                index == "1" ? RadioUnit.COM1 : RadioUnit.COM2,
                Khz(root, $"com{index}Khz", issues),
                Khz(root, $"com{index}StandbyKhz", issues),
                NullableBool(root, $"com{index}Available", issues),
                NullableInt(root, $"com{index}Status", -1, 255, issues),
                NullableInt(root, $"com{index}SpacingMode", 0, 2, issues),
                NullableBool(root, $"com{index}StandbyCommandMapped", issues),
                NullableBool(root, $"com{index}SwapCommandMapped", issues),
                NullableSequence(root, $"com{index}RadioSequence", issues));

            telemetry = new BridgeRadioV2Telemetry(
                NullableSequence(root, "generation", issues),
                ParseTransmit(root, issues),
                NullableBool(root, "radioCommandInputAvailable", issues),
                NullableBool(root, "radioSettlementSupported", issues),
                Unit("1"), Unit("2"), observedAt, issues);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool? NullableBool(JsonElement root, string name, List<string> issues)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return value.GetBoolean();
        issues.Add($"{name} 无效，已按缺测处理。");
        return null;
    }

    private static int? NullableInt(JsonElement root, string name, int minimum, int maximum, List<string> issues)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result)
            || result < minimum || result > maximum)
        {
            issues.Add($"{name} 无效，已按缺测处理。");
            return null;
        }
        return result;
    }

    private static long? NullableSequence(JsonElement root, string name, List<string> issues)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var result) || result <= 0)
        {
            issues.Add($"{name} 无效，已按缺测处理。");
            return null;
        }
        return result;
    }
}

/// <summary>
/// Strict V2 radio telemetry. Every field is nullable: null means missing,
/// stale, malformed or unsupported, never an assumed default.
/// </summary>
public sealed record BridgeRadioV2UnitTelemetry(
    RadioUnit Unit, int? ActiveKhz, int? StandbyKhz, bool? Available,
    int? Status, int? SpacingMode, bool? StandbyCommandMapped,
    bool? SwapCommandMapped, long? ObservationSequence);

public sealed record BridgeRadioV2Telemetry(
    long? ConnectionGeneration, RadioUnit? TransmitRadio,
    bool? CommandInputAvailable, bool? SettlementSupported,
    BridgeRadioV2UnitTelemetry Com1, BridgeRadioV2UnitTelemetry Com2,
    DateTimeOffset ObservedAt, IReadOnlyList<string> Issues);
