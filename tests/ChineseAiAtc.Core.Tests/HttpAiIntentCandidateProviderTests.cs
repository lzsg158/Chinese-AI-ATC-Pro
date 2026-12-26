using System.Net;
using System.Text;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class HttpAiIntentCandidateProviderTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? LastBody { get; private set; }
        public string? LastAuthorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastAuthorization = request.Headers.Authorization?.ToString();
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }

    private static AiProviderSettings Settings => new() { Model = "test-model" };

    private static AiIntentCandidateContext Context => new()
    {
        PilotMessage = "国航一二三上升高度三千",
        AircraftCallsign = "CCA123"
    };

    [TestMethod]
    public void ValidChatCompletionReturnsStructuredCandidate()
    {
        var handler = new StubHandler(HttpStatusCode.OK,
            """{"choices":[{"message":{"role":"assistant","content":"{\"intent\":\"ReportAltitude\",\"altitudeFeet\":3000,\"confidence\":0.9}"}}]}""");
        using var http = new HttpClient(handler);
        var provider = new HttpAiIntentCandidateProvider(Settings, http, _ => "secret-key");
        var candidate = provider.TryGetCandidateAsync(Context).GetAwaiter().GetResult();
        Assert.IsNotNull(candidate);
        Assert.AreEqual(AtcIntent.ReportAltitude, candidate.Intent);
        Assert.AreEqual(3000, candidate.AltitudeFeet);
        Assert.AreEqual(0.9, candidate.Confidence);
        Assert.AreEqual("Bearer secret-key", handler.LastAuthorization);
        StringAssert.Contains(handler.LastBody!, "test-model");
    }

    [TestMethod]
    public void MissingKeyOrFailureReturnsNull()
    {
        var handler = new StubHandler(HttpStatusCode.OK,
            """{"choices":[{"message":{"content":"{\"intent\":\"ReportAltitude\"}"}}]}""");
        using var http = new HttpClient(handler);
        var noKey = new HttpAiIntentCandidateProvider(Settings, http, _ => null);
        Assert.IsNull(noKey.TryGetCandidateAsync(Context).GetAwaiter().GetResult());
        var unauthorized = new HttpAiIntentCandidateProvider(Settings,
            new HttpClient(new StubHandler(HttpStatusCode.Unauthorized, "{}")), _ => "key");
        Assert.IsNull(unauthorized.TryGetCandidateAsync(Context).GetAwaiter().GetResult());
    }

    [TestMethod]
    public void MalformedOrUnknownIntentReturnsNull()
    {
        foreach (var content in new[]
                 {
                     "not json",
                     "{\"intent\":\"NotAnIntent\",\"confidence\":0.9}",
                     "{\"intent\":\"ReportAltitude\",\"altitudeFeet\":999999,\"confidence\":0.9}",
                     "{\"intent\":\"ReportAltitude\",\"confidence\":2}"
                 })
        {
            var body = "{\"choices\":[{\"message\":{\"content\":\"" +
                       content.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"}}]}";
            using var http = new HttpClient(new StubHandler(HttpStatusCode.OK, body));
            var provider = new HttpAiIntentCandidateProvider(Settings, http, _ => "key");
            Assert.IsNull(provider.TryGetCandidateAsync(Context).GetAwaiter().GetResult(), content);
        }
    }
}
