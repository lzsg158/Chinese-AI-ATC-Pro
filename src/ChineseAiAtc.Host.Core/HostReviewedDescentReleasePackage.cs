using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Only the reviewed package embedded at build time can become the default
/// source. No mutable file in AppData, OFP, terrain probe, or downloaded
/// response can opt itself into trust. Maintainers must approve records and
/// their simulation-only separation policy before building a new release.
/// </summary>
public sealed record HostReviewedDescentReleasePackage(
    HostReviewedDescentCorridorSource? Source, TrafficSeparationPolicy? Policy, string Message)
{
    private const string ResourceName = "ChineseAiAtc.Host.Core.ReviewedDescentCorridors.json";
    private const int MaxBytes = 1024 * 1024;
    private const int MaxCorridors = 1024;
    public bool Enabled => Source is not null && Policy is { IsValid: true };

    private static readonly string[] RootFields = ["schemaVersion", "reviewId", "policy", "corridors"];
    private static readonly string[] PolicyFields =
    [
        "requiredCoverageRadiusMeters", "airborneMinimumHorizontalMeters", "airborneMinimumVerticalFeet",
        "groundMinimumHorizontalMeters", "predictionHorizonSeconds", "maximumSnapshotAgeSeconds",
        "maximumSampleAgeSeconds", "maximumAlignmentSeconds", "movingTrackMinimumGroundSpeedKnots"
    ];
    private static readonly string[] CorridorFields =
    [
        "planSha256", "routeId", "segmentIndex", "segmentId", "targetAltitudeFeet",
        "minimumSafeAltitudeFeet", "entryLatitude", "entryLongitude", "entryRadiusNm",
        "terrainEvidenceId", "procedureEvidenceId", "reviewedAtUtc", "expiresAtUtc"
    ];
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8,
        IgnoreReadOnlyProperties = true
    };

    public static HostReviewedDescentReleasePackage LoadBundled()
    {
        // Resource bytes are coupled to the published assembly. This is not
        // an independent review signature; the build/release owner is the
        // trust boundary, as for the rest of the project-authored data.
        try
        {
            using var stream = typeof(HostReviewedDescentReleasePackage).Assembly
                .GetManifestResourceStream(ResourceName);
            if (stream is null || stream.Length is <= 0 or > MaxBytes)
                return Disabled("内置下降审核包缺失或大小无效");
            var bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
            return Parse(bytes);
        }
        catch (Exception error) when (error is IOException or NotSupportedException or InvalidOperationException)
        {
            return Disabled("内置下降审核包无法读取");
        }
    }

    /// <summary>Validates explicitly supplied bytes for testing/release tooling.
    /// A valid structure does not establish that its claimed review occurred.</summary>
    public static HostReviewedDescentReleasePackage Parse(ReadOnlyMemory<byte> bytes)
    {
        if (bytes.Length is <= 0 or > MaxBytes)
            return Disabled("下降审核包大小无效");
        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            if (!ExactFields(root, RootFields)
                || !root.GetProperty("schemaVersion").TryGetInt32(out var version) || version != 1
                || root.GetProperty("corridors") is not { ValueKind: JsonValueKind.Array } rows
                || rows.GetArrayLength() > MaxCorridors)
                return Disabled("下降审核包版本或字段无效");
            var review = root.GetProperty("reviewId");
            var policy = root.GetProperty("policy");
            if (rows.GetArrayLength() == 0)
                return review.ValueKind == JsonValueKind.Null && policy.ValueKind == JsonValueKind.Null
                    ? Disabled("本版尚未收录独立审核的下降通道")
                    : Disabled("空下降审核包不得设置审核编号或许可策略");
            if (review.ValueKind != JsonValueKind.String || review.GetString() is not { Length: >= 1 and <= 64 } reviewId
                || reviewId != reviewId.Trim() || reviewId.Any(char.IsControl)
                || !ExactFields(policy, PolicyFields))
                return Disabled("下降审核包缺少明确审核编号或完整策略");
            var parsedPolicy = policy.Deserialize<TrafficSeparationPolicy>(JsonOptions);
            if (parsedPolicy is not { IsValid: true })
                return Disabled("下降审核包策略无效");
            var corridors = new List<HostReviewedDescentCorridor>();
            foreach (var row in rows.EnumerateArray())
            {
                if (!ExactFields(row, CorridorFields)
                    || row.Deserialize<HostReviewedDescentCorridor>(JsonOptions) is not { IsValid: true } corridor)
                    return Disabled("下降审核包存在无效或缺失通道字段");
                corridors.Add(corridor);
            }
            // No overlapping versions of the same exact plan/route/segment
            // are admitted. The runtime still checks the entry radius and
            // expiry against the live flight, and denies ambiguity.
            if (corridors.GroupBy(c => (c.PlanSha256.ToUpperInvariant(), c.RouteId, c.SegmentIndex))
                .Any(group => group.Count() != 1))
                return Disabled("下降审核包存在重复计划/路由/航段");
            return new(new HostReviewedDescentCorridorSource(corridors), parsedPolicy,
                $"内置下降审核包 {reviewId} 已加载（{corridors.Count} 条）；只有同计划、航段、位置、有效期及实时交通/无线电/独立审批同时通过才可签发。");
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException
            or ArgumentException or FormatException or OverflowException)
        {
            return Disabled("下降审核包无法解析");
        }
    }

    private static bool ExactFields(JsonElement element, IReadOnlyCollection<string> expected)
    {
        if (element.ValueKind != JsonValueKind.Object) return false;
        var names = new HashSet<string>(StringComparer.Ordinal);
        return element.EnumerateObject().All(p => names.Add(p.Name) && expected.Contains(p.Name))
            && names.Count == expected.Count;
    }

    private static HostReviewedDescentReleasePackage Disabled(string reason) =>
        new(null, null, reason + "；主动下降许可保持关闭，其他基础管制继续。");
}
