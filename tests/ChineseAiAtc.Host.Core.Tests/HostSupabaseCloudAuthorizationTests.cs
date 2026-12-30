using System.Net;
using System.Text;
using ChineseAiAtc.Host.Core;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostSupabaseCloudAuthorizationTests
{
    private const string UserId = "11111111-2222-3333-4444-555555555555";

    [TestMethod]
    public async Task InvalidOrDisabledProductionConfigNeverPermitsLocalGate()
    {
        foreach (var url in new[] { "none", "not-a-url", "http://invalid" })
        {
            var service = HostSupabaseCloudAuthorizationService.CreateDefault(
                name => name == "CHINESE_AI_ATC_SUPABASE_URL" ? url : null);
            Assert.IsTrue(service.IsConfigured);
            Assert.IsInstanceOfType(service, typeof(IHostCloudCredentialAuthorizationService));
            var result = await ((IHostCloudCredentialAuthorizationService)service)
                .AuthenticateAsync("test@example.invalid", "not-a-real-secret", false);
            Assert.AreEqual(HostCloudAuthorizationStatus.Unavailable, result.Status);
            Assert.IsFalse(HostLoginGate.MayEnterMainWindow(true, result));
            Assert.IsFalse((await service.CheckAsync("test@example.invalid")).AllowsEntry);
        }
    }

    private sealed class FakeHandler(
        Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            Assert.IsTrue(request.Headers.Contains("apikey"));
            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    private static HostSupabaseCloudAuthorizationService Service(
        HttpMessageHandler handler, Func<DateTimeOffset>? utcNow = null) =>
        new("https://example.supabase.co", "anon-test-key", handler, utcNow);

    private static FakeHandler AuthThenProfile(string profileJson) => new(request =>
        request.RequestUri!.AbsolutePath.StartsWith("/auth/v1/", StringComparison.Ordinal)
            ? Json(HttpStatusCode.OK,
                "{\"access_token\":\"token-1\",\"user\":{\"id\":\"" + UserId + "\",\"email\":\"a@b.com\"}}")
            : Json(HttpStatusCode.OK, profileJson));

    [TestMethod]
    public async Task Login_ProEntitlement_Authorized()
    {
        var handler = AuthThenProfile(
            """[{"entitlement":"pro","entitlement_expires_at":"2999-01-01T00:00:00Z"}]""");
        var result = await Service(handler).AuthenticateAsync("a@b.com", "password123", register: false);
        Assert.AreEqual(HostCloudAuthorizationStatus.Authorized, result.Status);
        CollectionAssert.AreEqual(
            new[] { "/auth/v1/token", "/rest/v1/profiles" }, handler.Paths);
    }

    [TestMethod]
    public async Task Login_FreeEntitlement_Denied()
    {
        var handler = AuthThenProfile(
            """[{"entitlement":"free","entitlement_expires_at":null}]""");
        var result = await Service(handler).AuthenticateAsync("a@b.com", "password123", register: false);
        Assert.AreEqual(HostCloudAuthorizationStatus.Denied, result.Status);
        Assert.IsFalse(result.AllowsEntry);
    }

    [TestMethod]
    public async Task Login_ExpiredPro_Denied()
    {
        var handler = AuthThenProfile(
            """[{"entitlement":"pro","entitlement_expires_at":"2020-01-01T00:00:00Z"}]""");
        var result = await Service(handler, () => DateTimeOffset.UtcNow)
            .AuthenticateAsync("a@b.com", "password123", register: false);
        Assert.AreEqual(HostCloudAuthorizationStatus.Denied, result.Status);
    }

    [TestMethod]
    public async Task Login_MissingProfileRow_Denied()
    {
        var result = await Service(AuthThenProfile("[]"))
            .AuthenticateAsync("a@b.com", "password123", register: false);
        Assert.AreEqual(HostCloudAuthorizationStatus.Denied, result.Status);
    }

    [TestMethod]
    public async Task Login_WrongPassword_Denied()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.BadRequest,
            """{"msg":"Invalid login credentials"}"""));
        var result = await Service(handler).AuthenticateAsync("a@b.com", "wrong-password", register: false);
        Assert.AreEqual(HostCloudAuthorizationStatus.Denied, result.Status);
        StringAssert.Contains(result.Message, "不正确");
    }

    [TestMethod]
    public async Task Register_EmailConfirmationPending_DeniedWithHint()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
            "{\"id\":\"" + UserId + "\",\"email\":\"a@b.com\",\"confirmation_sent_at\":\"2026-12-30T00:00:00Z\"}"));
        var result = await Service(handler).AuthenticateAsync("a@b.com", "password123", register: true);
        Assert.AreEqual(HostCloudAuthorizationStatus.Denied, result.Status);
        StringAssert.Contains(result.Message, "确认链接");
    }

    [TestMethod]
    public async Task NetworkFailure_UnavailableFailClosed()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("offline"));
        var result = await Service(handler).AuthenticateAsync("a@b.com", "password123", register: false);
        Assert.AreEqual(HostCloudAuthorizationStatus.Unavailable, result.Status);
        Assert.IsFalse(result.AllowsEntry);
    }

    [TestMethod]
    public async Task MalformedAuthAnswer_UnavailableFailClosed()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, "not json"));
        var result = await Service(handler).AuthenticateAsync("a@b.com", "password123", register: false);
        Assert.AreEqual(HostCloudAuthorizationStatus.Unavailable, result.Status);
    }

    [TestMethod]
    public async Task CheckWithoutCloudLogin_UnavailableFailClosed()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, "[]"));
        var result = await Service(handler).CheckAsync("a@b.com");
        Assert.AreEqual(HostCloudAuthorizationStatus.Unavailable, result.Status);
        Assert.AreEqual(0, handler.Paths.Count);
    }

    [TestMethod]
    public async Task NonEmailIdentifier_DeniedWithoutNetwork()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, "{}"));
        var result = await Service(handler).AuthenticateAsync("pilot01", "password123", register: false);
        Assert.AreEqual(HostCloudAuthorizationStatus.Denied, result.Status);
        Assert.AreEqual(0, handler.Paths.Count);
    }

    [TestMethod]
    public void DeriveLocalUsername_DeterministicAndWithinLocalLimit()
    {
        var a = HostCloudLocalAccountMirror.DeriveLocalUsername("A@B.com");
        var b = HostCloudLocalAccountMirror.DeriveLocalUsername("a@b.com");
        Assert.AreEqual(a, b);
        Assert.IsTrue(a.Length <= 32);
        Assert.AreNotEqual(a, HostCloudLocalAccountMirror.DeriveLocalUsername("c@d.com"));
    }
    [TestMethod]
    public async Task FirstCloudLogin_AuthorizedAccountCreatesAndValidatesLocalSession()
    {
        var cloud = Service(AuthThenProfile("""[{"entitlement":"lifetime","entitlement_expires_at":null}]"""));
        var authorization = await cloud.AuthenticateAsync("a@b.com", "password123", register: false);
        Assert.IsTrue(authorization.AllowsEntry);
        var client = new AccountClient(new OfflineAccountService());
        var username = HostCloudLocalAccountMirror.DeriveLocalUsername("a@b.com");
        // Reproduce the actual first-run response: not AccountNotFound.
        var missing = await client.LoginAsync(AccountChannel.Username, username, "password123");
        Assert.AreEqual(AccountOperationStatus.InvalidCredentials, missing.Status);
        Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
            client, "a@b.com", "password123"));
        Assert.AreEqual(username, client.CurrentSession!.Identifier);
        Assert.AreEqual(AccountOperationStatus.Succeeded, (await client.ValidateSessionAsync()).Status);
    }

    [TestMethod]
    public async Task MirrorExistingAccount_PreservesAccountIdAcrossRestartAndCloudPasswordChange()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "accounts.json");
            var first = new AccountClient(new OfflineAccountService(accountStorePath: path));
            Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                first, "a@b.com", "password123"));
            var id = first.CurrentSession!.AccountId;
            var restarted = new AccountClient(new OfflineAccountService(accountStorePath: path));
            Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                restarted, "A@B.com", "password123"));
            Assert.AreEqual(id, restarted.CurrentSession!.AccountId);
            Assert.AreEqual(AccountOperationStatus.Succeeded, (await restarted.LogoutAsync()).Status);
            Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                restarted, "a@b.com", "new-password123"));
            Assert.AreEqual(id, restarted.CurrentSession!.AccountId);
            var afterReset = new AccountClient(new OfflineAccountService(accountStorePath: path));
            Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                afterReset, "a@b.com", "new-password123"));
            Assert.AreEqual(id, afterReset.CurrentSession!.AccountId);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public async Task MirrorCloudPasswordOutsideLocalLengthLimit_StillCreatesValidSession()
    {
        var client = new AccountClient(new OfflineAccountService());
        Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
            client, "a@b.com", "abc123"));
        Assert.AreEqual(AccountOperationStatus.Succeeded, (await client.ValidateSessionAsync()).Status);
        Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
            client, "other@b.com", new string('x', 129)));
        Assert.AreEqual(HostCloudLocalAccountMirror.DeriveLocalUsername("other@b.com"),
            client.CurrentSession!.Identifier);
    }

    [TestMethod]
    public async Task MirrorInvalidatedCurrentSession_DoesNotReuseInvalidSession()
    {
        var service = new OfflineAccountService();
        var client = new AccountClient(service);
        Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
            client, "a@b.com", "password123"));
        var original = client.CurrentSession!;
        Assert.AreEqual(AccountOperationStatus.Succeeded,
            (await service.LogoutAsync(original.SessionToken)).Status);
        Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
            client, "a@b.com", "password123"));
        Assert.AreEqual(original.AccountId, client.CurrentSession!.AccountId);
        Assert.AreNotEqual(original.SessionToken, client.CurrentSession.SessionToken);
    }

    [TestMethod]
    public async Task MirrorStoreUnavailable_FailsWithoutClaimingSession()
    {
        var file = Path.GetTempFileName();
        try
        {
            // A file cannot be the parent directory of the account store.
            var client = new AccountClient(new OfflineAccountService(
                accountStorePath: Path.Combine(file, "accounts.json")));
            Assert.IsFalse(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                client, "a@b.com", "password123"));
            Assert.IsNull(client.CurrentSession);
            Assert.IsFalse(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                client, "a@b.com", "password123"));
            Assert.IsNull(client.CurrentSession);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public async Task MirrorPasswordRecoveryWriteFailure_DoesNotChangeExistingCredentials()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "accounts.json");
            var service = new OfflineAccountService(accountStorePath: path);
            var client = new AccountClient(service);
            Assert.IsTrue(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                client, "a@b.com", "password123"));
            var original = client.CurrentSession!;
            await client.LogoutAsync();
            // Make the temporary save path unwritable without deleting the old store.
            Directory.CreateDirectory(path + ".tmp");
            Assert.IsFalse(await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                client, "a@b.com", "new-password123"));
            Assert.IsNull(client.CurrentSession);
            var oldLogin = await client.LoginAsync(AccountChannel.Username,
                original.Identifier, "password123");
            Assert.AreEqual(AccountOperationStatus.Succeeded, oldLogin.Status);
            Assert.AreEqual(original.AccountId, client.CurrentSession!.AccountId);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

}
