using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Local SimBrief public-endpoint authorization management: explicit grant, bounded
/// validity, binding to the current username, expiry and revocation. Only a salted
/// hash reference is stored; no password, OAuth token or plaintext username is kept.
/// Public username retrieval is not account-ownership proof and remains an operator
/// authorization, not an authenticated SimBrief session.
/// </summary>
public sealed class HostSimBriefAuthorizationWorkspace
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "simbrief-authorization.json";
    public const int CurrentSchemaVersion = 1;
    public static readonly TimeSpan MaximumValidity = TimeSpan.FromDays(365);
    private const long MaxFileBytes = 16 * 1024;
    private const int MaxUsernameLength = 128;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    private StoredAuthorization? _stored;
    private bool _loaded;

    public HostSimBriefAuthorizationWorkspace(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("SimBrief 授权文件路径不能为空。", nameof(filePath));

        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public string LoadStatus { get; private set; } = "尚未读取 SimBrief 授权。";

    public bool HadLoadWarning { get; private set; }

    public DateTimeOffset? ExpiresAtUtc => _stored?.ExpiresAtUtc;

    public DateTimeOffset? GrantedAtUtc => _stored?.GrantedAtUtc;

    public DateTimeOffset? RevokedAtUtc => _stored?.RevokedAtUtc;

    public static string DefaultFilePath
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("无法确定当前用户的本地应用数据目录。");

            return Path.Combine(root, ApplicationDirectoryName, FileName);
        }
    }

    public static string BuildCredentialReference(string? username) =>
        SimBriefAuthorizationReference.TryBuild(username)
        ?? throw new ArgumentException("SimBrief 用户名需为 1–128 个非控制字符。", nameof(username));

    public void Load()
    {
        _stored = null;
        HadLoadWarning = false;
        _loaded = true;
        try
        {
            if (!File.Exists(FilePath))
            {
                LoadStatus = "未发现 SimBrief 授权记录。";
                return;
            }

            var length = new FileInfo(FilePath).Length;
            if (length > MaxFileBytes)
            {
                HadLoadWarning = true;
                LoadStatus = $"SimBrief 授权文件超过 {MaxFileBytes / 1024} KiB，未加载。";
                return;
            }

            var json = File.ReadAllText(FilePath);
            var file = JsonSerializer.Deserialize<AuthorizationFile>(json, SerializerOptions);
            if (file is null || file.Version != CurrentSchemaVersion
                || !SimBriefAuthorizationReference.IsValidReference(file.CredentialReferenceId)
                || file.GrantedAtUtc.Offset != TimeSpan.Zero
                || file.ExpiresAtUtc.Offset != TimeSpan.Zero
                || file.ExpiresAtUtc <= file.GrantedAtUtc
                || file.ExpiresAtUtc - file.GrantedAtUtc > MaximumValidity
                || file.RevokedAtUtc is { } rejected
                   && (rejected.Offset != TimeSpan.Zero || rejected < file.GrantedAtUtc))
            {
                HadLoadWarning = true;
                LoadStatus = "SimBrief 授权记录无效或版本不受支持，未加载。";
                return;
            }

            _stored = new StoredAuthorization(file.CredentialReferenceId!, file.GrantedAtUtc,
                file.ExpiresAtUtc, file.RevokedAtUtc);
            LoadStatus = "已读取本机 SimBrief 授权记录；不代表账号所有权认证。";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or NotSupportedException or SecurityException)
        {
            _stored = null;
            HadLoadWarning = true;
            LoadStatus = $"读取 SimBrief 授权记录失败，未加载：{error.Message}";
        }
    }

    /// <summary>Returns the current authorization state for a username at the evaluation time.</summary>
    public SimBriefAuthorization GetAuthorizationFor(string? username, DateTimeOffset evaluationTimeUtc)
    {
        if (!_loaded) Load();
        if (NormalizeUsername(username) is not { } normalized || _stored is null)
            return new SimBriefAuthorization { State = SimBriefAuthorizationState.NotAuthorized };

        if (!string.Equals(_stored.CredentialReferenceId,
                BuildCredentialReference(normalized), StringComparison.Ordinal))
            return new SimBriefAuthorization { State = SimBriefAuthorizationState.NotAuthorized };

        if (_stored.RevokedAtUtc is not null)
            return new SimBriefAuthorization
            {
                State = SimBriefAuthorizationState.Revoked,
                CredentialReferenceId = _stored.CredentialReferenceId,
                ExpiresAtUtc = _stored.ExpiresAtUtc
            };
        if (_stored.ExpiresAtUtc <= evaluationTimeUtc)
            return new SimBriefAuthorization
            {
                State = SimBriefAuthorizationState.Expired,
                CredentialReferenceId = _stored.CredentialReferenceId,
                ExpiresAtUtc = _stored.ExpiresAtUtc
            };
        return new SimBriefAuthorization
        {
            State = SimBriefAuthorizationState.Authorized,
            CredentialReferenceId = _stored.CredentialReferenceId,
            ExpiresAtUtc = _stored.ExpiresAtUtc
        };
    }

    /// <summary>Explicit operator grant. It binds to the normalized username without storing it.</summary>
    public void Grant(string? username, DateTimeOffset grantedAtUtc, TimeSpan validity)
    {
        if (!_loaded) Load();
        var normalized = NormalizeUsername(username)
            ?? throw new ArgumentException("SimBrief 用户名需为 1–128 个非控制字符。", nameof(username));
        if (validity <= TimeSpan.Zero || validity > MaximumValidity)
            throw new ArgumentOutOfRangeException(nameof(validity),
                $"SimBrief 授权有效期需在 0 到 {MaximumValidity.TotalDays:0} 天之间。");

        var granted = grantedAtUtc.ToUniversalTime();
        var expires = granted + validity;
        var stored = new StoredAuthorization(BuildCredentialReference(normalized), granted, expires, null);
        var previous = _stored;
        _stored = stored;
        try
        {
            Persist();
        }
        catch
        {
            _stored = previous;
            throw;
        }

        HadLoadWarning = false;
        LoadStatus = $"已授权当前 SimBrief 用户名至 {expires:yyyy-MM-dd HH:mm} UTC；仍未验证账号所有权。";
    }

    /// <summary>Revokes the current local grant; the revoked record remains until a new grant or clear.</summary>
    public bool Revoke(DateTimeOffset revokedAtUtc)
    {
        if (!_loaded) Load();
        if (_stored is null) return false;
        var revoked = revokedAtUtc.ToUniversalTime();
        if (revoked < _stored.GrantedAtUtc)
            throw new ArgumentOutOfRangeException(nameof(revokedAtUtc),
                "撤销时间不能早于授权时间。");
        var updated = _stored with { RevokedAtUtc = revoked };
        var previous = _stored;
        _stored = updated;
        try
        {
            Persist();
        }
        catch
        {
            _stored = previous;
            throw;
        }

        HadLoadWarning = false;
        LoadStatus = "已撤销 SimBrief 授权；新的读取需要重新授权。";
        return true;
    }

    public void Clear()
    {
        _stored = null;
        _loaded = true;
        if (File.Exists(FilePath)) File.Delete(FilePath);
        HadLoadWarning = false;
        LoadStatus = "已清除本机 SimBrief 授权记录。";
    }

    private void Persist()
    {
        if (_stored is null) return;
        var directory = Path.GetDirectoryName(FilePath)
            ?? throw new InvalidOperationException("SimBrief 授权文件缺少目录。");
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new AuthorizationFile
                {
                    Version = CurrentSchemaVersion,
                    CredentialReferenceId = _stored.CredentialReferenceId,
                    GrantedAtUtc = _stored.GrantedAtUtc,
                    ExpiresAtUtc = _stored.ExpiresAtUtc,
                    RevokedAtUtc = _stored.RevokedAtUtc
                }, SerializerOptions);
            }
            File.Move(temp, FilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    private static string? NormalizeUsername(string? username)
    {
        var trimmed = username?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxUsernameLength
            || trimmed.Any(char.IsControl))
            return null;
        return trimmed;
    }

    private sealed record StoredAuthorization(
        string CredentialReferenceId,
        DateTimeOffset GrantedAtUtc,
        DateTimeOffset ExpiresAtUtc,
        DateTimeOffset? RevokedAtUtc);

    private sealed class AuthorizationFile
    {
        public int Version { get; set; }
        public string? CredentialReferenceId { get; set; }
        public DateTimeOffset GrantedAtUtc { get; set; }
        public DateTimeOffset ExpiresAtUtc { get; set; }
        public DateTimeOffset? RevokedAtUtc { get; set; }
    }
}
