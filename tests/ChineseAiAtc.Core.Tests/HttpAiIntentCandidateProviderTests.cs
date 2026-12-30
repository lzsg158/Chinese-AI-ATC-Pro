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
        public int CallCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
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

    [TestMethod]
    public void RequestCarriesChineseContextWithoutCallsignOrKeyInBody()
    {
        var handler = new StubHandler(HttpStatusCode.OK,
            """{"choices":[{"message":{"content":"{\"intent\":\"RequestTaxi\",\"confidence\":0.9}"}}]}""");
        using var http = new HttpClient(handler);
        var provider = new HttpAiIntentCandidateProvider(Settings, http, _ => "secret-key");
        var context = new AiIntentCandidateContext
        {
            PilotMessage = "我这边想把飞机挪一下。",
            AircraftCallsign = "CCA9999",
            ActiveStation = AtcStation.Ground,
            CurrentFlightPhase = FlightPhase.Parked,
            Language = AtcPhraseologyLanguage.Chinese
        };

        var candidate = provider.TryGetCandidateAsync(context).GetAwaiter().GetResult();

        Assert.IsNotNull(candidate);
        var body = handler.LastBody!;
        StringAssert.Contains(body, "中文");
        StringAssert.Contains(body, "RequestTaxi");
        StringAssert.Contains(body, "Ground");
        StringAssert.Contains(body, "Parked");
        StringAssert.Contains(body, "挪一下");
        // The session callsign is never sent as context, and the key only
        // travels in the Authorization header, never in the body.
        Assert.IsFalse(body.Contains("CCA9999", StringComparison.Ordinal));
        Assert.IsFalse(body.Contains("secret-key", StringComparison.Ordinal));
    }

    [TestMethod]
    public void StrictCandidateTypingRejectsWholeCandidate()
    {
        foreach (var content in new[]
                 {
                     // Wrong JSON types must not be silently dropped.
                     "{\"intent\":\"ReportAltitude\",\"altitudeFeet\":\"3000\",\"confidence\":0.9}",
                     "{\"intent\":\"ReportAltitude\",\"confidence\":\"0.9\"}",
                     "{\"intent\":\"RequestTaxi\",\"runway\":36,\"confidence\":0.9}",
                     "{\"intent\":\"RequestTaxi\",\"callsign\":1234,\"confidence\":0.9}",
                     // Confidence is required.
                     "{\"intent\":\"RequestTaxi\"}",
                     "{\"intent\":\"RequestTaxi\",\"confidence\":null}",
                     // Intent must be an enum name, never a number/numeric string/Unknown.
                     "{\"intent\":3,\"confidence\":0.9}",
                     "{\"intent\":\"3\",\"confidence\":0.9}",
                     "{\"intent\":\"Unknown\",\"confidence\":0.9}"
                 })
        {
            var body = "{\"choices\":[{\"message\":{\"content\":\"" +
                       content.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"}}]}";
            using var http = new HttpClient(new StubHandler(HttpStatusCode.OK, body));
            var provider = new HttpAiIntentCandidateProvider(Settings, http, _ => "key");
            Assert.IsNull(provider.TryGetCandidateAsync(Context).GetAwaiter().GetResult(), content);
        }
    }

    [TestMethod]
    public void FencedCandidateStillParsesAndMissingKeyNeverCallsHandler()
    {
        var fenced = new StubHandler(HttpStatusCode.OK,
            """{"choices":[{"message":{"content":"```json\n{\"intent\":\"RequestTaxi\",\"confidence\":0.9}\n```"}}]}""");
        using var http = new HttpClient(fenced);
        var provider = new HttpAiIntentCandidateProvider(Settings, http, _ => "key");
        Assert.AreEqual(AtcIntent.RequestTaxi,
            provider.TryGetCandidateAsync(Context).GetAwaiter().GetResult()?.Intent);

        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        using var http2 = new HttpClient(handler);
        var noKey = new HttpAiIntentCandidateProvider(Settings, http2, _ => null);
        Assert.IsNull(noKey.TryGetCandidateAsync(Context).GetAwaiter().GetResult());
        Assert.AreEqual(0, handler.CallCount);
    }

    [TestMethod]
    public void ValidatorRejectsEndpointCredentialsQueryFragmentAndLongTimeout()
    {
        foreach (var settings in new[]
                 {
                     Settings with { Endpoint = "https://user:pass@ai.example.test/v1" },
                     Settings with { Endpoint = "https://ai.example.test/v1?token=x" },
                     Settings with { Endpoint = "https://ai.example.test/v1#frag" },
                     Settings with { Endpoint = "http://ai.example.test/v1" },
                     Settings with { TimeoutSeconds = 31 },
                     Settings with { TimeoutSeconds = 0 }
                 })
        {
            Assert.IsTrue(AiProviderSettingsValidator.Validate(settings).Count > 0,
                settings.Endpoint);
            Assert.ThrowsException<ArgumentException>(() =>
                new HttpAiIntentCandidateProvider(settings));
        }
        Assert.AreEqual(0, AiProviderSettingsValidator.Validate(Settings).Count);
    }
}
