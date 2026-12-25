using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Account service contract for R16.09. A production implementation is a provider
/// adapter that talks to the chosen domestic cloud; <see cref="OfflineAccountService"/>
/// is a deterministic local reference used for offline development and tests. The
/// interface carries no SMS/email transport details, so provider differences stay
/// behind the adapter.
/// </summary>
public interface IAccountService
{
    Task<AccountResult> RequestVerificationCodeAsync(
        AccountChannel channel,
        string identifier,
        AccountVerificationPurpose purpose,
        CancellationToken cancellationToken = default);

    Task<AccountResult> RegisterAsync(
        AccountChannel channel,
        string identifier,
        string password,
        string? displayName = null,
        CancellationToken cancellationToken = default);

    Task<AccountResult> VerifyAsync(
        AccountChannel channel,
        string identifier,
        string code,
        CancellationToken cancellationToken = default);

    Task<AccountResult> LoginAsync(
        AccountChannel channel,
        string identifier,
        string password,
        CancellationToken cancellationToken = default);

    Task<AccountResult> RecoverAsync(
        AccountChannel channel,
        string identifier,
        string code,
        string newPassword,
        CancellationToken cancellationToken = default);

    Task<AccountResult> LogoutAsync(
        string sessionToken,
        CancellationToken cancellationToken = default);

    Task<AccountResult> ValidateSessionAsync(
        string sessionToken,
        CancellationToken cancellationToken = default);
}
