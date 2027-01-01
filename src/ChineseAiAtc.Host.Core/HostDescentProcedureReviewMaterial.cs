using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Only observed simulator STAR geometry and normalized restrictions.
/// This is a candidate review input, not an independent audit/approval record.
/// It must never be passed to the reviewed descent corridor source as proof.</summary>
public sealed record HostDescentProcedureReviewMaterial(
    string PlanSha256, string DestinationIcao, SimulatorProcedureReviewPath Path,
    IReadOnlyList<ProcedureConstraintCheck> AltitudeChecks)
{
    public int UnknownAltitudeCount => AltitudeChecks.Count(x =>
        x.Status is ProcedureConstraintStatus.Unverified or ProcedureConstraintStatus.MissingPlanValue);
    public int ConflictingAltitudeCount => AltitudeChecks.Count(x => x.Status == ProcedureConstraintStatus.Conflict);
    public bool ExactProcedureName => string.Equals(Path.PlannedName, Path.GameName, StringComparison.OrdinalIgnoreCase);

    public string Message =>
        $"下降程序审核材料：{DestinationIcao} 跑道 {Path.Runway}，{Path.PlannedName} → 游戏 {Path.GameName}，"
        + $"{Path.Legs.Count} 个唯一程序航段；高度限制未核验 {UnknownAltitudeCount}，冲突 {ConflictingAltitudeCount}。"
        + (ExactProcedureName ? "" : "程序版本/名称不一致，须独立核对。")
        + "仅供审核，不代表地形、障碍物、FMS 或下降许可已通过。";

    public static HostDescentProcedureReviewMaterial? TryCreate(ActiveFlightPlan active,
        SimBriefPlanResult queriedPlan, HostLivePlanNavigationResult result)
    {
        // Only bind the exact activated OFP object, not a reconstructed
        // or separately queried plan (including manual lookup-only hints).
        if (!ReferenceEquals(active.Plan, queriedPlan)
            || queriedPlan.Source == SimBriefPlanSource.ManualInput
            || queriedPlan.Issues.Any(x => x.Code.StartsWith("SIMBRIEF_NAVLOG_", StringComparison.Ordinal))
            || HostReviewedDescentCorridorSource.ComputePlanSha256(active) is not { } hash
            || queriedPlan.DestinationIcao is not { Length: 4 } airport
            || airport != result.ObservedArrivalAirport
            || result.ArrivalProcedure is not { ReviewPath: { IsArrival: true } path } comparison
            || !comparison.Constraints.UniquePath || path.Legs.Count == 0
            || path.PlannedName != queriedPlan.Star || path.Runway != queriedPlan.PlannedArrivalRunway
            || comparison.Candidates.Count != 1 || comparison.Candidates[0] != path.GameName)
            return null;

        // Each observed leg must have exactly one altitude row, including
        // explicit NONE and unknown constraints. Never fill missing rows.
        var altitude = comparison.Constraints.Checks.Where(c => c.IsAltitude).OrderBy(c => c.LegIndex).ToArray();
        if (altitude.Length != path.Legs.Count || path.MatchedLegIndices.Count == 0
            || altitude.Where((row, index) => row.LegIndex != index || row.Limit != path.Legs[index].AltitudeLimit).Any())
            return null;
        return new(hash, airport, path, Array.AsReadOnly(altitude));
    }
}
