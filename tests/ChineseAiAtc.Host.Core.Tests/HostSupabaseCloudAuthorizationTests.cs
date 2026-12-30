using System.Net;
using System.Text;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostSupabaseCloudAuthorizationTests
{
    private const string UserId = "11111111-2222-3333-4444-555555555555";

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
}
