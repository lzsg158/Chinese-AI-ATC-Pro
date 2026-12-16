using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// An immutable copy of one offline publication. The caller must obtain the expected
/// SHA-256 from a separately trusted review record, never from the candidate file.
/// The digest proves byte identity only, not the reviewer's authority or currency.
/// </summary>
public sealed class ReviewedRouteCatalog
{
    public const int MaxBytes = 2 * 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    };

    private readonly Snapshot _snapshot;

    private ReviewedRouteCatalog(string digest, Snapshot snapshot)
    {
        Sha256 = digest;
        _snapshot = snapshot;
    }

    public string Sha256 { get; }
    public string CoverageVersion => _snapshot.CoverageVersion;
    public string FrequencyVersion => _snapshot.FrequencyVersion;

    // Expose only immutable frequency references; sidecar consumers may not edit the snapshot.
    internal IReadOnlyList<RouteFrequency> FrequencyReferences => Array.AsReadOnly(_snapshot.Frequencies);

    public static ReviewedRouteCatalog? Load(ReadOnlyMemory<byte> bytes, string? expectedSha256,
        out string diagnostic)
    {
        if (!IsDigest(expectedSha256))
        {
            diagnostic = "PIN_REQUIRED: 缺少独立审核记录中的 SHA-256 或格式无效。";
            return null;
        }
        if (bytes.Length is 0 or > MaxBytes)
        {
            diagnostic = "INVALID_SIZE: 目录为空或超过 2 MiB。";
            return null;
        }

        // Hash and parse the very same copy, even if the caller reuses its buffer.
        var owned = bytes.ToArray();
        var digest = Convert.ToHexString(SHA256.HashData(owned));
        if (!string.Equals(digest, expectedSha256, StringComparison.OrdinalIgnoreCase))
        {
            diagnostic = "PIN_MISMATCH: 目录与独立审核摘要不一致。";
            return null;
        }

        try
        {
            using var json = JsonDocument.Parse(owned, new JsonDocumentOptions { MaxDepth = 16 });
            CheckMembers(json.RootElement);
            var data = json.RootElement.Deserialize<Snapshot>(Options);
            if (data is null || !IsConsistent(data))
            {
                diagnostic = "INVALID_CATALOG: 版本、原创频率、交接或逐段配置不完整或有冲突。";
                return null;
            }
            diagnostic = string.Empty;
            return new ReviewedRouteCatalog(digest, data);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            diagnostic = "INVALID_JSON: 目录格式不符、字段重复或缺少必填字段。";
            return null;
        }
    }

    /// <summary>Still requires the exact resolved plan; loading a catalogue never issues a clearance.</summary>
    public RouteCoverageResult Check(RoutePlan? route) =>
        RouteCoverageValidator.Validate(route, _snapshot.CoverageVersion, _snapshot.FrequencyVersion,
            _snapshot.Definitions, _snapshot.Frequencies, _snapshot.Edges);

    internal static void CheckMembers(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in value.EnumerateArray())
                CheckMembers(child);
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in value.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new JsonException();
                CheckMembers(property.Value);
            }
            // .NET 8 defaults an omitted positional int to zero. An omitted index must
            // never silently become an assignment for the first interval.
            if (value.TryGetProperty("assignments", out var assignments)
                && assignments.ValueKind == JsonValueKind.Array)
                foreach (var item in assignments.EnumerateArray())
                    if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("legIndex", out _))
                        throw new JsonException();
        }
    }

    private static bool IsConsistent(Snapshot data)
    {
        if (data.SchemaVersion != 1 || !IsId(data.CoverageVersion) || !IsId(data.FrequencyVersion) ||
            data.Definitions is not { Length: > 0 } || data.Frequencies is not { Length: > 0 } ||
            data.Edges is null)
            return false;

        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var frequency in data.Frequencies)
            if (frequency is null || !IsId(frequency.FrequencyId) || !IsId(frequency.PositionId) ||
                frequency.Origin != "project-authored-fictional" ||
                !owners.TryAdd(frequency.FrequencyId, frequency.PositionId))
                return false;

        var edges = new HashSet<(string From, string To)>();
        foreach (var edge in data.Edges)
            if (edge is null || !IsId(edge.FromPositionId) || !IsId(edge.ToPositionId) ||
                edge.FromPositionId == edge.ToPositionId ||
                !edges.Add((edge.FromPositionId, edge.ToPositionId)))
                return false;

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var definition in data.Definitions)
        {
            if (definition is null || !IsDigest(definition.RouteKey) ||
                definition.RouteKey != definition.RouteKey.ToUpperInvariant() ||
                !keys.Add(definition.RouteKey) || definition.CoverageVersion != data.CoverageVersion ||
                definition.FrequencyVersion != data.FrequencyVersion ||
                definition.Assignments is not { Count: > 0 })
                return false;

            var assignments = new RouteAssignment[definition.Assignments.Count];
            foreach (var row in definition.Assignments)
            {
                if (row is null || row.LegIndex < 0 || row.LegIndex >= assignments.Length ||
                    assignments[row.LegIndex] is not null || !IsId(row.FrequencyId) ||
                    !owners.TryGetValue(row.FrequencyId, out var owner) || owner != row.PositionId)
                    return false;
                assignments[row.LegIndex] = row;
            }
            for (var i = 1; i < assignments.Length; i++)
            {
                var from = assignments[i - 1];
                var to = assignments[i];
                if (from.PositionId == to.PositionId
                    ? from.FrequencyId != to.FrequencyId
                    : !edges.Contains((from.PositionId, to.PositionId)))
                    return false;
            }
        }
        return true;
    }

    private static bool IsDigest(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);

    private static bool IsId(string? value) =>
        !string.IsNullOrEmpty(value) &&
        !value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || char.IsSurrogate(c));

    private sealed record Snapshot(
        int SchemaVersion, string CoverageVersion, string FrequencyVersion,
        RouteCoverageDefinition[] Definitions, RouteFrequency[] Frequencies, RouteEdge[] Edges);
}
