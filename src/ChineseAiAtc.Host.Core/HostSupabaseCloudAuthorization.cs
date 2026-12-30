using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Credential-aware cloud authorization: email/password sign-in against the
/// cloud provider, then a paid-entitlement check. Implementations must fail
/// closed: network errors, malformed answers and unknown entitlements never
/// allow entry.
/// </summary>
public interface IHostCloudCredentialAuthorizationService : IHostCloudAuthorizationService
{
    Task<HostCloudAuthorizationResult> AuthenticateAsync(
        string email,
        string password,
        bool register,
        CancellationToken cancellationToken = default);

    Task<HostCloudAuthorizationResult> RequestPasswordResetAsync(
        string email,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Supabase (GoTrue + PostgREST) implementation. The anon key is a public
/// client key: row-level security on the server is what protects data, so
/// embedding it in the client is the documented Supabase model. The
/// service_role key must never ship in the client.
/// Entitlement lives in public.profiles.entitlement ('free' | 'pro' |
/// 'lifetime') with optional entitlement_expires_at; only paid, unexpired
/// rows authorize entry. See docs/SUPABASE_CLOUD_AUTHORIZATION.md for the
/// schema/RLS SQL that must be run once in the Supabase SQL editor.
/// </summary>
public sealed class HostSupabaseCloudAuthorizationService
    : IHostCloudCredentialAuthorizationService
{
    public const string DefaultProjectUrl = "https://fuyfwrzkbjgqgliurhzk.supabase.co";

    // Public anon key for the project above (role=anon). Safe to embed;
    // RLS policies decide what it may read. Never replace with service_role.
    public const string DefaultAnonKey =
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6ImZ1eWZ3cnprYmpncWdsaXVyaHprIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTg2MjUyMDQsImV4cCI6MjExNDIwMTIwNH0.1s_04rvwZzZSFN47pweGYCYIQ_8if9YA0G2pysW19Kk";

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

    private readonly Uri _baseUri;
    private readonly string _anonKey;
    private readonly HttpClient _http;
    private readonly Func<DateTimeOffset> _utcNow;
    private string? _accessToken;
    private string? _userId;
    private string? _email;

    public HostSupabaseCloudAuthorizationService(
        string projectUrl = DefaultProjectUrl,
        string anonKey = DefaultAnonKey,
        HttpMessageHandler? handler = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        if (!Uri.TryCreate(projectUrl, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Supabase project URL must be absolute HTTPS.", nameof(projectUrl));
        if (string.IsNullOrWhiteSpace(anonKey))
            throw new ArgumentException("Supabase anon key is required.", nameof(anonKey));
        _baseUri = new Uri(uri.GetLeftPart(UriPartial.Authority) + "/");
        _anonKey = anonKey.Trim();
        _http = handler is null
            ? new HttpClient { Timeout = RequestTimeout }
            : new HttpClient(handler, disposeHandler: false) { Timeout = RequestTimeout };
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public bool IsConfigured => true;

    /// <summary>Production authorization always fails closed. A missing
    /// override uses the built-in project; an invalid or disabled override
    /// cannot downgrade a paid product to an offline-account gate.</summary>
    public static IHostCloudAuthorizationService CreateDefault(
        Func<string, string?>? readEnvironment = null)
    {
        var read = readEnvironment ?? Environment.GetEnvironmentVariable;
        var url = read("CHINESE_AI_ATC_SUPABASE_URL");
        var key = read("CHINESE_AI_ATC_SUPABASE_ANON_KEY");
        if (string.Equals(url?.Trim(), "none", StringComparison.OrdinalIgnoreCase))
            return new UnavailableAuthorization();
        try
        {
            return new HostSupabaseCloudAuthorizationService(
                string.IsNullOrWhiteSpace(url) ? DefaultProjectUrl : url.Trim(),
                string.IsNullOrWhiteSpace(key) ? DefaultAnonKey : key.Trim());
        }
        catch (ArgumentException)
        {
            return new UnavailableAuthorization();
        }
    }

    // Implement credential-aware mode so neither login nor password recovery
    // accidentally falls back to the local account provider on a config error.
    private sealed class UnavailableAuthorization : IHostCloudCredentialAuthorizationService
    {
        public bool IsConfigured => true;
        private static Task<HostCloudAuthorizationResult> Reject() =>
            Task.FromResult(new HostCloudAuthorizationResult(HostCloudAuthorizationStatus.Unavailable,
                "云授权配置无效，无法校验付费权限；请修复授权服务配置后重试。"));
        public Task<HostCloudAuthorizationResult> CheckAsync(string accountIdentifier,
            CancellationToken cancellationToken = default) => Reject();
        public Task<HostCloudAuthorizationResult> AuthenticateAsync(string email, string password,
            bool register, CancellationToken cancellationToken = default) => Reject();
        public Task<HostCloudAuthorizationResult> RequestPasswordResetAsync(string email,
            CancellationToken cancellationToken = default) => Reject();
    }

    public async Task<HostCloudAuthorizationResult> AuthenticateAsync(
        string email,
        string password,
        bool register,
        CancellationToken cancellationToken = default)
    {
        email = (email ?? string.Empty).Trim();
        if (!IsPlausibleEmail(email))
            return Denied("云账号需使用邮箱地址登录。");
        if (string.IsNullOrEmpty(password))
            return Denied("请输入密码。");
        if (register && password.Length < 8)
            return Denied("注册密码至少 8 位。");

        _accessToken = null;
        _userId = null;
        _email = null;
        try
        {
            var path = register ? "auth/v1/signup" : "auth/v1/token?grant_type=password";
            using var response = await PostJsonAsync(path,
                new { email, password }, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return Denied(MapAuthError(response.StatusCode, body, register));
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var token = GetString(root, "access_token");
            var user = root.TryGetProperty("user", out var userElement)
                ? userElement
                : root;
            var userId = GetString(user, "id");
            if (string.IsNullOrWhiteSpace(token))
            {
                // Signup with email confirmation enabled returns the user
                // without a session. Not an error, but no entry yet.
                return register && Guid.TryParse(userId, out _)
                    ? Denied("注册成功，请先到邮箱点击确认链接，再回来登录。")
                    : Unavailable("云授权服务器返回了无法识别的登录结果。");
            }
            if (!Guid.TryParse(userId, out _))
                return Unavailable("云授权服务器返回了无法识别的用户标识。");
            _accessToken = token;
            _userId = userId;
            _email = email;
            return await CheckEntitlementAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (IsTransportFailure(error, cancellationToken))
        {
            return Unavailable("无法连接云授权服务器，请检查网络后重试。");
        }
        catch (JsonException)
        {
            return Unavailable("云授权服务器返回了无法识别的数据。");
        }
    }

    /// <summary>
    /// Entitlement re-check for an already authenticated cloud session.
    /// Without one this fails closed; it never invents an entitlement from
    /// the local account identifier alone.
    /// </summary>
    public async Task<HostCloudAuthorizationResult> CheckAsync(
        string accountIdentifier,
        CancellationToken cancellationToken = default)
    {
        if (_accessToken is null || _userId is null)
            return Unavailable("尚未完成云账号登录，无法校验付费授权。");
        try
        {
            return await CheckEntitlementAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (IsTransportFailure(error, cancellationToken))
        {
            return Unavailable("无法连接云授权服务器，请检查网络后重试。");
        }
        catch (JsonException)
        {
            return Unavailable("云授权服务器返回了无法识别的数据。");
        }
    }

    public async Task<HostCloudAuthorizationResult> RequestPasswordResetAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        email = (email ?? string.Empty).Trim();
        if (!IsPlausibleEmail(email))
            return Denied("请输入注册邮箱。");
        try
        {
            using var response = await PostJsonAsync("auth/v1/recover",
                new { email }, cancellationToken).ConfigureAwait(false);
            // GoTrue answers 200 whether or not the mailbox exists.
            return response.IsSuccessStatusCode
                ? new HostCloudAuthorizationResult(HostCloudAuthorizationStatus.Denied,
                    "重置邮件已发送（若该邮箱已注册），请按邮件链接设置新密码后登录。")
                : Unavailable("重置邮件发送失败，请稍后重试。");
        }
        catch (Exception error) when (IsTransportFailure(error, cancellationToken))
        {
            return Unavailable("无法连接云授权服务器，请检查网络后重试。");
        }
    }

    private async Task<HostCloudAuthorizationResult> CheckEntitlementAsync(
        CancellationToken cancellationToken)
    {
        var path = "rest/v1/profiles?select=entitlement,entitlement_expires_at"
            + $"&id=eq.{Uri.EscapeDataString(_userId!)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_baseUri, path));
        request.Headers.TryAddWithoutValidation("apikey", _anonKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await _http.SendAsync(request, cancellationToken)
            .ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            return Unavailable("付费授权校验失败（服务器未返回授权记录），请稍后重试。");
        using var document = JsonDocument.Parse(body);
        if (document.RootElement.ValueKind != JsonValueKind.Array
            || document.RootElement.GetArrayLength() != 1)
            return Denied("该云账号尚未开通付费授权。");
        var profile = document.RootElement[0];
        var entitlement = GetString(profile, "entitlement")?.Trim().ToLowerInvariant();
        if (entitlement is not ("pro" or "lifetime"))
            return Denied("该云账号尚未开通付费授权。");
        if (profile.TryGetProperty("entitlement_expires_at", out var expires)
            && expires.ValueKind == JsonValueKind.String)
        {
            if (!DateTimeOffset.TryParse(expires.GetString(), out var expiresAt))
                return Unavailable("付费授权到期时间无法识别，已拒绝进入。");
            if (expiresAt <= _utcNow())
                return Denied("付费授权已到期，请续费后再登录。");
        }
        return new HostCloudAuthorizationResult(
            HostCloudAuthorizationStatus.Authorized,
            entitlement == "lifetime" ? "云授权通过（终身版）。" : "云授权通过（专业版）。");
    }

    private async Task<HttpResponseMessage> PostJsonAsync(
        string path, object payload, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_baseUri, path));
        request.Headers.TryAddWithoutValidation("apikey", _anonKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _anonKey);
        request.Content = new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        return await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static string MapAuthError(HttpStatusCode status, string body, bool register)
    {
        var serverMessage = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(body);
            serverMessage = GetString(document.RootElement, "msg")
                ?? GetString(document.RootElement, "message")
                ?? GetString(document.RootElement, "error_description")
                ?? string.Empty;
        }
        catch (JsonException)
        {
            // fall through to status-based message
        }
        if (serverMessage.Contains("already registered", StringComparison.OrdinalIgnoreCase)
            || serverMessage.Contains("already been registered", StringComparison.OrdinalIgnoreCase))
            return "该邮箱已注册，请直接登录。";
        if (serverMessage.Contains("Email not confirmed", StringComparison.OrdinalIgnoreCase))
            return "邮箱尚未确认，请先到邮箱点击确认链接。";
        if (status is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized
            or HttpStatusCode.UnprocessableEntity)
            return register ? "注册失败：邮箱或密码不符合要求。" : "邮箱或密码不正确。";
        if ((int)status == 429)
            return "操作过于频繁，请稍后再试。";
        return "云账号服务暂时不可用，请稍后重试。";
    }

    private static bool IsPlausibleEmail(string email)
    {
        if (email.Length is < 3 or > 254) return false;
        var at = email.IndexOf('@');
        return at > 0 && at == email.LastIndexOf('@')
            && email.IndexOf('.', at) > at + 1
            && !email.Any(char.IsWhiteSpace);
    }

    private static bool IsTransportFailure(Exception error, CancellationToken cancellationToken) =>
        error is HttpRequestException or TaskCanceledException
        && !cancellationToken.IsCancellationRequested;

    private static string? GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static HostCloudAuthorizationResult Denied(string message) =>
        new(HostCloudAuthorizationStatus.Denied, message);

    private static HostCloudAuthorizationResult Unavailable(string message) =>
        new(HostCloudAuthorizationStatus.Unavailable, message);
}

/// <summary>
/// Bridges a cloud-authorized email account to the existing local account
/// session the rest of the Host uses (backup workspace, continuity). The
/// local identifier is a deterministic hash of the email because local
/// usernames are capped at 32 chars. Call ONLY after cloud authorization
/// succeeded: the cloud-verified password is then mirrored locally, and a
/// stale local password (changed via cloud reset) is re-synced.
/// </summary>
public static class HostCloudLocalAccountMirror
{
    public static string DeriveLocalUsername(string email)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant()));
        return "cloud-" + Convert.ToHexString(hash)[..24].ToLowerInvariant();
    }

    public static async Task<bool> EnsureLocalSessionAsync(
        AccountClient client,
        string email,
        string password,
        string? displayName = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return false;

        var username = DeriveLocalUsername(email);
        // Cloud providers may accept passwords outside the local reference-store
        // length policy. Use a separate, policy-compatible local credential in
        // that case; never reject an otherwise authorized cloud login solely
        // because the two password policies differ.
        var localPassword = AccountValidation.IsValidPassword(password)
            ? password
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                "ChineseAiAtcPro/local-mirror/v1\0" + password)));

        if (MatchesLocalSession()
            && (await client.ValidateSessionAsync(cancellationToken).ConfigureAwait(false))
                .Status == AccountOperationStatus.Succeeded)
            return true;

        var login = await client.LoginAsync(
            AccountChannel.Username, username, localPassword, cancellationToken).ConfigureAwait(false);
        if (login.Status == AccountOperationStatus.Succeeded)
            return await VerifyCurrentSessionAsync().ConfigureAwait(false);

        // OfflineAccountService intentionally uses InvalidCredentials both for
        // nonexistent accounts and for incorrect passwords. Do not change that
        // privacy boundary. Cloud authorization has already succeeded, so try
        // creating the local mirror before falling back to password recovery.
        if (login.Status is not (AccountOperationStatus.InvalidCredentials
            or AccountOperationStatus.AccountNotFound))
            return false;

        var register = await client.RegisterAsync(
            AccountChannel.Username, username, localPassword,
            string.IsNullOrWhiteSpace(displayName) ? email.Trim() : displayName.Trim(),
            cancellationToken).ConfigureAwait(false);
        if (register.Status == AccountOperationStatus.Succeeded)
            return await VerifyCurrentSessionAsync().ConfigureAwait(false);

        // Only an existing account may be recovered, never a missing account
        // or a failed store write. This retains the existing account ID/data.
        if (register.Status != AccountOperationStatus.AccountExists)
            return false;

        var recover = await client.RecoverAsync(
            AccountChannel.Username, username, string.Empty, localPassword, cancellationToken)
            .ConfigureAwait(false);
        if (recover.Status != AccountOperationStatus.Succeeded)
            return false;
        var retry = await client.LoginAsync(
            AccountChannel.Username, username, localPassword, cancellationToken).ConfigureAwait(false);
        return retry.Status == AccountOperationStatus.Succeeded
            && await VerifyCurrentSessionAsync().ConfigureAwait(false);

        bool MatchesLocalSession() => client.CurrentSession is { Channel: AccountChannel.Username } session
            && string.Equals(session.Identifier, username, StringComparison.OrdinalIgnoreCase);

        async Task<bool> VerifyCurrentSessionAsync() => MatchesLocalSession()
            && (await client.ValidateSessionAsync(cancellationToken).ConfigureAwait(false))
                .Status == AccountOperationStatus.Succeeded;
    }
}
