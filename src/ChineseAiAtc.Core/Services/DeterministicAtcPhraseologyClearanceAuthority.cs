using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Production deterministic controller clearance authority for the phraseology
/// approval chain. It is deliberately stateless and only approves the exact
/// immutable request that passed the operational review and template checks.
/// It is not installed by default; callers must inject it explicitly.
/// </summary>
public sealed class DeterministicAtcPhraseologyClearanceAuthority
    : IAtcPhraseologyClearanceAuthority
{
    public static readonly TimeSpan DefaultApprovalValidity = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan MaximumApprovalValidity = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan DefaultMaximumEvidenceAge = OperationalClearanceGate.DefaultMaximumEvidenceAge;
    public static readonly TimeSpan MaximumEvidenceAge = OperationalClearanceGate.DefaultMaximumWeatherEvidenceAge;

    private static readonly Regex RunwayPattern = new(
        @"^(?<number>[0-9]{1,2})(?<suffix>[LRC])?$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly string[] ForbiddenBroadcastTexts =
    {
        "城市级 ACC",
        "项目模拟",
        "模拟频率",
        "这不是许可"
    };

    private readonly Func<DateTimeOffset> _utcNow;
    private readonly Func<string> _approvalIdFactory;
    private readonly TimeSpan _approvalValidity;
    private readonly TimeSpan _maximumEvidenceAge;

    public DeterministicAtcPhraseologyClearanceAuthority(
        Func<DateTimeOffset>? utcNow = null,
        Func<string>? approvalIdFactory = null,
        TimeSpan? approvalValidity = null,
        TimeSpan? maximumEvidenceAge = null)
    {
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _approvalIdFactory = approvalIdFactory ?? (() => Guid.NewGuid().ToString("N"));
        _approvalValidity = approvalValidity ?? DefaultApprovalValidity;
        _maximumEvidenceAge = maximumEvidenceAge ?? DefaultMaximumEvidenceAge;
    }

    public AtcPhraseologyApprovalDecision? ConsumeApproval(AtcPhraseologyApprovalRequest request)
    {
        try
        {
            return TryConsumeApproval(request);
        }
        catch (Exception)
        {
            // Approval is fail-closed: malformed input, clocks, or identifiers
            // never throw into the caller and never produce an approval.
            return null;
        }
    }

    private AtcPhraseologyApprovalDecision? TryConsumeApproval(AtcPhraseologyApprovalRequest? request)
    {
        if (request is null
            || request.Proposal is not { } proposal
            || request.SessionContext is not { } context
            || request.Review is not { } review
            || request.Phraseology is not { } phraseology
            || phraseology.Request is not { } pilot
            || phraseology.ClearanceContext is not { } clearance
            || review.Status != ClearanceValidationStatus.ValidatedForControllerReview
            || review.Failures is not { Count: 0 }
            || review.EvidenceSnapshot is not { } evidence
            || string.IsNullOrWhiteSpace(review.EvidenceSnapshotId)
            || string.IsNullOrWhiteSpace(evidence.SnapshotId)
            || !string.Equals(review.EvidenceSnapshotId, evidence.SnapshotId, StringComparison.Ordinal))
            return null;

        if (_approvalValidity <= TimeSpan.Zero || _approvalValidity > MaximumApprovalValidity
            || _maximumEvidenceAge <= TimeSpan.Zero || _maximumEvidenceAge > MaximumEvidenceAge)
            return null;

        var now = _utcNow();
        if (now == default || now.Offset != TimeSpan.Zero)
            return null;
        if (!IsUtc(request.RequestedAtUtc) || request.RequestedAtUtc > now
            || now - request.RequestedAtUtc > _maximumEvidenceAge)
            return null;
        if (!IsUtc(evidence.ObservedAtUtc) || evidence.ObservedAtUtc > now
            || now - evidence.ObservedAtUtc > _maximumEvidenceAge)
            return null;

        if (!ValidIdentity(proposal, context, evidence))
            return null;
        if (!ValidProposal(proposal, pilot))
            return null;

        var scenario = proposal.Intent switch
        {
            AtcIntent.RequestDepartureClearance => AtcPhraseologyScenario.ClearanceInstruction,
            AtcIntent.RequestPushback => AtcPhraseologyScenario.PushbackInstruction,
            AtcIntent.RequestTaxi => AtcPhraseologyScenario.TaxiInstruction,
            AtcIntent.RequestTakeoff => AtcPhraseologyScenario.TakeoffInstruction,
            AtcIntent.RequestLanding => AtcPhraseologyScenario.LandingInstruction,
            AtcIntent.ControllerDescent => AtcPhraseologyScenario.CenterInstruction,
            _ => AtcPhraseologyScenario.Unknown
        };
        if (scenario == AtcPhraseologyScenario.Unknown
            || !IsStationAllowed(proposal.Intent, context.ActiveStation)
            || !IsFlightPhaseAllowed(proposal.Intent, context.CurrentFlightPhase)
            || phraseology.Scenario != scenario
            || clearance.Status != ClearanceValidationStatus.ValidatedForControllerReview
            || clearance.Scenario != scenario
            || clearance.ValidationFailures is { Count: > 0 }
            || pilot.Intent != proposal.Intent
            || pilot.Station != context.ActiveStation
            || !string.Equals(pilot.Callsign, context.Callsign, StringComparison.OrdinalIgnoreCase)
            || pilot.UntrustedFields is { Count: > 0 })
            return null;

        if (scenario == AtcPhraseologyScenario.ClearanceInstruction
            && (proposal.DepartureClearance is not { IsValid: true } departure
                || evidence.DepartureClearance != departure
                || request.ActivePlanVersion != departure.PlanVersion
                || !evidence.ActiveRadioVerified
                || !new OperationalClearanceGate(null).IsEvidenceFresh(evidence, now, proposal.Intent)))
            return null;

        if (scenario == AtcPhraseologyScenario.CenterInstruction
            && (proposal.DescentClearance is not { IsValid: true } descent
                || evidence.DescentSafety is not { IsSafe: true } safety
                || safety.Values != descent || request.ActivePlanVersion != descent.PlanVersion
                || !descent.MatchesRoute(phraseology.RouteResolution, phraseology.CurrentSegmentIndex)
                || evidence.TrafficStatus != TrafficSeparationStatus.Satisfied
                || !evidence.ActiveRadioVerified
                || !new OperationalClearanceGate(null).IsEvidenceFresh(evidence, now, proposal.Intent)))
            return null;

        if (!ValidCandidateFields(proposal, clearance, scenario))
            return null;
        if (!ValidRouteResolution(phraseology, scenario, context.AirportId))
            return null;

        var approvalId = _approvalIdFactory();
        if (!AtcPhraseologyApprovalAudit.IsValidApprovalId(approvalId))
            return null;

        var expiresAtUtc = now + _approvalValidity;
        var evidenceExpiry = evidence.ObservedAtUtc + _maximumEvidenceAge;
        if (evidenceExpiry < expiresAtUtc)
            expiresAtUtc = evidenceExpiry;
        if (expiresAtUtc <= now)
            return null;

        return new AtcPhraseologyApprovalDecision(request, approvalId, now, expiresAtUtc);
    }

    private static bool ValidIdentity(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        OperationalClearanceEvidenceSnapshot evidence)
    {
        if (string.IsNullOrWhiteSpace(proposal.ProposalId)
            || proposal.ProposalId.Length > 128
            || proposal.ProposalId.Any(char.IsControl)
            || string.IsNullOrWhiteSpace(proposal.SessionId)
            || string.IsNullOrWhiteSpace(proposal.Callsign)
            || string.IsNullOrWhiteSpace(proposal.AirportId)
            || string.IsNullOrWhiteSpace(context.SessionId)
            || string.IsNullOrWhiteSpace(context.Callsign)
            || string.IsNullOrWhiteSpace(context.AirportId)
            || !Enum.IsDefined(context.ActiveStation)
            || context.ActiveStation == AtcStation.Unknown
            || !Enum.IsDefined(context.CurrentFlightPhase)
            || context.CurrentFlightPhase == FlightPhase.Unknown)
            return false;

        return string.Equals(proposal.SessionId, context.SessionId, StringComparison.Ordinal)
            && string.Equals(proposal.SessionId, evidence.SessionId, StringComparison.Ordinal)
            && string.Equals(proposal.Callsign, context.Callsign, StringComparison.OrdinalIgnoreCase)
            && string.Equals(proposal.Callsign, evidence.Callsign, StringComparison.OrdinalIgnoreCase)
            && string.Equals(proposal.AirportId, context.AirportId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(proposal.AirportId, evidence.AirportId, StringComparison.OrdinalIgnoreCase)
            && Enum.IsDefined(proposal.RequestedByStation)
            && proposal.RequestedByStation == context.ActiveStation
            && evidence.ActiveStation == context.ActiveStation
            && evidence.CurrentFlightPhase == context.CurrentFlightPhase;
    }

    private static bool ValidProposal(
        OperationalClearanceProposal proposal,
        AtcRequest pilot)
    {
        if (!Enum.IsDefined(proposal.Intent) || proposal.Intent == AtcIntent.Unknown)
            return false;

        return !string.IsNullOrWhiteSpace(pilot.Callsign)
            && string.Equals(pilot.Callsign, proposal.Callsign, StringComparison.OrdinalIgnoreCase)
            && pilot.Station == proposal.RequestedByStation;
    }

    private static bool ValidCandidateFields(
        OperationalClearanceProposal proposal,
        AtcPhraseologyClearanceContext clearance,
        AtcPhraseologyScenario scenario)
    {
        // No unrelated clearance fields may ride along with this scenario.
        if ((scenario != AtcPhraseologyScenario.ClearanceInstruction
                && (clearance.Destination is not null || clearance.RouteOrDepartureProcedure is not null
                    || clearance.InitialAltitudeFeet.HasValue || clearance.Squawk is not null))
            || (scenario != AtcPhraseologyScenario.CenterInstruction
                && (clearance.AssignedAltitudeFeet.HasValue
                    || clearance.AltitudeInstruction != AtcPhraseologyAltitudeInstruction.None))
            || clearance.AssignedHeadingDegrees.HasValue
            || clearance.AssignedSpeedKnots.HasValue
            || clearance.DirectToFix is not null
            || clearance.ApproachGuidance is not null
            || clearance.CancelledClearance is not null)
            return false;

        switch (scenario)
        {
            case AtcPhraseologyScenario.ClearanceInstruction:
                return proposal.DepartureClearance is { IsValid: true } departure
                    && departure.Matches(clearance)
                    && proposal.Runway is null && proposal.GroundRouteId is null
                    && clearance.Runway is null && clearance.GroundRouteId is null
                    && clearance.Stand is null && clearance.TaxiRoute is null && clearance.HoldShortPoint is null
                    && clearance.WindDirectionDegrees is null && clearance.WindSpeedKnots is null;

            case AtcPhraseologyScenario.CenterInstruction:
                return proposal.DescentClearance is { IsValid: true } descent && descent.Matches(clearance)
                    && proposal.Runway is null && proposal.GroundRouteId is null
                    && clearance.Runway is null && clearance.GroundRouteId is null
                    && clearance.Stand is null && clearance.TaxiRoute is null && clearance.HoldShortPoint is null
                    && clearance.WindDirectionDegrees is null && clearance.WindSpeedKnots is null;

            case AtcPhraseologyScenario.PushbackInstruction:
                return HasText(clearance.GroundRouteId)
                    && IsValidRouteId(clearance.GroundRouteId)
                    && string.Equals(clearance.GroundRouteId, proposal.GroundRouteId, StringComparison.Ordinal)
                    && IsValidOperationalText(clearance.Stand)
                    && clearance.TaxiRoute is null
                    && clearance.HoldShortPoint is null
                    && clearance.Runway is null
                    && !clearance.WindDirectionDegrees.HasValue
                    && !clearance.WindSpeedKnots.HasValue;

            case AtcPhraseologyScenario.TaxiInstruction:
                return HasText(clearance.GroundRouteId)
                    && IsValidRouteId(clearance.GroundRouteId)
                    && string.Equals(clearance.GroundRouteId, proposal.GroundRouteId, StringComparison.Ordinal)
                    && IsValidOperationalText(clearance.TaxiRoute)
                    && IsValidOperationalText(clearance.HoldShortPoint)
                    && IsValidRunway(clearance.Runway)
                    && clearance.Stand is null
                    && !clearance.WindDirectionDegrees.HasValue
                    && !clearance.WindSpeedKnots.HasValue;

            case AtcPhraseologyScenario.TakeoffInstruction:
            case AtcPhraseologyScenario.LandingInstruction:
                return clearance.GroundRouteId is null
                    && proposal.GroundRouteId is null
                    && clearance.Stand is null
                    && clearance.TaxiRoute is null
                    && clearance.HoldShortPoint is null
                    && IsValidRunway(clearance.Runway)
                    && string.Equals(
                        clearance.Runway?.Trim(),
                        proposal.Runway?.Trim(),
                        StringComparison.OrdinalIgnoreCase)
                    && clearance.WindDirectionDegrees is >= 0 and <= 360
                    && clearance.WindSpeedKnots is >= 0 and <= 200;

            default:
                return false;
        }
    }

    private static bool ValidRouteResolution(
        AtcPhraseologyTemplateRequest phraseology,
        AtcPhraseologyScenario scenario,
        string airportId)
    {
        if (phraseology.RouteResolution is null)
            return scenario is not (AtcPhraseologyScenario.ClearanceInstruction or AtcPhraseologyScenario.CenterInstruction)
                && phraseology.CurrentSegmentIndex is null;

        var resolution = phraseology.RouteResolution;
        if (!RealAtcRouteResolver.IsVerifiedForBroadcast(resolution)
            || phraseology.CurrentSegmentIndex is not int index
            || index < 0
            || resolution.Segments is null
            || index >= resolution.Segments.Count)
            return false;

        if (scenario == AtcPhraseologyScenario.ClearanceInstruction
            && (resolution.Segments[index].UnitKind != AtcAirspaceUnitKind.ClearanceDelivery
                || resolution.Segments.Take(index).Any(segment => segment.UnitKind == AtcAirspaceUnitKind.ClearanceDelivery)))
            return false;
        var endpoint = scenario is AtcPhraseologyScenario.LandingInstruction or AtcPhraseologyScenario.CenterInstruction
            ? resolution.DestinationAirportId
            : resolution.OriginAirportId;
        return string.Equals(endpoint, airportId, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsStationAllowed(AtcIntent intent, AtcStation station) =>
        intent switch
        {
            AtcIntent.RequestDepartureClearance => station == AtcStation.ClearanceDelivery,
            AtcIntent.ControllerDescent => station == AtcStation.Center,
            AtcIntent.RequestPushback => station is AtcStation.Ground or AtcStation.Apron,
            AtcIntent.RequestTaxi => station == AtcStation.Ground,
            AtcIntent.RequestTakeoff or AtcIntent.RequestLanding => station == AtcStation.Tower,
            _ => false
        };

    private static bool IsFlightPhaseAllowed(AtcIntent intent, FlightPhase phase) =>
        intent switch
        {
            AtcIntent.RequestDepartureClearance => phase == FlightPhase.Parked,
            AtcIntent.ControllerDescent => phase == FlightPhase.Cruise,
            AtcIntent.RequestPushback => phase == FlightPhase.Parked,
            AtcIntent.RequestTaxi => phase is FlightPhase.Parked or FlightPhase.Pushback,
            AtcIntent.RequestTakeoff => phase == FlightPhase.Taxi,
            AtcIntent.RequestLanding => phase == FlightPhase.Approach,
            _ => false
        };

    private static bool IsUtc(DateTimeOffset value) => value.Offset == TimeSpan.Zero;

    private static bool HasText(string? value) => !string.IsNullOrWhiteSpace(value);

    private static bool IsValidOperationalText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        var trimmed = value.Trim();
        return trimmed.Length <= 64
            && !trimmed.Any(char.IsControl)
            && !ForbiddenBroadcastTexts.Any(marker =>
                trimmed.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsValidRouteId(string? value) =>
        value is { Length: >= 1 and <= 64 }
        && value.All(character => char.IsLetterOrDigit(character) || character is '-' or '_' or '.');

    private static bool IsValidRunway(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        var token = value.Trim().ToUpperInvariant();
        var match = RunwayPattern.Match(token);
        return match.Success
            && int.TryParse(match.Groups["number"].Value, out var number)
            && number is >= 1 and <= 36;
    }
}
