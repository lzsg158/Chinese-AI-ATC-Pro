using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Immutable, read-only inputs for offline fallback-candidate qualification.</summary>
public sealed class FallbackCandidateQualificationInputV2
{
    public FallbackCandidateQualificationInputV2(
        HandoffOperationContext request,
        AvailabilityEvidenceV2? primaryFailureEvidence,
        IEnumerable<string> primaryFaultDomainIds,
        IEnumerable<FallbackDirectedLinkV2> directedLinks,
        RadioCapabilitySnapshot? radioCapabilities,
        bool sourceRetainsHandoffAuthority,
        bool pilotHasTakenOver,
        bool radioOperationSettled,
        long currentControlEpoch,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(primaryFaultDomainIds);
        ArgumentNullException.ThrowIfNull(directedLinks);
        if (currentControlEpoch < 0) throw new ArgumentOutOfRangeException(nameof(currentControlEpoch));
        if (nowUtc == default || nowUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Evaluation time must be UTC.", nameof(nowUtc));
        Request = request;
        PrimaryFailureEvidence = primaryFailureEvidence;
        PrimaryFaultDomainIds = FallbackHandoffRuleV2.CopyIdentifiers(
            primaryFaultDomainIds, nameof(primaryFaultDomainIds));
        DirectedLinks = Array.AsReadOnly(directedLinks.ToArray());
        if (DirectedLinks.Any(link => link is null))
            throw new ArgumentException("Directed links cannot contain null entries.", nameof(directedLinks));
        RadioCapabilities = radioCapabilities;
        SourceRetainsHandoffAuthority = sourceRetainsHandoffAuthority;
        PilotHasTakenOver = pilotHasTakenOver;
        RadioOperationSettled = radioOperationSettled;
        CurrentControlEpoch = currentControlEpoch;
        NowUtc = nowUtc;
    }

    public HandoffOperationContext Request { get; }
    public AvailabilityEvidenceV2? PrimaryFailureEvidence { get; }
    public IReadOnlyCollection<string> PrimaryFaultDomainIds { get; }
    public IReadOnlyList<FallbackDirectedLinkV2> DirectedLinks { get; }
    public RadioCapabilitySnapshot? RadioCapabilities { get; }
    public bool SourceRetainsHandoffAuthority { get; }
    public bool PilotHasTakenOver { get; }
    public bool RadioOperationSettled { get; }
    public long CurrentControlEpoch { get; }
    public DateTimeOffset NowUtc { get; }
}

/// <summary>
/// Performs structural qualification only. It has no radio adapter, session
/// mutator, dispatcher, or fallback activation API by design.
/// </summary>
public static class FallbackCandidateQualificationV2
{
    private static readonly FallbackRadioCapabilityV2[] RequiredSafeCapabilities =
        Enum.GetValues<FallbackRadioCapabilityV2>();

    public static FallbackCandidateQualificationResultV2 Evaluate(
        FallbackCandidateQualificationInputV2 input,
        IEnumerable<FallbackHandoffRuleV2> rules)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(rules);
        var ruleList = rules.ToArray();
        if (ruleList.Any(rule => rule is null))
            throw new ArgumentException("Rules cannot contain null entries.", nameof(rules));

        var duplicateIds = ruleList.GroupBy(rule => rule.RuleId, StringComparer.Ordinal)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        if (duplicateIds.Count > 0)
        {
            var duplicateResults = ruleList.Select(rule => new FallbackRuleQualificationV2(
                rule.RuleId, false, duplicateIds.Contains(rule.RuleId)
                    ? FallbackRuleRejectionCodeV2.DuplicateRuleIdentity
                    : FallbackRuleRejectionCodeV2.None)).ToArray();
            return ManualOnly(FallbackCandidateQualificationReasonV2.DuplicateRuleIdentity, duplicateResults);
        }

        var approvedRules = ruleList.Where(rule => rule.ReviewStatus == FallbackRuleReviewStatusV2.Approved).ToArray();
        if (approvedRules.Length == 0)
        {
            var unapproved = ruleList.Select(rule => new FallbackRuleQualificationV2(
                rule.RuleId, false, rule.ReviewStatus == FallbackRuleReviewStatusV2.Revoked
                    ? FallbackRuleRejectionCodeV2.Revoked
                    : FallbackRuleRejectionCodeV2.NotApproved)).ToArray();
            return ManualOnly(FallbackCandidateQualificationReasonV2.NoApprovedRules, unapproved);
        }

        var prerequisiteFailure = CheckPrerequisites(input);
        if (prerequisiteFailure is not null)
        {
            var blocked = ruleList.Select(rule => new FallbackRuleQualificationV2(
                rule.RuleId, false, FallbackRuleRejectionCodeV2.None)).ToArray();
            return ManualOnly(prerequisiteFailure.Value, blocked);
        }

        var evaluations = new List<FallbackRuleQualificationV2>(ruleList.Length);
        var qualified = new List<FallbackHandoffRuleV2>();
        foreach (var rule in ruleList)
        {
            if (rule.ReviewStatus != FallbackRuleReviewStatusV2.Approved)
            {
                evaluations.Add(new(rule.RuleId, false, rule.ReviewStatus == FallbackRuleReviewStatusV2.Revoked
                    ? FallbackRuleRejectionCodeV2.Revoked : FallbackRuleRejectionCodeV2.NotApproved));
                continue;
            }

            var rejection = EvaluateRule(input, rule);
            var accepted = rejection == FallbackRuleRejectionCodeV2.None;
            evaluations.Add(new(rule.RuleId, accepted, rejection));
            if (accepted) qualified.Add(rule);
        }

        if (qualified.Count == 1)
        {
            return new(
                FallbackCandidateQualificationStatusV2.SingleCandidateAvailableForReview,
                FallbackCandidateQualificationReasonV2.SingleCandidateAvailableForReview,
                qualified[0], Array.AsReadOnly(evaluations.ToArray()));
        }

        return ManualOnly(
            qualified.Count == 0
                ? FallbackCandidateQualificationReasonV2.NoQualifiedCandidate
                : FallbackCandidateQualificationReasonV2.MultipleQualifiedCandidates,
            evaluations);
    }

    private static FallbackCandidateQualificationReasonV2? CheckPrerequisites(
        FallbackCandidateQualificationInputV2 input)
    {
        if (input.PilotHasTakenOver) return FallbackCandidateQualificationReasonV2.PilotTakeover;
        if (!input.SourceRetainsHandoffAuthority) return FallbackCandidateQualificationReasonV2.SourceAuthorityMissing;
        if (input.CurrentControlEpoch != input.Request.ControlEpoch)
            return FallbackCandidateQualificationReasonV2.ControlEpochChanged;
        if (!input.RadioOperationSettled) return FallbackCandidateQualificationReasonV2.RadioOperationNotSettled;

        var evidence = input.PrimaryFailureEvidence;
        if (evidence is null || evidence.State != AvailabilityEvidenceStateV2.Current || evidence.Observation is null)
            return FallbackCandidateQualificationReasonV2.PrimaryFailureEvidenceMissing;
        if (evidence.Sequence != evidence.Observation.ObservationSequence)
            return FallbackCandidateQualificationReasonV2.PrimaryFailureNotAuthoritative;
        if (!HandoffV2ContractValidator.IsAuthoritativeControllerFailure(
            input.Request, evidence.Observation, input.NowUtc))
            return FallbackCandidateQualificationReasonV2.PrimaryFailureNotAuthoritative;

        if (input.RadioCapabilities is null
            || !HandoffV2ContractValidator.HasSafeRadioCapabilities(
                input.Request, input.RadioCapabilities, input.NowUtc, out _))
            return FallbackCandidateQualificationReasonV2.RadioCapabilitiesUnavailable;
        return null;
    }

    private static FallbackRuleRejectionCodeV2 EvaluateRule(
        FallbackCandidateQualificationInputV2 input, FallbackHandoffRuleV2 rule)
    {
        var request = input.Request;
        var now = input.NowUtc;
        var failure = input.PrimaryFailureEvidence!.Observation!;

        if (rule.RevocationRecordId is not null || rule.RevokedAtUtc is not null)
            return FallbackRuleRejectionCodeV2.Revoked;
        if (rule.ApprovalRecordId is null || rule.ReviewAuthorityId is null
            || rule.ApprovalEvidenceDigest is null || rule.ReviewedAtUtc is null)
            return FallbackRuleRejectionCodeV2.ApprovalEvidenceMissing;
        if (!IsSha256(rule.ApprovalEvidenceDigest))
            return FallbackRuleRejectionCodeV2.InvalidApprovalDigest;
        if (rule.ReviewedAtUtc.Value > now || rule.ReviewedAtUtc.Value > rule.ValidFromUtc)
            return FallbackRuleRejectionCodeV2.ReviewTimeInvalid;
        if (now < rule.ValidFromUtc) return FallbackRuleRejectionCodeV2.NotYetValid;
        if (now >= rule.ValidUntilUtc) return FallbackRuleRejectionCodeV2.Expired;

        if (rule.PlanVersion != request.PlanVersion
            || rule.CoverageVersion != request.CoverageVersion
            || rule.FrequencyPlanVersion != request.FrequencyPlanVersion)
            return FallbackRuleRejectionCodeV2.VersionMismatch;
        if (rule.AirportRecordId != request.AirportRecordId
            || rule.RouteKey != request.RouteKey || rule.LegIndex != request.LegIndex)
            return FallbackRuleRejectionCodeV2.ScopeMismatch;
        if (rule.SourcePositionId != request.SourcePositionId)
            return FallbackRuleRejectionCodeV2.SourceMismatch;
        if (rule.PrimaryTargetPositionId != request.TargetPositionId)
            return FallbackRuleRejectionCodeV2.PrimaryTargetMismatch;
        if (rule.PrimaryFailureKind != failure.FailureKind)
            return FallbackRuleRejectionCodeV2.FailureKindMismatch;
        if (rule.PrimaryFailureSubjectId != failure.SubjectId)
            return FallbackRuleRejectionCodeV2.FailureSubjectMismatch;
        if (rule.RequiredFlightPhase != request.FlightPhase)
            return FallbackRuleRejectionCodeV2.FlightPhaseMismatch;
        if (rule.RadioUnit != request.RadioUnit)
            return FallbackRuleRejectionCodeV2.RadioUnitMismatch;
        if (rule.FallbackTargetPositionId == request.SourcePositionId
            || rule.FallbackTargetPositionId == request.TargetPositionId)
            return FallbackRuleRejectionCodeV2.InvalidFallbackTarget;

        if (rule.PrimaryFaultDomainIds.Count == 0 || input.PrimaryFaultDomainIds.Count == 0)
            return FallbackRuleRejectionCodeV2.PrimaryFaultDomainsMissing;
        if (!SetEquals(rule.PrimaryFaultDomainIds, input.PrimaryFaultDomainIds))
            return FallbackRuleRejectionCodeV2.PrimaryFaultDomainsMismatch;
        if (rule.FallbackDependencyDomainIds.Count == 0)
            return FallbackRuleRejectionCodeV2.FallbackDependenciesMissing;

        if (request.DirectedHandoffLinkId is not null
            && rule.FallbackDirectedHandoffLinkId == request.DirectedHandoffLinkId)
            return FallbackRuleRejectionCodeV2.FallbackLinkSameAsPrimary;

        var matchingLinks = input.DirectedLinks
            .Where(link => link.LinkId == rule.FallbackDirectedHandoffLinkId).ToArray();
        if (matchingLinks.Length == 0) return FallbackRuleRejectionCodeV2.DirectLinkMissing;
        if (matchingLinks.Length > 1) return FallbackRuleRejectionCodeV2.DirectLinkAmbiguous;
        var directLink = matchingLinks[0];
        if (directLink.FromPositionId != request.SourcePositionId
            || directLink.ToPositionId != rule.FallbackTargetPositionId)
            return FallbackRuleRejectionCodeV2.DirectLinkDirectionMismatch;
        if (!directLink.IsEnabled) return FallbackRuleRejectionCodeV2.DirectLinkDisabled;
        if (!directLink.TargetPositionEnabled) return FallbackRuleRejectionCodeV2.FallbackTargetDisabled;
        if (directLink.CoverageVersion != request.CoverageVersion)
            return FallbackRuleRejectionCodeV2.CoverageMismatch;
        if (directLink.DependencyFaultDomainIds.Count == 0)
            return FallbackRuleRejectionCodeV2.FallbackDependenciesMissing;
        if (!SetEquals(rule.FallbackDependencyDomainIds, directLink.DependencyFaultDomainIds))
            return FallbackRuleRejectionCodeV2.FallbackDependenciesMismatch;
        if (rule.PrimaryFaultDomainIds.Intersect(rule.FallbackDependencyDomainIds, StringComparer.Ordinal).Any())
            return FallbackRuleRejectionCodeV2.SharedFaultDomain;

        if (!RequiredSafeCapabilities.All(rule.RequiredRadioCapabilities.Contains))
            return FallbackRuleRejectionCodeV2.RequiredRadioCapabilitiesIncomplete;

        return FallbackRuleRejectionCodeV2.None;
    }

    private static bool SetEquals(IReadOnlyCollection<string> left, IReadOnlyCollection<string> right) =>
        left.Count == right.Count && left.All(value => right.Contains(value, StringComparer.Ordinal));

    private static bool IsSha256(string value) =>
        value.Length == 64 && value.All(Uri.IsHexDigit);

    private static FallbackCandidateQualificationResultV2 ManualOnly(
        FallbackCandidateQualificationReasonV2 reason,
        IEnumerable<FallbackRuleQualificationV2> evaluations) =>
        new(FallbackCandidateQualificationStatusV2.ManualOnly, reason, null,
            Array.AsReadOnly(evaluations.ToArray()));
}
