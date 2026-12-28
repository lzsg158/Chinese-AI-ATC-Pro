using System.Text.RegularExpressions;
using System.Runtime.CompilerServices;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Resolves an origin/destination project-airport pair to an ordered real ATC
/// control chain. Unknown routes and missing/invalid data return an explicit
/// unavailable result; no chain is fabricated and no network/file access occurs.
/// </summary>
public static class RealAtcRouteResolver
{
    private static readonly Regex ProjectAirportIdRegex = new(@"^CN-APT-[0-9]+$", RegexOptions.CultureInvariant);
    // Identity-based evidence: a public record, a with-copy or deserialized result
    // cannot inherit the resolver's frequency-plan verification. Segment data is immutable.
    private sealed record FrequencyVerification(string PlanVersion, string CoverageVersion,
        IReadOnlyList<string> FrequencyIds);
    internal static bool TryGetVerifiedMetadata(RealAtcRouteResolution resolution,
        out string frequencyVersion, out string coverageVersion, out IReadOnlyList<string> frequencyIds)
    {
        if (Verified.TryGetValue(resolution, out var proof))
        {
            frequencyVersion = proof.PlanVersion;
            coverageVersion = proof.CoverageVersion;
            frequencyIds = proof.FrequencyIds;
            return true;
        }
        frequencyVersion = coverageVersion = string.Empty;
        frequencyIds = Array.Empty<string>();
        return false;
    }
    private static readonly ConditionalWeakTable<RealAtcRouteResolution, FrequencyVerification> Verified = new();

    internal static bool IsVerifiedForBroadcast(RealAtcRouteResolution? resolution, string? expectedVersion = null) =>
        resolution is not null && Verified.TryGetValue(resolution, out var proof)
        && (expectedVersion is null || string.Equals(proof.PlanVersion, expectedVersion, StringComparison.Ordinal));

    public const string RouteNotVerifiedCode = "ROUTE_NOT_VERIFIED";
    public const string AirportIdNotProjectCode = "AIRPORT_ID_NOT_PROJECT";
    public const string AirportIdRequiredCode = "AIRPORT_PROJECT_ID_REQUIRED";
    public const string PlanUnavailableCode = "AIRSPACE_PLAN_MISSING";
    public const string PlanInvalidCode = "AIRSPACE_PLAN_INVALID";

    public static RealAtcRouteResolution Resolve(
        AtcAirspacePlan? plan,
        string? originAirportId,
        string? destinationAirportId,
        FrequencyPlan? existingFrequencyPlan = null)
    {
        var origin = originAirportId?.Trim() ?? string.Empty;
        var destination = destinationAirportId?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(origin) || string.IsNullOrWhiteSpace(destination))
            return Unavailable(null, origin, destination,
                [new AtcAirspaceIssue(AirportIdRequiredCode, "必须提供起降机场的项目机场 ID。")]);

        if (!IsProjectAirportId(origin) || !IsProjectAirportId(destination))
            return Unavailable(null, origin, destination,
                [new AtcAirspaceIssue(AirportIdNotProjectCode, "起降机场必须使用项目机场 ID（CN-APT-...），不得用 ICAO 代码冒充。")]);

        if (plan is null)
            return Unavailable(null, origin, destination,
                [new AtcAirspaceIssue(PlanUnavailableCode, "现实 ATC 管制区划数据不可用；不编造管制链。")]);

        var validation = RealAtcAirspaceValidator.Validate(plan, existingFrequencyPlan);
        if (!validation.IsValid)
        {
            var issues = new List<AtcAirspaceIssue>
            {
                new(PlanInvalidCode, "现实 ATC 管制区划数据未通过校验；不生成管制链。")
            };
            issues.AddRange(validation.Issues);
            return Unavailable(null, origin, destination, issues);
        }

        var route = (plan.Routes ?? []).FirstOrDefault(r =>
            r is not null
            && string.Equals(r.OriginAirportId, origin, StringComparison.Ordinal)
            && string.Equals(r.DestinationAirportId, destination, StringComparison.Ordinal));
        if (route is null)
            return Unavailable(null, origin, destination,
                [new AtcAirspaceIssue(RouteNotVerifiedCode, "该起降机场组合尚无已核实的现实管制链，不可用/待核实；不编造管制链。")]);

        var units = (plan.Units ?? [])
            .Where(u => u is not null && !string.IsNullOrWhiteSpace(u.Id))
            .GroupBy(u => u.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var segments = (plan.Segments ?? [])
            .Where(s => s is not null && !string.IsNullOrWhiteSpace(s.Id))
            .GroupBy(s => s.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var frequencies = (plan.Frequencies ?? [])
            .Where(f => f is not null && !string.IsNullOrWhiteSpace(f.Id))
            .GroupBy(f => f.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var routeSegmentIds = route.SegmentIds ?? [];
        var resolved = new List<RealAtcResolvedSegment>(routeSegmentIds.Count);
        for (var i = 0; i < routeSegmentIds.Count; i++)
        {
            var segmentId = routeSegmentIds[i];
            var segment = segments[segmentId];
            var unit = units[segment.UnitId];
            var frequency = frequencies[segment.FrequencyId];
            var nextSegmentId = i + 1 < routeSegmentIds.Count ? routeSegmentIds[i + 1] : null;
            resolved.Add(new RealAtcResolvedSegment(
                Sequence: i + 1,
                SegmentId: segment.Id,
                UnitId: unit.Id,
                UnitKind: unit.Kind,
                DisplayName: unit.RealName,
                Region: unit.Region,
                ParentUnitId: unit.ParentUnitId,
                FrequencyMHz: frequency.FrequencyMHz,
                SpacingKHz: frequency.SpacingKHz,
                FrequencyOrigin: frequency.Origin,
                HandoffToNextSegmentId: nextSegmentId));
        }

        var result = new RealAtcRouteResolution(
            RealAtcRouteStatus.Available,
            route.Id,
            origin,
            destination,
            resolved.AsReadOnly(),
            Array.Empty<AtcAirspaceIssue>());
        // A resolution without a supplied, valid project catalogue is still useful
        // for offline inspection, but is never proof for a radio broadcast.
        if (existingFrequencyPlan is not null
            && new FrequencyPlanValidator().Validate(existingFrequencyPlan).IsValid)
            Verified.Add(result, new FrequencyVerification(existingFrequencyPlan.PlanVersion,
                plan.PlanVersion, Array.AsReadOnly(routeSegmentIds.Select(id => segments[id].FrequencyId).ToArray())));
        return result;
    }

    private static RealAtcRouteResolution Unavailable(
        string? routeId,
        string origin,
        string destination,
        IReadOnlyList<AtcAirspaceIssue> issues) =>
        new(RealAtcRouteStatus.Unavailable, routeId, origin, destination,
            Array.Empty<RealAtcResolvedSegment>(), issues);

    private static bool IsProjectAirportId(string value) =>
        ProjectAirportIdRegex.IsMatch(value);
}
