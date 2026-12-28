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
    // 2-1 contains a verified ordered logical control chain, not geographic fixes.
    // ConfirmedFixId binds the explicitly observed source segment ID in this mode.
    internal RadioRouteV2? ResolveAirspace(ActiveAirspaceRouteSnapshot active,
        string currentId, int segmentIndex)
    {
        if (ActivationStamp != active.Stamp || FrequencyVersion != active.FrequencyVersion
            || SourceLegIndex != segmentIndex || segmentIndex < 0
            || segmentIndex >= active.Resolution.Segments.Count - 1
            || ConfirmedFixId != currentId || Source is null || Target is null)
            return null;
        var from = active.Resolution.Segments[segmentIndex];
        var to = active.Resolution.Segments[segmentIndex + 1];
        bool Match(CenterChannelV2 channel, RealAtcResolvedSegment segment, int i) =>
            segment.UnitKind == AtcAirspaceUnitKind.AreaControl
            && channel.PositionId == segment.SegmentId
            && channel.FrequencyId == active.FrequencyIds[i]
            && channel.Origin == segment.FrequencyOrigin
            && channel.PositionEnabled && channel.Channel.Enabled
            && channel.Channel.FrequencyMHz == segment.FrequencyMHz
            && channel.Channel.SpacingKHz == segment.SpacingKHz
            && FrequencyPlanValidator.IsValidFrequencyAssignment(channel.Channel, out _);
        if (from.SegmentId != currentId || from.UnitId == to.UnitId
            || !Match(Source, from, segmentIndex) || !Match(Target, to, segmentIndex + 1)
            || Source.Channel.RadioUnit is not { } radio || Target.Channel.RadioUnit != radio
            || Source.Channel.SpacingKHz != Target.Channel.SpacingKHz
            || Source.Channel.FrequencyMHz == Target.Channel.FrequencyMHz)
            return null;
        return new(active.Stamp.ToString("N"), active.CoverageVersion, active.FrequencyVersion,
            active.Resolution.RouteId!, segmentIndex, from.SegmentId, to.SegmentId,
            AtcStation.Center, radio, from.FrequencyMHz, to.FrequencyMHz, to.SpacingKHz);
    }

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
