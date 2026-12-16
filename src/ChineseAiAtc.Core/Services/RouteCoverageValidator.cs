using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace ChineseAiAtc.Core.Services;

/// <summary>One resolved, indivisible coverage interval, not a display name or a coordinate guess.</summary>
public sealed record RouteLeg(string FromFixId, string ToFixId)
{
    public string? AltitudeBandId { get; init; }
}

public sealed record RoutePlan(
    string OriginAirportId,
    string DestinationAirportId,
    string NavigationVersion,
    IReadOnlyList<RouteLeg> Legs)
{
    // Either supply both terminal positions, or check the ACC portion only.
    public string? DeparturePositionId { get; init; }
    public string? ApproachPositionId { get; init; }
}

public sealed record RouteAssignment(int LegIndex, string PositionId, string FrequencyId);

public sealed record RouteCoverageDefinition(
    string RouteKey,
    string CoverageVersion,
    string FrequencyVersion,
    IReadOnlyList<RouteAssignment> Assignments);

public sealed record RouteFrequency(string FrequencyId, string PositionId, string Origin);
public sealed record RouteEdge(string FromPositionId, string ToPositionId);

public sealed record RouteCoverageResult(
    bool IsReady,
    string RouteKey,
    IReadOnlyList<RouteAssignment> Assignments,
    IReadOnlyList<string> Diagnostics);

/// <summary>
/// Offline preflight for one resolved plan. Supply the already scoped, reviewed edges
/// and project frequency references for the specified versions. Not an ATC clearance,
/// a live COM acknowledgement, or proof of catalogue provenance.
/// </summary>
public static class RouteCoverageValidator
{
    private const string FictionalOrigin = "project-authored-fictional";

    /// <summary>Returns an empty key for malformed plans. IDs are ordinal, never trimmed or guessed.</summary>
    public static string GetRouteKey(RoutePlan? route) => BuildKey(route, [], out _);

    public static RouteCoverageResult Validate(
        RoutePlan? route,
        string? coverageVersion,
        string? frequencyVersion,
        IReadOnlyList<RouteCoverageDefinition>? definitions,
        IReadOnlyList<RouteFrequency>? frequencies,
        IReadOnlyList<RouteEdge>? edges)
    {
        var issues = new List<string>();
        var key = BuildKey(route, issues, out var legCount);
        RouteCoverageResult Blocked() => new(false, key, Array.Empty<RouteAssignment>(), issues.AsReadOnly());

        if (!IsId(coverageVersion) || !IsId(frequencyVersion))
            issues.Add("VERSION_REQUIRED: 必须指定覆盖版本及频率版本。");
        if (definitions is null || frequencies is null || edges is null)
            issues.Add("CATALOG_REQUIRED: 缺少覆盖、频率或交接目录。");
        if (issues.Count != 0 || route is null || definitions is null || frequencies is null || edges is null)
            return Blocked();

        RouteCoverageDefinition? selected = null;
        foreach (var definition in definitions)
        {
            if (definition is null)
            {
                issues.Add("INVALID_DEFINITION: 覆盖目录存在空记录。");
                return Blocked();
            }
            if (definition.RouteKey != key || definition.CoverageVersion != coverageVersion ||
                definition.FrequencyVersion != frequencyVersion)
                continue;
            if (selected is not null)
            {
                issues.Add("AMBIGUOUS_DEFINITION: 同一航线和版本有多条配置，不能取第一条。");
                return Blocked();
            }
            selected = definition;
        }
        if (selected?.Assignments is null)
        {
            issues.Add("MISSING_DEFINITION: 没有与本航线及版本完全一致的区调配置。");
            return Blocked();
        }

        var byFrequency = new Dictionary<string, RouteFrequency?>(StringComparer.Ordinal);
        foreach (var frequency in frequencies)
        {
            if (frequency is null || !IsId(frequency.FrequencyId))
            {
                issues.Add("INVALID_FREQUENCY: 目录含空记录或无效频率编号。");
                return Blocked();
            }
            // A duplicate must not override a prior record, even if its values agree.
            if (!byFrequency.TryAdd(frequency.FrequencyId, frequency))
                byFrequency[frequency.FrequencyId] = null;
        }

        var directed = new HashSet<(string From, string To)>();
        var repeated = new HashSet<(string From, string To)>();
        foreach (var edge in edges)
        {
            if (edge is null || !IsId(edge.FromPositionId) || !IsId(edge.ToPositionId))
            {
                issues.Add("INVALID_EDGE: 交接目录含空记录或无效席位。");
                return Blocked();
            }
            var pair = (edge.FromPositionId, edge.ToPositionId);
            if (!directed.Add(pair))
                repeated.Add(pair);
        }

        var ordered = new RouteAssignment[legCount];
        foreach (var assignment in selected.Assignments)
        {
            if (assignment is null)
            {
                issues.Add("INVALID_ASSIGNMENT: 航段配置存在空记录。");
                continue;
            }
            var i = assignment.LegIndex;
            if (i < 0 || i >= legCount)
                issues.Add($"OUT_OF_RANGE leg[{i}]: 航段编号超出范围。");
            else if (ordered[i] is not null)
                issues.Add($"DUPLICATE_ASSIGNMENT leg[{i}]: 同一航段存在重复或冲突配置。");
            else
                ordered[i] = assignment;
        }

        void CheckEdge(string from, string to, int i)
        {
            if (!directed.Contains((from, to)))
                issues.Add($"MISSING_EDGE leg[{i}]: 缺少指定方向的直达交接。");
            else if (repeated.Contains((from, to)))
                issues.Add($"AMBIGUOUS_EDGE leg[{i}]: 同一方向存在重复交接。");
        }

        for (var i = 0; i < legCount; i++)
        {
            var item = ordered[i];
            if (item is null)
            {
                issues.Add($"MISSING_ASSIGNMENT leg[{i}]: 未指定责任区调。");
                continue;
            }
            if (!IsId(item.PositionId) || !IsId(item.FrequencyId))
            {
                issues.Add($"INVALID_ASSIGNMENT leg[{i}]: 席位或频率编号无效。");
                continue;
            }
            if (!byFrequency.TryGetValue(item.FrequencyId, out var frequency))
                issues.Add($"MISSING_FREQUENCY leg[{i}]: 找不到指定的频率条目。");
            else if (frequency is null)
                issues.Add($"DUPLICATE_FREQUENCY leg[{i}]: 频率编号不唯一。");
            else if (frequency.PositionId != item.PositionId)
                issues.Add($"WRONG_POSITION leg[{i}]: 频率不属于指定席位。");
            else if (frequency.Origin != FictionalOrigin)
                issues.Add($"INVALID_ORIGIN leg[{i}]: 仅可使用项目原创模拟频率。");

            if (i == 0 && route.DeparturePositionId is not null)
                CheckEdge(route.DeparturePositionId, item.PositionId, i);
            if (i > 0 && ordered[i - 1] is { } previous && IsId(previous.PositionId))
            {
                if (previous.PositionId != item.PositionId)
                    CheckEdge(previous.PositionId, item.PositionId, i);
                else if (previous.FrequencyId != item.FrequencyId)
                    issues.Add($"FREQUENCY_CONFLICT leg[{i}]: 相邻同席航段不得静默更改频率。");
            }
            if (i == legCount - 1 && route.ApproachPositionId is not null)
                CheckEdge(item.PositionId, route.ApproachPositionId, i);
        }

        return issues.Count == 0
            ? new RouteCoverageResult(true, key, Array.AsReadOnly(ordered), Array.Empty<string>())
            : Blocked();
    }

    private static string BuildKey(RoutePlan? route, List<string> issues, out int legCount)
    {
        legCount = 0;
        if (route is null || !IsId(route.OriginAirportId) || !IsId(route.DestinationAirportId) ||
            !IsId(route.NavigationVersion) || route.Legs is null || route.Legs.Count == 0)
        {
            issues.Add("INVALID_ROUTE: 缺少有效的起降机场、导航版本或有序航段。");
            return string.Empty;
        }
        if ((route.DeparturePositionId is not null || route.ApproachPositionId is not null) &&
            (!IsId(route.DeparturePositionId) || !IsId(route.ApproachPositionId)))
        {
            issues.Add("INVALID_TERMINALS: 离场与进近席位必须成对指定。");
            return string.Empty;
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        // Length-prefixed UTF-8 keeps field boundaries unambiguous even for IDs containing delimiters.
        void Add(string? field)
        {
            var bytes = field is null ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(field);
            Span<byte> length = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(length, bytes.Length);
            hash.AppendData(length);
            hash.AppendData(bytes);
        }

        Add("ROUTE-COV-01/v1");
        Add(route.OriginAirportId);
        Add(route.DestinationAirportId);
        Add(route.NavigationVersion);
        Add(route.DeparturePositionId);
        Add(route.ApproachPositionId);
        string? lastFix = null;
        foreach (var leg in route.Legs)
        {
            if (leg is null || !IsId(leg.FromFixId) || !IsId(leg.ToFixId) ||
                leg.FromFixId == leg.ToFixId || (leg.AltitudeBandId is not null && !IsId(leg.AltitudeBandId)))
            {
                issues.Add($"INVALID_LEG leg[{legCount}]: 航点或高度带无效。");
                return string.Empty;
            }
            if (lastFix is not null && lastFix != leg.FromFixId)
            {
                issues.Add($"DISCONNECTED_LEG leg[{legCount}]: 此段起点与前段终点不一致。");
                return string.Empty;
            }
            Add(leg.FromFixId);
            Add(leg.ToFixId);
            Add(leg.AltitudeBandId);
            lastFix = leg.ToFixId;
            legCount++;
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static bool IsId(string? value) =>
        !string.IsNullOrEmpty(value) &&
        !value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || char.IsSurrogate(c));
}
