using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChineseAiAtc.Core.Services;

public sealed record RoutePreviewTerminal(
    string PositionId, string DisplayName, string FrequencyId, int ChannelKHz);

public sealed record RoutePreviewRow(
    int LegIndex, string FromFixId, string ToFixId, string PositionId,
    string DisplayName, string FrequencyId, int ChannelKHz);

public sealed record RoutePreviewResult(
    bool IsReady, string RouteKey, IReadOnlyList<RoutePreviewRow> Rows,
    IReadOnlyList<string> Diagnostics, RoutePreviewTerminal? Departure, RoutePreviewTerminal? Approach);

/// <summary>
/// Joins a resolved flight plan to a reviewed simulation pilot package for display only.
/// Both review pins must come from the same trusted publication, not the input files.
/// This service cannot activate a plan, issue clearance or access radios.
/// </summary>
public static class RoutePreviewService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    };

    public static RoutePreviewResult Preview(RoutePlan? route, ReviewedRouteCatalog? catalog,
        ReadOnlyMemory<byte> channelBytes, string? expectedChannelsSha256)
    {
        var key = string.Empty;
        RoutePreviewResult Block(string message) =>
            new(false, key, Array.Empty<RoutePreviewRow>(), new[] { message }, null, null);

        if (catalog is null)
            return Block("CATALOG_REQUIRED: 缺少独立核验的航线目录。");
        if (route?.Legs is null || route.DeparturePositionId is null || route.ApproachPositionId is null)
            return Block("TERMINALS_REQUIRED: 预览需要航段及明确的离场、进近席位。");

        // Validate and render the same ordered occurrences, not a later view of a caller-owned list.
        var plan = route with { Legs = Array.AsReadOnly(route.Legs.ToArray()) };
        var coverage = catalog.Check(plan);
        key = coverage.RouteKey;
        if (!coverage.IsReady)
            return new(false, key, Array.Empty<RoutePreviewRow>(), coverage.Diagnostics, null, null);

        if (expectedChannelsSha256 is not { Length: 64 } || !expectedChannelsSha256.All(Uri.IsHexDigit))
            return Block("CHANNEL_PIN_REQUIRED: 缺少频道表的独立审核摘要或格式无效。");
        if (channelBytes.Length is 0 or > ReviewedRouteCatalog.MaxBytes)
            return Block("CHANNEL_SIZE: 频道表为空或超过 2 MiB。");

        var owned = channelBytes.ToArray();
        if (!Convert.ToHexString(SHA256.HashData(owned)).Equals(expectedChannelsSha256,
                StringComparison.OrdinalIgnoreCase))
            return Block("CHANNEL_PIN_MISMATCH: 频道表与审核版本不一致。");

        PilotChannels? data;
        try
        {
            using var document = JsonDocument.Parse(owned, new JsonDocumentOptions { MaxDepth = 16 });
            ReviewedRouteCatalog.CheckMembers(document.RootElement);
            data = document.RootElement.Deserialize<PilotChannels>(Options);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            return Block("CHANNEL_JSON: 频道表格式无效或有重复字段。");
        }

        if (data is null || data.SchemaVersion != 1 || data.FrequencyVersion != catalog.FrequencyVersion ||
            data.Mode != "offline-simulation-pilot" || data.RuntimeEnabled is not false ||
            data.Allocations is not { Length: > 0 })
            return Block("CHANNEL_SCOPE: 只接受同版本、明确禁用运行时的离线模拟频道表。");

        // The pilot schema has one channel per position. Avoid picking the first terminal by label.
        var byPosition = new Dictionary<string, Allocation>(StringComparer.Ordinal);
        var numbers = new HashSet<int>();
        var references = catalog.FrequencyReferences;
        if (references.Count != data.Allocations.Length)
            return Block("CHANNEL_COUNT: 频道表和审核目录条目数不同。");

        foreach (var item in data.Allocations)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.PositionId) ||
                string.IsNullOrWhiteSpace(item.FrequencyId) ||
                string.IsNullOrWhiteSpace(item.DisplayName) || item.DisplayName.Any(char.IsControl) ||
                item.Origin != "project-authored-fictional" ||
                item.Role is not ("departure" or "acc" or "approach") ||
                item.SpacingKHz != 25 || item.ChannelKHz is < 118000 or > 136990 ||
                (item.ChannelKHz - 118000) % 25 != 0 || !numbers.Add(item.ChannelKHz) ||
                !byPosition.TryAdd(item.PositionId, item))
                return Block("CHANNEL_INVALID: 席位、名称、来源或模拟频道有缺项或冲突。");
        }

        foreach (var reference in references)
            if (!byPosition.TryGetValue(reference.PositionId, out var entry) ||
                entry.FrequencyId != reference.FrequencyId || entry.Origin != reference.Origin)
                return Block("CHANNEL_REFERENCE: 频道条目与审核目录的席位或来源不一致。");

        if (!byPosition.TryGetValue(route.DeparturePositionId, out var departure) ||
            departure.Role != "departure" ||
            !byPosition.TryGetValue(route.ApproachPositionId, out var approach) ||
            approach.Role != "approach")
            return Block("CHANNEL_TERMINAL: 未找到与离场或进近职责一致的频道。");

        var rows = new List<RoutePreviewRow>(coverage.Assignments.Count);
        foreach (var assigned in coverage.Assignments)
        {
            if (!byPosition.TryGetValue(assigned.PositionId, out var item) || item.Role != "acc" ||
                item.FrequencyId != assigned.FrequencyId)
                return Block($"CHANNEL_ASSIGNMENT leg[{assigned.LegIndex}]: 区调频道或席位职责不匹配。");
            var leg = plan.Legs[assigned.LegIndex];
            rows.Add(new(assigned.LegIndex, leg.FromFixId, leg.ToFixId, assigned.PositionId,
                item.DisplayName, assigned.FrequencyId, item.ChannelKHz));
        }

        return new(true, key, rows.AsReadOnly(), Array.Empty<string>(),
            Terminal(departure), Terminal(approach));
    }

    private static RoutePreviewTerminal Terminal(Allocation item) =>
        new(item.PositionId, item.DisplayName, item.FrequencyId, item.ChannelKHz);

    // Nullable bool is deliberate: absent and null are not an explicit offline-only declaration.
    private sealed record PilotChannels(int SchemaVersion, string FrequencyVersion, string Mode,
        bool? RuntimeEnabled, Allocation[] Allocations);

    private sealed record Allocation(string PositionId, string FrequencyId, string DisplayName,
        string Role, string Origin, int ChannelKHz, int SpacingKHz);
}
