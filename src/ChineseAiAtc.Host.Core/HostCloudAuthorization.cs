namespace ChineseAiAtc.Host.Core;

/// <summary>Honest cloud-authorization states for the startup login gate.</summary>
public enum HostCloudAuthorizationStatus
{
    /// <summary>No authorization server is configured; never claim a paid entitlement.</summary>
    NotConfigured,
    Authorized,
    Denied,
    Unavailable
}

public sealed record HostCloudAuthorizationResult(
    HostCloudAuthorizationStatus Status,
    string Message)
{
    /// <summary>
    /// Only a configured server may block entry. While no server is wired,
    /// the local account login is the gate and the UI must say so plainly.
    /// </summary>
    public bool AllowsEntry => Status is HostCloudAuthorizationStatus.Authorized
        or HostCloudAuthorizationStatus.NotConfigured;
}

/// <summary>
/// Reserved seam for the future paid-entitlement server. Implementations
/// must fail closed on malformed/unknown server answers (Denied/Unavailable),
/// never invent an entitlement.
/// </summary>
public interface IHostCloudAuthorizationService
{
    bool IsConfigured { get; }

    Task<HostCloudAuthorizationResult> CheckAsync(
        string accountIdentifier,
        CancellationToken cancellationToken = default);
}

/// <summary>Current production state: no authorization server is connected.</summary>
public sealed class HostOfflineCloudAuthorizationService : IHostCloudAuthorizationService
{
    public bool IsConfigured => false;

    public Task<HostCloudAuthorizationResult> CheckAsync(
        string accountIdentifier,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new HostCloudAuthorizationResult(
            HostCloudAuthorizationStatus.NotConfigured,
            "云授权服务器未接通：当前仅校验本机账号，未校验付费授权。"));
}

/// <summary>Pure startup-gate decision, unit-tested without WPF.</summary>
public static class HostLoginGate
{
    public static bool MayEnterMainWindow(
        bool localSessionPresent,
        HostCloudAuthorizationResult authorization) =>
        localSessionPresent && authorization.AllowsEntry;

    /// <summary>Remembered/auto login is allowed only in Home policy.</summary>
    public static bool MayRememberLogin(HostSessionPolicy policy) =>
        policy == HostSessionPolicy.Home;
}
