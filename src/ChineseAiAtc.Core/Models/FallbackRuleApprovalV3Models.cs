using System.Collections.ObjectModel;

namespace ChineseAiAtc.Core.Models;

public enum FallbackRuleDualApprovalStatusV3
{
    Rejected,
    AwaitingLocalConfirmation,
    EligibleForCandidateQualification
}

public enum FallbackRuleDualApprovalFailureV3
{
    None,
    RuleNotApproved,
    RuleAlreadyRevoked,
    RuleApprovalMetadataMissing,
    RuleDigestInvalid,
    RuleDigestMismatch,
    SignatureDigestMismatch,
    SignatureMalformed,
    SignatureFuture,
    ApprovalSequenceRollback,
    TrustedKeyMissing,
    TrustedKeyRevoked,
    SigningAuthorityMismatch,
    SigningKeyNotValidAtSigningTime,
    OfficialSignatureInvalid,
    RevocationSnapshotMissing,
    RevocationSnapshotFuture,
    RevocationSnapshotExpired,
    RevocationSnapshotValidityTooLong,
    RevocationSequenceRollback,
    RevocationAuthorityMismatch,
    RevocationSignatureInvalid,
    OfficiallyRevoked,
    RuleNotYetValid,
    RuleExpired,
    LocalApprovalMissing,
    LocalApprovalDigestMismatch,
    LocalApprovalTimeInvalid,
    LocalApprovalVerifierUnavailable,
    LocalApprovalProofInvalid,
    LocalAdministratorNotAuthorized,
    LocalDeviceMismatch,
    LocallyDisabled
}

public enum LocalFallbackRuleApprovalVerificationStatusV3
{
    Valid,
    InvalidProof,
    AdministratorNotAuthorized,
    DeviceMismatch,
    LocallyDisabled
}

/// <summary>
/// An official public verification key. The containing trust store must be
/// pinned by the trusted application bootstrap; a caller-supplied key list is
/// not itself a trust anchor.
/// </summary>
public sealed class FallbackRuleTrustedSigningKeyV3
{
    public FallbackRuleTrustedSigningKeyV3(
        string keyId, string authorityId, string publicKeySubjectPublicKeyInfoBase64,
        DateTimeOffset validFromUtc, DateTimeOffset validUntilUtc, bool isRevoked = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(authorityId);
        ArgumentException.ThrowIfNullOrWhiteSpace(publicKeySubjectPublicKeyInfoBase64);
        if (validFromUtc == default || validFromUtc.Offset != TimeSpan.Zero
            || validUntilUtc == default || validUntilUtc.Offset != TimeSpan.Zero
            || validUntilUtc <= validFromUtc)
            throw new ArgumentException("Signing-key validity must be a non-empty UTC interval.");
        try { _ = Convert.FromBase64String(publicKeySubjectPublicKeyInfoBase64); }
        catch (FormatException ex) { throw new ArgumentException("Public key must be base64 SubjectPublicKeyInfo.", nameof(publicKeySubjectPublicKeyInfoBase64), ex); }

        KeyId = keyId;
        AuthorityId = authorityId;
        PublicKeySubjectPublicKeyInfoBase64 = publicKeySubjectPublicKeyInfoBase64;
        ValidFromUtc = validFromUtc;
        ValidUntilUtc = validUntilUtc;
        IsRevoked = isRevoked;
    }

    public string KeyId { get; }
    public string AuthorityId { get; }
    public string PublicKeySubjectPublicKeyInfoBase64 { get; }
    public DateTimeOffset ValidFromUtc { get; }
    public DateTimeOffset ValidUntilUtc { get; }
    public bool IsRevoked { get; }
}

public sealed class FallbackRuleTrustStoreV3
{
    public FallbackRuleTrustStoreV3(IEnumerable<FallbackRuleTrustedSigningKeyV3> trustedKeys)
    {
        ArgumentNullException.ThrowIfNull(trustedKeys);
        var keys = trustedKeys.ToArray();
        if (keys.Any(key => key is null))
            throw new ArgumentException("Trust-store keys cannot contain null entries.", nameof(trustedKeys));
        if (keys.GroupBy(key => key.KeyId, StringComparer.Ordinal).Any(group => group.Count() != 1))
            throw new ArgumentException("Signing key IDs must be unique.", nameof(trustedKeys));
        TrustedKeys = Array.AsReadOnly(keys);
    }

    public IReadOnlyList<FallbackRuleTrustedSigningKeyV3> TrustedKeys { get; }
}

/// <summary>
/// Official ECDSA P-256 / SHA-256 / IEEE-P1363 signature over the canonical
/// fallback-rule digest and its approval metadata.
/// </summary>
public sealed class OfficialFallbackRuleSignatureV3
{
    public OfficialFallbackRuleSignatureV3(
        string authorityId, string keyId, string payloadDigestSha256,
        DateTimeOffset signedAtUtc, long approvalSequence, string signatureBase64)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authorityId);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        if (!FallbackRuleCanonicalizerV3.IsSha256(payloadDigestSha256))
            throw new ArgumentException("Payload digest must be a 64-character SHA-256 hex value.", nameof(payloadDigestSha256));
        if (signedAtUtc == default || signedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Signature time must be UTC.", nameof(signedAtUtc));
        if (approvalSequence <= 0) throw new ArgumentOutOfRangeException(nameof(approvalSequence));
        ArgumentException.ThrowIfNullOrWhiteSpace(signatureBase64);
        try { _ = Convert.FromBase64String(signatureBase64); }
        catch (FormatException ex) { throw new ArgumentException("Signature must be base64.", nameof(signatureBase64), ex); }

        AuthorityId = authorityId;
        KeyId = keyId;
        PayloadDigestSha256 = payloadDigestSha256.ToUpperInvariant();
        SignedAtUtc = signedAtUtc;
        ApprovalSequence = approvalSequence;
        SignatureBase64 = signatureBase64;
    }

    public string AuthorityId { get; }
    public string KeyId { get; }
    public string PayloadDigestSha256 { get; }
    public DateTimeOffset SignedAtUtc { get; }
    public long ApprovalSequence { get; }
    public string SignatureBase64 { get; }
}

public sealed class SignedFallbackRulePackageV3
{
    public SignedFallbackRulePackageV3(
        FallbackHandoffRuleV2 rule, OfficialFallbackRuleSignatureV3 officialSignature)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(officialSignature);
        Rule = rule;
        OfficialSignature = officialSignature;
    }

    public FallbackHandoffRuleV2 Rule { get; }
    public OfficialFallbackRuleSignatureV3 OfficialSignature { get; }
}

public sealed class OfficialFallbackRevocationEntryV3
{
    public OfficialFallbackRevocationEntryV3(
        string ruleId, string ruleVersion, string payloadDigestSha256,
        string revocationRecordId, DateTimeOffset revokedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleVersion);
        if (!FallbackRuleCanonicalizerV3.IsSha256(payloadDigestSha256))
            throw new ArgumentException("Payload digest must be a SHA-256 hex value.", nameof(payloadDigestSha256));
        ArgumentException.ThrowIfNullOrWhiteSpace(revocationRecordId);
        if (revokedAtUtc == default || revokedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Revocation time must be UTC.", nameof(revokedAtUtc));
        RuleId = ruleId;
        RuleVersion = ruleVersion;
        PayloadDigestSha256 = payloadDigestSha256.ToUpperInvariant();
        RevocationRecordId = revocationRecordId;
        RevokedAtUtc = revokedAtUtc;
    }

    public string RuleId { get; }
    public string RuleVersion { get; }
    public string PayloadDigestSha256 { get; }
    public string RevocationRecordId { get; }
    public DateTimeOffset RevokedAtUtc { get; }
}

public sealed class OfficialFallbackRevocationSnapshotV3
{
    public OfficialFallbackRevocationSnapshotV3(
        string authorityId, string keyId, long sequence,
        DateTimeOffset issuedAtUtc, DateTimeOffset validUntilUtc,
        IEnumerable<OfficialFallbackRevocationEntryV3> entries, string signatureBase64)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authorityId);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        if (sequence < 0) throw new ArgumentOutOfRangeException(nameof(sequence));
        if (issuedAtUtc == default || issuedAtUtc.Offset != TimeSpan.Zero
            || validUntilUtc == default || validUntilUtc.Offset != TimeSpan.Zero
            || validUntilUtc <= issuedAtUtc)
            throw new ArgumentException("Revocation snapshot must have a non-empty UTC validity interval.");
        ArgumentNullException.ThrowIfNull(entries);
        var values = entries.ToArray();
        if (values.Any(entry => entry is null))
            throw new ArgumentException("Revocation entries cannot contain null values.", nameof(entries));
        var ordered = values.OrderBy(entry => entry.RuleId, StringComparer.Ordinal)
            .ThenBy(entry => entry.RuleVersion, StringComparer.Ordinal)
            .ThenBy(entry => entry.PayloadDigestSha256, StringComparer.Ordinal).ToArray();
        if (ordered.Select(entry => (entry.RuleId, entry.RuleVersion, entry.PayloadDigestSha256))
            .Distinct().Count() != ordered.Length)
            throw new ArgumentException("Revocation entries must be unique.", nameof(entries));
        ArgumentException.ThrowIfNullOrWhiteSpace(signatureBase64);
        try { _ = Convert.FromBase64String(signatureBase64); }
        catch (FormatException ex) { throw new ArgumentException("Revocation signature must be base64.", nameof(signatureBase64), ex); }

        AuthorityId = authorityId;
        KeyId = keyId;
        Sequence = sequence;
        IssuedAtUtc = issuedAtUtc;
        ValidUntilUtc = validUntilUtc;
        Entries = Array.AsReadOnly(ordered);
        SignatureBase64 = signatureBase64;
    }

    public string AuthorityId { get; }
    public string KeyId { get; }
    public long Sequence { get; }
    public DateTimeOffset IssuedAtUtc { get; }
    public DateTimeOffset ValidUntilUtc { get; }
    public IReadOnlyList<OfficialFallbackRevocationEntryV3> Entries { get; }
    public string SignatureBase64 { get; }
}

public sealed class LocalFallbackRuleActivationApprovalV3
{
    public LocalFallbackRuleActivationApprovalV3(
        string approvalRecordId, string ruleDigestSha256, string administratorPrincipalId,
        string deviceId, DateTimeOffset approvedAtUtc, string protectedProofBase64)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(approvalRecordId);
        if (!FallbackRuleCanonicalizerV3.IsSha256(ruleDigestSha256))
            throw new ArgumentException("Rule digest must be a SHA-256 hex value.", nameof(ruleDigestSha256));
        ArgumentException.ThrowIfNullOrWhiteSpace(administratorPrincipalId);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        if (approvedAtUtc == default || approvedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Local approval time must be UTC.", nameof(approvedAtUtc));
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedProofBase64);
        try { _ = Convert.FromBase64String(protectedProofBase64); }
        catch (FormatException ex) { throw new ArgumentException("Protected local proof must be base64.", nameof(protectedProofBase64), ex); }

        ApprovalRecordId = approvalRecordId;
        RuleDigestSha256 = ruleDigestSha256.ToUpperInvariant();
        AdministratorPrincipalId = administratorPrincipalId;
        DeviceId = deviceId;
        ApprovedAtUtc = approvedAtUtc;
        ProtectedProofBase64 = protectedProofBase64;
    }

    public string ApprovalRecordId { get; }
    public string RuleDigestSha256 { get; }
    public string AdministratorPrincipalId { get; }
    public string DeviceId { get; }
    public DateTimeOffset ApprovedAtUtc { get; }
    public string ProtectedProofBase64 { get; }
}

/// <summary>
/// Host boundary: must verify a device-bound, OS-protected local administrator
/// proof and consult the local disable store. Core deliberately has no
/// "bool isAdmin" shortcut or permissive default implementation.
/// </summary>
public interface ILocalFallbackRuleApprovalVerifierV3
{
    LocalFallbackRuleApprovalVerificationStatusV3 Verify(
        LocalFallbackRuleActivationApprovalV3 approval,
        string expectedRuleDigestSha256,
        DateTimeOffset nowUtc);
}

public sealed record FallbackRuleDualApprovalResultV3(
    FallbackRuleDualApprovalStatusV3 Status,
    FallbackRuleDualApprovalFailureV3 Failure,
    string? RuleDigestSha256,
    long? OfficialApprovalSequence,
    long? RevocationSequence)
{
    public bool MayEnterCandidateQualification =>
        Status == FallbackRuleDualApprovalStatusV3.EligibleForCandidateQualification;
    public bool MayActivateRuntime => false;
    public bool MayCreateHandoffRequest => false;
    public bool MayWriteRadio => false;
    public bool MayChangeActivePosition => false;
}
