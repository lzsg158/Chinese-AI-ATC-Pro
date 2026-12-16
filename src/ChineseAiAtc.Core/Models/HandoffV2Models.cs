namespace ChineseAiAtc.Core.Models;

public enum ControllerContactVerificationStatus { Unknown, Unverified, Verified, Rejected }
public enum ControllerAvailabilityStatus { Unknown, Available, Unavailable }
public enum ControllerAvailabilitySubjectKind { Position, DirectedHandoffLink }
public enum ControllerAvailabilityFailureKind { None, PositionDisabled, DirectedHandoffLinkDisabled, Unknown }

/// <summary>Immutable request snapshot captured before the first asynchronous handoff operation.</summary>
public sealed record HandoffOperationContext
{
    public HandoffOperationContext(
        string sessionId, string handoffId, string sourcePositionId, string targetPositionId,
        AtcStation sourceStation, AtcStation targetStation,
        string planVersion, string coverageVersion, string frequencyPlanVersion,
        string? routeKey, int? legIndex, string? airportRecordId, string? directedHandoffLinkId,
        FlightPhase flightPhase, long flightPhaseVersion, long radioConnectionGeneration,
        long radioObservationSequenceBaseline,
        string? controllerContactSourceId, long? controllerContactSourceGeneration,
        long controllerContactSequenceBaseline,
        string? controllerAvailabilityAuthorityId, long? controllerAvailabilityAuthorityGeneration,
        long controllerAvailabilitySequenceBaseline,
        RadioUnit radioUnit, decimal expectedActiveFrequencyMHz, decimal? expectedStandbyFrequencyMHz,
        decimal targetFrequencyMHz, decimal targetSpacingKHz, DateTimeOffset startedAtUtc, long controlEpoch)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(handoffId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePositionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPositionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(planVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(coverageVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(frequencyPlanVersion);
        if (sourcePositionId == targetPositionId) throw new ArgumentException("Source and target position IDs must differ.");
        if (!Enum.IsDefined(sourceStation) || sourceStation == AtcStation.Unknown) throw new ArgumentOutOfRangeException(nameof(sourceStation));
        if (!Enum.IsDefined(targetStation) || targetStation == AtcStation.Unknown) throw new ArgumentOutOfRangeException(nameof(targetStation));
        if (!Enum.IsDefined(flightPhase) || flightPhase == FlightPhase.Unknown) throw new ArgumentOutOfRangeException(nameof(flightPhase));
        if (!Enum.IsDefined(radioUnit)) throw new ArgumentOutOfRangeException(nameof(radioUnit));
        if ((routeKey is null) != (legIndex is null)) throw new ArgumentException("RouteKey and LegIndex must be supplied together.");
        if (routeKey is not null && string.IsNullOrWhiteSpace(routeKey)) throw new ArgumentException("RouteKey cannot be empty.", nameof(routeKey));
        if (legIndex is < 0) throw new ArgumentOutOfRangeException(nameof(legIndex));
        if (string.IsNullOrWhiteSpace(airportRecordId) && routeKey is null)
            throw new ArgumentException("An airport record ID or an exact route key and leg index is required.");
        if (string.IsNullOrWhiteSpace(controllerContactSourceId) != (controllerContactSourceGeneration is null))
            throw new ArgumentException("Controller contact source ID and generation must be supplied together.");
        if (controllerContactSourceId is not null && string.IsNullOrWhiteSpace(controllerContactSourceId))
            throw new ArgumentException("Controller contact source ID cannot be empty.", nameof(controllerContactSourceId));
        if (string.IsNullOrWhiteSpace(controllerAvailabilityAuthorityId) != (controllerAvailabilityAuthorityGeneration is null))
            throw new ArgumentException("Controller availability authority ID and generation must be supplied together.");
        if (controllerAvailabilityAuthorityId is not null && string.IsNullOrWhiteSpace(controllerAvailabilityAuthorityId))
            throw new ArgumentException("Controller availability authority ID cannot be empty.", nameof(controllerAvailabilityAuthorityId));
        if (flightPhaseVersion < 0 || radioConnectionGeneration < 0 || radioObservationSequenceBaseline < 0
            || controllerContactSourceGeneration is < 0 || controllerContactSequenceBaseline < 0
            || controllerAvailabilityAuthorityGeneration is < 0 || controllerAvailabilitySequenceBaseline < 0
            || controlEpoch < 0)
            throw new ArgumentOutOfRangeException(nameof(radioConnectionGeneration), "Versions, generations, sequences and epochs cannot be negative.");
        if (expectedActiveFrequencyMHz <= 0 || expectedStandbyFrequencyMHz is <= 0
            || targetFrequencyMHz <= 0 || targetSpacingKHz <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetFrequencyMHz), "Radio frequencies and spacing must be positive.");
        if (startedAtUtc == default || startedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("A non-default UTC start time is required.", nameof(startedAtUtc));

        SessionId = sessionId;
        HandoffId = handoffId;
        SourcePositionId = sourcePositionId;
        TargetPositionId = targetPositionId;
        SourceStation = sourceStation;
        TargetStation = targetStation;
        PlanVersion = planVersion;
        CoverageVersion = coverageVersion;
        FrequencyPlanVersion = frequencyPlanVersion;
        RouteKey = routeKey;
        LegIndex = legIndex;
        AirportRecordId = string.IsNullOrWhiteSpace(airportRecordId) ? null : airportRecordId;
        if (directedHandoffLinkId is not null && string.IsNullOrWhiteSpace(directedHandoffLinkId))
            throw new ArgumentException("Directed handoff link ID cannot be empty.", nameof(directedHandoffLinkId));
        DirectedHandoffLinkId = directedHandoffLinkId;
        FlightPhase = flightPhase;
        FlightPhaseVersion = flightPhaseVersion;
        RadioConnectionGeneration = radioConnectionGeneration;
        RadioObservationSequenceBaseline = radioObservationSequenceBaseline;
        ControllerContactSourceId = controllerContactSourceId;
        ControllerContactSourceGeneration = controllerContactSourceGeneration;
        ControllerContactSequenceBaseline = controllerContactSequenceBaseline;
        ControllerAvailabilityAuthorityId = controllerAvailabilityAuthorityId;
        ControllerAvailabilityAuthorityGeneration = controllerAvailabilityAuthorityGeneration;
        ControllerAvailabilitySequenceBaseline = controllerAvailabilitySequenceBaseline;
        RadioUnit = radioUnit;
        ExpectedActiveFrequencyMHz = expectedActiveFrequencyMHz;
        ExpectedStandbyFrequencyMHz = expectedStandbyFrequencyMHz;
        TargetFrequencyMHz = targetFrequencyMHz;
        TargetSpacingKHz = targetSpacingKHz;
        StartedAtUtc = startedAtUtc;
        ControlEpoch = controlEpoch;
    }

    public string SessionId { get; }
    public string HandoffId { get; }
    public string SourcePositionId { get; }
    public string TargetPositionId { get; }
    public AtcStation SourceStation { get; }
    public AtcStation TargetStation { get; }
    public string PlanVersion { get; }
    public string CoverageVersion { get; }
    public string FrequencyPlanVersion { get; }
    public string? RouteKey { get; }
    public int? LegIndex { get; }
    public string? AirportRecordId { get; }
    public string? DirectedHandoffLinkId { get; }
    public FlightPhase FlightPhase { get; }
    public long FlightPhaseVersion { get; }
    public long RadioConnectionGeneration { get; }
    public long RadioObservationSequenceBaseline { get; }
    public string? ControllerContactSourceId { get; }
    public long? ControllerContactSourceGeneration { get; }
    public long ControllerContactSequenceBaseline { get; }
    public string? ControllerAvailabilityAuthorityId { get; }
    public long? ControllerAvailabilityAuthorityGeneration { get; }
    public long ControllerAvailabilitySequenceBaseline { get; }
    public RadioUnit RadioUnit { get; }
    public decimal ExpectedActiveFrequencyMHz { get; }
    public decimal? ExpectedStandbyFrequencyMHz { get; }
    public decimal TargetFrequencyMHz { get; }
    public decimal TargetSpacingKHz { get; }
    public DateTimeOffset StartedAtUtc { get; }
    public long ControlEpoch { get; }
}

public sealed record ControllerContactObservation
{
    public ControllerContactObservation(
        string sessionId, string handoffId, string targetPositionId, RadioUnit radioUnit,
        long sourceGeneration, long observationSequence, DateTimeOffset receivedAtUtc,
        string sourceId, string messageId, ControllerContactVerificationStatus verificationStatus)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(handoffId);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPositionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        if (!Enum.IsDefined(radioUnit)) throw new ArgumentOutOfRangeException(nameof(radioUnit));
        if (sourceGeneration < 0 || observationSequence < 1) throw new ArgumentOutOfRangeException(nameof(observationSequence));
        if (receivedAtUtc == default || receivedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("A non-default UTC receive time is required.", nameof(receivedAtUtc));
        if (!Enum.IsDefined(verificationStatus)) throw new ArgumentOutOfRangeException(nameof(verificationStatus));
        SessionId = sessionId;
        HandoffId = handoffId;
        TargetPositionId = targetPositionId;
        RadioUnit = radioUnit;
        SourceGeneration = sourceGeneration;
        ObservationSequence = observationSequence;
        ReceivedAtUtc = receivedAtUtc;
        SourceId = sourceId;
        MessageId = messageId;
        VerificationStatus = verificationStatus;
    }

    public string SessionId { get; }
    public string HandoffId { get; }
    public string TargetPositionId { get; }
    public RadioUnit RadioUnit { get; }
    public long SourceGeneration { get; }
    public long ObservationSequence { get; }
    public DateTimeOffset ReceivedAtUtc { get; }
    public string SourceId { get; }
    public string MessageId { get; }
    public ControllerContactVerificationStatus VerificationStatus { get; }
}

public sealed record ControllerAvailabilityObservation
{
    public ControllerAvailabilityObservation(
        string sessionId, string planVersion, string coverageVersion, string frequencyPlanVersion,
        long authorityGeneration, long observationSequence,
        DateTimeOffset observedAtUtc, ControllerAvailabilitySubjectKind subjectKind, string subjectId,
        string? fromPositionId, string? toPositionId, ControllerAvailabilityStatus status,
        ControllerAvailabilityFailureKind failureKind, string authorityId, string evidenceId,
        string? evidenceDigest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(planVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(coverageVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(frequencyPlanVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(subjectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(authorityId);
        ArgumentException.ThrowIfNullOrWhiteSpace(evidenceId);
        if (!Enum.IsDefined(subjectKind) || !Enum.IsDefined(status) || !Enum.IsDefined(failureKind))
            throw new ArgumentOutOfRangeException(nameof(subjectKind));
        if (authorityGeneration < 0 || observationSequence < 1) throw new ArgumentOutOfRangeException(nameof(observationSequence));
        if (observedAtUtc == default || observedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("A non-default UTC observation time is required.", nameof(observedAtUtc));
        if (subjectKind == ControllerAvailabilitySubjectKind.Position)
        {
            if (fromPositionId is not null || toPositionId is not null)
                throw new ArgumentException("Position observations cannot include directed-link endpoints.");
            if (status == ControllerAvailabilityStatus.Unavailable && failureKind != ControllerAvailabilityFailureKind.PositionDisabled)
                throw new ArgumentException("Unavailable position evidence must use PositionDisabled.");
        }
        else
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(fromPositionId);
            ArgumentException.ThrowIfNullOrWhiteSpace(toPositionId);
            if (fromPositionId == toPositionId) throw new ArgumentException("Directed-link endpoints must differ.");
            if (status == ControllerAvailabilityStatus.Unavailable && failureKind != ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled)
                throw new ArgumentException("Unavailable link evidence must use DirectedHandoffLinkDisabled.");
        }
        if (status == ControllerAvailabilityStatus.Available && failureKind != ControllerAvailabilityFailureKind.None)
            throw new ArgumentException("Available observations must use failure kind None.");
        if (status == ControllerAvailabilityStatus.Unknown && failureKind != ControllerAvailabilityFailureKind.Unknown)
            throw new ArgumentException("Unknown observations must use failure kind Unknown.");
        if (status == ControllerAvailabilityStatus.Unavailable
            && (string.IsNullOrWhiteSpace(evidenceDigest) || evidenceDigest.Length != 64
                || evidenceDigest.Any(character => !Uri.IsHexDigit(character))))
            throw new ArgumentException("Unavailable evidence requires a 64-character SHA-256 digest.", nameof(evidenceDigest));

        SessionId = sessionId;
        PlanVersion = planVersion;
        CoverageVersion = coverageVersion;
        FrequencyPlanVersion = frequencyPlanVersion;
        AuthorityGeneration = authorityGeneration;
        ObservationSequence = observationSequence;
        ObservedAtUtc = observedAtUtc;
        SubjectKind = subjectKind;
        SubjectId = subjectId;
        FromPositionId = fromPositionId;
        ToPositionId = toPositionId;
        Status = status;
        FailureKind = failureKind;
        AuthorityId = authorityId;
        EvidenceId = evidenceId;
        EvidenceDigest = evidenceDigest;
    }

    public string SessionId { get; }
    public string PlanVersion { get; }
    public string CoverageVersion { get; }
    public string FrequencyPlanVersion { get; }
    public long AuthorityGeneration { get; }
    public long ObservationSequence { get; }
    public DateTimeOffset ObservedAtUtc { get; }
    public ControllerAvailabilitySubjectKind SubjectKind { get; }
    public string SubjectId { get; }
    public string? FromPositionId { get; }
    public string? ToPositionId { get; }
    public ControllerAvailabilityStatus Status { get; }
    public ControllerAvailabilityFailureKind FailureKind { get; }
    public string AuthorityId { get; }
    public string EvidenceId { get; }
    public string? EvidenceDigest { get; }
}
