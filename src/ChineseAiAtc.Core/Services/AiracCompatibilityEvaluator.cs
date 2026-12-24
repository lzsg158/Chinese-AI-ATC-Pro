using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>R06.05–07: version mismatch is diagnostic, not a reason to
/// discard a valid route. No label-only equivalence or partial route commit.</summary>
public sealed class AiracCompatibilityEvaluator
{
    private static readonly string[] Sources = ["FMS", "MSFS", "SimBrief"];

    public AiracCompatibilityResult Evaluate(AiracCompatibilityRequest? request)
    {
        var original = request?.RequestedWaypoints?.Select(x => x ?? string.Empty).ToArray()
            ?? Array.Empty<string>();
        AiracCompatibilityResult Fail(string code, string message,
            AiracCompatibilityStatus status = AiracCompatibilityStatus.Rejected, bool different = false,
            AiracPendingConfirmation? pending = null) => new()
        {
            Status = status, FinalWaypoints = original, CyclesDiffer = different,
            PendingConfirmations = pending is null ? [] : [pending],
            Issues = [new(code, message)], Message = message
        };
        if (request is null || original.Length is < 1 or > 256
            || original.Any(string.IsNullOrWhiteSpace))
            return Fail("AIRAC_ROUTE_INVALID", "航路缺失或含无效航点，保留原计划。");
        if (original.Zip(original.Skip(1)).Any(p => p.First == p.Second))
            return Fail("AIRAC_ADJACENT_DUPLICATE", "连续重复航点未消歧，保留原计划。");
        if (!request.CycleSetComplete || request.Cycles is null || request.Cycles.Count != Sources.Length)
            return Fail("AIRAC_CYCLES_INCOMPLETE", "缺少 FMS、MSFS 或 SimBrief 周期证据。");
        var cycles = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in request.Cycles)
        {
            if (e?.SourceName is not { } name || !Sources.Contains(name)
                || e.Cycle is not { } cycle || !IsValidCycle(cycle)
                || !cycles.TryAdd(name, cycle))
                return Fail("AIRAC_CYCLE_INVALID", "周期来源重复、未知或格式非法。");
        }
        var different = cycles.Values.Distinct(StringComparer.Ordinal).Count() > 1;
        var conflict = different ? AiracCompatibilityStatus.CycleConflict : AiracCompatibilityStatus.WaypointConflict;
        AiracCompatibilityResult Unresolved(string code, string message,
            AiracPendingConfirmation? pending = null) =>
            Fail(code, message, conflict, different, pending);

        if (!request.AvailableSetComplete || request.AvailableWaypoints is null
            || request.AvailableWaypoints.Any(string.IsNullOrWhiteSpace)
            || request.RouteEvidence is null || request.RouteEvidence.Count != Sources.Length)
            return Unresolved("AIRAC_ROUTE_EVIDENCE_MISSING",
                "导航来源或航段核验不完整，保留原计划；不能仅凭航点名称自动替代。");

        var evidence = new Dictionary<string, AiracSourceRouteEvidence>(StringComparer.Ordinal);
        foreach (var e in request.RouteEvidence)
        {
            if (e?.SourceName is not { } name || !cycles.TryGetValue(name, out var cycle)
                || e.Cycle != cycle || !e.LegsVerified || e.Occurrences?.Count != original.Length
                || !evidence.TryAdd(name, e))
                return Unresolved("AIRAC_ROUTE_EVIDENCE_INVALID", "来源、周期、航点位置或航段证据不匹配。");
        }
        var final = new List<string>();
        var announcements = new List<string>();
        if (different) announcements.Add("AIRAC 周期不同，已按逐航点身份及航段证据兼容，不要求升级周期。");
        var available = new HashSet<string>(request.AvailableWaypoints.Select(x => x!), StringComparer.Ordinal);
        for (var i = 0; i < original.Length; i++)
        {
            var resolved = Sources.Select(s => evidence[s].Occurrences![i]).ToArray();
            if (resolved.Any(p => p is null || p.OriginalLabel != original[i]
                || string.IsNullOrWhiteSpace(p.ResolvedLabel) || string.IsNullOrWhiteSpace(p.IdentityKey))
                || resolved.Select(p => p!.IdentityKey).Distinct(StringComparer.Ordinal).Count() != 1)
                return Unresolved("AIRAC_WAYPOINT_IDENTITY_CONFLICT", $"第 {i + 1} 个航点身份未统一，整条原计划保留。");
            var target = resolved[0]!.ResolvedLabel;
            if (!available.Contains(target))
                return Unresolved("AIRAC_TARGET_MISSING", $"第 {i + 1} 个 FMS 航点不可用，保留原计划。");
            if (target != original[i])
            {
                var candidates = Array.Empty<string>();
                if (request.SubstituteCandidates?.TryGetValue(original[i], out var candidateValues) == true
                    && candidateValues is not null)
                {
                    candidates = candidateValues.Where(x => !string.IsNullOrWhiteSpace(x))
                        .Select(x => x!).Distinct(StringComparer.Ordinal).ToArray();
                }
                if (candidates.Length > 0 && !candidates.Contains(target, StringComparer.Ordinal))
                    return Unresolved("AIRAC_TARGET_NOT_CANDIDATE", "替代候选证据不包含已核验目标，保留原计划。");
                if (request.PilotConfirmedSubstitutes?.TryGetValue(original[i], out var choice) == true)
                {
                    if (!string.Equals(choice, target, StringComparison.Ordinal))
                        return Unresolved("AIRAC_CONFIRMATION_MISMATCH", "确认的替代航点与已核验目标不一致。");
                }
                else if (candidates.Length > 1)
                    return Unresolved("AIRAC_SUBSTITUTE_NEEDS_CONFIRMATION", "存在多个替代候选，须确认已核验目标。",
                        new AiracPendingConfirmation
                        {
                            OriginalWaypoint = original[i],
                            ResolvedWaypoint = target,
                            Candidates = candidates
                        });
                announcements.Add($"第 {i + 1} 个航点 {original[i]} 已按核验证据替代为 {target}。");
            }
            final.Add(target);
        }
        if (final.Zip(final.Skip(1)).Any(p => p.First == p.Second))
            return Unresolved("AIRAC_RESOLVED_DUPLICATE", "替代产生连续重复航点，整条原计划保留。");
        if (ValidateProcedures(request) is { } procedureIssue)
            return Fail(procedureIssue.Code, procedureIssue.Message,
                AiracCompatibilityStatus.ProcedureConflict, different);
        return new()
        {
            Status = AiracCompatibilityStatus.Compatible,
            AgreedCycle = different ? null : cycles["FMS"], CyclesDiffer = different,
            FinalWaypoints = final.ToArray(), Announcements = announcements.ToArray(),
            Message = announcements.Count == 0 ? "逐航点身份和航段证据一致。" : string.Join("；", announcements)
        };
    }

    private static AiracIssue? ValidateProcedures(AiracCompatibilityRequest request)
    {
        var requested = new List<(string Kind, string Name)>();
        if (!string.IsNullOrWhiteSpace(request.RequestedSid))
            requested.Add(("SID", request.RequestedSid));
        if (!string.IsNullOrWhiteSpace(request.RequestedStar))
            requested.Add(("STAR", request.RequestedStar));
        if (requested.Count == 0)
            return null;
        var procedures = request.Procedures;
        if (procedures is null)
            return new("AIRAC_PROCEDURE_EVIDENCE_MISSING",
                "缺少 FMS、MSFS、SimBrief 程序证据，保留原计划；不凭名称自动接受 SID/STAR。");
        foreach (var procedure in procedures)
        {
            if (procedure is null || procedure.SourceName is not { } source
                || !Sources.Contains(source) || procedure.Kind is not ("SID" or "STAR")
                || string.IsNullOrWhiteSpace(procedure.Name)
                || procedure.LegIdentityKeys is not { Count: >= 1 and <= 128 }
                || procedure.LegIdentityKeys.Any(string.IsNullOrWhiteSpace))
                return new("AIRAC_PROCEDURE_EVIDENCE_INVALID",
                    "SID/STAR 证据来源、类型、名称或航段序列非法，保留原计划。");
        }
        foreach (var (kind, name) in requested)
        {
            var bodies = new List<string>();
            foreach (var source in Sources)
            {
                var matches = procedures.Where(p => p!.SourceName == source
                    && p.Kind == kind && string.Equals(p.Name, name, StringComparison.Ordinal)).ToArray();
                if (matches.Length != 1)
                    return new("AIRAC_PROCEDURE_EVIDENCE_MISSING",
                        $"{kind} {name} 缺少 FMS、MSFS、SimBrief 的完整程序证据，禁止自动替换并保留原计划。");
                bodies.Add(string.Join("\u001f", matches[0]!.LegIdentityKeys!.Select(x => x!)));
            }
            if (bodies.Distinct(StringComparer.Ordinal).Count() != 1)
                return new("AIRAC_PROCEDURE_CONTENT_CONFLICT",
                    $"{kind} {name} 名称相同但来源间航段内容不同，禁止自动替换并保留原计划。");
        }
        return null;
    }

    public static bool IsValidCycle(string? cycle) => cycle is { Length: 4 }
        && cycle.All(char.IsAsciiDigit) && int.Parse(cycle[2..]) is >= 1 and <= 14;
}
