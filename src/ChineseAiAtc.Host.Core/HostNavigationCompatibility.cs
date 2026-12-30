using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// PC-07 navigation-compatibility assessment for the automatic material /
/// release path. This is deliberately weaker than
/// <see cref="AiracCompatibilityEvaluator"/>: the one-click path has no
/// FMS/MSFS waypoint-identity or leg evidence, so it can never declare a
/// route "compatible". It only (a) fail-closes on a present-but-illegal OFP
/// AIRAC cycle, (b) reports cycle presence / difference against any supplied
/// FMS/MSFS reference cycles as a diagnostic that never discards an otherwise
/// valid route, and (c) labels the navigation version UNVERIFIED whenever
/// adapter evidence is missing. A matching cycle label alone is not proof of
/// navigation identity.
/// </summary>
public enum HostNavigationCompatibilityStatus
{
    /// <summary>OFP cycle present but not a legal YYNN cycle. Blocking.</summary>
    InvalidCycle,

    /// <summary>Supplied FMS/MSFS reference evidence is malformed. Blocking.</summary>
    InvalidReferenceEvidence,

    /// <summary>No OFP cycle supplied; age and compatibility cannot be judged.</summary>
    CycleMissingUnverified,

    /// <summary>Legal OFP cycle, but no FMS/MSFS evidence to compare against.</summary>
    CycleValidUnverified,

    /// <summary>Legal OFP cycle that differs from a supplied reference cycle.</summary>
    CycleDiffersUnverified,

    /// <summary>Cycle labels agree, but identity/leg evidence is still missing.</summary>
    CycleMatchesUnverified
}

public sealed record HostNavigationCompatibilityAssessment(
    HostNavigationCompatibilityStatus Status,
    string? OfpCycle,
    string NavigationVersion,
    bool IsBlocking,
    IReadOnlyList<FormalRouteIssue> Issues,
    string Summary)
{
    /// <summary>Always false on this path: no adapter evidence is evaluated here.</summary>
    public bool IsCompatibilityVerified => false;
}

public static class HostNavigationCompatibility
{
    private static readonly string[] ReferenceSources = ["FMS", "MSFS"];

    public static HostNavigationCompatibilityAssessment Assess(
        SimBriefPlanResult? plan,
        IEnumerable<AiracCycleEvidence?>? referenceCycles = null)
    {
        var raw = plan?.AiracCycle?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            const string summary =
                "OFP 未提供 AIRAC 周期，无法判断导航数据新旧与兼容性，已标注未验证；不冒充兼容。";
            return new(
                HostNavigationCompatibilityStatus.CycleMissingUnverified,
                null, "OFP-NAV-UNVERIFIED", false,
                [new FormalRouteIssue("AUTO_NAV_CYCLE_MISSING", null, null, summary)],
                summary);
        }

        if (!AiracCompatibilityEvaluator.IsValidCycle(raw))
        {
            var summary =
                $"OFP AIRAC 周期 '{raw}' 格式非法（须为 YYNN 且序号 01–14），" +
                "自动材料与放行已 fail-closed 拒绝，保留原状态。";
            return new(
                HostNavigationCompatibilityStatus.InvalidCycle,
                raw, "OFP-NAV-INVALID", true,
                [new FormalRouteIssue("AUTO_NAV_CYCLE_INVALID", null, null, summary)],
                summary);
        }

        var navigationVersion = $"OFP-AIRAC-{raw}-UNVERIFIED";
        var references = new Dictionary<string, string>(StringComparer.Ordinal);
        if (referenceCycles is not null)
        {
            foreach (var evidence in referenceCycles)
            {
                var source = evidence?.SourceName?.Trim();
                var cycle = evidence?.Cycle?.Trim();
                if (source is null || !ReferenceSources.Contains(source)
                    || cycle is null || !AiracCompatibilityEvaluator.IsValidCycle(cycle)
                    || !references.TryAdd(source, cycle))
                {
                    var summary =
                        "提供的 FMS/MSFS 周期证据来源重复、未知或格式非法，" +
                        "自动材料与放行已 fail-closed 拒绝，保留原状态。";
                    return new(
                        HostNavigationCompatibilityStatus.InvalidReferenceEvidence,
                        raw, navigationVersion, true,
                        [new FormalRouteIssue(
                            "AUTO_NAV_REFERENCE_INVALID", null, null, summary)],
                        summary);
                }
            }
        }

        if (references.Count == 0)
        {
            var summary =
                $"OFP AIRAC 周期 {raw} 格式合法，但缺少 FMS/MSFS 周期与航点身份证据，" +
                "无法判断新旧与兼容性，已标注未验证；不冒充兼容。";
            return new(
                HostNavigationCompatibilityStatus.CycleValidUnverified,
                raw, navigationVersion, false,
                [new FormalRouteIssue("AUTO_NAV_EVIDENCE_MISSING", null, null, summary)],
                summary);
        }

        var differences = references
            .Where(pair => pair.Value != raw)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair =>
                $"{pair.Key} 周期 {pair.Value} 与 OFP 周期 {raw} 不同" +
                $"（OFP {AgeRelation(raw, pair.Value)}）")
            .ToArray();
        if (differences.Length > 0)
        {
            // R06 rule: a cycle difference is diagnostic only. The route is
            // kept; without identity/leg evidence it stays UNVERIFIED rather
            // than being declared compatible or discarded.
            var summary =
                string.Join("；", differences) +
                "。周期差仅作诊断，不丢弃有效航线；缺少逐航点身份与航段证据，" +
                "导航兼容性仍未验证，不冒充兼容。";
            return new(
                HostNavigationCompatibilityStatus.CycleDiffersUnverified,
                raw, navigationVersion, false,
                [new FormalRouteIssue("AUTO_NAV_CYCLE_DIFFERS", null, null, summary)],
                summary);
        }

        var matched = string.Join("、", references.Keys.OrderBy(k => k, StringComparer.Ordinal));
        var matchSummary =
            $"OFP AIRAC 周期 {raw} 与 {matched} 周期标签一致，但仅凭周期标签不能证明" +
            "航点身份与航段兼容，仍标注未验证；不冒充兼容。";
        return new(
            HostNavigationCompatibilityStatus.CycleMatchesUnverified,
            raw, navigationVersion, false,
            [new FormalRouteIssue("AUTO_NAV_EVIDENCE_MISSING", null, null, matchSummary)],
            matchSummary);
    }

    // YYNN labels order lexicographically within a century; this only states
    // which label is newer, never an exact age in days or cycles.
    private static string AgeRelation(string ofpCycle, string referenceCycle) =>
        string.CompareOrdinal(ofpCycle, referenceCycle) > 0 ? "较新" : "较旧";
}
