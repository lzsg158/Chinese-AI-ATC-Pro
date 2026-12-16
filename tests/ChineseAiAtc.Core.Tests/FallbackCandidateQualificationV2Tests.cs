using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FallbackCandidateQualificationV2Tests
{
    private static DateTimeOffset Now => DateTimeOffset.UtcNow;
    private static readonly FallbackRadioCapabilityV2[] AllCapabilities =
        Enum.GetValues<FallbackRadioCapabilityV2>();

    private static HandoffOperationContext Context(
        string? airportRecordId = "APT-001", string? routeKey = null, int? legIndex = null,
        FlightPhase phase = FlightPhase.Climb, string? source = null, string? primary = null,
        long? controlEpoch = null)
    {
        var now = Now;
        var sourceId = source ?? "POS-SOURCE";
        var primaryId = primary ?? "POS-PRIMARY";
        return new HandoffOperationContext(
            "SESSION-W02", "HANDOFF-W02", sourceId, primaryId, AtcStation.Ground, AtcStation.Tower,
            "PLAN-1", "COVERAGE-1", "FREQUENCY-1", routeKey, legIndex, airportRecordId,
            "PRIMARY-LINK", phase, 3, 7, 100,
            null, null, 0, "AUTH-W02", 2, 40,
            RadioUnit.COM1, 121.775m, 118.275m, 118.275m, 25m,
            now.AddSeconds(-2), controlEpoch ?? 9);
    }

    private static ControllerAvailabilityObservation Failure(
        HandoffOperationContext c, DateTimeOffset now, ControllerAvailabilityFailureKind kind,
        ControllerAvailabilityStatus status = ControllerAvailabilityStatus.Unavailable,
        string? subjectId = null)
    {
        var isLink = kind == ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled;
        var actualKind = status == ControllerAvailabilityStatus.Unknown
            ? ControllerAvailabilityFailureKind.Unknown
            : status == ControllerAvailabilityStatus.Available
                ? ControllerAvailabilityFailureKind.None : kind;
        return new ControllerAvailabilityObservation(
            c.SessionId, c.PlanVersion, c.CoverageVersion, c.FrequencyPlanVersion,
            c.ControllerAvailabilityAuthorityGeneration!.Value,
            c.ControllerAvailabilitySequenceBaseline + 1, now,
            isLink ? ControllerAvailabilitySubjectKind.DirectedHandoffLink : ControllerAvailabilitySubjectKind.Position,
            subjectId ?? (isLink ? c.DirectedHandoffLinkId! : c.TargetPositionId),
            isLink ? c.SourcePositionId : null, isLink ? c.TargetPositionId : null,
            status, actualKind, c.ControllerAvailabilityAuthorityId!, "FAILURE-W02",
            status == ControllerAvailabilityStatus.Unavailable ? new string('a', 64) : null);
    }

    private static RadioCapabilitySet Capabilities(RadioCapabilitySupport support = RadioCapabilitySupport.Supported) =>
        new(support, support, support, support, support, support, support, support, support, support, support, support);

    private static RadioCapabilitySnapshot Radio(HandoffOperationContext c, DateTimeOffset? observedAt = null,
        long? generation = null, RadioCapabilitySet? capabilities = null) =>
        new(c.RadioUnit, RadioAvailabilityStatus.Available, generation ?? c.RadioConnectionGeneration,
            c.RadioObservationSequenceBaseline + 1, observedAt ?? Now, capabilities ?? Capabilities(), c.TargetSpacingKHz);

    private static FallbackDirectedLinkV2 Link(HandoffOperationContext c, string linkId = "FALLBACK-LINK",
        string? from = null, string? to = null, string coverage = "COVERAGE-1",
        bool enabled = true, IEnumerable<string>? dependencies = null,
        bool targetEnabled = true) =>
        new(linkId, from ?? c.SourcePositionId, to ?? "POS-FALLBACK", coverage, enabled,
            dependencies ?? new[] { "FALLBACK-POWER" }, targetEnabled);

    private static FallbackHandoffRuleV2 Rule(HandoffOperationContext c, string ruleId = "RULE-1",
        FallbackRuleReviewStatusV2 status = FallbackRuleReviewStatusV2.Approved,
        string? approvalRecordId = "APPROVAL-1", string? reviewAuthorityId = "REVIEW-AUTH",
        string? digest = null, DateTimeOffset? reviewedAt = null,
        string? revocationRecordId = null, DateTimeOffset? revokedAt = null,
        DateTimeOffset? validFrom = null, DateTimeOffset? validUntil = null,
        string? planVersion = null, string? coverageVersion = null, string? frequencyVersion = null,
        string? airportRecordId = null, string? routeKey = null, int? legIndex = null,
        string? source = null, string? primary = null, string? failureSubject = null,
        string fallbackTarget = "POS-FALLBACK", string linkId = "FALLBACK-LINK",
        ControllerAvailabilityFailureKind? failureKind = null,
        IEnumerable<string>? primaryDomains = null, IEnumerable<string>? fallbackDomains = null,
        FlightPhase? phase = null, RadioUnit? radioUnit = null,
        IEnumerable<FallbackRadioCapabilityV2>? requiredCapabilities = null)
    {
        var now = Now;
        return new FallbackHandoffRuleV2(
            ruleId, "1", status, approvalRecordId, reviewAuthorityId,
            digest ?? new string('b', 64), reviewedAt ?? now.AddMinutes(-2),
            status == FallbackRuleReviewStatusV2.Revoked ? "REVOCATION-1" : revocationRecordId,
            status == FallbackRuleReviewStatusV2.Revoked ? now.AddMinutes(-1) : revokedAt,
            planVersion ?? c.PlanVersion, coverageVersion ?? c.CoverageVersion,
            frequencyVersion ?? c.FrequencyPlanVersion,
            airportRecordId ?? c.AirportRecordId, routeKey ?? c.RouteKey, legIndex ?? c.LegIndex,
            source ?? c.SourcePositionId, primary ?? c.TargetPositionId,
            failureSubject ?? (failureKind == ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled
                ? c.DirectedHandoffLinkId! : c.TargetPositionId),
            fallbackTarget, linkId, failureKind ?? ControllerAvailabilityFailureKind.PositionDisabled,
            primaryDomains ?? new[] { "PRIMARY-POWER" },
            fallbackDomains ?? new[] { "FALLBACK-POWER" },
            phase ?? c.FlightPhase, radioUnit ?? c.RadioUnit,
            requiredCapabilities ?? AllCapabilities,
            validFrom ?? now.AddMinutes(-1), validUntil ?? now.AddMinutes(10));
    }

    private static FallbackCandidateQualificationInputV2 Input(
        HandoffOperationContext? context = null,
        AvailabilityEvidenceV2? evidence = null,
        IEnumerable<string>? primaryDomains = null,
        IEnumerable<FallbackDirectedLinkV2>? links = null,
        RadioCapabilitySnapshot? radio = null,
        bool sourceAuthorized = true, bool pilotTakeover = false,
        bool operationSettled = true, long? currentEpoch = null,
        DateTimeOffset? now = null, bool omitRadioCapabilities = false)
    {
        var c = context ?? Context();
        var at = now ?? Now;
        evidence ??= new AvailabilityEvidenceV2(
            AvailabilityEvidenceStateV2.Current,
            c.ControllerAvailabilitySequenceBaseline + 1,
            Failure(c, at, ControllerAvailabilityFailureKind.PositionDisabled));
        return new FallbackCandidateQualificationInputV2(
            c, evidence, primaryDomains ?? new[] { "PRIMARY-POWER" },
            links ?? new[] { Link(c) }, omitRadioCapabilities ? null : radio ?? Radio(c),
            sourceAuthorized, pilotTakeover, operationSettled,
            currentEpoch ?? c.ControlEpoch, at);
    }

    private static FallbackCandidateQualificationResultV2 Evaluate(
        FallbackCandidateQualificationInputV2 input, params FallbackHandoffRuleV2[] rules) =>
        FallbackCandidateQualificationV2.Evaluate(input, rules);

    [TestMethod]
    public void SingleApprovedExactDirectIndependentRuleIsAvailableForReviewOnly()
    {
        var c = Context();
        var result = Evaluate(Input(c), Rule(c));
        Assert.AreEqual(FallbackCandidateQualificationStatusV2.SingleCandidateAvailableForReview, result.Status);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.SingleCandidateAvailableForReview, result.Reason);
        Assert.AreEqual("RULE-1", result.CandidateForReview!.RuleId);
        Assert.IsTrue(result.RuleEvaluations.Single().IsQualifiedForReview);
        Assert.IsFalse(result.MayCreateHandoffRequest);
        Assert.IsFalse(result.MayWriteRadio);
        Assert.IsFalse(result.MayChangeActivePosition);
    }

    [TestMethod]
    public void EmptyRuleSetDefaultsToManualOnly()
    {
        var result = Evaluate(Input(), Array.Empty<FallbackHandoffRuleV2>());
        Assert.AreEqual(FallbackCandidateQualificationStatusV2.ManualOnly, result.Status);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.NoApprovedRules, result.Reason);
        Assert.IsNull(result.CandidateForReview);
    }

    [TestMethod]
    public void DraftRuleCannotQualify()
    {
        var c = Context();
        var result = Evaluate(Input(c), Rule(c, status: FallbackRuleReviewStatusV2.Draft));
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.NoApprovedRules, result.Reason);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.NotApproved, result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void RevokedRuleCannotQualifyEvenWithPriorApprovalFields()
    {
        var c = Context();
        var result = Evaluate(Input(c), Rule(c, status: FallbackRuleReviewStatusV2.Revoked));
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.NoApprovedRules, result.Reason);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.Revoked, result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void ApprovedRuleRequiresApprovalRecordAuthorityDigestAndReviewTime()
    {
        var c = Context();
        var result = Evaluate(Input(c), Rule(c, approvalRecordId: null));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.ApprovalEvidenceMissing, result.RuleEvaluations.Single().RejectionCode);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.NoQualifiedCandidate, result.Reason);
    }

    [TestMethod]
    public void InvalidApprovalDigestIsRejected()
    {
        var c = Context();
        var result = Evaluate(Input(c), Rule(c, digest: "not-a-sha256"));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.InvalidApprovalDigest, result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void ReviewTimestampCannotBeInFutureOrAfterEffectiveStart()
    {
        var c = Context();
        var now = Now;
        var result = Evaluate(Input(c, now: now), Rule(c,
            reviewedAt: now.AddMinutes(1), validFrom: now.AddMinutes(2)));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.ReviewTimeInvalid, result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void RuleNotYetEffectiveIsRejected()
    {
        var c = Context();
        var now = Now;
        var result = Evaluate(Input(c, now: now), Rule(c,
            reviewedAt: now.AddMinutes(-2), validFrom: now.AddMinutes(1), validUntil: now.AddMinutes(10)));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.NotYetValid, result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void ExpiredRuleIsRejected()
    {
        var c = Context();
        var now = Now;
        var result = Evaluate(Input(c, now: now), Rule(c,
            reviewedAt: now.AddMinutes(-3), validFrom: now.AddMinutes(-2), validUntil: now.AddSeconds(-1)));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.Expired, result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void AllThreePlanVersionsMustMatch()
    {
        var c = Context();
        foreach (var rule in new[]
        {
            Rule(c, planVersion: "OLD-PLAN"),
            Rule(c, coverageVersion: "OLD-COVERAGE"),
            Rule(c, frequencyVersion: "OLD-FREQUENCY")
        })
        {
            var result = Evaluate(Input(c), rule);
            Assert.AreEqual(FallbackRuleRejectionCodeV2.VersionMismatch, result.RuleEvaluations.Single().RejectionCode);
        }
    }

    [TestMethod]
    public void AirportIdentityMustMatchExactly()
    {
        var c = Context(airportRecordId: "APT-001");
        var result = Evaluate(Input(c), Rule(c, airportRecordId: "APT-002"));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.ScopeMismatch, result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void RouteAndLegMustMatchExactly()
    {
        var c = Context(airportRecordId: "APT-001", routeKey: "ROUTE-1", legIndex: 2);
        var result = Evaluate(Input(c), Rule(c, routeKey: "ROUTE-1", legIndex: 3));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.ScopeMismatch, result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void SourceAndPrimaryTargetMustMatchExactly()
    {
        var c = Context();
        Assert.AreEqual(FallbackRuleRejectionCodeV2.SourceMismatch,
            Evaluate(Input(c), Rule(c, source: "OTHER-SOURCE")).RuleEvaluations.Single().RejectionCode);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.PrimaryTargetMismatch,
            Evaluate(Input(c), Rule(c, primary: "OTHER-PRIMARY")).RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void FlightPhaseAndRadioUnitMustMatchExactly()
    {
        var c = Context();
        Assert.AreEqual(FallbackRuleRejectionCodeV2.FlightPhaseMismatch,
            Evaluate(Input(c), Rule(c, phase: FlightPhase.Cruise)).RuleEvaluations.Single().RejectionCode);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.RadioUnitMismatch,
            Evaluate(Input(c), Rule(c, radioUnit: RadioUnit.COM2)).RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void PrimaryFailureMustBeCurrentAuthoritativeAndExact()
    {
        var c = Context();
        var now = Now;
        var unknown = Failure(c, now, ControllerAvailabilityFailureKind.PositionDisabled,
            ControllerAvailabilityStatus.Unknown);
        var unknownInput = Input(c, new AvailabilityEvidenceV2(
            AvailabilityEvidenceStateV2.Current, unknown.ObservationSequence, unknown), now: now);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.PrimaryFailureNotAuthoritative,
            Evaluate(unknownInput, Rule(c)).Reason);

        var missingInput = Input(c, evidence: new AvailabilityEvidenceV2(
            AvailabilityEvidenceStateV2.Expired, null, null), now: now);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.PrimaryFailureEvidenceMissing,
            Evaluate(missingInput, Rule(c)).Reason);

        var wrongSubject = Failure(c, now, ControllerAvailabilityFailureKind.PositionDisabled,
            subjectId: "OTHER-POSITION");
        var wrongInput = Input(c, new AvailabilityEvidenceV2(
            AvailabilityEvidenceStateV2.Current, wrongSubject.ObservationSequence, wrongSubject), now: now);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.PrimaryFailureNotAuthoritative,
            Evaluate(wrongInput, Rule(c)).Reason);
    }

    [TestMethod]
    public void LinkFailureMustMatchCurrentDirectedPrimaryLink()
    {
        var c = Context(airportRecordId: null, routeKey: "ROUTE-LINK", legIndex: 1);
        var now = Now;
        var evidence = new AvailabilityEvidenceV2(
            AvailabilityEvidenceStateV2.Current,
            c.ControllerAvailabilitySequenceBaseline + 1,
            Failure(c, now, ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled));
        var result = Evaluate(Input(c, evidence, now: now),
            Rule(c, failureKind: ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled));
        Assert.AreEqual(FallbackCandidateQualificationStatusV2.SingleCandidateAvailableForReview, result.Status);
    }

    [TestMethod]
    public void SourceMustRetainAuthorityAndPilotTakeoverAlwaysBlocks()
    {
        var c = Context();
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.SourceAuthorityMissing,
            Evaluate(Input(c, sourceAuthorized: false), Rule(c)).Reason);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.PilotTakeover,
            Evaluate(Input(c, pilotTakeover: true), Rule(c)).Reason);
    }

    [TestMethod]
    public void ControlEpochChangeAndUnsettledRadioOperationBlockCandidate()
    {
        var c = Context();
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.ControlEpochChanged,
            Evaluate(Input(c, currentEpoch: c.ControlEpoch + 1), Rule(c)).Reason);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.RadioOperationNotSettled,
            Evaluate(Input(c, operationSettled: false), Rule(c)).Reason);
    }

    [TestMethod]
    public void RadioCapabilitiesMustBeFreshAndFullySupported()
    {
        var c = Context();
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.RadioCapabilitiesUnavailable,
            Evaluate(Input(c, omitRadioCapabilities: true), Rule(c)).Reason);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.RadioCapabilitiesUnavailable,
            Evaluate(Input(c, radio: Radio(c, generation: c.RadioConnectionGeneration + 1)), Rule(c)).Reason);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.RadioCapabilitiesUnavailable,
            Evaluate(Input(c, radio: Radio(c, capabilities: Capabilities(RadioCapabilitySupport.Unknown))), Rule(c)).Reason);
    }

    [TestMethod]
    public void EverySafeRadioCapabilityMustBeExplicitlyListedByRule()
    {
        var c = Context();
        var incomplete = AllCapabilities.Where(capability =>
            capability != FallbackRadioCapabilityV2.ConfirmCommandSettled).ToArray();
        var result = Evaluate(Input(c), Rule(c, requiredCapabilities: incomplete));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.RequiredRadioCapabilitiesIncomplete,
            result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void FallbackTargetCannotBeSourceOrPrimaryTarget()
    {
        var c = Context();
        Assert.AreEqual(FallbackRuleRejectionCodeV2.InvalidFallbackTarget,
            Evaluate(Input(c), Rule(c, fallbackTarget: c.SourcePositionId)).RuleEvaluations.Single().RejectionCode);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.InvalidFallbackTarget,
            Evaluate(Input(c), Rule(c, fallbackTarget: c.TargetPositionId)).RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void FallbackRequiresOneExactEnabledDirectLink()
    {
        var c = Context();
        var missing = Input(c, links: Array.Empty<FallbackDirectedLinkV2>());
        Assert.AreEqual(FallbackRuleRejectionCodeV2.DirectLinkMissing,
            Evaluate(missing, Rule(c)).RuleEvaluations.Single().RejectionCode);

        var reverseOnly = Input(c, links: new[] { Link(c, from: "POS-FALLBACK", to: c.SourcePositionId) });
        Assert.AreEqual(FallbackRuleRejectionCodeV2.DirectLinkDirectionMismatch,
            Evaluate(reverseOnly, Rule(c)).RuleEvaluations.Single().RejectionCode);

        var multiHopOnly = Input(c, links: new[]
        {
            Link(c, linkId: "EDGE-1", to: "POS-MIDDLE"),
            Link(c, linkId: "EDGE-2", from: "POS-MIDDLE", to: "POS-FALLBACK")
        });
        Assert.AreEqual(FallbackRuleRejectionCodeV2.DirectLinkMissing,
            Evaluate(multiHopOnly, Rule(c)).RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void DisabledDuplicateOrWrongCoverageDirectLinkIsRejected()
    {
        var c = Context();
        Assert.AreEqual(FallbackRuleRejectionCodeV2.DirectLinkDisabled,
            Evaluate(Input(c, links: new[] { Link(c, enabled: false) }), Rule(c))
                .RuleEvaluations.Single().RejectionCode);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.DirectLinkAmbiguous,
            Evaluate(Input(c, links: new[] { Link(c), Link(c) }), Rule(c))
                .RuleEvaluations.Single().RejectionCode);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.CoverageMismatch,
            Evaluate(Input(c, links: new[] { Link(c, coverage: "OLD-COVERAGE") }), Rule(c))
                .RuleEvaluations.Single().RejectionCode);
    }


    [TestMethod]
    public void DisabledFallbackPositionIsRejectedEvenWhenItsLinkIsEnabled()
    {
        var c = Context();
        var result = Evaluate(Input(c, links: new[] { Link(c, targetEnabled: false) }), Rule(c));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.FallbackTargetDisabled,
            result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void PrimaryFaultDomainsMustMatchAndBePresent()
    {
        var c = Context();
        Assert.AreEqual(FallbackRuleRejectionCodeV2.PrimaryFaultDomainsMissing,
            Evaluate(Input(c, primaryDomains: Array.Empty<string>()), Rule(c))
                .RuleEvaluations.Single().RejectionCode);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.PrimaryFaultDomainsMismatch,
            Evaluate(Input(c, primaryDomains: new[] { "OTHER-DOMAIN" }), Rule(c))
                .RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void FallbackDependenciesMustMatchCurrentLinkAndBeIndependent()
    {
        var c = Context();
        Assert.AreEqual(FallbackRuleRejectionCodeV2.FallbackDependenciesMismatch,
            Evaluate(Input(c), Rule(c, fallbackDomains: new[] { "STALE-DEPENDENCY" }))
                .RuleEvaluations.Single().RejectionCode);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.SharedFaultDomain,
            Evaluate(Input(c, links: new[] { Link(c, dependencies: new[] { "PRIMARY-POWER" }) }),
                Rule(c, fallbackDomains: new[] { "PRIMARY-POWER" }))
                .RuleEvaluations.Single().RejectionCode);
        Assert.AreEqual(FallbackRuleRejectionCodeV2.FallbackDependenciesMissing,
            Evaluate(Input(c, links: new[] { Link(c, dependencies: Array.Empty<string>()) }),
                Rule(c, fallbackDomains: Array.Empty<string>()))
                .RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void MultipleQualifiedRulesAreManualOnlyAndNeverPickFirst()
    {
        var c = Context();
        var second = Rule(c, ruleId: "RULE-2", fallbackTarget: "POS-FALLBACK-2", linkId: "FALLBACK-LINK-2");
        var input = Input(c, links: new[] { Link(c), Link(c, linkId: "FALLBACK-LINK-2", to: "POS-FALLBACK-2") });
        var result = Evaluate(input, Rule(c), second);
        Assert.AreEqual(FallbackCandidateQualificationStatusV2.ManualOnly, result.Status);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.MultipleQualifiedCandidates, result.Reason);
        Assert.IsNull(result.CandidateForReview);
    }

    [TestMethod]
    public void DuplicateRuleIdentityFailsClosed()
    {
        var c = Context();
        var rule = Rule(c);
        var result = Evaluate(Input(c), rule, rule);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.DuplicateRuleIdentity, result.Reason);
        Assert.IsNull(result.CandidateForReview);
    }

    [TestMethod]
    public void AirportGraphBaselineHas472DirectionsWithNoApprovedRuleAndNoAction()
    {
        var baseDirectory = Path.Combine(AppContext.BaseDirectory, "data");
        var airportLines = File.ReadAllLines(Path.Combine(baseDirectory, "ARCH_202_AIRPORTS.csv"));
        var linkLines = File.ReadAllLines(Path.Combine(baseDirectory, "ARCH_202_LINKS.csv"));
        var airports = airportLines.Skip(1).Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.Split(',')).ToArray();
        var links = linkLines.Skip(1).Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.Split(',')).ToArray();

        Assert.AreEqual(270, airports.Length);
        Assert.AreEqual(570, links.Length);

        var neighbours = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var link in links)
        {
            if (!neighbours.TryGetValue(link[0], out var from)) neighbours[link[0]] = from = new(StringComparer.Ordinal);
            if (!neighbours.TryGetValue(link[1], out var to)) neighbours[link[1]] = to = new(StringComparer.Ordinal);
            from.Add(link[1]);
            to.Add(link[0]);
        }

        Assert.AreEqual(260, neighbours.Count);
        var singleConnectionNodes = neighbours.Where(pair => pair.Value.Count == 1)
            .Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
        Assert.AreEqual(229, singleConnectionNodes.Count);
        var reviewedAirportRows = airports.Where(row => singleConnectionNodes.Contains(row[3])).ToArray();
        Assert.AreEqual(236, reviewedAirportRows.Length);

        var checkedDirections = 0;
        foreach (var airport in reviewedAirportRows)
        {
            for (var direction = 0; direction < 2; direction++)
            {
                var now = Now;
                var c = new HandoffOperationContext(
                    "SESSION-" + airport[0] + "-" + direction,
                    "HANDOFF-" + airport[0] + "-" + direction,
                    "SRC-" + airport[0] + "-" + direction,
                    "PRIMARY-" + airport[0] + "-" + direction,
                    AtcStation.Ground, AtcStation.Tower,
                    "PLAN-1", "COVERAGE-1", "FREQUENCY-1",
                    null, null, airport[0], "PRIMARY-LINK-" + airport[0] + "-" + direction,
                    FlightPhase.Climb, 1, 1, 0,
                    null, null, 0, null, null, 0,
                    RadioUnit.COM1, 121.775m, null, 118.275m, 25m,
                    now.AddSeconds(-1), 1);
                var input = new FallbackCandidateQualificationInputV2(
                    c, null, Array.Empty<string>(), Array.Empty<FallbackDirectedLinkV2>(),
                    null, true, false, true, c.ControlEpoch, now);
                var result = FallbackCandidateQualificationV2.Evaluate(
                    input, Array.Empty<FallbackHandoffRuleV2>());
                Assert.AreEqual(FallbackCandidateQualificationReasonV2.NoApprovedRules, result.Reason);
                Assert.IsNull(result.CandidateForReview);
                Assert.IsFalse(result.MayCreateHandoffRequest);
                Assert.IsFalse(result.MayWriteRadio);
                Assert.IsFalse(result.MayChangeActivePosition);
                checkedDirections++;
            }
        }
        Assert.AreEqual(472, checkedDirections);
    }

    [TestMethod]
    public void ApprovedStatusCannotOverrideRevocationMetadata()
    {
        var c = Context();
        var result = Evaluate(Input(c), Rule(c,
            revocationRecordId: "REVOCATION-2", revokedAt: Now.AddSeconds(-1)));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.Revoked,
            result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void FallbackLinkCannotReuseTheFailedPrimaryLinkIdentity()
    {
        var c = Context(airportRecordId: null, routeKey: "ROUTE-LINK", legIndex: 1);
        var result = Evaluate(Input(c, links: new[]
        {
            Link(c, linkId: c.DirectedHandoffLinkId!, to: "POS-FALLBACK")
        }), Rule(c, linkId: c.DirectedHandoffLinkId!));
        Assert.AreEqual(FallbackRuleRejectionCodeV2.FallbackLinkSameAsPrimary,
            result.RuleEvaluations.Single().RejectionCode);
    }

    [TestMethod]
    public void AvailabilitySnapshotSequenceMustMatchItsObservation()
    {
        var c = Context();
        var now = Now;
        var observation = Failure(c, now, ControllerAvailabilityFailureKind.PositionDisabled);
        var mismatched = new AvailabilityEvidenceV2(
            AvailabilityEvidenceStateV2.Current, observation.ObservationSequence + 1, observation);
        Assert.AreEqual(FallbackCandidateQualificationReasonV2.PrimaryFailureNotAuthoritative,
            Evaluate(Input(c, mismatched, now: now), Rule(c)).Reason);
    }

}
