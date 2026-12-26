using Microsoft.VisualStudio.TestTools.UnitTesting;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AccountServiceTests
{
    [TestMethod]
    public async Task PhoneRegistrationVerificationLoginAndLogoutFlow()
    {
        var now = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        var service = new OfflineAccountService(() => now, () => "123456");
        var vault = new InMemoryAccountSessionVault();
        var client = new AccountClient(service, vault);

        var register = await client.RegisterAsync(AccountChannel.Phone, "+86 138-0013-8000", "password123", "测试机长");
        Assert.AreEqual(AccountOperationStatus.VerificationRequired, register.Status);

        var unverifiedLogin = await client.LoginAsync(AccountChannel.Phone, "13800138000", "password123");
        Assert.AreEqual(AccountOperationStatus.AccountNotVerified, unverifiedLogin.Status);

        var code = await client.RequestVerificationCodeAsync(AccountChannel.Phone, "13800138000", AccountVerificationPurpose.Register);
        Assert.AreEqual(AccountOperationStatus.Succeeded, code.Status);
        Assert.AreEqual("123456", code.OfflineDebugCode);

        var wrong = await client.VerifyAsync(AccountChannel.Phone, "13800138000", "000000");
        Assert.AreEqual(AccountOperationStatus.InvalidCode, wrong.Status);
        Assert.AreEqual(4, wrong.RemainingAttempts);

        var verify = await client.VerifyAsync(AccountChannel.Phone, "13800138000", "123456");
        Assert.AreEqual(AccountOperationStatus.Succeeded, verify.Status);
        Assert.IsNotNull(verify.Session);
        Assert.AreEqual("测试机长", verify.Session!.DisplayName);
        Assert.AreEqual("13800138000", verify.Session.Identifier);
        Assert.AreEqual(now.AddDays(30), verify.Session.ExpiresAtUtc);
        Assert.AreEqual(verify.Session.SessionToken, vault.Load()!.SessionToken);
        Assert.AreEqual(verify.Session.AccountId, client.CurrentAccountId);

        var repeatedVerify = await client.VerifyAsync(AccountChannel.Phone, "13800138000", "123456");
        Assert.AreEqual(AccountOperationStatus.AlreadyVerified, repeatedVerify.Status);

        var token = verify.Session.SessionToken;
        var logout = await client.LogoutAsync();
        Assert.AreEqual(AccountOperationStatus.Succeeded, logout.Status);
        Assert.IsNull(client.CurrentSession);
        Assert.IsNull(vault.Load());
        Assert.AreEqual(AccountOperationStatus.SessionInvalid, (await service.ValidateSessionAsync(token)).Status);

        var login = await client.LoginAsync(AccountChannel.Phone, "13800138000", "password123");
        Assert.AreEqual(AccountOperationStatus.Succeeded, login.Status);
        Assert.IsNotNull(login.Session);

        var duplicate = await client.RegisterAsync(AccountChannel.Phone, "13800138000", "password456");
        Assert.AreEqual(AccountOperationStatus.AccountExists, duplicate.Status);
    }

    [TestMethod]
    public async Task CodeCooldownExpiryAndAttemptLimitAreEnforced()
    {
        var now = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        var service = new OfflineAccountService(() => now, () => "123456");
        await service.RegisterAsync(AccountChannel.Email, "pilot@example.com", "password123");

        var first = await service.RequestVerificationCodeAsync(AccountChannel.Email, "pilot@example.com", AccountVerificationPurpose.Register);
        Assert.AreEqual(AccountOperationStatus.Succeeded, first.Status);

        var cooldown = await service.RequestVerificationCodeAsync(AccountChannel.Email, "pilot@example.com", AccountVerificationPurpose.Register);
        Assert.AreEqual(AccountOperationStatus.CodeCooldown, cooldown.Status);
        Assert.AreEqual(60, cooldown.RetryAfterSeconds);

        now = now.AddSeconds(61);
        Assert.AreEqual(AccountOperationStatus.Succeeded,
            (await service.RequestVerificationCodeAsync(AccountChannel.Email, "pilot@example.com", AccountVerificationPurpose.Register)).Status);

        now = now.AddMinutes(11);
        var expired = await service.VerifyAsync(AccountChannel.Email, "pilot@example.com", "123456");
        Assert.AreEqual(AccountOperationStatus.CodeExpired, expired.Status);

        Assert.AreEqual(AccountOperationStatus.Succeeded,
            (await service.RequestVerificationCodeAsync(AccountChannel.Email, "pilot@example.com", AccountVerificationPurpose.Register)).Status);

        for (var attempt = 1; attempt <= OfflineAccountService.MaximumCodeAttempts; attempt++)
        {
            var result = await service.VerifyAsync(AccountChannel.Email, "pilot@example.com", "000000");
            if (attempt < OfflineAccountService.MaximumCodeAttempts)
            {
                Assert.AreEqual(AccountOperationStatus.InvalidCode, result.Status);
                Assert.AreEqual(OfflineAccountService.MaximumCodeAttempts - attempt, result.RemainingAttempts);
            }
            else
            {
                Assert.AreEqual(AccountOperationStatus.TooManyCodeAttempts, result.Status);
                Assert.AreEqual(0, result.RemainingAttempts);
            }
        }

        var afterLimit = await service.VerifyAsync(AccountChannel.Email, "pilot@example.com", "123456");
        Assert.AreEqual(AccountOperationStatus.TooManyCodeAttempts, afterLimit.Status);
    }

    [TestMethod]
    public async Task EmailRecoveryRevokesSessionsAndChangesPassword()
    {
        var now = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        var service = new OfflineAccountService(() => now, () => "654321");
        await service.RegisterAsync(AccountChannel.Email, "  PILOT@Example.COM ", "password123");
        await service.RequestVerificationCodeAsync(AccountChannel.Email, "pilot@example.com", AccountVerificationPurpose.Register);
        var verified = await service.VerifyAsync(AccountChannel.Email, "pilot@example.com", "654321");
        Assert.AreEqual(AccountOperationStatus.Succeeded, verified.Status);
        var oldToken = verified.Session!.SessionToken;

        var recoverCode = await service.RequestVerificationCodeAsync(AccountChannel.Email, "pilot@example.com", AccountVerificationPurpose.Recover);
        Assert.AreEqual(AccountOperationStatus.Succeeded, recoverCode.Status);
        var recovered = await service.RecoverAsync(AccountChannel.Email, "pilot@example.com", "654321", "newpassword456");
        Assert.AreEqual(AccountOperationStatus.Succeeded, recovered.Status);
        Assert.IsNull(recovered.Session);

        Assert.AreEqual(AccountOperationStatus.SessionInvalid, (await service.ValidateSessionAsync(oldToken)).Status);
        Assert.AreEqual(AccountOperationStatus.InvalidCredentials,
            (await service.LoginAsync(AccountChannel.Email, "pilot@example.com", "password123")).Status);
        var login = await service.LoginAsync(AccountChannel.Email, "pilot@example.com", "newpassword456");
        Assert.AreEqual(AccountOperationStatus.Succeeded, login.Status);
        Assert.IsNotNull(login.Session);

        var reusedCode = await service.RecoverAsync(AccountChannel.Email, "pilot@example.com", "654321", "anotherpassword789");
        Assert.AreEqual(AccountOperationStatus.InvalidCode, reusedCode.Status);
    }

    [TestMethod]
    public async Task ClientValidatesInputsAndServiceRejectsUnknownSessions()
    {
        var now = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        var service = new OfflineAccountService(() => now);
        var client = new AccountClient(service);

        Assert.AreEqual(AccountOperationStatus.InvalidIdentifier,
            (await client.RegisterAsync(AccountChannel.Phone, "123", "password123")).Status);
        Assert.AreEqual(AccountOperationStatus.InvalidIdentifier,
            (await client.RegisterAsync(AccountChannel.Email, "not-an-email", "password123")).Status);
        Assert.AreEqual(AccountOperationStatus.InvalidPassword,
            (await client.RegisterAsync(AccountChannel.Phone, "13800138000", "short")).Status);
        Assert.AreEqual(AccountOperationStatus.InvalidIdentifier,
            (await client.RequestVerificationCodeAsync(AccountChannel.Phone, "+1 202 555 0100", AccountVerificationPurpose.Register)).Status);
        await service.RegisterAsync(AccountChannel.Phone, "13800138000", "password123");
        Assert.AreEqual(AccountOperationStatus.InvalidCode,
            (await service.VerifyAsync(AccountChannel.Phone, "13800138000", "123456")).Status);
        Assert.AreEqual(AccountOperationStatus.SessionInvalid,
            (await service.LogoutAsync("unknown-token")).Status);
        Assert.AreEqual(AccountOperationStatus.SessionInvalid,
            (await service.ValidateSessionAsync("")).Status);
        Assert.AreEqual(AccountOperationStatus.Succeeded, (await client.LogoutAsync()).Status);
    }

    [TestMethod]
    public async Task SwitchingAccountsAndLocalLogoutClearAccountScopedData()
    {
        var now = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        var service = new OfflineAccountService(() => now, () => "111111");
        var vault = new InMemoryAccountSessionVault();
        var data = new AccountScopedDataStore();
        var client = new AccountClient(service, vault, data);

        await client.RegisterAsync(AccountChannel.Phone, "13800138000", "password123");
        await client.RequestVerificationCodeAsync(AccountChannel.Phone, "13800138000", AccountVerificationPurpose.Register);
        var first = await client.VerifyAsync(AccountChannel.Phone, "13800138000", "111111");
        Assert.AreEqual(AccountOperationStatus.Succeeded, first.Status);
        Assert.IsTrue(client.SetAccountData("flight", "A"));
        Assert.AreEqual("A", client.GetAccountData("flight"));

        await client.RegisterAsync(AccountChannel.Email, "second@example.com", "password456");
        await client.RequestVerificationCodeAsync(AccountChannel.Email, "second@example.com", AccountVerificationPurpose.Register);
        var second = await client.VerifyAsync(AccountChannel.Email, "second@example.com", "111111");
        Assert.AreEqual(AccountOperationStatus.Succeeded, second.Status);
        Assert.AreEqual(second.Session!.AccountId, client.CurrentAccountId);
        Assert.IsNull(client.GetAccountData("flight"));
        Assert.AreEqual(second.Session.SessionToken, vault.Load()!.SessionToken);

        var logout = await client.LogoutAsync();
        Assert.AreEqual(AccountOperationStatus.Succeeded, logout.Status);
        Assert.IsNull(client.CurrentSession);
        Assert.IsNull(client.GetAccountData("flight"));
        Assert.IsNull(vault.Load());
        Assert.IsFalse(client.SetAccountData("flight", "after-logout"));

        var reloginFirst = await client.LoginAsync(AccountChannel.Phone, "13800138000", "password123");
        Assert.AreEqual(AccountOperationStatus.Succeeded, reloginFirst.Status);
        Assert.IsNull(client.GetAccountData("flight"));
    }

    [TestMethod]
    public async Task OfflineLogoutClearsLocalSessionAndMarksAccountCloudUnavailable()
    {
        var now = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        var inner = new OfflineAccountService(() => now, () => "222222");
        var service = new ThrowOnLogoutAccountService(inner);
        var vault = new InMemoryAccountSessionVault();
        var continuity = new CloudServiceContinuity(() => now);
        var client = new AccountClient(service, vault, continuity: continuity);

        await client.RegisterAsync(AccountChannel.Phone, "13900139000", "password123");
        await client.RequestVerificationCodeAsync(AccountChannel.Phone, "13900139000", AccountVerificationPurpose.Register);
        var verified = await client.VerifyAsync(AccountChannel.Phone, "13900139000", "222222");
        Assert.AreEqual(AccountOperationStatus.Succeeded, verified.Status);
        Assert.IsTrue(client.SetAccountData("draft", "mine"));

        var logout = await client.LogoutAsync();

        Assert.AreEqual(AccountOperationStatus.SignedOutLocally, logout.Status);
        Assert.IsNull(client.CurrentSession);
        Assert.IsNull(client.GetAccountData("draft"));
        Assert.IsNull(vault.Load());
        Assert.AreEqual(CloudServiceState.Unavailable, continuity.GetStatus(CloudDependentFeature.Account).State);
        Assert.IsTrue(continuity.Snapshot().LocalBasicAtcAvailable);
    }

    [TestMethod]
    public async Task ExpiredSessionIsRejectedByServiceAndClient()
    {
        var now = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        var service = new OfflineAccountService(() => now, () => "333333");
        var client = new AccountClient(service);

        await client.RegisterAsync(AccountChannel.Phone, "13700137000", "password123");
        await client.RequestVerificationCodeAsync(AccountChannel.Phone, "13700137000", AccountVerificationPurpose.Register);
        var verified = await client.VerifyAsync(AccountChannel.Phone, "13700137000", "333333");
        Assert.AreEqual(AccountOperationStatus.Succeeded, verified.Status);
        var token = verified.Session!.SessionToken;

        now = now.AddDays(31);

        Assert.AreEqual(AccountOperationStatus.SessionInvalid, (await service.ValidateSessionAsync(token)).Status);
        Assert.AreEqual(AccountOperationStatus.SessionInvalid, (await client.ValidateSessionAsync()).Status);
        Assert.IsNull(client.CurrentSession);
    }

    [TestMethod]
    public async Task ServiceUnavailabilityDoesNotDropCurrentSessionOrLocalAtc()
    {
        var now = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        var service = new ThrowOnEveryCallAccountService();
        var continuity = new CloudServiceContinuity(() => now);
        var client = new AccountClient(service, continuity: continuity);

        var result = await client.LoginAsync(AccountChannel.Phone, "13800138000", "password123");

        Assert.AreEqual(AccountOperationStatus.ServiceUnavailable, result.Status);
        Assert.AreEqual(CloudServiceState.Unavailable, continuity.GetStatus(CloudDependentFeature.Account).State);
        Assert.IsTrue(continuity.Snapshot().LocalBasicAtcAvailable);
    }

    [TestMethod]
    public async Task UsernameRegistrationIsDirectAndAcceptsArbitraryNames()
    {
        var now = new DateTimeOffset(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
        var service = new OfflineAccountService(() => now, () => "123456");
        var client = new AccountClient(service);

        var register = await client.RegisterAsync(AccountChannel.Username, "  机长小王 !  ", "password123", "小王");
        Assert.AreEqual(AccountOperationStatus.Succeeded, register.Status);
        Assert.IsNotNull(register.Session);
        Assert.AreEqual("机长小王 !", register.Session!.Identifier);
        Assert.AreEqual("小王", register.Session.DisplayName);
        Assert.AreEqual(register.Session.AccountId, client.CurrentAccountId);
        Assert.IsNotNull(client.CurrentSession);

        var code = await client.RequestVerificationCodeAsync(AccountChannel.Username, "机长小王 !", AccountVerificationPurpose.Register);
        Assert.AreEqual(AccountOperationStatus.AlreadyVerified, code.Status);

        var wrong = await client.LoginAsync(AccountChannel.Username, "机长小王 !", "password000");
        Assert.AreEqual(AccountOperationStatus.InvalidCredentials, wrong.Status);

        var duplicate = await client.RegisterAsync(AccountChannel.Username, "机长小王 !", "password456");
        Assert.AreEqual(AccountOperationStatus.AccountExists, duplicate.Status);

        Assert.AreEqual(AccountOperationStatus.Succeeded, (await client.LogoutAsync()).Status);
        var login = await client.LoginAsync(AccountChannel.Username, " 机长小王 ! ", "password123");
        Assert.AreEqual(AccountOperationStatus.Succeeded, login.Status);
        Assert.AreEqual(register.Session.AccountId, login.Session!.AccountId);

        Assert.AreEqual(AccountOperationStatus.InvalidIdentifier,
            (await client.RegisterAsync(AccountChannel.Username, "   ", "password123")).Status);
        Assert.AreEqual(AccountOperationStatus.InvalidIdentifier,
            (await client.RegisterAsync(AccountChannel.Username, new string('a', 33), "password123")).Status);
        Assert.AreEqual(AccountOperationStatus.InvalidPassword,
            (await client.RegisterAsync(AccountChannel.Username, "pilot", "short")).Status);
    }

    [TestMethod]
    public async Task UsernameRecoveryAndAccountStorePersistAcrossRestart()
    {
        var directory = Path.Combine(Path.GetTempPath(), "atc-account-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "offline-accounts.json");
        try
        {
            var now = new DateTimeOffset(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
            var first = new OfflineAccountService(() => now, () => "000000", path);
            var client = new AccountClient(first);
            var registered = await client.RegisterAsync(AccountChannel.Username, "机长小王 !", "password123", "小王");
            Assert.AreEqual(AccountOperationStatus.Succeeded, registered.Status);
            var oldToken = registered.Session!.SessionToken;

            var reopened = new OfflineAccountService(() => now, () => "000000", path);
            Assert.AreEqual(AccountOperationStatus.Succeeded,
                (await reopened.LoginAsync(AccountChannel.Username, " 机长小王 ! ", "password123")).Status);

            var recovered = await reopened.RecoverAsync(AccountChannel.Username, "机长小王 !", string.Empty, "newpassword456");
            Assert.AreEqual(AccountOperationStatus.Succeeded, recovered.Status);
            Assert.IsNull(recovered.Session);
            Assert.AreEqual(AccountOperationStatus.SessionInvalid, (await reopened.ValidateSessionAsync(oldToken)).Status);
            Assert.AreEqual(AccountOperationStatus.InvalidCredentials,
                (await reopened.LoginAsync(AccountChannel.Username, "机长小王 !", "password123")).Status);
            Assert.AreEqual(AccountOperationStatus.Succeeded,
                (await reopened.LoginAsync(AccountChannel.Username, "机长小王 !", "newpassword456")).Status);

            var afterRecovery = new OfflineAccountService(() => now, () => "000000", path);
            Assert.AreEqual(AccountOperationStatus.Succeeded,
                (await afterRecovery.LoginAsync(AccountChannel.Username, "机长小王 !", "newpassword456")).Status);
            Assert.AreEqual(AccountOperationStatus.AccountNotFound,
                (await afterRecovery.RecoverAsync(AccountChannel.Username, "missing-user", string.Empty, "newpassword456")).Status);
            Assert.AreEqual(AccountOperationStatus.InvalidPassword,
                (await afterRecovery.RecoverAsync(AccountChannel.Username, "机长小王 !", string.Empty, "short")).Status);
            Assert.AreEqual(AccountOperationStatus.InvalidIdentifier,
                (await afterRecovery.RecoverAsync(AccountChannel.Username, "  ", string.Empty, "newpassword456")).Status);

            var contents = await File.ReadAllTextAsync(path);
            Assert.IsFalse(contents.Contains("password123", StringComparison.Ordinal));
            Assert.IsFalse(contents.Contains("newpassword456", StringComparison.Ordinal));
            Assert.IsTrue(contents.Contains("Identifier", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class ThrowOnLogoutAccountService : IAccountService
    {
        private readonly IAccountService _inner;

        public ThrowOnLogoutAccountService(IAccountService inner) => _inner = inner;

        public Task<AccountResult> RequestVerificationCodeAsync(AccountChannel channel, string identifier, AccountVerificationPurpose purpose, CancellationToken cancellationToken = default) =>
            _inner.RequestVerificationCodeAsync(channel, identifier, purpose, cancellationToken);

        public Task<AccountResult> RegisterAsync(AccountChannel channel, string identifier, string password, string? displayName = null, CancellationToken cancellationToken = default) =>
            _inner.RegisterAsync(channel, identifier, password, displayName, cancellationToken);

        public Task<AccountResult> VerifyAsync(AccountChannel channel, string identifier, string code, CancellationToken cancellationToken = default) =>
            _inner.VerifyAsync(channel, identifier, code, cancellationToken);

        public Task<AccountResult> LoginAsync(AccountChannel channel, string identifier, string password, CancellationToken cancellationToken = default) =>
            _inner.LoginAsync(channel, identifier, password, cancellationToken);

        public Task<AccountResult> RecoverAsync(AccountChannel channel, string identifier, string code, string newPassword, CancellationToken cancellationToken = default) =>
            _inner.RecoverAsync(channel, identifier, code, newPassword, cancellationToken);

        public Task<AccountResult> LogoutAsync(string sessionToken, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("模拟账号服务不可达。");

        public Task<AccountResult> ValidateSessionAsync(string sessionToken, CancellationToken cancellationToken = default) =>
            _inner.ValidateSessionAsync(sessionToken, cancellationToken);
    }

    private sealed class ThrowOnEveryCallAccountService : IAccountService
    {
        public Task<AccountResult> RequestVerificationCodeAsync(AccountChannel channel, string identifier, AccountVerificationPurpose purpose, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("模拟账号服务不可达。");

        public Task<AccountResult> RegisterAsync(AccountChannel channel, string identifier, string password, string? displayName = null, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("模拟账号服务不可达。");

        public Task<AccountResult> VerifyAsync(AccountChannel channel, string identifier, string code, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("模拟账号服务不可达。");

        public Task<AccountResult> LoginAsync(AccountChannel channel, string identifier, string password, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("模拟账号服务不可达。");

        public Task<AccountResult> RecoverAsync(AccountChannel channel, string identifier, string code, string newPassword, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("模拟账号服务不可达。");

        public Task<AccountResult> LogoutAsync(string sessionToken, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("模拟账号服务不可达。");

        public Task<AccountResult> ValidateSessionAsync(string sessionToken, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("模拟账号服务不可达。");
    }
}
