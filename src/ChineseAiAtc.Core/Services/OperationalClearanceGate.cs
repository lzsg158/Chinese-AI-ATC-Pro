using System.Diagnostics;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Trusted host adapter for current simulator and project-authored operational evidence.
/// AI/NLU components must never implement or supply this provider.
/// </summary>
public interface IOperationalClearanceEvidenceProvider
{
    Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Deterministic fail-closed gate. A positive result only permits presentation for
/// controller review; it does not issue a clearance or command simulator equipment.
/// </summary>
public sealed class OperationalClearanceGate
{
    public static readonly TimeSpan DefaultMaximumEvidenceAge = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan DefaultEvidenceLookupTimeout = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan DefaultMaximumWeatherEvidenceAge = TimeSpan.FromMinutes(90);

    private readonly TimeSpan _evidenceLookupTimeout;
    private readonly IOperationalClearanceEvidenceProvider? _evidenceProvider;
    private readonly TimeSpan _maximumEvidenceAge;
    private readonly TimeSpan _maximumWeatherEvidenceAge;

    public OperationalClearanceGate(
        IOperationalClearanceEvidenceProvider? evidenceProvider,
        TimeSpan? maximumEvidenceAge = null,
        TimeSpan? evidenceLookupTimeout = null,
        TimeSpan? maximumWeatherEvidenceAge = null)
    {
        _evidenceProvider = evidenceProvider;
        _evidenceLookupTimeout = evidenceLookupTimeout ?? DefaultEvidenceLookupTimeout;
        if (_evidenceLookupTimeout < TimeSpan.FromMilliseconds(1)
            || _evidenceLookupTimeout > TimeSpan.FromMinutes(1))
            throw new ArgumentOutOfRangeException(nameof(evidenceLookupTimeout));
        _maximumEvidenceAge = maximumEvidenceAge ?? DefaultMaximumEvidenceAge;
        if (_maximumEvidenceAge <= TimeSpan.Zero || _maximumEvidenceAge > TimeSpan.FromMinutes(1))
            throw new ArgumentOutOfRangeException(
                nameof(maximumEvidenceAge),
                "证据有效期必须大于零且不超过一分钟。");
        _maximumWeatherEvidenceAge = maximumWeatherEvidenceAge ?? DefaultMaximumWeatherEvidenceAge;
        if (_maximumWeatherEvidenceAge <= TimeSpan.Zero
            || _maximumWeatherEvidenceAge > TimeSpan.FromHours(6))
            throw new ArgumentOutOfRangeException(
                nameof(maximumWeatherEvidenceAge),
                "天气证据有效期必须大于零且不超过六小时。");
    }

    public async Task<ClearanceValidationResult> ValidateAsync(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(context);

        cancellationToken.ThrowIfCancellationRequested();
        var failures = new HashSet<ClearanceValidationFailure>();
        if (!IsValidProposal(proposal))
            failures.Add(ClearanceValidationFailure.InvalidProposal);

        if (!IsValidContext(context) || nowUtc == default || nowUtc.Offset != TimeSpan.Zero)
            failures.Add(ClearanceValidationFailure.InvalidContext);

        if (!Enum.IsDefined(proposal.Intent)
            || proposal.Intent is not (AtcIntent.RequestPushback
                or AtcIntent.RequestTaxi
                or AtcIntent.RequestTakeoff
                or AtcIntent.RequestLanding
                or AtcIntent.RequestDepartureClearance
                or AtcIntent.ControllerDescent))
            failures.Add(ClearanceValidationFailure.UnsupportedIntent);

        if (proposal.SessionId != context.SessionId
            || !string.Equals(proposal.Callsign, context.Callsign, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(proposal.AirportId, context.AirportId, StringComparison.OrdinalIgnoreCase)
            || proposal.RequestedByStation != context.ActiveStation)
            failures.Add(ClearanceValidationFailure.ContextMismatch);

        if (!IsStationAllowed(proposal.Intent, context.ActiveStation))
            failures.Add(ClearanceValidationFailure.StationNotAllowed);

        if (!IsFlightPhaseAllowed(proposal.Intent, context.CurrentFlightPhase))
            failures.Add(ClearanceValidationFailure.FlightPhaseNotAllowed);

        if (failures.Count > 0)
            return Rejected(failures);

        if (_evidenceProvider is null)
            return Rejected(ClearanceValidationFailure.EvidenceProviderUnavailable);

        OperationalClearanceEvidenceSnapshot? evidence;
        using var lookup = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var evidenceLookupStartedAt = Stopwatch.GetTimestamp();
        lookup.CancelAfter(_evidenceLookupTimeout);
        try
        {
            // A provider may ignore cancellation. Stop waiting independently and
            // never attach a late result to this review or a subsequent one.
            var pending = _evidenceProvider.GetEvidenceAsync(proposal, context, lookup.Token);
            evidence = await pending.WaitAsync(lookup.Token).ConfigureAwait(false);
        }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Rejected(ClearanceValidationFailure.EvidenceProviderFailure);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (lookup.IsCancellationRequested
            || Stopwatch.GetElapsedTime(evidenceLookupStartedAt) >= _evidenceLookupTimeout)
            return Rejected(ClearanceValidationFailure.EvidenceProviderFailure);

        if (evidence is null)
            return Rejected(ClearanceValidationFailure.EvidenceUnavailable);

        var auditEvidence = IsStructurallyValidEvidence(evidence) ? evidence : null;
        var evidenceSnapshotId = IsGuidN(evidence.SnapshotId) ? evidence.SnapshotId : null;

        var validationTimeUtc = nowUtc + Stopwatch.GetElapsedTime(evidenceLookupStartedAt);
        ValidateEvidence(proposal, context, evidence, validationTimeUtc, failures);
        if (failures.Count > 0)
            return Rejected(failures, evidenceSnapshotId, auditEvidence);

        return new ClearanceValidationResult(
            ClearanceValidationStatus.ValidatedForControllerReview,
            Array.Empty<ClearanceValidationFailure>(),
            evidenceSnapshotId)
        {
            EvidenceSnapshot = auditEvidence
        };
    }

    internal bool IsEvidenceFresh(OperationalClearanceEvidenceSnapshot evidence, DateTimeOffset nowUtc) =>
        evidence.ObservedAtUtc != default && evidence.ObservedAtUtc.Offset == TimeSpan.Zero
        && nowUtc.Offset == TimeSpan.Zero && nowUtc >= evidence.ObservedAtUtc
        && nowUtc - evidence.ObservedAtUtc <= _maximumEvidenceAge;

    internal bool IsEvidenceFresh(OperationalClearanceEvidenceSnapshot evidence,
        DateTimeOffset nowUtc, AtcIntent intent)
    {
        if (!IsEvidenceFresh(evidence, nowUtc)) return false;
        var failures = new HashSet<ClearanceValidationFailure>();
        ValidateProvenance(intent, evidence, nowUtc, failures);
        return failures.Count == 0;
    }

    private void ValidateEvidence(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        OperationalClearanceEvidenceSnapshot evidence,
        DateTimeOffset nowUtc,
        ISet<ClearanceValidationFailure> failures)
    {
        if (!IsStructurallyValidEvidence(evidence))
        {
            failures.Add(ClearanceValidationFailure.InvalidEvidence);
            return;
        }

        if (evidence.SessionId != context.SessionId
            || !string.Equals(evidence.Callsign, context.Callsign, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(evidence.AirportId, context.AirportId, StringComparison.OrdinalIgnoreCase)
            || evidence.ActiveStation != context.ActiveStation
            || evidence.CurrentFlightPhase != context.CurrentFlightPhase)
            failures.Add(ClearanceValidationFailure.ContextMismatch);

        if (evidence.ObservedAtUtc == default
            || evidence.ObservedAtUtc.Offset != TimeSpan.Zero
            || nowUtc < evidence.ObservedAtUtc
            || nowUtc - evidence.ObservedAtUtc > _maximumEvidenceAge)
            failures.Add(ClearanceValidationFailure.StaleEvidence);

        ValidateProvenance(proposal.Intent, evidence, nowUtc, failures);

        if (!evidence.ActiveRadioVerified)
            failures.Add(ClearanceValidationFailure.RadioNotVerified);

        switch (proposal.Intent)
        {
            case AtcIntent.RequestDepartureClearance:
                if (proposal.DepartureClearance is not { IsValid: true } values
                    || evidence.DepartureClearance != values)
                    failures.Add(ClearanceValidationFailure.DepartureClearanceMismatch);
                break;

            case AtcIntent.ControllerDescent:
                if (proposal.DescentClearance is not { IsValid: true } descent
                    || evidence.DescentSafety?.Values != descent)
                    failures.Add(ClearanceValidationFailure.DescentClearanceMismatch);
                if (evidence.DescentSafety is not { IsSafe: true })
                    failures.Add(ClearanceValidationFailure.DescentAltitudeNotSafe);
                if (evidence.TrafficStatus != TrafficSeparationStatus.Satisfied)
                    failures.Add(ClearanceValidationFailure.TrafficSeparationNotConfirmed);
                break;

            case AtcIntent.RequestPushback:
                if (evidence.StandAreaStatus != GroundAreaSafetyStatus.Clear)
                    failures.Add(ClearanceValidationFailure.StandAreaNotClear);
                ValidateGroundRoute(proposal, evidence, failures);
                break;

            case AtcIntent.RequestTaxi:
                ValidateGroundRoute(proposal, evidence, failures);
                if (evidence.RunwayCrossingStatus is not (
                    RunwayCrossingAuthorizationStatus.NotRequired
                    or RunwayCrossingAuthorizationStatus.Authorized))
                    failures.Add(ClearanceValidationFailure.RunwayCrossingNotAuthorized);
                break;

            case AtcIntent.RequestTakeoff:
            case AtcIntent.RequestLanding:
                if (!string.Equals(proposal.Runway, evidence.Runway, StringComparison.OrdinalIgnoreCase))
                    failures.Add(ClearanceValidationFailure.RunwayMismatch);
                if (evidence.RunwayOccupancy != RunwayOccupancyStatus.Clear)
                    failures.Add(ClearanceValidationFailure.RunwayNotClear);
                if (evidence.WeatherStatus != WeatherOperationalStatus.WithinLimits)
                    failures.Add(ClearanceValidationFailure.WeatherNotWithinLimits);
                if (evidence.TrafficStatus != TrafficSeparationStatus.Satisfied)
                    failures.Add(ClearanceValidationFailure.TrafficSeparationNotConfirmed);
                break;
        }
    }

    private static void ValidateGroundRoute(
        OperationalClearanceProposal proposal,
        OperationalClearanceEvidenceSnapshot evidence,
        ISet<ClearanceValidationFailure> failures)
    {
        if (!string.Equals(
            proposal.GroundRouteId,
            evidence.GroundRouteId,
            StringComparison.Ordinal))
            failures.Add(ClearanceValidationFailure.GroundRouteNotValidated);

        if (evidence.GroundRouteStatus != GroundRouteValidationStatus.Validated)
            failures.Add(ClearanceValidationFailure.GroundRouteNotValidated);
    }

    private static ClearanceValidationResult Rejected(
        ClearanceValidationFailure failure) =>
        Rejected(new[] { failure });

    private static ClearanceValidationResult Rejected(
        IEnumerable<ClearanceValidationFailure> failures,
        string? evidenceSnapshotId = null,
        OperationalClearanceEvidenceSnapshot? evidenceSnapshot = null) =>
        new(
            ClearanceValidationStatus.Rejected,
            failures.Distinct().ToList().AsReadOnly(),
            evidenceSnapshotId)
        {
            EvidenceSnapshot = evidenceSnapshot
        };

    private void ValidateProvenance(
        AtcIntent intent,
        OperationalClearanceEvidenceSnapshot evidence,
        DateTimeOffset nowUtc,
        ISet<ClearanceValidationFailure> failures)
    {
        foreach (var field in RequiredEvidenceFields(intent))
        {
            if (!evidence.Provenance.TryGetValue(field, out var provenance)
                || provenance is null)
            {
                failures.Add(ClearanceValidationFailure.EvidenceNotTrusted);
                continue;
            }

            if (provenance.Trust != OperationalEvidenceTrust.Trusted)
            {
                failures.Add(ClearanceValidationFailure.EvidenceNotTrusted);
                continue;
            }

            var maximumAge = field == OperationalEvidenceField.WeatherStatus
                ? _maximumWeatherEvidenceAge
                : _maximumEvidenceAge;
            if (provenance.ObservedAtUtc == default
                || provenance.ObservedAtUtc.Offset != TimeSpan.Zero
                || nowUtc < provenance.ObservedAtUtc
                || nowUtc - provenance.ObservedAtUtc > maximumAge)
                failures.Add(ClearanceValidationFailure.StaleEvidence);
        }
    }

    private static IReadOnlyList<OperationalEvidenceField> RequiredEvidenceFields(
        AtcIntent intent) => intent switch
    {
        AtcIntent.RequestDepartureClearance =>
        [
            OperationalEvidenceField.ActiveRadio,
            OperationalEvidenceField.DepartureClearance
        ],
        AtcIntent.ControllerDescent =>
        [
            OperationalEvidenceField.ActiveRadio,
            OperationalEvidenceField.DescentClearance,
            OperationalEvidenceField.TrafficStatus
        ],
        AtcIntent.RequestPushback =>
        [
            OperationalEvidenceField.ActiveRadio,
            OperationalEvidenceField.StandAreaStatus,
            OperationalEvidenceField.GroundRouteStatus,
            OperationalEvidenceField.GroundRouteId
        ],
        AtcIntent.RequestTaxi =>
        [
            OperationalEvidenceField.ActiveRadio,
            OperationalEvidenceField.GroundRouteStatus,
            OperationalEvidenceField.GroundRouteId,
            OperationalEvidenceField.RunwayCrossingStatus
        ],
        AtcIntent.RequestTakeoff or AtcIntent.RequestLanding =>
        [
            OperationalEvidenceField.ActiveRadio,
            OperationalEvidenceField.Runway,
            OperationalEvidenceField.RunwayOccupancy,
            OperationalEvidenceField.WeatherStatus,
            OperationalEvidenceField.TrafficStatus
        ],
        _ => Array.Empty<OperationalEvidenceField>()
    };

    private static bool IsStructurallyValidEvidence(
        OperationalClearanceEvidenceSnapshot evidence) =>
        IsGuidN(evidence.SnapshotId)
        && IsGuidN(evidence.SessionId)
        && IsValidCallsign(evidence.Callsign)
        && IsValidAirportId(evidence.AirportId)
        && evidence.ObservedAtUtc != default
        && evidence.ObservedAtUtc.Offset == TimeSpan.Zero
        && Enum.IsDefined(evidence.ActiveStation)
        && Enum.IsDefined(evidence.CurrentFlightPhase)
        && Enum.IsDefined(evidence.StandAreaStatus)
        && Enum.IsDefined(evidence.GroundRouteStatus)
        && Enum.IsDefined(evidence.RunwayCrossingStatus)
        && Enum.IsDefined(evidence.RunwayOccupancy)
        && Enum.IsDefined(evidence.WeatherStatus)
        && Enum.IsDefined(evidence.TrafficStatus)
        && IsBounded(evidence.Runway, 16)
        && IsBounded(evidence.GroundRouteId, 64)
        && (evidence.DepartureClearance is null || evidence.DepartureClearance.IsValid)
        && (evidence.DescentSafety is null || evidence.DescentSafety.IsValid)
        && IsStructurallyValidProvenance(evidence.Provenance);

    private static bool IsStructurallyValidProvenance(
        IReadOnlyDictionary<OperationalEvidenceField, OperationalEvidenceProvenance>? provenance)
    {
        if (provenance is null)
            return false;

        foreach (var pair in provenance)
        {
            if (!Enum.IsDefined(pair.Key)
                || pair.Value is not { } value
                || string.IsNullOrWhiteSpace(value.Source)
                || value.Source.Length > 128
                || value.Detail is { Length: > 256 }
                || value.ObservedAtUtc == default
                || value.ObservedAtUtc.Offset != TimeSpan.Zero
                || !Enum.IsDefined(value.Trust))
                return false;
        }

        return true;
    }

    private static bool IsValidProposal(OperationalClearanceProposal proposal) =>
        IsGuidN(proposal.ProposalId)
        && IsGuidN(proposal.SessionId)
        && IsValidCallsign(proposal.Callsign)
        && IsValidAirportId(proposal.AirportId)
        && Enum.IsDefined(proposal.Intent)
        && Enum.IsDefined(proposal.RequestedByStation)
        && (proposal.Intent is not (AtcIntent.RequestTakeoff or AtcIntent.RequestLanding)
            || IsValidRunway(proposal.Runway))
        && (proposal.Intent is not (AtcIntent.RequestPushback or AtcIntent.RequestTaxi)
            || IsValidRouteId(proposal.GroundRouteId))
        && (proposal.Intent == AtcIntent.RequestDepartureClearance
            ? proposal.DepartureClearance is { IsValid: true } && proposal.Runway is null && proposal.GroundRouteId is null
            : proposal.DepartureClearance is null)
        && (proposal.Intent == AtcIntent.ControllerDescent
            ? proposal.DescentClearance is { IsValid: true } && proposal.Runway is null && proposal.GroundRouteId is null
            : proposal.DescentClearance is null);

    private static bool IsValidContext(OperationalClearanceContext context) =>
        IsGuidN(context.SessionId)
        && IsValidCallsign(context.Callsign)
        && IsValidAirportId(context.AirportId)
        && Enum.IsDefined(context.ActiveStation)
        && context.ActiveStation != AtcStation.Unknown
        && Enum.IsDefined(context.CurrentFlightPhase)
        && context.CurrentFlightPhase != FlightPhase.Unknown;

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

    private static bool IsBounded(string? value, int maximumLength) =>
        value is null || value.Length <= maximumLength;

    private static bool IsGuidN(string? value) =>
        value is { Length: 32 } && Guid.TryParseExact(value, "N", out _);

    private static bool IsValidCallsign(string? value) =>
        value is { Length: >= 2 and <= 16 }
        && value == value.Trim()
        && !string.Equals(value, "未知呼号", StringComparison.Ordinal)
        && value.All(char.IsLetterOrDigit);

    private static bool IsValidAirportId(string? value) =>
        value is { Length: >= 2 and <= 32 }
        && value[0] != '-'
        && value.All(character => char.IsLetterOrDigit(character) || character is '-' or '_');

    private static bool IsValidRouteId(string? value) =>
        value is { Length: >= 1 and <= 64 }
        && value.All(character => char.IsLetterOrDigit(character) || character is '-' or '_' or '.');

    private static bool IsValidRunway(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length is not (2 or 3))
            return false;

        if (!int.TryParse(normalized[..2], out var number) || number is < 1 or > 36)
            return false;

        return normalized.Length == 2 || normalized[2] is 'L' or 'R' or 'C';
    }
}
