using System.Security.Cryptography;
using System.Text;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Deterministic, auditable project-airspace authority for target position and
/// directed-link availability. It only marks a route link available when the
/// active Host control is connected at the exact generation/epoch and the link
/// is a declared adjacent link in the validated project airspace plan.
/// No UI input, network, simulator scan or guessed boundary is used.
/// </summary>
public sealed class HostControllerAvailabilityAuthority
{
    public const long AuthorityGeneration = 1;
    private readonly AtcAirspacePlan airspace;
    private readonly FrequencyPlan frequency;
    private readonly Func<HostHandoffControl?> controlSource;
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private readonly string authorityId;
    private long sequence;

    public HostControllerAvailabilityAuthority(AtcAirspacePlan airspace, FrequencyPlan frequency,
        Func<HostHandoffControl?> controlSource, TimeProvider? clock = null)
    {
        this.airspace = airspace ?? throw new ArgumentNullException(nameof(airspace));
        this.frequency = frequency ?? throw new ArgumentNullException(nameof(frequency));
        this.controlSource = controlSource ?? throw new ArgumentNullException(nameof(controlSource));
        this.clock = clock ?? TimeProvider.System;
        if (string.IsNullOrWhiteSpace(airspace.PlanId) || string.IsNullOrWhiteSpace(airspace.PlanVersion)
            || string.IsNullOrWhiteSpace(frequency.PlanVersion))
            throw new ArgumentException("Airspace and frequency plan identity is required.");
        authorityId = $"project-airspace/{airspace.PlanId}/{airspace.PlanVersion}";
    }

    public string AuthorityId => authorityId;

    public ControllerAvailabilitySourceV2 CreateSource()
    {
        lock (gate)
            return new(AuthorityId, AuthorityGeneration, sequence);
    }

    public IReadOnlyList<HostHandoffAvailabilityInput> Observe(HandoffOperationContext request)
    {
        try
        {
            if (request is null || string.IsNullOrWhiteSpace(request.DirectedHandoffLinkId)
                || request.LegIndex is not int legIndex || legIndex < 0
                || request.CoverageVersion != airspace.PlanVersion
                || request.FrequencyPlanVersion != frequency.PlanVersion
                || request.TargetPositionId == request.SourcePositionId)
                return [];

            var control = controlSource();
            if (control is not { Connected: true }
                || control.Generation != request.RadioConnectionGeneration
                || control.Epoch != request.ControlEpoch)
                return [];

            var route = airspace.Routes.FirstOrDefault(candidate =>
                candidate.SegmentIds.Count > legIndex + 1
                && candidate.SegmentIds[legIndex] == request.SourcePositionId
                && candidate.SegmentIds[legIndex + 1] == request.TargetPositionId);
            if (route is null || string.IsNullOrWhiteSpace(route.Id))
                return [];
            var source = airspace.Segments.SingleOrDefault(item => item.Id == request.SourcePositionId);
            var target = airspace.Segments.SingleOrDefault(item => item.Id == request.TargetPositionId);
            if (source is null || target is null)
                return [];
            var sourceUnit = airspace.Units.SingleOrDefault(unit => unit.Id == source.UnitId);
            var targetUnit = airspace.Units.SingleOrDefault(unit => unit.Id == target.UnitId);
            if (sourceUnit is null || targetUnit is null
                || Station(sourceUnit.Kind) != request.SourceStation
                || Station(targetUnit.Kind) != request.TargetStation)
                return [];

            var expectedLink = $"AIRSPACE/{route.Id}/{legIndex}";
            var expectedCenterLink = $"ACC/{request.RouteKey}/{legIndex}";
            if (request.DirectedHandoffLinkId != expectedLink
                && request.DirectedHandoffLinkId != expectedCenterLink)
                return [];

            var now = clock.GetUtcNow();
            if (now.Offset != TimeSpan.Zero)
                return [];
            var evidence = Encoding.UTF8.GetBytes(
                $"{airspace.PlanId}|{airspace.PlanVersion}|{frequency.PlanVersion}|{route.Id}|{legIndex}|{source.Id}|{target.Id}");
            var digest = Convert.ToHexString(SHA256.HashData(evidence));
            var evidenceId = $"{authorityId}/{route.Id}/{legIndex}/{source.Id}>{target.Id}";
            var available = ControllerAvailabilityStatus.Available;
            var none = ControllerAvailabilityFailureKind.None;
            lock (gate)
            {
                var first = ++sequence;
                var second = ++sequence;
                var position = new ControllerAvailabilityObservation(
                    request.SessionId, request.PlanVersion, request.CoverageVersion,
                    request.FrequencyPlanVersion, AuthorityGeneration, first, now,
                    ControllerAvailabilitySubjectKind.Position, request.TargetPositionId,
                    null, null, available, none, AuthorityId, evidenceId, digest);
                var link = new ControllerAvailabilityObservation(
                    request.SessionId, request.PlanVersion, request.CoverageVersion,
                    request.FrequencyPlanVersion, AuthorityGeneration, second, now,
                    ControllerAvailabilitySubjectKind.DirectedHandoffLink,
                    request.DirectedHandoffLinkId!, request.SourcePositionId,
                    request.TargetPositionId, available, none, AuthorityId, evidenceId, digest);
                return
                [
                    new HostHandoffAvailabilityInput(position, evidence),
                    new HostHandoffAvailabilityInput(link, evidence)
                ];
            }
        }
        catch (Exception)
        {
            return [];
        }
    }

    private static AtcStation Station(AtcAirspaceUnitKind kind) => kind switch
    {
        AtcAirspaceUnitKind.ClearanceDelivery => AtcStation.ClearanceDelivery,
        AtcAirspaceUnitKind.Ground => AtcStation.Ground,
        AtcAirspaceUnitKind.Tower => AtcStation.Tower,
        AtcAirspaceUnitKind.Departure => AtcStation.Departure,
        AtcAirspaceUnitKind.Approach => AtcStation.Approach,
        AtcAirspaceUnitKind.AreaControl => AtcStation.Center,
        _ => AtcStation.Unknown
    };
}
