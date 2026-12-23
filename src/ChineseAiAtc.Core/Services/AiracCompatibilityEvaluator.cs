using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// MOD-14 AIRAC compatibility (R06.05-R06.07). Cycle disagreement is a
/// conflict, never silently resolved. A missing waypoint is announced;
/// a single unambiguous substitute for a waypoint conflict is applied
/// automatically and explicitly announced (lin rule), multiple candidates
/// need pilot confirmation, and no candidate keeps the original route.
/// </summary>
public sealed class AiracCompatibilityEvaluator
{
    public AiracCompatibilityResult Evaluate(AiracCompatibilityRequest? request)
    {
        var issues = new List<AiracIssue>();
        if (request is null)
            return Reject([new("AIRAC_REQUEST_MISSING", "AIRAC 判定请求缺失，已拒绝。")], []);
        if (!request.CycleSetComplete || request.Cycles is null || request.Cycles.Count == 0)
            return Reject([new("AIRAC_CYCLES_INCOMPLETE", "AIRAC 周期集合未声明完整，已拒绝判定。")], []);
        if (!request.AvailableSetComplete || request.AvailableWaypoints is null)
            return Reject([new("AIRAC_WAYPOINT_SET_INCOMPLETE", "可用航点集合未声明完整，已拒绝判定。")], []);
        if (request.RequestedWaypoints is null || request.RequestedWaypoints.Count == 0)
            return Reject([new("AIRAC_ROUTE_MISSING", "航路缺失，已拒绝判定。")], []);

        var requested = new List<string>();
        foreach (var w in request.RequestedWaypoints)
        {
            var v = w?.Trim();
            if (string.IsNullOrEmpty(v))
                return Reject([new("AIRAC_WAYPOINT_INVALID", "航路含缺失航点，已拒绝，不静默跳过。")], []);
            requested.Add(v);
        }
        if (requested.Distinct(StringComparer.Ordinal).Count() != requested.Count)
            return Reject([new("AIRAC_WAYPOINT_DUPLICATE", "航路含重复航点，已拒绝判定。")], requested);

        var cycles = new List<string>();
        foreach (var evidence in request.Cycles)
        {
            var cycle = evidence?.Cycle?.Trim();
            if (evidence is null || string.IsNullOrWhiteSpace(evidence.SourceName)
                || cycle is null || !ValidCycle(cycle))
                return Reject([new("AIRAC_CYCLE_INVALID",
                    "AIRAC 周期证据缺失或格式非法（须 YYNN），已拒绝判定。")], requested);
            cycles.Add(cycle);
        }
        var distinctCycles = cycles.Distinct(StringComparer.Ordinal).ToList();
        if (distinctCycles.Count > 1)
        {
            issues.Add(new("AIRAC_CYCLE_CONFLICT",
                $"AIRAC 周期不一致（{string.Join("、", distinctCycles)}），已提示冲突，不静默选新或选旧。"));
            return new AiracCompatibilityResult
            {
                Status = AiracCompatibilityStatus.CycleConflict,
                FinalWaypoints = requested,
                Issues = issues,
                Message = issues[0].Message
            };
        }

        var available = new HashSet<string>(StringComparer.Ordinal);
        foreach (var w in request.AvailableWaypoints)
        {
            var v = w?.Trim();
            if (string.IsNullOrEmpty(v))
                return Reject([new("AIRAC_AVAILABLE_INVALID", "可用航点集合含缺失项，已拒绝判定。")], requested);
            available.Add(v);
        }

        var final = new List<string>();
        var announcements = new List<string>();
        var unresolved = false;
        foreach (var waypoint in requested)
        {
            if (available.Contains(waypoint)) { final.Add(waypoint); continue; }

            // Pilot-confirmed substitute wins and is announced.
            if (request.PilotConfirmedSubstitutes is not null
                && request.PilotConfirmedSubstitutes.TryGetValue(waypoint, out var confirmed)
                && !string.IsNullOrWhiteSpace(confirmed)
                && available.Contains(confirmed.Trim()))
            {
                final.Add(confirmed.Trim());
                announcements.Add($"航点 {waypoint} 不存在，已按飞行员确认替代为 {confirmed.Trim()}。");
                continue;
            }

            var candidates = new List<string>();
            if (request.SubstituteCandidates is not null
                && request.SubstituteCandidates.TryGetValue(waypoint, out var raw)
                && raw is not null)
            {
                foreach (var c in raw)
                {
                    var v = c?.Trim();
                    if (!string.IsNullOrEmpty(v) && available.Contains(v)
                        && !candidates.Contains(v))
                        candidates.Add(v);
                }
            }
            if (candidates.Count == 1)
            {
                // Waypoint conflict with one unambiguous substitute:
                // automatic substitution, explicitly announced.
                final.Add(candidates[0]);
                announcements.Add($"航点 {waypoint} 不存在，已自动替代为 {candidates[0]}。");
            }
            else if (candidates.Count > 1)
            {
                unresolved = true;
                final.Add(waypoint);
                issues.Add(new("AIRAC_SUBSTITUTE_NEEDS_CONFIRMATION",
                    $"航点 {waypoint} 不存在，替代候选 {string.Join("、", candidates)} 须飞行员确认，未自动替换。"));
            }
            else
            {
                unresolved = true;
                final.Add(waypoint);
                issues.Add(new("AIRAC_WAYPOINT_MISSING",
                    $"航点 {waypoint} 不存在且无可用替代，已保留原航点并明说，不伪造航点。"));
            }
        }

        if (unresolved)
            return new AiracCompatibilityResult
            {
                Status = AiracCompatibilityStatus.WaypointConflict,
                AgreedCycle = distinctCycles[0],
                FinalWaypoints = final,
                Announcements = announcements,
                Issues = issues,
                Message = string.Join("；", issues.Select(i => i.Message))
            };
        return new AiracCompatibilityResult
        {
            Status = AiracCompatibilityStatus.Compatible,
            AgreedCycle = distinctCycles[0],
            FinalWaypoints = final,
            Announcements = announcements,
            Issues = issues,
            Message = announcements.Count > 0
                ? string.Join("；", announcements)
                : $"AIRAC 周期 {distinctCycles[0]} 一致，航点全部存在。"
        };
    }

    private static bool ValidCycle(string cycle) =>
        cycle.Length == 4 && cycle.All(char.IsAsciiDigit)
        && int.Parse(cycle[2..]) is >= 1 and <= 14;

    private static AiracCompatibilityResult Reject(List<AiracIssue> issues,
        IReadOnlyList<string> route) => new()
    {
        Status = AiracCompatibilityStatus.Rejected,
        FinalWaypoints = route,
        Issues = issues,
        Message = string.Join("；", issues.Select(i => i.Message))
    };
}
