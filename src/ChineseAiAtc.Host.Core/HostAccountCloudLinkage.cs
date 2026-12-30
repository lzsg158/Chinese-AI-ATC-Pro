using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Outcome of one automatic remembered-login restore attempt.</summary>
public sealed record HostAutoLoginResult
{
    public bool Attempted { get; init; }
    public bool Succeeded { get; init; }
    public string Message { get; init; } = string.Empty;
}

/// <summary>Outcome of one automatic flight-record backup attempt.</summary>
public sealed record HostAutoBackupResult
{
    public bool Attempted { get; init; }
    public bool Succeeded { get; init; }
    public string FlightId { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// PC-16 production linkage: one shared account client, cloud-continuity tracker and
/// cloud-backup workspace for the whole Host session, so the main window, account
/// window and backup window act on the same state instead of each creating its own
/// (previously the continuity tracker was never wired into production, remembered
/// login only pre-filled the form, and backup only ran from a manual button).
///
/// Fail-closed boundaries: the account service is the offline local account store,
/// there is no SMS provider, and the backup destination is an operator-selected
/// local or already-synced folder. This linkage therefore never reports a real
/// cloud account, SMS delivery or cloud sync as confirmed; cloud features are
/// reported degraded/unavailable with the reason, and local basic ATC is never
/// gated on any of it.
/// </summary>
public sealed class HostAccountCloudLinkage
{
    private readonly HashSet<string> _autoBackedUpFlights = new(StringComparer.Ordinal);
    private bool _autoLoginAttempted;

    public HostAccountCloudLinkage(
        string accountStorePath,
        string flightsDirectory,
        string dataDirectory,
        Func<DateTimeOffset>? utcNow = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountStorePath);
        Continuity = new CloudServiceContinuity(utcNow);
        Client = new AccountClient(
            new OfflineAccountService(accountStorePath: accountStorePath),
            continuity: Continuity);
        Backup = new HostCloudBackupWorkspace(flightsDirectory, dataDirectory, utcNow);
        RefreshContinuity();
    }

    public AccountClient Client { get; }
    public CloudServiceContinuity Continuity { get; }
    public HostCloudBackupWorkspace Backup { get; }

    /// <summary>
    /// Re-derives the honest cloud-feature states from what is actually configured:
    /// offline local account only, no SMS provider, backup folder only when the
    /// operator enabled it. Call after account/backup window use so a state the
    /// account client reported as plain "available" is corrected to the offline
    /// boundary instead of implying a real cloud service.
    /// </summary>
    public void RefreshContinuity()
    {
        Continuity.ReportDegraded(
            CloudDependentFeature.Account,
            CloudFailureKind.NotConfigured,
            Client.CurrentSession is null
                ? "仅本机离线账号可用，真实云账号未配置"
                : $"已登录本机离线账号 {Client.CurrentSession.Identifier}，真实云账号未配置");
        Continuity.ReportUnavailable(
            CloudDependentFeature.SmsVerification,
            CloudFailureKind.NotConfigured,
            "短信服务未配置，不发送验证码");
        if (Backup.Settings.Enabled && !string.IsNullOrWhiteSpace(Backup.Settings.BackupDirectory))
        {
            Continuity.ReportDegraded(
                CloudDependentFeature.CloudBackup,
                CloudFailureKind.NotConfigured,
                "备份写入操作员指定目录，未确认真实云同步");
        }
        else
        {
            Continuity.ReportUnavailable(
                CloudDependentFeature.CloudBackup,
                CloudFailureKind.NotConfigured,
                "云备份未启用");
        }
    }

    /// <summary>
    /// One automatic remembered-login restore per Host session. Wrong or stale
    /// credentials fail closed (stays logged out, no retry loop); a missing
    /// remembered login is not an error. Local ATC is unaffected either way.
    /// </summary>
    public async Task<HostAutoLoginResult> TryAutoLoginAsync(
        string? username,
        string? password,
        CancellationToken cancellationToken = default)
    {
        if (_autoLoginAttempted)
            return new HostAutoLoginResult { Message = "本次启动已尝试过自动登录，不重复尝试。" };
        if (Client.CurrentSession is not null)
            return new HostAutoLoginResult { Message = "已登录，无需自动恢复。" };
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return new HostAutoLoginResult { Message = "没有记住的登录信息，未自动登录；本地基础管制继续。" };

        _autoLoginAttempted = true;
        var result = await Client.LoginAsync(
            AccountChannel.Username, username, password, cancellationToken).ConfigureAwait(false);
        RefreshContinuity();
        return result.Status == AccountOperationStatus.Succeeded && Client.CurrentSession is not null
            ? new HostAutoLoginResult
            {
                Attempted = true,
                Succeeded = true,
                Message = $"已自动恢复本机离线账号登录：{Client.CurrentSession.Identifier}（真实云账号未配置）。"
            }
            : new HostAutoLoginResult
            {
                Attempted = true,
                Message = $"记住的登录未能恢复（{result.Status}），保持未登录；本地基础管制继续。"
            };
    }

    /// <summary>
    /// Automatic backup of one finished flight record. Skipped (no write) when the
    /// operator has not enabled backup or this flight was already auto-backed-up
    /// in this session. A backup failure is reported into the continuity tracker
    /// and returned, never thrown into the ATC path and never touches the local
    /// record.
    /// </summary>
    public async Task<HostAutoBackupResult> TryAutoBackupFlightAsync(
        string? flightId,
        CancellationToken cancellationToken = default)
    {
        var id = flightId?.Trim() ?? string.Empty;
        if (id.Length == 0)
            return new HostAutoBackupResult { Message = "没有航班 ID，未自动备份。" };
        if (!Backup.Settings.Enabled)
            return new HostAutoBackupResult
            {
                FlightId = id,
                Message = "云备份未启用，未自动备份；本地记录保留。"
            };
        if (_autoBackedUpFlights.Contains(id))
            return new HostAutoBackupResult
            {
                FlightId = id,
                Message = $"航班 {id} 本次已自动备份，不重复备份。"
            };

        var result = await Backup.BackupFlightAsync(id, cancellationToken).ConfigureAwait(false);
        if (result.Succeeded)
        {
            _autoBackedUpFlights.Add(id);
            RefreshContinuity();
            return new HostAutoBackupResult
            {
                Attempted = true,
                Succeeded = true,
                FlightId = id,
                Message = $"航班 {id} 已自动备份到指定目录（未确认真实云同步）；本地记录未改动。"
            };
        }

        Continuity.ReportUnavailable(
            CloudDependentFeature.CloudBackup,
            CloudFailureKind.ServiceFailure,
            $"航班 {id} 自动备份失败：{result.Message}");
        return new HostAutoBackupResult
        {
            Attempted = true,
            FlightId = id,
            Message = $"航班 {id} 自动备份失败：{result.Message} 本地记录保留，本地基础管制继续。"
        };
    }

    /// <summary>One-line honest status for the startup log; never claims cloud health.</summary>
    public string DescribeStatus()
    {
        var snapshot = Continuity.Snapshot();
        var account = Continuity.GetStatus(CloudDependentFeature.Account);
        var backup = Continuity.GetStatus(CloudDependentFeature.CloudBackup);
        return $"账号/云状态：{account.Explanation}；{backup.Explanation}；"
            + $"本地基础管制可用={snapshot.LocalBasicAtcAvailable}（不依赖云服务）。";
    }
}
