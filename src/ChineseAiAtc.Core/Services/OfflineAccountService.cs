using System.Security.Cryptography;
using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic offline reference account service for R16.09. It implements the
/// service-side rules (verification-code lifetime, attempt limit, resend cooldown,
/// password credentials and session revocation) in memory so the client boundary and
/// Host flow can be developed and tested without a cloud provider. It does not send
/// SMS or email and is not a production account backend.
/// </summary>
public sealed class OfflineAccountService : IAccountService
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan CodeResendCooldown = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);
    public const int MaximumCodeAttempts = 5;

    private const int PasswordHashIterations = 100_000;
    private const int PasswordHashBytes = 32;

    private readonly object _gate = new();
    private readonly Dictionary<string, AccountRecord> _accountsByKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AccountRecord> _accountsById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SessionRecord> _sessions = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<string> _codeGenerator;
    private readonly string? _accountStorePath;

    public OfflineAccountService(
        Func<DateTimeOffset>? clock = null,
        Func<string>? codeGenerator = null,
        string? accountStorePath = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _codeGenerator = codeGenerator ?? (() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6"));
        _accountStorePath = accountStorePath;
        LoadAccounts();
    }

    public Task<AccountResult> RequestVerificationCodeAsync(
        AccountChannel channel,
        string identifier,
        AccountVerificationPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (channel == AccountChannel.Username)
        {
            return Task.FromResult(new AccountResult
            {
                Status = AccountOperationStatus.AlreadyVerified,
                Message = "用户名账号无需验证码，直接注册或登录即可。"
            });
        }
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return Task.FromResult(InvalidIdentifier(channel));
        if (!Enum.IsDefined(purpose))
            return Task.FromResult(new AccountResult { Status = AccountOperationStatus.InvalidIdentifier, Message = "未知的验证码用途。" });

        lock (_gate)
        {
            var now = _clock();
            var account = FindAccount(channel, normalized);
            if (purpose == AccountVerificationPurpose.Register)
            {
                if (account is null)
                    return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AccountNotFound, Message = "账号不存在，请先提交注册。" });
                if (account.Verified)
                    return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AlreadyVerified, Message = "该账号已完成验证，无需再次验证。" });
            }
            else
            {
                if (account is null)
                    return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AccountNotFound, Message = "账号不存在，无法找回。" });
            }

            if (account.Codes.TryGetValue(purpose, out var existing) &&
                now < existing.IssuedAtUtc + CodeResendCooldown)
            {
                var retryAfter = (int)Math.Ceiling((existing.IssuedAtUtc + CodeResendCooldown - now).TotalSeconds);
                return Task.FromResult(new AccountResult
                {
                    Status = AccountOperationStatus.CodeCooldown,
                    Message = $"验证码请求过于频繁，请在 {retryAfter} 秒后重试。",
                    RetryAfterSeconds = retryAfter
                });
            }

            var code = _codeGenerator();
            if (!AccountValidation.IsValidVerificationCode(code))
                code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            account.Codes[purpose] = new CodeRecord
            {
                Code = code,
                IssuedAtUtc = now,
                ExpiresAtUtc = now + CodeLifetime,
                AttemptsRemaining = MaximumCodeAttempts,
                Consumed = false
            };

            return Task.FromResult(new AccountResult
            {
                Status = AccountOperationStatus.Succeeded,
                Message = "验证码已生成（离线参考服务不会发送短信或邮件）。",
                OfflineDebugCode = code
            });
        }
    }

    public Task<AccountResult> RegisterAsync(
        AccountChannel channel,
        string identifier,
        string password,
        string? displayName = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return Task.FromResult(InvalidIdentifier(channel));
        if (!AccountValidation.IsValidPassword(password))
            return Task.FromResult(InvalidPassword());

        lock (_gate)
        {
            if (channel == AccountChannel.Username)
            {
                if (FindAccount(channel, normalized) is not null)
                    return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AccountExists, Message = "该用户名已注册。" });

                var usernameNow = _clock();
                var usernameSalt = RandomNumberGenerator.GetBytes(16);
                var usernameAccount = new AccountRecord
                {
                    AccountId = Guid.NewGuid().ToString("N"),
                    Channel = channel,
                    Identifier = normalized,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? normalized : displayName.Trim(),
                    Verified = true,
                    PasswordSalt = usernameSalt,
                    PasswordHash = HashPassword(password, usernameSalt)
                };
                _accountsByKey[Key(channel, normalized)] = usernameAccount;
                _accountsById[usernameAccount.AccountId] = usernameAccount;
                try
                {
                    SaveAccounts();
                }
                catch
                {
                    // A failed local write must not leave a usable in-memory
                    // account behind for the next login attempt.
                    _accountsByKey.Remove(Key(channel, normalized));
                    _accountsById.Remove(usernameAccount.AccountId);
                    throw;
                }
                var session = CreateSession(usernameAccount, usernameNow);
                return Task.FromResult(new AccountResult
                {
                    Status = AccountOperationStatus.Succeeded,
                    Message = "注册成功，已自动登录。用户名可自行设置，无需手机号或邮箱验证。",
                    Session = session
                });
            }

            if (FindAccount(channel, normalized) is not null)
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AccountExists, Message = "该账号已注册。" });

            var salt = RandomNumberGenerator.GetBytes(16);
            var account = new AccountRecord
            {
                AccountId = Guid.NewGuid().ToString("N"),
                Channel = channel,
                Identifier = normalized,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? normalized : displayName.Trim(),
                Verified = false,
                PasswordSalt = salt,
                PasswordHash = HashPassword(password, salt)
            };
            _accountsByKey[Key(channel, normalized)] = account;
            _accountsById[account.AccountId] = account;
            SaveAccounts();
            return Task.FromResult(new AccountResult
            {
                Status = AccountOperationStatus.VerificationRequired,
                Message = "注册已受理；请请求并输入验证码完成验证。"
            });
        }
    }

    public Task<AccountResult> VerifyAsync(
        AccountChannel channel,
        string identifier,
        string code,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (channel == AccountChannel.Username)
        {
            return Task.FromResult(new AccountResult
            {
                Status = AccountOperationStatus.AlreadyVerified,
                Message = "用户名账号注册即完成验证，无需输入验证码。"
            });
        }
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return Task.FromResult(InvalidIdentifier(channel));

        lock (_gate)
        {
            var now = _clock();
            var account = FindAccount(channel, normalized);
            if (account is null)
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AccountNotFound, Message = "账号不存在。" });
            if (account.Verified)
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AlreadyVerified, Message = "该账号已完成验证。" });
            if (!account.Codes.TryGetValue(AccountVerificationPurpose.Register, out var record) || record.Consumed)
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.InvalidCode, Message = "验证码无效，请重新获取。" });

            var codeError = CheckCode(record, code, now);
            if (codeError is not null)
                return Task.FromResult(codeError);

            record.Consumed = true;
            account.Verified = true;
            SaveAccounts();
            var session = CreateSession(account, now);
            return Task.FromResult(new AccountResult
            {
                Status = AccountOperationStatus.Succeeded,
                Message = "验证成功，已创建会话。",
                Session = session
            });
        }
    }

    public Task<AccountResult> LoginAsync(
        AccountChannel channel,
        string identifier,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return Task.FromResult(InvalidIdentifier(channel));
        if (!AccountValidation.IsValidPassword(password))
            return Task.FromResult(new AccountResult { Status = AccountOperationStatus.InvalidCredentials, Message = "账号或密码不正确。" });

        lock (_gate)
        {
            var account = FindAccount(channel, normalized);
            if (account is null || !VerifyPassword(account, password))
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.InvalidCredentials, Message = "账号或密码不正确。" });
            if (!account.Verified)
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AccountNotVerified, Message = "账号尚未完成手机号或邮箱验证。" });

            var now = _clock();
            var session = CreateSession(account, now);
            return Task.FromResult(new AccountResult
            {
                Status = AccountOperationStatus.Succeeded,
                Message = "登录成功。",
                Session = session
            });
        }
    }

    public Task<AccountResult> RecoverAsync(
        AccountChannel channel,
        string identifier,
        string code,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!AccountValidation.TryNormalizeIdentifier(channel, identifier, out var normalized))
            return Task.FromResult(InvalidIdentifier(channel));
        if (!AccountValidation.IsValidPassword(newPassword))
            return Task.FromResult(InvalidPassword());

        if (channel == AccountChannel.Username)
        {
            lock (_gate)
            {
                var usernameAccount = FindAccount(channel, normalized);
                if (usernameAccount is null)
                    return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AccountNotFound, Message = "账号不存在，无法找回。" });

                var usernameSalt = RandomNumberGenerator.GetBytes(16);
                var previousSalt = usernameAccount.PasswordSalt;
                var previousHash = usernameAccount.PasswordHash;
                var previousVerified = usernameAccount.Verified;
                usernameAccount.PasswordSalt = usernameSalt;
                usernameAccount.PasswordHash = HashPassword(newPassword, usernameSalt);
                usernameAccount.Verified = true;
                try
                {
                    SaveAccounts();
                }
                catch
                {
                    usernameAccount.PasswordSalt = previousSalt;
                    usernameAccount.PasswordHash = previousHash;
                    usernameAccount.Verified = previousVerified;
                    throw;
                }
                foreach (var existing in _sessions.Values.Where(s => s.AccountId == usernameAccount.AccountId))
                    existing.Revoked = true;
                return Task.FromResult(new AccountResult
                {
                    Status = AccountOperationStatus.Succeeded,
                    Message = "密码已重置，所有现有会话已撤销，请使用新密码登录。离线参考服务不验证真实身份。"
                });
            }
        }

        lock (_gate)
        {
            var now = _clock();
            var account = FindAccount(channel, normalized);
            if (account is null)
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.AccountNotFound, Message = "账号不存在，无法找回。" });
            if (!account.Codes.TryGetValue(AccountVerificationPurpose.Recover, out var record) || record.Consumed)
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.InvalidCode, Message = "验证码无效，请重新获取。" });

            var codeError = CheckCode(record, code, now);
            if (codeError is not null)
                return Task.FromResult(codeError);

            record.Consumed = true;
            var salt = RandomNumberGenerator.GetBytes(16);
            account.PasswordSalt = salt;
            account.PasswordHash = HashPassword(newPassword, salt);
            account.Verified = true;
            foreach (var session in _sessions.Values.Where(s => s.AccountId == account.AccountId))
                session.Revoked = true;
            SaveAccounts();
            return Task.FromResult(new AccountResult
            {
                Status = AccountOperationStatus.Succeeded,
                Message = "密码已重置，所有现有会话已撤销，请重新登录。"
            });
        }
    }

    public Task<AccountResult> LogoutAsync(string sessionToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(sessionToken) ||
                !_sessions.TryGetValue(sessionToken, out var session) ||
                session.Revoked ||
                IsExpired(session, _clock()))
            {
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.SessionInvalid, Message = "会话不存在、已过期或已撤销。" });
            }

            session.Revoked = true;
            return Task.FromResult(new AccountResult { Status = AccountOperationStatus.Succeeded, Message = "已退出登录，会话已撤销。" });
        }
    }

    public Task<AccountResult> ValidateSessionAsync(string sessionToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(sessionToken) ||
                !_sessions.TryGetValue(sessionToken, out var session) ||
                session.Revoked ||
                IsExpired(session, _clock()) ||
                !_accountsById.TryGetValue(session.AccountId, out var account))
            {
                return Task.FromResult(new AccountResult { Status = AccountOperationStatus.SessionInvalid, Message = "会话不存在、已过期或已撤销。" });
            }

            return Task.FromResult(new AccountResult
            {
                Status = AccountOperationStatus.Succeeded,
                Message = "会话有效。",
                Session = ToSession(account, session)
            });
        }
    }

    private void LoadAccounts()
    {
        if (string.IsNullOrWhiteSpace(_accountStorePath) || !File.Exists(_accountStorePath))
            return;

        try
        {
            var document = JsonSerializer.Deserialize<StoredAccountDocument>(File.ReadAllText(_accountStorePath));
            if (document is null || document.SchemaVersion != 1 || document.Accounts is null)
                return;

            foreach (var stored in document.Accounts)
            {
                if (stored is null || string.IsNullOrWhiteSpace(stored.AccountId) ||
                    string.IsNullOrWhiteSpace(stored.Identifier) ||
                    !Enum.IsDefined(stored.Channel) ||
                    !AccountValidation.TryNormalizeIdentifier(stored.Channel, stored.Identifier, out var normalized))
                    continue;

                if (string.IsNullOrWhiteSpace(stored.PasswordSalt) ||
                    string.IsNullOrWhiteSpace(stored.PasswordHash))
                    continue;

                byte[] salt;
                byte[] hash;
                try
                {
                    salt = Convert.FromBase64String(stored.PasswordSalt);
                    hash = Convert.FromBase64String(stored.PasswordHash);
                }
                catch (FormatException)
                {
                    continue;
                }
                if (salt.Length == 0 || hash.Length != PasswordHashBytes)
                    continue;

                var account = new AccountRecord
                {
                    AccountId = stored.AccountId,
                    Channel = stored.Channel,
                    Identifier = normalized,
                    DisplayName = string.IsNullOrWhiteSpace(stored.DisplayName) ? normalized : stored.DisplayName,
                    Verified = stored.Verified,
                    PasswordSalt = salt,
                    PasswordHash = hash
                };
                _accountsByKey[Key(account.Channel, account.Identifier)] = account;
                _accountsById[account.AccountId] = account;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A missing/corrupt reference store starts empty; the account window still opens.
        }
    }

    private void SaveAccounts()
    {
        if (string.IsNullOrWhiteSpace(_accountStorePath))
            return;

        var document = new StoredAccountDocument
        {
            SchemaVersion = 1,
            Accounts = _accountsById.Values
                .OrderBy(a => a.AccountId, StringComparer.Ordinal)
                .Select(a => new StoredAccount
                {
                    AccountId = a.AccountId,
                    Channel = a.Channel,
                    Identifier = a.Identifier,
                    DisplayName = a.DisplayName,
                    Verified = a.Verified,
                    PasswordSalt = Convert.ToBase64String(a.PasswordSalt),
                    PasswordHash = Convert.ToBase64String(a.PasswordHash)
                })
                .ToList()
        };
        var directory = Path.GetDirectoryName(_accountStorePath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);
        var temporary = _accountStorePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(document, StoreJsonOptions));
        File.Move(temporary, _accountStorePath, overwrite: true);
    }

    private static readonly JsonSerializerOptions StoreJsonOptions = new() { WriteIndented = true };

    private AccountResult? CheckCode(CodeRecord record, string code, DateTimeOffset now)
    {
        if (now > record.ExpiresAtUtc)
            return new AccountResult { Status = AccountOperationStatus.CodeExpired, Message = "验证码已过期，请重新获取。" };
        if (record.AttemptsRemaining <= 0)
            return new AccountResult { Status = AccountOperationStatus.TooManyCodeAttempts, Message = "验证码尝试次数过多，请重新获取。", RemainingAttempts = 0 };
        if (string.IsNullOrWhiteSpace(code) || !AccountValidation.FixedTimeCodeEquals(record.Code, code.Trim()))
        {
            record.AttemptsRemaining--;
            return record.AttemptsRemaining <= 0
                ? new AccountResult { Status = AccountOperationStatus.TooManyCodeAttempts, Message = "验证码尝试次数过多，请重新获取。", RemainingAttempts = 0 }
                : new AccountResult { Status = AccountOperationStatus.InvalidCode, Message = "验证码不正确。", RemainingAttempts = record.AttemptsRemaining };
        }
        return null;
    }

    private AccountSession CreateSession(AccountRecord account, DateTimeOffset now)
    {
        var session = new SessionRecord
        {
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            AccountId = account.AccountId,
            IssuedAtUtc = now,
            ExpiresAtUtc = now + SessionLifetime
        };
        _sessions[session.Token] = session;
        return ToSession(account, session);
    }

    private static AccountSession ToSession(AccountRecord account, SessionRecord session) => new()
    {
        AccountId = account.AccountId,
        Channel = account.Channel,
        Identifier = account.Identifier,
        DisplayName = account.DisplayName,
        SessionToken = session.Token,
        IssuedAtUtc = session.IssuedAtUtc,
        ExpiresAtUtc = session.ExpiresAtUtc
    };

    private static bool IsExpired(SessionRecord session, DateTimeOffset now) => now > session.ExpiresAtUtc;

    private AccountRecord? FindAccount(AccountChannel channel, string normalized) =>
        _accountsByKey.TryGetValue(Key(channel, normalized), out var account) ? account : null;

    private static string Key(AccountChannel channel, string normalized) => $"{(int)channel}|{normalized}";

    private static byte[] HashPassword(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, PasswordHashIterations, HashAlgorithmName.SHA256, PasswordHashBytes);

    private static bool VerifyPassword(AccountRecord account, string password)
    {
        var candidate = HashPassword(password, account.PasswordSalt);
        return CryptographicOperations.FixedTimeEquals(candidate, account.PasswordHash);
    }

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

    private sealed class StoredAccountDocument
    {
        public int SchemaVersion { get; set; }
        public List<StoredAccount>? Accounts { get; set; }
    }

    private sealed class StoredAccount
    {
        public string? AccountId { get; set; }
        public AccountChannel Channel { get; set; }
        public string? Identifier { get; set; }
        public string? DisplayName { get; set; }
        public bool Verified { get; set; }
        public string? PasswordSalt { get; set; }
        public string? PasswordHash { get; set; }
    }

    private sealed class AccountRecord
    {
        public string AccountId { get; init; } = string.Empty;
        public AccountChannel Channel { get; init; }
        public string Identifier { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public bool Verified { get; set; }
        public byte[] PasswordSalt { get; set; } = [];
        public byte[] PasswordHash { get; set; } = [];
        public Dictionary<AccountVerificationPurpose, CodeRecord> Codes { get; } = [];
    }

    private sealed class CodeRecord
    {
        public string Code { get; init; } = string.Empty;
        public DateTimeOffset IssuedAtUtc { get; init; }
        public DateTimeOffset ExpiresAtUtc { get; init; }
        public int AttemptsRemaining { get; set; }
        public bool Consumed { get; set; }
    }

    private sealed class SessionRecord
    {
        public string Token { get; init; } = string.Empty;
        public string AccountId { get; init; } = string.Empty;
        public DateTimeOffset IssuedAtUtc { get; init; }
        public DateTimeOffset ExpiresAtUtc { get; init; }
        public bool Revoked { get; set; }
    }
}
