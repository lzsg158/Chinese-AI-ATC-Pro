using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Client-side account flow for R16.09. It validates identifier/password shape,
/// delegates verification, credential and session rules to <see cref="IAccountService"/>,
/// keeps only the minimal session in an <see cref="IAccountSessionVault"/>, clears
/// account-scoped local data when switching accounts or logging out, and keeps local
/// logout working when the account service is unreachable. It never gates local ATC.
/// </summary>
public sealed class AccountClient
{
    private readonly IAccountService _service;
    private readonly IAccountSessionVault _vault;
    private readonly AccountScopedDataStore _data;
    private readonly CloudServiceContinuity? _continuity;

    public AccountClient(
        IAccountService service,
        IAccountSessionVault? vault = null,
        AccountScopedDataStore? data = null,
        CloudServiceContinuity? continuity = null)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
        _vault = vault ?? new InMemoryAccountSessionVault();
        _data = data ?? new AccountScopedDataStore();
        _continuity = continuity;
        CurrentSession = _vault.Load();
    }

    public AccountSession? CurrentSession { get; private set; }

    public string? CurrentAccountId => CurrentSession?.AccountId;

    public async Task<AccountResult> RequestVerificationCodeAsync(
        AccountChannel channel,
        string identifier,
        AccountVerificationPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return InvalidIdentifier(channel);
        return await CallAsync(
            () => _service.RequestVerificationCodeAsync(channel, normalized, purpose, cancellationToken),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<AccountResult> RegisterAsync(
        AccountChannel channel,
        string identifier,
        string password,
        string? displayName = null,
        CancellationToken cancellationToken = default)
    {
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return InvalidIdentifier(channel);
        if (!AccountValidation.IsValidPassword(password))
            return InvalidPassword();
        var result = await CallAsync(
            () => _service.RegisterAsync(channel, normalized, password, displayName, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        if (result.Status == AccountOperationStatus.Succeeded && result.Session is not null)
            ApplySession(result.Session);
        return result;
    }

    public async Task<AccountResult> VerifyAsync(
        AccountChannel channel,
        string identifier,
        string code,
        CancellationToken cancellationToken = default)
    {
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return InvalidIdentifier(channel);
        var result = await CallAsync(
            () => _service.VerifyAsync(channel, normalized, code, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        if (result.Status == AccountOperationStatus.Succeeded && result.Session is not null)
            ApplySession(result.Session);
        return result;
    }

    public async Task<AccountResult> LoginAsync(
        AccountChannel channel,
        string identifier,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return InvalidIdentifier(channel);
        var result = await CallAsync(
            () => _service.LoginAsync(channel, normalized, password, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        if (result.Status == AccountOperationStatus.Succeeded && result.Session is not null)
            ApplySession(result.Session);
        return result;
    }

    public async Task<AccountResult> RecoverAsync(
        AccountChannel channel,
        string identifier,
        string code,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return InvalidIdentifier(channel);
        if (!AccountValidation.IsValidPassword(newPassword))
            return InvalidPassword();
        var result = await CallAsync(
            () => _service.RecoverAsync(channel, normalized, code, newPassword, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        if (result.Status == AccountOperationStatus.Succeeded &&
            CurrentSession is not null &&
            CurrentSession.Channel == channel &&
            string.Equals(CurrentSession.Identifier, normalized, StringComparison.Ordinal))
        {
            ClearLocalSession();
        }
        return result;
    }

    /// <summary>
    /// Logs out locally and asks the service to revoke the session. When the service is
    /// unreachable the local session and account-scoped data are still cleared and the
    /// result is <see cref="AccountOperationStatus.SignedOutLocally"/>.
    /// </summary>
    public async Task<AccountResult> LogoutAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentSession is null)
            return new AccountResult { Status = AccountOperationStatus.Succeeded, Message = "当前未登录。" };

        var session = CurrentSession;
        try
        {
            var result = await _service.LogoutAsync(session.SessionToken, cancellationToken).ConfigureAwait(false);
            ClearLocalSession();
            if (result.Status == AccountOperationStatus.Succeeded)
            {
                _continuity?.ReportAvailable(CloudDependentFeature.Account);
                return result;
            }
            return new AccountResult { Status = AccountOperationStatus.Succeeded, Message = "已退出本地登录，服务器会话已失效。" };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            ClearLocalSession();
            _continuity?.ReportUnavailable(
                CloudDependentFeature.Account,
                CloudFailureKind.NetworkFailure,
                "账号服务不可达；已退出本地登录，服务器会话撤销未确认，本地基础管制继续。");
            return new AccountResult
            {
                Status = AccountOperationStatus.SignedOutLocally,
                Message = "账号服务不可达，已退出本地登录；服务器会话撤销未能确认。本地基础管制不受影响。"
            };
        }
    }

    public async Task<AccountResult> ValidateSessionAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentSession is null)
            return new AccountResult { Status = AccountOperationStatus.SessionInvalid, Message = "当前未登录。" };

        var result = await CallAsync(
            () => _service.ValidateSessionAsync(CurrentSession.SessionToken, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        if (result.Status == AccountOperationStatus.SessionInvalid)
            ClearLocalSession();
        return result;
    }

    public string? GetAccountData(string key)
    {
        return CurrentSession is null ? null : _data.Get(CurrentSession.AccountId, key);
    }

    public bool SetAccountData(string key, string value)
    {
        if (CurrentSession is null)
            return false;
        _data.Set(CurrentSession.AccountId, key, value);
        return true;
    }

    private async Task<AccountResult> CallAsync(
        Func<Task<AccountResult>> operation,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await operation().ConfigureAwait(false);
            if (result.Status == AccountOperationStatus.ServiceUnavailable)
                ReportUnavailable();
            else
                _continuity?.ReportAvailable(CloudDependentFeature.Account);
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            ReportUnavailable();
            return new AccountResult
            {
                Status = AccountOperationStatus.ServiceUnavailable,
                Message = "云账号服务不可达；本地基础管制不受影响。"
            };
        }
    }

    private void ApplySession(AccountSession session)
    {
        if (CurrentSession is not null &&
            !string.Equals(CurrentSession.AccountId, session.AccountId, StringComparison.Ordinal))
        {
            _data.ClearAll();
        }
        CurrentSession = session;
        _vault.Save(session);
    }

    private void ClearLocalSession()
    {
        CurrentSession = null;
        _data.ClearAll();
        _vault.Clear();
    }

    private void ReportUnavailable() =>
        _continuity?.ReportUnavailable(
            CloudDependentFeature.Account,
            CloudFailureKind.NetworkFailure,
            "账号服务不可达；本地基础管制继续。");

    private static AccountResult InvalidIdentifier(AccountChannel channel) => new()
    {
        Status = AccountOperationStatus.InvalidIdentifier,
        Message = AccountValidation.InvalidIdentifierMessage(channel)
    };

    private static AccountResult InvalidPassword() => new()
    {
        Status = AccountOperationStatus.InvalidPassword,
        Message = $"密码长度必须为 {AccountValidation.MinimumPasswordLength}–{AccountValidation.MaximumPasswordLength} 个字符。"
    };
}
