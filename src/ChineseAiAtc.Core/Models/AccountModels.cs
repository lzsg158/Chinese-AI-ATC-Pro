namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Account identifier channel for R16.09. <see cref="Username"/> is the default
/// user-chosen name (no phone or email verification); phone and email are kept for
/// provider adapters that still support verified contact identifiers.
/// </summary>
public enum AccountChannel
{
    Phone,
    Email,
    Username
}

public enum AccountVerificationPurpose
{
    Register,
    Recover
}

public enum AccountOperationStatus
{
    Succeeded,
    VerificationRequired,
    AlreadyVerified,
    CodeCooldown,
    InvalidIdentifier,
    InvalidPassword,
    AccountExists,
    AccountNotFound,
    AccountNotVerified,
    InvalidCode,
    CodeExpired,
    TooManyCodeAttempts,
    InvalidCredentials,
    SessionInvalid,
    ServiceUnavailable,
    SignedOutLocally
}

/// <summary>
/// Minimal client-side account session. The session token is a secret and must stay in
/// protected storage; it is never written to plain settings files by this project.
/// </summary>
public sealed record AccountSession
{
    public string AccountId { get; init; } = string.Empty;
    public AccountChannel Channel { get; init; }
    public string Identifier { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string SessionToken { get; init; } = string.Empty;
    public DateTimeOffset IssuedAtUtc { get; init; }
    public DateTimeOffset ExpiresAtUtc { get; init; }
}

/// <summary>
/// Result of an account operation. <see cref="OfflineDebugCode"/> is only populated by
/// the offline reference service for local development; a real provider adapter must
/// never return a verification code to the client.
/// </summary>
public sealed record AccountResult
{
    public AccountOperationStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
    public AccountSession? Session { get; init; }
    public int? RetryAfterSeconds { get; init; }
    public int? RemainingAttempts { get; init; }
    public string? OfflineDebugCode { get; init; }
}
