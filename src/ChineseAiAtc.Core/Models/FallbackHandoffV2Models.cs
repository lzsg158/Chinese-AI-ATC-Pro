using System.Collections.ObjectModel;

namespace ChineseAiAtc.Core.Models;

public enum FallbackRuleReviewStatusV2 { Draft, Approved, Revoked }

public enum FallbackRadioCapabilityV2
{
    ReadActiveFrequency,
    ReadStandbyFrequency,
    WriteStandbyFrequency,
    SwapActiveStandby,
    ReadAvailability,
    ReadStatus,
    ReadSpacingMode,
    ObserveTransmitSelection,
    DetectManualActiveChange,
    DetectManualStandbyChange,
    TrackInFlightCommands,
    ConfirmCommandSettled
}

public enum FallbackCandidateQualificationStatusV2
{
    ManualOnly,
    SingleCandidateAvailableForReview
}

public enum FallbackCandidateQualificationReasonV2
{
    NoApprovedRules,
    DuplicateRuleIdentity,
    PilotTakeover,
    SourceAuthorityMissing,
    ControlEpochChanged,
    RadioOperationNotSettled,
    PrimaryFailureEvidenceMissing,
    PrimaryFailureNotAuthoritative,
    RadioCapabilitiesUnavailable,
    NoQualifiedCandidate,
    MultipleQualifiedCandidates,
    SingleCandidateAvailableForReview
}

public enum FallbackRuleRejectionCodeV2
{
    None,
    NotApproved,
    Revoked,
    ApprovalEvidenceMissing,
    InvalidApprovalDigest,
    ReviewTimeInvalid,
    NotYetValid,
    Expired,
    VersionMismatch,
    ScopeMismatch,
    SourceMismatch,
    PrimaryTargetMismatch,
    FailureKindMismatch,
    FailureSubjectMismatch,
    FlightPhaseMismatch,
    RadioUnitMismatch,
    InvalidFallbackTarget,
    DirectLinkMissing,
    DirectLinkAmbiguous,
    DirectLinkDisabled,
    DirectLinkDirectionMismatch,
    CoverageMismatch,
    PrimaryFaultDomainsMissing,
    PrimaryFaultDomainsMismatch,
    FallbackDependenciesMissing,
    FallbackDependenciesMismatch,
    SharedFaultDomain,
    RequiredRadioCapabilitiesIncomplete,
    FallbackTargetDisabled,
    FallbackLinkSameAsPrimary,
    DuplicateRuleIdentity
}

/// <summary>
/// Reviewed fallback rule data. An Approved value is only a data claim; this
/// model does not authenticate the reviewer or authorize a runtime handoff.
/// </summary>
public sealed record FallbackHandoffRuleV2
{
    public FallbackHandoffRuleV2(
        string ruleId, string ruleVersion, FallbackRuleReviewStatusV2 reviewStatus,
        string? approvalRecordId, string? reviewAuthorityId, string? approvalEvidenceDigest,
        DateTimeOffset? reviewedAtUtc, string? revocationRecordId, DateTimeOffset? revokedAtUtc,
        string planVersion, string coverageVersion, string frequencyPlanVersion,
        string? airportRecordId, string? routeKey, int? legIndex,
        string sourcePositionId, string primaryTargetPositionId, string primaryFailureSubjectId,
        string fallbackTargetPositionId, string fallbackDirectedHandoffLinkId,
        ControllerAvailabilityFailureKind primaryFailureKind,
        IEnumerable<string> primaryFaultDomainIds, IEnumerable<string> fallbackDependencyDomainIds,
        FlightPhase requiredFlightPhase, RadioUnit radioUnit,
        IEnumerable<FallbackRadioCapabilityV2> requiredRadioCapabilities,
        DateTimeOffset validFromUtc, DateTimeOffset validUntilUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(planVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(coverageVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(frequencyPlanVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePositionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(primaryTargetPositionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(primaryFailureSubjectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackTargetPositionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackDirectedHandoffLinkId);
        if (!Enum.IsDefined(reviewStatus)) throw new ArgumentOutOfRangeException(nameof(reviewStatus));
        if (primaryFailureKind is not (ControllerAvailabilityFailureKind.PositionDisabled
            or ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled))
            throw new ArgumentOutOfRangeException(nameof(primaryFailureKind));
        if (!Enum.IsDefined(requiredFlightPhase) || requiredFlightPhase == FlightPhase.Unknown)
            throw new ArgumentOutOfRangeException(nameof(requiredFlightPhase));
        if (!Enum.IsDefined(radioUnit)) throw new ArgumentOutOfRangeException(nameof(radioUnit));
        if ((routeKey is null) != (legIndex is null))
            throw new ArgumentException("RouteKey and LegIndex must be supplied together.");
        if (routeKey is not null && string.IsNullOrWhiteSpace(routeKey))
            throw new ArgumentException("RouteKey cannot be empty.", nameof(routeKey));
        if (legIndex is < 0) throw new ArgumentOutOfRangeException(nameof(legIndex));
        if (string.IsNullOrWhiteSpace(airportRecordId) && routeKey is null)
            throw new ArgumentException("An airport record ID or an exact route key and leg index is required.");
        if (validFromUtc == default || validFromUtc.Offset != TimeSpan.Zero
            || validUntilUtc == default || validUntilUtc.Offset != TimeSpan.Zero
            || validUntilUtc <= validFromUtc)
            throw new ArgumentException("Rule validity must be a non-empty UTC interval.");
        if (reviewedAtUtc is not null && (reviewedAtUtc.Value == default || reviewedAtUtc.Value.Offset != TimeSpan.Zero))
            throw new ArgumentException("Review time must be UTC.", nameof(reviewedAtUtc));
        if (revokedAtUtc is not null && (revokedAtUtc.Value == default || revokedAtUtc.Value.Offset != TimeSpan.Zero))
            throw new ArgumentException("Revocation time must be UTC.", nameof(revokedAtUtc));

        RuleId = ruleId;
        RuleVersion = ruleVersion;
        ReviewStatus = reviewStatus;
        ApprovalRecordId = NormalizeOptional(approvalRecordId);
        ReviewAuthorityId = NormalizeOptional(reviewAuthorityId);
        ApprovalEvidenceDigest = NormalizeOptional(approvalEvidenceDigest);
        ReviewedAtUtc = reviewedAtUtc;
        RevocationRecordId = NormalizeOptional(revocationRecordId);
        RevokedAtUtc = revokedAtUtc;
        PlanVersion = planVersion;
        CoverageVersion = coverageVersion;
        FrequencyPlanVersion = frequencyPlanVersion;
        AirportRecordId = NormalizeOptional(airportRecordId);
        RouteKey = routeKey;
        LegIndex = legIndex;
        SourcePositionId = sourcePositionId;
        PrimaryTargetPositionId = primaryTargetPositionId;
        PrimaryFailureSubjectId = primaryFailureSubjectId;
        FallbackTargetPositionId = fallbackTargetPositionId;
        FallbackDirectedHandoffLinkId = fallbackDirectedHandoffLinkId;
        PrimaryFailureKind = primaryFailureKind;
        PrimaryFaultDomainIds = CopyIdentifiers(primaryFaultDomainIds, nameof(primaryFaultDomainIds));
        FallbackDependencyDomainIds = CopyIdentifiers(fallbackDependencyDomainIds, nameof(fallbackDependencyDomainIds));
        RequiredFlightPhase = requiredFlightPhase;
        RadioUnit = radioUnit;
        ArgumentNullException.ThrowIfNull(requiredRadioCapabilities);
        var capabilities = requiredRadioCapabilities.Distinct().OrderBy(x => x).ToArray();
        if (capabilities.Any(x => !Enum.IsDefined(x)))
            throw new ArgumentOutOfRangeException(nameof(requiredRadioCapabilities));
        RequiredRadioCapabilities = Array.AsReadOnly(capabilities);
        ValidFromUtc = validFromUtc;
        ValidUntilUtc = validUntilUtc;
    }

    public string RuleId { get; }
    public string RuleVersion { get; }
    public FallbackRuleReviewStatusV2 ReviewStatus { get; }
    public string? ApprovalRecordId { get; }
    public string? ReviewAuthorityId { get; }
    public string? ApprovalEvidenceDigest { get; }
    public DateTimeOffset? ReviewedAtUtc { get; }
    public string? RevocationRecordId { get; }
    public DateTimeOffset? RevokedAtUtc { get; }
    public string PlanVersion { get; }
    public string CoverageVersion { get; }
    public string FrequencyPlanVersion { get; }
    public string? AirportRecordId { get; }
    public string? RouteKey { get; }
    public int? LegIndex { get; }
    public string SourcePositionId { get; }
    public string PrimaryTargetPositionId { get; }
    public string PrimaryFailureSubjectId { get; }
    public string FallbackTargetPositionId { get; }
    public string FallbackDirectedHandoffLinkId { get; }
    public ControllerAvailabilityFailureKind PrimaryFailureKind { get; }
    public IReadOnlyCollection<string> PrimaryFaultDomainIds { get; }
    public IReadOnlyCollection<string> FallbackDependencyDomainIds { get; }
    public FlightPhase RequiredFlightPhase { get; }
    public RadioUnit RadioUnit { get; }
    public IReadOnlyCollection<FallbackRadioCapabilityV2> RequiredRadioCapabilities { get; }
    public DateTimeOffset ValidFromUtc { get; }
    public DateTimeOffset ValidUntilUtc { get; }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    internal static IReadOnlyCollection<string> CopyIdentifiers(IEnumerable<string> values, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(values, parameterName);
        var result = values.Select(value =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
            return value.Trim();
        }).Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray();
        return Array.AsReadOnly(result);
    }
}

/// <summary>A single reviewed directed edge in the current coverage snapshot.</summary>
public sealed record FallbackDirectedLinkV2
{
    public FallbackDirectedLinkV2(
        string linkId, string fromPositionId, string toPositionId,
        string coverageVersion, bool isEnabled, IEnumerable<string> dependencyFaultDomainIds,
        bool targetPositionEnabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linkId);
        ArgumentException.ThrowIfNullOrWhiteSpace(fromPositionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(toPositionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(coverageVersion);
        if (fromPositionId == toPositionId) throw new ArgumentException("A directed handoff link cannot be a self-loop.");
        LinkId = linkId;
        FromPositionId = fromPositionId;
        ToPositionId = toPositionId;
        CoverageVersion = coverageVersion;
        IsEnabled = isEnabled;
        TargetPositionEnabled = targetPositionEnabled;
        DependencyFaultDomainIds = FallbackHandoffRuleV2.CopyIdentifiers(
            dependencyFaultDomainIds, nameof(dependencyFaultDomainIds));
    }

    public string LinkId { get; }
    public string FromPositionId { get; }
    public string ToPositionId { get; }
    public string CoverageVersion { get; }
    public bool IsEnabled { get; }
    public bool TargetPositionEnabled { get; }
    public IReadOnlyCollection<string> DependencyFaultDomainIds { get; }
}

public sealed record FallbackRuleQualificationV2(
    string RuleId, bool IsQualifiedForReview, FallbackRuleRejectionCodeV2 RejectionCode);

/// <summary>
/// A single qualified rule is a review candidate only. It is never a dispatch,
/// radio-write, controller-change, or operational authorization.
/// </summary>
public sealed record FallbackCandidateQualificationResultV2(
    FallbackCandidateQualificationStatusV2 Status,
    FallbackCandidateQualificationReasonV2 Reason,
    FallbackHandoffRuleV2? CandidateForReview,
    IReadOnlyList<FallbackRuleQualificationV2> RuleEvaluations)
{
    public bool MayCreateHandoffRequest => false;
    public bool MayWriteRadio => false;
    public bool MayChangeActivePosition => false;
}
