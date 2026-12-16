using System.Security.Cryptography;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FallbackRuleOfficialVerificationGateV3Tests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
    private const string Authority = "CHINESE-AI-ATC-OFFICIAL";
    private const string KeyId = "OFFICIAL-P256-01";

    private sealed class Fixture : IDisposable
    {
        public ECDsa SigningKey { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        public FallbackHandoffRuleV2 Rule { get; }
        public SignedFallbackRulePackageV3 Package { get; }
        public FallbackRuleTrustStoreV3 TrustStore { get; }
        public OfficialFallbackRevocationSnapshotV3 Revocations { get; }

        public Fixture(
            IEnumerable<OfficialFallbackRevocationEntryV3>? revocationEntries = null,
            long revocationSequence = 5,
            DateTimeOffset? revocationIssuedAt = null,
            DateTimeOffset? revocationValidUntil = null,
            long approvalSequence = 7,
            DateTimeOffset? signedAt = null,
            DateTimeOffset? ruleValidFrom = null,
            DateTimeOffset? ruleValidUntil = null,
            FallbackRuleReviewStatusV2 reviewStatus = FallbackRuleReviewStatusV2.Approved,
            bool keyRevoked = false,
            DateTimeOffset? keyValidFrom = null,
            DateTimeOffset? keyValidUntil = null)
        {
            var reviewedAt = signedAt ?? Now.AddMinutes(-2);
            var unsignedRule = CreateRule(
                new string('0', 64), reviewStatus, reviewedAt,
                ruleValidFrom ?? Now.AddMinutes(-1),
                ruleValidUntil ?? Now.AddMinutes(30));
            var digest = FallbackRuleCanonicalizerV3.ComputeRuleDigestSha256(unsignedRule);
            Rule = CloneRule(unsignedRule, digest);
            Package = SignRule(Rule, SigningKey, Authority, KeyId, approvalSequence, reviewedAt);

            var spki = Convert.ToBase64String(SigningKey.ExportSubjectPublicKeyInfo());
            TrustStore = new FallbackRuleTrustStoreV3(new[]
            {
                new FallbackRuleTrustedSigningKeyV3(
                    KeyId, Authority, spki,
                    keyValidFrom ?? Now.AddDays(-1),
                    keyValidUntil ?? Now.AddDays(30),
                    keyRevoked)
            });

            Revocations = SignRevocations(
                SigningKey, Authority, KeyId, revocationSequence,
                revocationIssuedAt ?? Now.AddMinutes(-1),
                revocationValidUntil ?? Now.AddHours(12),
                revocationEntries ?? Array.Empty<OfficialFallbackRevocationEntryV3>());

        }

        public void Dispose() => SigningKey.Dispose();
    }

    private static FallbackHandoffRuleV2 CreateRule(
        string digest,
        FallbackRuleReviewStatusV2 status,
        DateTimeOffset reviewedAt,
        DateTimeOffset validFrom,
        DateTimeOffset validUntil,
        string fallbackTarget = "POS-FALLBACK")
    {
        var revoked = status == FallbackRuleReviewStatusV2.Revoked;
        return new FallbackHandoffRuleV2(
            "RULE-DUAL-01", "1", status, "APPROVAL-OFFICIAL-01", Authority,
            digest, reviewedAt, revoked ? "REVOCATION-RULE-01" : null,
            revoked ? Now.AddMinutes(-1) : null,
            "PLAN-1", "COVERAGE-1", "FREQUENCY-1",
            "APT-001", null, null, "POS-SOURCE", "POS-PRIMARY",
            "POS-PRIMARY", fallbackTarget, "LINK-FALLBACK",
            ControllerAvailabilityFailureKind.PositionDisabled,
            new[] { "PRIMARY-POWER" }, new[] { "FALLBACK-POWER" },
            FlightPhase.Climb, RadioUnit.COM1,
            Enum.GetValues<FallbackRadioCapabilityV2>(),
            validFrom, validUntil);
    }

    private static FallbackHandoffRuleV2 CloneRule(FallbackHandoffRuleV2 rule, string digest) =>
        new(rule.RuleId, rule.RuleVersion, rule.ReviewStatus,
            rule.ApprovalRecordId, rule.ReviewAuthorityId, digest,
            rule.ReviewedAtUtc, rule.RevocationRecordId, rule.RevokedAtUtc,
            rule.PlanVersion, rule.CoverageVersion, rule.FrequencyPlanVersion,
            rule.AirportRecordId, rule.RouteKey, rule.LegIndex,
            rule.SourcePositionId, rule.PrimaryTargetPositionId, rule.PrimaryFailureSubjectId,
            rule.FallbackTargetPositionId, rule.FallbackDirectedHandoffLinkId,
            rule.PrimaryFailureKind, rule.PrimaryFaultDomainIds, rule.FallbackDependencyDomainIds,
            rule.RequiredFlightPhase, rule.RadioUnit, rule.RequiredRadioCapabilities,
            rule.ValidFromUtc, rule.ValidUntilUtc);

    private static SignedFallbackRulePackageV3 SignRule(
        FallbackHandoffRuleV2 rule, ECDsa key, string authority, string keyId,
        long sequence, DateTimeOffset signedAt)
    {
        var digest = FallbackRuleCanonicalizerV3.ComputeRuleDigestSha256(rule);
        var placeholder = new OfficialFallbackRuleSignatureV3(
            authority, keyId, digest, signedAt, sequence,
            Convert.ToBase64String(new byte[64]));
        var signatureBytes = key.SignData(
            FallbackRuleCanonicalizerV3.BuildApprovalSignatureMessage(placeholder),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        var signature = new OfficialFallbackRuleSignatureV3(
            authority, keyId, digest, signedAt, sequence,
            Convert.ToBase64String(signatureBytes));
        return new SignedFallbackRulePackageV3(rule, signature);
    }

    private static OfficialFallbackRevocationSnapshotV3 SignRevocations(
        ECDsa key, string authority, string keyId, long sequence,
        DateTimeOffset issuedAt, DateTimeOffset validUntil,
        IEnumerable<OfficialFallbackRevocationEntryV3> entries)
    {
        var placeholder = new OfficialFallbackRevocationSnapshotV3(
            authority, keyId, sequence, issuedAt, validUntil, entries,
            Convert.ToBase64String(new byte[64]));
        var signatureBytes = key.SignData(
            FallbackRuleCanonicalizerV3.BuildRevocationSnapshotSignatureMessage(placeholder),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return new OfficialFallbackRevocationSnapshotV3(
            authority, keyId, sequence, issuedAt, validUntil, placeholder.Entries,
            Convert.ToBase64String(signatureBytes));
    }

    private static FallbackRuleOfficialVerificationResultV3 Evaluate(
        Fixture f,
        SignedFallbackRulePackageV3? package = null,
        FallbackRuleTrustStoreV3? trustStore = null,
        OfficialFallbackRevocationSnapshotV3? revocations = null,
        long minimumRevocationSequence = 4,
        long minimumApprovalSequence = 6) =>
        FallbackRuleOfficialVerificationGateV3.Evaluate(
            package ?? f.Package, trustStore ?? f.TrustStore,
            revocations ?? f.Revocations, minimumRevocationSequence,
            minimumApprovalSequence, Now);

    [TestMethod]
    public void ValidOfficialSignatureAndFreshRevocationSnapshotPassOnlyToCandidateReview()
    {
        using var f = new Fixture();
        var result = Evaluate(f);
        Assert.AreEqual(FallbackRuleOfficialVerificationStatusV3.EligibleForCandidateQualification, result.Status);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.None, result.Failure);
        Assert.IsTrue(result.MayEnterCandidateQualification);
        Assert.IsFalse(result.MayActivateRuntime);
        Assert.IsFalse(result.MayCreateHandoffRequest);
        Assert.IsFalse(result.MayWriteRadio);
        Assert.IsFalse(result.MayChangeActivePosition);
    }

    [TestMethod]
    public void TamperedOfficialSignatureIsRejected()
    {
        using var f = new Fixture();
        var old = f.Package.OfficialSignature;
        var invalid = new OfficialFallbackRuleSignatureV3(
            old.AuthorityId, old.KeyId, old.PayloadDigestSha256, old.SignedAtUtc,
            old.ApprovalSequence, Convert.ToBase64String(Enumerable.Repeat((byte)0xA5, 64).ToArray()));
        var result = Evaluate(f, package: new SignedFallbackRulePackageV3(f.Rule, invalid));
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.OfficialSignatureInvalid, result.Failure);
    }

    [TestMethod]
    public void ChangingAnySignedRuleFieldInvalidatesThePayloadDigest()
    {
        using var f = new Fixture();
        var changed = CreateRule(f.Rule.ApprovalEvidenceDigest!, FallbackRuleReviewStatusV2.Approved,
            f.Rule.ReviewedAtUtc!.Value, f.Rule.ValidFromUtc, f.Rule.ValidUntilUtc,
            fallbackTarget: "POS-ATTACKER-CHANGED");
        var result = Evaluate(f, package: new SignedFallbackRulePackageV3(changed, f.Package.OfficialSignature));
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.RuleDigestMismatch, result.Failure);
    }

    [TestMethod]
    public void WrongOfficialAuthorityIsRejected()
    {
        using var f = new Fixture();
        var old = f.Package.OfficialSignature;
        var wrong = new OfficialFallbackRuleSignatureV3(
            "UNTRUSTED-AUTHORITY", old.KeyId, old.PayloadDigestSha256,
            old.SignedAtUtc, old.ApprovalSequence, old.SignatureBase64);
        var result = Evaluate(f, package: new SignedFallbackRulePackageV3(f.Rule, wrong));
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.SigningAuthorityMismatch, result.Failure);
    }

    [TestMethod]
    public void UnknownOfficialKeyIsRejected()
    {
        using var f = new Fixture();
        var result = Evaluate(f, trustStore: new FallbackRuleTrustStoreV3(Array.Empty<FallbackRuleTrustedSigningKeyV3>()));
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.TrustedKeyMissing, result.Failure);
    }

    [TestMethod]
    public void OfficialKeyMarkedRevokedIsRejected()
    {
        using var f = new Fixture();
        var key = f.TrustStore.TrustedKeys.Single();
        var revoked = new FallbackRuleTrustStoreV3(new[]
        {
            new FallbackRuleTrustedSigningKeyV3(
                key.KeyId, key.AuthorityId, key.PublicKeySubjectPublicKeyInfoBase64,
                key.ValidFromUtc, key.ValidUntilUtc, isRevoked: true)
        });
        var result = Evaluate(f, trustStore: revoked);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.TrustedKeyRevoked, result.Failure);
    }

    [TestMethod]
    public void ApprovalSequenceRollbackIsRejected()
    {
        using var f = new Fixture();
        var result = Evaluate(f, minimumApprovalSequence: f.Package.OfficialSignature.ApprovalSequence + 1);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.ApprovalSequenceRollback, result.Failure);
    }

    [TestMethod]
    public void OfficialSignatureFromTheFutureIsRejected()
    {
        using var f = new Fixture(signedAt: Now.AddMinutes(1));
        var result = Evaluate(f);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.SignatureFuture, result.Failure);
    }

    [TestMethod]
    public void RevocationSnapshotIsMandatory()
    {
        using var f = new Fixture();
        var result = FallbackRuleOfficialVerificationGateV3.Evaluate(
            f.Package, f.TrustStore, null, 0, 0, Now);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.RevocationSnapshotMissing, result.Failure);
    }

    [TestMethod]
    public void RevocationSnapshotRollbackIsRejected()
    {
        using var f = new Fixture(revocationSequence: 5);
        var result = Evaluate(f, minimumRevocationSequence: 6);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.RevocationSequenceRollback, result.Failure);
    }

    [TestMethod]
    public void ExpiredRevocationSnapshotIsRejected()
    {
        using var f = new Fixture(
            revocationIssuedAt: Now.AddHours(-2),
            revocationValidUntil: Now.AddMinutes(-1));
        var result = Evaluate(f);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.RevocationSnapshotExpired, result.Failure);
    }

    [TestMethod]
    public void OverlongRevocationSnapshotValidityIsRejected()
    {
        using var f = new Fixture(
            revocationIssuedAt: Now.AddMinutes(-1),
            revocationValidUntil: Now.AddHours(25));
        var result = Evaluate(f);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.RevocationSnapshotValidityTooLong, result.Failure);
    }

    [TestMethod]
    public void TamperedRevocationSignatureIsRejected()
    {
        using var f = new Fixture();
        var old = f.Revocations;
        var invalid = new OfficialFallbackRevocationSnapshotV3(
            old.AuthorityId, old.KeyId, old.Sequence, old.IssuedAtUtc, old.ValidUntilUtc,
            old.Entries, Convert.ToBase64String(Enumerable.Repeat((byte)0x5A, 64).ToArray()));
        var result = Evaluate(f, revocations: invalid);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.RevocationSignatureInvalid, result.Failure);
    }

    [TestMethod]
    public void OfficiallyRevokedExactRuleDigestIsRejected()
    {
        using var f = new Fixture();
        var entry = new OfficialFallbackRevocationEntryV3(
            f.Rule.RuleId, f.Rule.RuleVersion, f.Package.OfficialSignature.PayloadDigestSha256,
            "OFFICIAL-REVOCATION-01", Now.AddSeconds(-30));
        var snapshot = SignRevocations(f.SigningKey, Authority, KeyId, 6,
            Now.AddMinutes(-1), Now.AddHours(12), new[] { entry });
        var result = Evaluate(f, revocations: snapshot, minimumRevocationSequence: 6);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.OfficiallyRevoked, result.Failure);
    }

    [TestMethod]
    public void RuleOutsideItsValidityWindowIsRejected()
    {
        using var f = new Fixture(ruleValidUntil: Now.AddSeconds(-1));
        var result = Evaluate(f);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.RuleExpired, result.Failure);
    }

    [TestMethod]
    public void RevokedRuleStatusIsRejectedEvenIfAValidSignatureExists()
    {
        using var f = new Fixture(reviewStatus: FallbackRuleReviewStatusV2.Revoked);
        var result = Evaluate(f);
        Assert.AreEqual(FallbackRuleOfficialVerificationFailureV3.RuleNotApproved, result.Failure);
    }
}
