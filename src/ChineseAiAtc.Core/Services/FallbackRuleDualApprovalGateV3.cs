using System.Security.Cryptography;
using System.Text;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Stable binary canonicalization for official signatures. The digest excludes
/// only ApprovalEvidenceDigest itself to avoid a recursive hash; every policy
/// and approval field is included.
/// </summary>
public static class FallbackRuleCanonicalizerV3
{
    private const string RuleDomain = "ChineseAIATCPro/FallbackRulePayload/v3";
    private const string ApprovalDomain = "ChineseAIATCPro/FallbackRuleApprovalSignature/v3";
    private const string RevocationDomain = "ChineseAIATCPro/FallbackRuleRevocationSnapshot/v3";

    public static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);

    public static string ComputeRuleDigestSha256(FallbackHandoffRuleV2 rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var bytes = WriteCanonical(writer =>
        {
            writer.Write(RuleDomain);
            writer.Write(rule.RuleId);
            writer.Write(rule.RuleVersion);
            writer.Write((int)rule.ReviewStatus);
            WriteNullableString(writer, rule.ApprovalRecordId);
            WriteNullableString(writer, rule.ReviewAuthorityId);
            WriteNullableDateTime(writer, rule.ReviewedAtUtc);
            WriteNullableString(writer, rule.RevocationRecordId);
            WriteNullableDateTime(writer, rule.RevokedAtUtc);
            writer.Write(rule.PlanVersion);
            writer.Write(rule.CoverageVersion);
            writer.Write(rule.FrequencyPlanVersion);
            WriteNullableString(writer, rule.AirportRecordId);
            WriteNullableString(writer, rule.RouteKey);
            WriteNullableInt(writer, rule.LegIndex);
            writer.Write(rule.SourcePositionId);
            writer.Write(rule.PrimaryTargetPositionId);
            writer.Write(rule.PrimaryFailureSubjectId);
            writer.Write(rule.FallbackTargetPositionId);
            writer.Write(rule.FallbackDirectedHandoffLinkId);
            writer.Write((int)rule.PrimaryFailureKind);
            WriteStrings(writer, rule.PrimaryFaultDomainIds);
            WriteStrings(writer, rule.FallbackDependencyDomainIds);
            writer.Write((int)rule.RequiredFlightPhase);
            writer.Write((int)rule.RadioUnit);
            var capabilities = rule.RequiredRadioCapabilities.OrderBy(value => value).ToArray();
            writer.Write(capabilities.Length);
            foreach (var capability in capabilities) writer.Write((int)capability);
            writer.Write(rule.ValidFromUtc.UtcDateTime.Ticks);
            writer.Write(rule.ValidUntilUtc.UtcDateTime.Ticks);
        });
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    public static byte[] BuildApprovalSignatureMessage(OfficialFallbackRuleSignatureV3 signature)
    {
        ArgumentNullException.ThrowIfNull(signature);
        return WriteCanonical(writer =>
        {
            writer.Write(ApprovalDomain);
            writer.Write("ECDSA-P256-SHA256-P1363");
            writer.Write(Convert.FromHexString(signature.PayloadDigestSha256));
            writer.Write(signature.AuthorityId);
            writer.Write(signature.KeyId);
            writer.Write(signature.SignedAtUtc.UtcDateTime.Ticks);
            writer.Write(signature.ApprovalSequence);
        });
    }

    public static byte[] BuildRevocationSnapshotSignatureMessage(OfficialFallbackRevocationSnapshotV3 snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return WriteCanonical(writer =>
        {
            writer.Write(RevocationDomain);
            writer.Write("ECDSA-P256-SHA256-P1363");
            writer.Write(snapshot.AuthorityId);
            writer.Write(snapshot.KeyId);
            writer.Write(snapshot.Sequence);
            writer.Write(snapshot.IssuedAtUtc.UtcDateTime.Ticks);
            writer.Write(snapshot.ValidUntilUtc.UtcDateTime.Ticks);
            writer.Write(snapshot.Entries.Count);
            foreach (var entry in snapshot.Entries)
            {
                writer.Write(entry.RuleId);
                writer.Write(entry.RuleVersion);
                writer.Write(Convert.FromHexString(entry.PayloadDigestSha256));
                writer.Write(entry.RevocationRecordId);
                writer.Write(entry.RevokedAtUtc.UtcDateTime.Ticks);
            }
        });
    }

    private static byte[] WriteCanonical(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), leaveOpen: true))
        {
            write(writer);
            writer.Flush();
        }
        return stream.ToArray();
    }

    private static void WriteNullableString(BinaryWriter writer, string? value)
    {
        writer.Write(value is not null);
        if (value is not null) writer.Write(value);
    }

    private static void WriteNullableDateTime(BinaryWriter writer, DateTimeOffset? value)
    {
        writer.Write(value.HasValue);
        if (value.HasValue) writer.Write(value.Value.UtcDateTime.Ticks);
    }

    private static void WriteNullableInt(BinaryWriter writer, int? value)
    {
        writer.Write(value.HasValue);
        if (value.HasValue) writer.Write(value.Value);
    }

    private static void WriteStrings(BinaryWriter writer, IEnumerable<string> values)
    {
        var ordered = values.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        writer.Write(ordered.Length);
        foreach (var value in ordered) writer.Write(value);
    }
}

/// <summary>
/// Offline dual-approval gate. It verifies official signatures and revocation
/// state, then delegates local administrator proof verification to the trusted
/// Windows Host. Passing this gate only permits candidate qualification.
/// </summary>
public static class FallbackRuleDualApprovalGateV3
{
    private static readonly TimeSpan MaximumRevocationSnapshotLifetime = TimeSpan.FromHours(24);
    private const string P256Oid = "1.2.840.10045.3.1.7";

    public static FallbackRuleDualApprovalResultV3 Evaluate(
        SignedFallbackRulePackageV3 package,
        FallbackRuleTrustStoreV3 trustStore,
        OfficialFallbackRevocationSnapshotV3? revocationSnapshot,
        long minimumRevocationSequence,
        long minimumApprovalSequenceForRule,
        LocalFallbackRuleActivationApprovalV3? localApproval,
        ILocalFallbackRuleApprovalVerifierV3? localApprovalVerifier,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(trustStore);
        if (minimumRevocationSequence < 0) throw new ArgumentOutOfRangeException(nameof(minimumRevocationSequence));
        if (minimumApprovalSequenceForRule < 0) throw new ArgumentOutOfRangeException(nameof(minimumApprovalSequenceForRule));
        if (nowUtc == default || nowUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Evaluation time must be UTC.", nameof(nowUtc));

        var rule = package.Rule;
        var signature = package.OfficialSignature;
        var digest = FallbackRuleCanonicalizerV3.ComputeRuleDigestSha256(rule);

        if (rule.ReviewStatus != FallbackRuleReviewStatusV2.Approved)
            return Reject(FallbackRuleDualApprovalFailureV3.RuleNotApproved, digest, signature.ApprovalSequence);
        if (rule.RevocationRecordId is not null || rule.RevokedAtUtc is not null)
            return Reject(FallbackRuleDualApprovalFailureV3.RuleAlreadyRevoked, digest, signature.ApprovalSequence);
        if (rule.ApprovalRecordId is null || rule.ReviewAuthorityId is null || rule.ReviewedAtUtc is null)
            return Reject(FallbackRuleDualApprovalFailureV3.RuleApprovalMetadataMissing, digest, signature.ApprovalSequence);
        if (!FallbackRuleCanonicalizerV3.IsSha256(rule.ApprovalEvidenceDigest))
            return Reject(FallbackRuleDualApprovalFailureV3.RuleDigestInvalid, digest, signature.ApprovalSequence);
        if (!FixedHexEquals(rule.ApprovalEvidenceDigest!, digest))
            return Reject(FallbackRuleDualApprovalFailureV3.RuleDigestMismatch, digest, signature.ApprovalSequence);
        if (!FixedHexEquals(signature.PayloadDigestSha256, digest))
            return Reject(FallbackRuleDualApprovalFailureV3.SignatureDigestMismatch, digest, signature.ApprovalSequence);
        if (signature.AuthorityId != rule.ReviewAuthorityId)
            return Reject(FallbackRuleDualApprovalFailureV3.SigningAuthorityMismatch, digest, signature.ApprovalSequence);
        if (signature.SignedAtUtc != rule.ReviewedAtUtc.Value)
            return Reject(FallbackRuleDualApprovalFailureV3.RuleApprovalMetadataMissing, digest, signature.ApprovalSequence);
        if (signature.SignedAtUtc > nowUtc)
            return Reject(FallbackRuleDualApprovalFailureV3.SignatureFuture, digest, signature.ApprovalSequence);
        if (signature.ApprovalSequence < minimumApprovalSequenceForRule)
            return Reject(FallbackRuleDualApprovalFailureV3.ApprovalSequenceRollback, digest, signature.ApprovalSequence);

        var signingKey = FindTrustedKey(trustStore, signature.KeyId, signature.AuthorityId);
        if (signingKey is null)
            return Reject(FallbackRuleDualApprovalFailureV3.TrustedKeyMissing, digest, signature.ApprovalSequence);
        if (signingKey.IsRevoked)
            return Reject(FallbackRuleDualApprovalFailureV3.TrustedKeyRevoked, digest, signature.ApprovalSequence);
        if (signature.SignedAtUtc < signingKey.ValidFromUtc || signature.SignedAtUtc >= signingKey.ValidUntilUtc)
            return Reject(FallbackRuleDualApprovalFailureV3.SigningKeyNotValidAtSigningTime, digest, signature.ApprovalSequence);
        if (!VerifyEcdsaP256(signingKey, FallbackRuleCanonicalizerV3.BuildApprovalSignatureMessage(signature), signature.SignatureBase64))
            return Reject(FallbackRuleDualApprovalFailureV3.OfficialSignatureInvalid, digest, signature.ApprovalSequence);

        if (nowUtc < rule.ValidFromUtc)
            return Reject(FallbackRuleDualApprovalFailureV3.RuleNotYetValid, digest, signature.ApprovalSequence);
        if (nowUtc >= rule.ValidUntilUtc)
            return Reject(FallbackRuleDualApprovalFailureV3.RuleExpired, digest, signature.ApprovalSequence);

        if (revocationSnapshot is null)
            return Reject(FallbackRuleDualApprovalFailureV3.RevocationSnapshotMissing, digest, signature.ApprovalSequence);
        if (revocationSnapshot.AuthorityId != signature.AuthorityId)
            return Reject(FallbackRuleDualApprovalFailureV3.RevocationAuthorityMismatch, digest, signature.ApprovalSequence);
        if (revocationSnapshot.Sequence < minimumRevocationSequence)
            return Reject(FallbackRuleDualApprovalFailureV3.RevocationSequenceRollback, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);
        if (revocationSnapshot.IssuedAtUtc > nowUtc)
            return Reject(FallbackRuleDualApprovalFailureV3.RevocationSnapshotFuture, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);
        if (revocationSnapshot.ValidUntilUtc <= nowUtc)
            return Reject(FallbackRuleDualApprovalFailureV3.RevocationSnapshotExpired, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);
        if (revocationSnapshot.ValidUntilUtc - revocationSnapshot.IssuedAtUtc > MaximumRevocationSnapshotLifetime)
            return Reject(FallbackRuleDualApprovalFailureV3.RevocationSnapshotValidityTooLong, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);

        var revocationKey = FindTrustedKey(trustStore, revocationSnapshot.KeyId, revocationSnapshot.AuthorityId);
        if (revocationKey is null)
            return Reject(FallbackRuleDualApprovalFailureV3.TrustedKeyMissing, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);
        if (revocationKey.IsRevoked)
            return Reject(FallbackRuleDualApprovalFailureV3.TrustedKeyRevoked, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);
        if (revocationSnapshot.IssuedAtUtc < revocationKey.ValidFromUtc || revocationSnapshot.IssuedAtUtc >= revocationKey.ValidUntilUtc)
            return Reject(FallbackRuleDualApprovalFailureV3.SigningKeyNotValidAtSigningTime, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);
        if (!VerifyEcdsaP256(revocationKey, FallbackRuleCanonicalizerV3.BuildRevocationSnapshotSignatureMessage(revocationSnapshot), revocationSnapshot.SignatureBase64))
            return Reject(FallbackRuleDualApprovalFailureV3.RevocationSignatureInvalid, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);

        if (revocationSnapshot.Entries.Any(entry =>
            entry.RuleId == rule.RuleId && entry.RuleVersion == rule.RuleVersion
            && FixedHexEquals(entry.PayloadDigestSha256, digest)))
            return Reject(FallbackRuleDualApprovalFailureV3.OfficiallyRevoked, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);

        if (localApproval is null)
            return new(FallbackRuleDualApprovalStatusV3.AwaitingLocalConfirmation,
                FallbackRuleDualApprovalFailureV3.LocalApprovalMissing, digest,
                signature.ApprovalSequence, revocationSnapshot.Sequence);
        if (!FixedHexEquals(localApproval.RuleDigestSha256, digest))
            return Reject(FallbackRuleDualApprovalFailureV3.LocalApprovalDigestMismatch, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);
        if (localApproval.ApprovedAtUtc < signature.SignedAtUtc || localApproval.ApprovedAtUtc > nowUtc)
            return Reject(FallbackRuleDualApprovalFailureV3.LocalApprovalTimeInvalid, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);
        if (localApprovalVerifier is null)
            return Reject(FallbackRuleDualApprovalFailureV3.LocalApprovalVerifierUnavailable, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);

        var localStatus = localApprovalVerifier.Verify(localApproval, digest, nowUtc);
        var localFailure = localStatus switch
        {
            LocalFallbackRuleApprovalVerificationStatusV3.Valid => FallbackRuleDualApprovalFailureV3.None,
            LocalFallbackRuleApprovalVerificationStatusV3.InvalidProof => FallbackRuleDualApprovalFailureV3.LocalApprovalProofInvalid,
            LocalFallbackRuleApprovalVerificationStatusV3.AdministratorNotAuthorized => FallbackRuleDualApprovalFailureV3.LocalAdministratorNotAuthorized,
            LocalFallbackRuleApprovalVerificationStatusV3.DeviceMismatch => FallbackRuleDualApprovalFailureV3.LocalDeviceMismatch,
            LocalFallbackRuleApprovalVerificationStatusV3.LocallyDisabled => FallbackRuleDualApprovalFailureV3.LocallyDisabled,
            _ => FallbackRuleDualApprovalFailureV3.LocalApprovalProofInvalid
        };
        if (localFailure != FallbackRuleDualApprovalFailureV3.None)
            return Reject(localFailure, digest, signature.ApprovalSequence, revocationSnapshot.Sequence);

        return new(FallbackRuleDualApprovalStatusV3.EligibleForCandidateQualification,
            FallbackRuleDualApprovalFailureV3.None, digest,
            signature.ApprovalSequence, revocationSnapshot.Sequence);
    }

    private static FallbackRuleTrustedSigningKeyV3? FindTrustedKey(
        FallbackRuleTrustStoreV3 store, string keyId, string authorityId) =>
        store.TrustedKeys.SingleOrDefault(key =>
            key.KeyId == keyId && key.AuthorityId == authorityId);

    private static bool VerifyEcdsaP256(
        FallbackRuleTrustedSigningKeyV3 trustedKey, byte[] message, string signatureBase64)
    {
        try
        {
            var publicKeyBytes = Convert.FromBase64String(trustedKey.PublicKeySubjectPublicKeyInfoBase64);
            var signatureBytes = Convert.FromBase64String(signatureBase64);
            if (signatureBytes.Length != 64) return false;
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(publicKeyBytes, out var bytesRead);
            if (bytesRead != publicKeyBytes.Length || key.KeySize != 256) return false;
            if (key.ExportParameters(false).Curve.Oid.Value != P256Oid) return false;
            return key.VerifyData(message, signatureBytes, HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException)
        {
            return false;
        }
    }

    private static bool FixedHexEquals(string left, string right)
    {
        if (!FallbackRuleCanonicalizerV3.IsSha256(left) || !FallbackRuleCanonicalizerV3.IsSha256(right)) return false;
        return CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(left), Convert.FromHexString(right));
    }

    private static FallbackRuleDualApprovalResultV3 Reject(
        FallbackRuleDualApprovalFailureV3 failure, string digest,
        long approvalSequence, long? revocationSequence = null) =>
        new(FallbackRuleDualApprovalStatusV3.Rejected, failure, digest,
            approvalSequence, revocationSequence);
}
