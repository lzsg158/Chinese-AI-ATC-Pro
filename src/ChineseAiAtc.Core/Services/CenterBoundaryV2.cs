using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Host-approved binding to one project-authored ACC frequency reference.</summary>
public sealed record CenterChannelV2(string PositionId, string FrequencyId,
    string Origin, bool PositionEnabled, FrequencyAssignment Channel)
{
    internal bool Matches(RouteAssignment assignment) =>
        PositionEnabled && PositionId == assignment.PositionId && FrequencyId == assignment.FrequencyId
        && Origin == "project-authored-fictional" && Channel is { Enabled: true }
        && FrequencyPlanValidator.IsValidFrequencyAssignment(Channel, out _);
}

/// <summary>
/// The trusted Host confirms a crossing at the end of SourceLegIndex and supplies
/// the authorized channels. The request cannot declare its own plan or coverage.
/// </summary>
public sealed record CenterBoundaryV2(Guid ActivationStamp, int SourceLegIndex,
    string ConfirmedFixId, string FrequencyVersion, CenterChannelV2 Source, CenterChannelV2 Target)
{
    internal RadioRouteV2? Resolve(RouteReleaseGate gate, string currentId, int firstLeg)
    {
        var active = gate.Active;
        var catalog = gate.CurrentCatalog;
        if (active is null || catalog is null || active.Stamp != ActivationStamp
            || catalog.Sha256 != active.CatalogSha256 || FrequencyVersion != catalog.FrequencyVersion
            || Source is null || Target is null || Source.PositionId != currentId
            || string.Equals(currentId, Target.PositionId, StringComparison.OrdinalIgnoreCase)
            || SourceLegIndex < firstLeg || SourceLegIndex >= active.Assignments.Count - 1
            || active.Plan.Legs[SourceLegIndex].ToFixId != ConfirmedFixId)
            return null;

        // Activation required complete coverage and a unique directed edge at
        // every change of owner. Only that exact adjacent pair is eligible.
        var from = active.Assignments[SourceLegIndex];
        var to = active.Assignments[SourceLegIndex + 1];
        if (!Source.Matches(from) || !Target.Matches(to)
            || Source.Channel.RadioUnit != Target.Channel.RadioUnit
            || Source.Channel.SpacingKHz != Target.Channel.SpacingKHz
            || Source.Channel.FrequencyMHz == Target.Channel.FrequencyMHz)
            return null;

        // Adjacent legs with the same owner need no swap. Never skip B in A-B-A.
        for (var i = firstLeg; i < SourceLegIndex; i++)
            if (active.Assignments[i].PositionId != currentId) return null;

        return new RadioRouteV2(active.Stamp.ToString("N"), catalog.CoverageVersion, FrequencyVersion,
            active.RouteKey, SourceLegIndex, currentId, to.PositionId, AtcStation.Center,
            Target.Channel.RadioUnit!.Value, Source.Channel.FrequencyMHz, Target.Channel.FrequencyMHz,
            Target.Channel.SpacingKHz);
    }
}
