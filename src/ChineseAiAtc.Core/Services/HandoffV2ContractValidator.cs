using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public static class HandoffV2ContractValidator
{
    public static TimeSpan DefaultMaximumObservationAge { get; } = TimeSpan.FromSeconds(10);

    public static bool HasSafeRadioCapabilities(
        HandoffOperationContext context, RadioCapabilitySnapshot snapshot,
        DateTimeOffset nowUtc, out string failureCode)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.RadioUnit != context.RadioUnit) return Fail("RADIO_UNIT_MISMATCH", out failureCode);
        if (snapshot.ConnectionGeneration != context.RadioConnectionGeneration) return Fail("CONNECTION_GENERATION_MISMATCH", out failureCode);
        if (snapshot.ObservationSequence <= context.RadioObservationSequenceBaseline
            || snapshot.ObservedAtUtc < context.StartedAtUtc
            || !snapshot.IsFreshAt(nowUtc, DefaultMaximumObservationAge))
            return Fail("STALE_CAPABILITY_SNAPSHOT", out failureCode);
        if (!snapshot.CanSafelyExecuteStandbyHandoff) return Fail("REQUIRED_RADIO_CAPABILITY_UNKNOWN_OR_UNSUPPORTED", out failureCode);
        failureCode = string.Empty;
        return true;
    }

    public static bool IsFreshRadioObservation(HandoffOperationContext context, RadioObservation observation, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(observation);
        return observation.RadioUnit == context.RadioUnit
            && observation.ConnectionGeneration == context.RadioConnectionGeneration
            && observation.ObservationSequence > context.RadioObservationSequenceBaseline
            && observation.Availability == RadioAvailabilityStatus.Available
            && IsFresh(observation.ObservedAtUtc, context.StartedAtUtc, nowUtc);
    }

    public static bool IsOriginalRadioState(HandoffOperationContext context, RadioObservation observation, DateTimeOffset nowUtc) =>
        IsFreshRadioObservation(context, observation, nowUtc)
        && observation.ActiveFrequencyMHz == context.ExpectedActiveFrequencyMHz
        && observation.StandbyFrequencyMHz == context.ExpectedStandbyFrequencyMHz
        && observation.SpacingKHz == context.TargetSpacingKHz;

    public static bool IsStandbyPreparedForTarget(HandoffOperationContext context, RadioObservation observation, DateTimeOffset nowUtc) =>
        IsFreshRadioObservation(context, observation, nowUtc)
        && observation.ActiveFrequencyMHz == context.ExpectedActiveFrequencyMHz
        && observation.StandbyFrequencyMHz == context.TargetFrequencyMHz
        && observation.SpacingKHz == context.TargetSpacingKHz;

    public static bool IsTargetFrequencyActive(HandoffOperationContext context, RadioObservation observation, DateTimeOffset nowUtc) =>
        IsFreshRadioObservation(context, observation, nowUtc)
        && observation.ActiveFrequencyMHz == context.TargetFrequencyMHz
        && observation.SpacingKHz == context.TargetSpacingKHz;

    public static bool IsCorrelatedReceipt(
        HandoffOperationContext context, RadioOperationReceipt receipt,
        string expectedOperationId, RadioOperationKind expectedOperationKind)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedOperationId);
        return receipt.OperationId == expectedOperationId
            && receipt.HandoffId == context.HandoffId
            && receipt.RadioUnit == context.RadioUnit
            && receipt.ConnectionGeneration == context.RadioConnectionGeneration
            && receipt.OperationKind == expectedOperationKind
            && receipt.RequestedFrequencyMHz == context.TargetFrequencyMHz
            && receipt.SubmittedAtUtc >= context.StartedAtUtc;
    }

    public static bool IsAppliedReceiptForCurrentContext(
        HandoffOperationContext context, RadioOperationReceipt receipt,
        string expectedOperationId, RadioOperationKind expectedOperationKind, DateTimeOffset nowUtc) =>
        IsCorrelatedReceipt(context, receipt, expectedOperationId, expectedOperationKind)
        && receipt.Status == RadioOperationLifecycleStatus.ObservedApplied
        && receipt.ObservedAtUtc is not null
        && receipt.ObservationSequence is not null
        && receipt.ObservationSequence.Value > context.RadioObservationSequenceBaseline
        && receipt.ObservedAtUtc.Value >= receipt.SubmittedAtUtc
        && IsFresh(receipt.ObservedAtUtc.Value, context.StartedAtUtc, nowUtc);

    public static bool IsVerifiedControllerContact(
        HandoffOperationContext context, ControllerContactObservation observation, DateTimeOffset nowUtc)
    {
        return IsCorrelatedContact(context, observation)
            && observation.VerificationStatus == ControllerContactVerificationStatus.Verified
            && IsFresh(observation.ReceivedAtUtc, context.StartedAtUtc, nowUtc);
    }

    internal static bool IsCorrelatedContact(
        HandoffOperationContext context, ControllerContactObservation observation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(observation);
        return context.ControllerContactSourceId is not null
            && context.ControllerContactSourceGeneration is not null
            && observation.SessionId == context.SessionId
            && observation.HandoffId == context.HandoffId
            && observation.TargetPositionId == context.TargetPositionId
            && observation.SourceId == context.ControllerContactSourceId
            && observation.RadioUnit == context.RadioUnit
            && observation.SourceGeneration == context.ControllerContactSourceGeneration
            && observation.ObservationSequence > context.ControllerContactSequenceBaseline;
    }

    public static bool IsAuthoritativeControllerFailure(
        HandoffOperationContext context, ControllerAvailabilityObservation observation, DateTimeOffset nowUtc) =>
        IsCorrelatedAvailability(context, observation)
        && observation.Status == ControllerAvailabilityStatus.Unavailable
        && observation.FailureKind == (observation.SubjectKind == ControllerAvailabilitySubjectKind.Position
            ? ControllerAvailabilityFailureKind.PositionDisabled
            : ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled)
        && IsFresh(observation.ObservedAtUtc, context.StartedAtUtc, nowUtc);

    // Filter by authority and subject before ordering, never by failure status.
    internal static bool IsCorrelatedAvailability(
        HandoffOperationContext context, ControllerAvailabilityObservation observation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(observation);
        if (context.ControllerAvailabilityAuthorityId is null
            || context.ControllerAvailabilityAuthorityGeneration is null
            || observation.SessionId != context.SessionId
            || observation.PlanVersion != context.PlanVersion
            || observation.CoverageVersion != context.CoverageVersion
            || observation.FrequencyPlanVersion != context.FrequencyPlanVersion
            || observation.AuthorityId != context.ControllerAvailabilityAuthorityId
            || observation.AuthorityGeneration != context.ControllerAvailabilityAuthorityGeneration
            || observation.ObservationSequence <= context.ControllerAvailabilitySequenceBaseline)
            return false;

        return observation.SubjectKind switch
        {
            ControllerAvailabilitySubjectKind.Position =>
                observation.SubjectId == context.TargetPositionId,
            ControllerAvailabilitySubjectKind.DirectedHandoffLink =>
                context.RouteKey is not null
                && context.DirectedHandoffLinkId is not null
                && observation.SubjectId == context.DirectedHandoffLinkId
                && observation.FromPositionId == context.SourcePositionId
                && observation.ToPositionId == context.TargetPositionId,
            _ => false
        };
    }

    private static bool IsFresh(DateTimeOffset observedAtUtc, DateTimeOffset startedAtUtc, DateTimeOffset nowUtc) =>
        nowUtc.Offset == TimeSpan.Zero && observedAtUtc.Offset == TimeSpan.Zero
        && observedAtUtc >= startedAtUtc && observedAtUtc <= nowUtc.AddSeconds(1)
        && nowUtc - observedAtUtc <= DefaultMaximumObservationAge;

    private static bool Fail(string code, out string failureCode)
    {
        failureCode = code;
        return false;
    }
}
