using System.Net;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

/// <summary>
/// PC-20 offline landing: environment composition must never silently fall
/// back to the demo, status/audit text must never carry the key or endpoint
/// path/query, and a stub HTTP endpoint must work through the real Host
/// dialogue entry. No network is touched; all handlers are stubs.
/// </summary>
[TestClass]
public sealed class HostAiCandidateCompositionTests
{
    private const string SecretSentinel = "SENTINEL-SECRET-KEY-9f3a";
    private const string PathSentinel = "SENTINEL-PATH-7b1c";
    private const string QuerySentinel = "SENTINEL-QUERY-5d2e";

    private sealed class StubHandler(
        HttpStatusCode status = HttpStatusCode.OK,
        string body = "",
        TimeSpan delay = default) : HttpMessageHandler
    {
        public int CallCount { get; private set; }
        public string? LastBody { get; private set; }
        public string? LastAuthorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            LastAuthorization = request.Headers.Authorization?.ToString();
            LastBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            if (delay > TimeSpan.Zero)
                await Task.Delay(delay, cancellationToken);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class RecordingJournalSink : IAtcSessionEventJournalSink
    {
        public List<AtcSessionEvent> Events { get; } = [];

        public bool TryAppend(AtcSessionEvent item, out string errorCode)
        {
            Events.Add(item);
            errorCode = string.Empty;
            return true;
        }
    }

    private static Func<string, string?> Env(Dictionary<string, string> values) =>
        name => values.TryGetValue(name, out var value) ? value : null;

    private static Dictionary<string, string> ValidEnv() => new()
    {
        ["CHINESE_ATC_AI_MODEL"] = "test-model",
        ["CHINESE_ATC_AI_ENDPOINT"] =
            $"https://ai.example.test/{PathSentinel}/chat/completions",
        ["CHINESE_ATC_AI_API_KEY"] = SecretSentinel
    };

    private static string ChatBody(string candidateJson) =>
        JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { content = candidateJson } } }
        });

    [TestMethod]
    public void NoVariables_ExplicitOfflineDemo()
    {
        var composition = HostAiCandidateCompositionFactory.Create(Env([]));

        Assert.AreEqual(HostAiCandidateMode.OfflineDemo, composition.Mode);
        Assert.IsInstanceOfType<DemoAiIntentCandidateProvider>(composition.Provider);
        Assert.AreEqual("AI 候选（离线演示）", composition.CheckboxLabel);
        StringAssert.Contains(composition.SafeStatusText, "离线演示");
        StringAssert.Contains(composition.SafeStatusText, "不是真实模型");
        Assert.AreEqual(0, composition.Issues.Count);
    }

    [TestMethod]
    public void CompleteHttp_StatusSafeAndTimeoutSynced()
    {
        var env = ValidEnv();
        env["CHINESE_ATC_AI_TIMEOUT_SECONDS"] = "7";
        var handler = new StubHandler();
        using var http = new HttpClient(handler);

        var composition = HostAiCandidateCompositionFactory.Create(Env(env), http);

        Assert.AreEqual(HostAiCandidateMode.HttpOpenAiCompatible, composition.Mode);
        Assert.AreEqual("http-chat:test-model", composition.Provider!.ProviderId);
        Assert.AreEqual("AI 候选（真实端点）", composition.CheckboxLabel);
        Assert.AreEqual(TimeSpan.FromSeconds(7), composition.ProviderTimeout);
        Assert.AreEqual(7, composition.Settings!.TimeoutSeconds);
        StringAssert.Contains(composition.SafeStatusText, "https://ai.example.test");
        StringAssert.Contains(composition.SafeStatusText, "test-model");
        StringAssert.Contains(composition.SafeStatusText, "超时 7 秒");
        StringAssert.Contains(composition.SafeStatusText, "密钥已配置");
        Assert.IsFalse(composition.SafeStatusText.Contains(SecretSentinel, StringComparison.Ordinal));
        Assert.IsFalse(composition.SafeStatusText.Contains(PathSentinel, StringComparison.Ordinal));
        Assert.AreEqual(0, handler.CallCount);
    }

    [TestMethod]
    public void Defaults_EndpointAndKeyVariableAndTimeout()
    {
        var composition = HostAiCandidateCompositionFactory.Create(Env(new()
        {
            ["CHINESE_ATC_AI_MODEL"] = "test-model",
            ["CHINESE_ATC_AI_API_KEY"] = SecretSentinel
        }));

        Assert.AreEqual(HostAiCandidateMode.HttpOpenAiCompatible, composition.Mode);
        StringAssert.Contains(composition.SafeStatusText, "https://api.openai.com");
        Assert.AreEqual(TimeSpan.FromSeconds(10), composition.ProviderTimeout);
        Assert.AreEqual(10, composition.Settings!.TimeoutSeconds);
    }

    [TestMethod]
    public void CustomKeyVariable_IsHonored()
    {
        var env = ValidEnv();
        env.Remove("CHINESE_ATC_AI_API_KEY");
        env["CHINESE_ATC_AI_API_KEY_VARIABLE"] = "MY_OWN_KEY";
        env["MY_OWN_KEY"] = SecretSentinel;

        var composition = HostAiCandidateCompositionFactory.Create(Env(env));

        Assert.AreEqual(HostAiCandidateMode.HttpOpenAiCompatible, composition.Mode);
        Assert.AreEqual("MY_OWN_KEY", composition.Settings!.ApiKeyEnvironmentVariable);
        Assert.IsFalse(composition.SafeStatusText.Contains(SecretSentinel, StringComparison.Ordinal));
    }

    [TestMethod]
    public void AnyInvalidConfiguration_DisabledNeverDemo()
    {
        var cases = new List<Dictionary<string, string>>
        {
            // Partial intent: only one variable present.
            new() { ["CHINESE_ATC_AI_ENDPOINT"] = "https://ai.example.test/v1/chat/completions" },
            new() { ["CHINESE_ATC_AI_API_KEY_VARIABLE"] = "CHINESE_ATC_AI_API_KEY" },
            new() { ["CHINESE_ATC_AI_TIMEOUT_SECONDS"] = "5" },
            new() { ["CHINESE_ATC_AI_MODEL"] = "  " },
            new() { ["CHINESE_ATC_AI_MODEL"] = "bad model", ["CHINESE_ATC_AI_API_KEY"] = SecretSentinel },
            // Model present but key missing / blank.
            new() { ["CHINESE_ATC_AI_MODEL"] = "test-model" },
            new() { ["CHINESE_ATC_AI_MODEL"] = "test-model", ["CHINESE_ATC_AI_API_KEY"] = " " },
            // Bad key variable name.
            new()
            {
                ["CHINESE_ATC_AI_MODEL"] = "test-model",
                ["CHINESE_ATC_AI_API_KEY_VARIABLE"] = "9BAD-NAME",
                ["CHINESE_ATC_AI_API_KEY"] = SecretSentinel
            },
            // Endpoint problems.
            EndpointCase("http://ai.example.test/v1/chat/completions"),
            EndpointCase("https://user:pass@ai.example.test/v1/chat/completions"),
            EndpointCase($"https://ai.example.test/v1/chat/completions?token={QuerySentinel}"),
            EndpointCase("https://ai.example.test/v1/chat/completions#frag"),
            EndpointCase("not a url"),
            EndpointCase(""),
            // Timeout problems.
            TimeoutCase("0"), TimeoutCase("31"), TimeoutCase("abc"), TimeoutCase("1.5"),
            TimeoutCase("-3"), TimeoutCase("")
        };

        foreach (var env in cases)
        {
            var composition = HostAiCandidateCompositionFactory.Create(Env(env));
            var label = string.Join(",", env.Keys);
            Assert.AreEqual(HostAiCandidateMode.InvalidConfiguration, composition.Mode, label);
            Assert.IsNull(composition.Provider, label);
            Assert.IsFalse(composition.IsEnabled, label);
            Assert.IsTrue(composition.Issues.Count > 0, label);
            StringAssert.Contains(composition.SafeStatusText, "不会回退离线演示");
            Assert.IsFalse(composition.SafeStatusText.Contains(SecretSentinel, StringComparison.Ordinal), label);
            Assert.IsFalse(composition.SafeStatusText.Contains(QuerySentinel, StringComparison.Ordinal), label);
        }

        static Dictionary<string, string> EndpointCase(string endpoint) => new()
        {
            ["CHINESE_ATC_AI_MODEL"] = "test-model",
            ["CHINESE_ATC_AI_ENDPOINT"] = endpoint,
            ["CHINESE_ATC_AI_API_KEY"] = SecretSentinel
        };

        static Dictionary<string, string> TimeoutCase(string timeout) => new()
        {
            ["CHINESE_ATC_AI_MODEL"] = "test-model",
            ["CHINESE_ATC_AI_API_KEY"] = SecretSentinel,
            ["CHINESE_ATC_AI_TIMEOUT_SECONDS"] = timeout
        };
    }

    [TestMethod]
    public async Task StubHttp_ThroughDialogue_AcceptedAndAuditHasNoSecret()
    {
        var handler = new StubHandler(body: ChatBody(
            """{"intent":"RequestTaxi","confidence":0.92}"""));
        using var http = new HttpClient(handler);
        var composition = HostAiCandidateCompositionFactory.Create(Env(ValidEnv()), http);
        var sink = new RecordingJournalSink();
        var sessions = new HostSessionWorkspace(eventJournalSink: sink);
        sessions.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        var dialogue = new HostDialogueWorkspace(sessions);

        var result = await dialogue.SendAsync("aircraft-a",
            "CCA1234，我这边想把飞机挪一下。", byCallsign: false,
            provider: composition.Provider,
            providerTimeout: composition.ProviderTimeout);

        var evaluation = result.Routing.AiIntentCandidateEvaluation;
        Assert.IsTrue(result.Routing.IsProcessed);
        Assert.AreEqual(AiIntentCandidateStatus.Accepted, evaluation?.Status);
        Assert.AreEqual(AtcIntent.RequestTaxi, evaluation?.EffectiveIntent);
        Assert.AreEqual("http-chat:test-model", evaluation?.ProviderId);
        Assert.AreEqual(1, handler.CallCount);
        Assert.AreEqual($"Bearer {SecretSentinel}", handler.LastAuthorization);
        Assert.IsFalse(handler.LastBody!.Contains(SecretSentinel, StringComparison.Ordinal));
        StringAssert.Contains(handler.LastBody, "中文");
        StringAssert.Contains(handler.LastBody, "Ground");

        var audit = JsonSerializer.Serialize(new { evaluation, sink.Events });
        Assert.IsFalse(audit.Contains(SecretSentinel, StringComparison.Ordinal));
        Assert.IsFalse(audit.Contains(PathSentinel, StringComparison.Ordinal));
        Assert.IsFalse(audit.Contains(QuerySentinel, StringComparison.Ordinal));
        Assert.IsTrue(sink.Events.Any(item =>
            item.Type == AtcSessionEventType.AiIntentCandidateEvaluated));
    }

    [TestMethod]
    public async Task StubHttp500_FallsBackToDeterministic()
    {
        var handler = new StubHandler(HttpStatusCode.InternalServerError, "{}");
        using var http = new HttpClient(handler);
        var composition = HostAiCandidateCompositionFactory.Create(Env(ValidEnv()), http);
        var sessions = new HostSessionWorkspace();
        sessions.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        var dialogue = new HostDialogueWorkspace(sessions);

        var result = await dialogue.SendAsync("aircraft-a",
            "CCA1234，我这边想把飞机挪一下。", byCallsign: false,
            provider: composition.Provider,
            providerTimeout: composition.ProviderTimeout);

        Assert.IsTrue(result.Routing.IsProcessed);
        Assert.AreEqual(AiIntentCandidateStatus.NoCandidate,
            result.Routing.AiIntentCandidateEvaluation?.Status);
        Assert.AreEqual(AtcIntent.Unknown,
            result.Routing.AiIntentCandidateEvaluation?.EffectiveIntent);
        Assert.AreEqual(1, handler.CallCount);
    }

    [TestMethod]
    public async Task StubHttpSlow_ProviderTimeoutForwardedAndFallsBack()
    {
        var handler = new StubHandler(
            body: ChatBody("""{"intent":"RequestTaxi","confidence":0.92}"""),
            delay: TimeSpan.FromSeconds(5));
        using var http = new HttpClient(handler);
        var composition = HostAiCandidateCompositionFactory.Create(Env(ValidEnv()), http);
        var sessions = new HostSessionWorkspace();
        sessions.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        var dialogue = new HostDialogueWorkspace(sessions);

        // Short manager-side timeout proves HostDialogueWorkspace forwards it;
        // the composition value itself is covered by the factory tests.
        var result = await dialogue.SendAsync("aircraft-a",
            "CCA1234，我这边想把飞机挪一下。", byCallsign: false,
            provider: composition.Provider,
            providerTimeout: TimeSpan.FromMilliseconds(200));

        Assert.IsTrue(result.Routing.IsProcessed);
        Assert.AreEqual(AiIntentCandidateStatus.ProviderTimedOut,
            result.Routing.AiIntentCandidateEvaluation?.Status);
        Assert.AreEqual(AtcIntent.Unknown,
            result.Routing.AiIntentCandidateEvaluation?.EffectiveIntent);
    }

    [TestMethod]
    public async Task KnownIntent_HandlerNeverCalled()
    {
        var handler = new StubHandler(body: ChatBody(
            """{"intent":"RequestTaxi","confidence":0.92}"""));
        using var http = new HttpClient(handler);
        var composition = HostAiCandidateCompositionFactory.Create(Env(ValidEnv()), http);
        var sessions = new HostSessionWorkspace();
        sessions.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        var dialogue = new HostDialogueWorkspace(sessions);

        var result = await dialogue.SendAsync("aircraft-a",
            "CCA1234，申请滑行。", byCallsign: false,
            provider: composition.Provider,
            providerTimeout: composition.ProviderTimeout);

        Assert.AreEqual(AiIntentCandidateStatus.NotNeeded,
            result.Routing.AiIntentCandidateEvaluation?.Status);
        Assert.AreEqual(0, handler.CallCount);
    }

    [TestMethod]
    public async Task InvalidConfiguration_PureDeterministicDemoNotUsed()
    {
        // Model set but key missing: previously this silently became the demo,
        // which would accept "挪一下" as RequestTaxi. Now no provider exists.
        var composition = HostAiCandidateCompositionFactory.Create(Env(new()
        {
            ["CHINESE_ATC_AI_MODEL"] = "test-model"
        }));
        Assert.AreEqual(HostAiCandidateMode.InvalidConfiguration, composition.Mode);
        Assert.IsNull(composition.Provider);

        var sessions = new HostSessionWorkspace();
        sessions.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        var dialogue = new HostDialogueWorkspace(sessions);

        var result = await dialogue.SendAsync("aircraft-a",
            "CCA1234，我这边想把飞机挪一下。", byCallsign: false,
            provider: composition.Provider,
            providerTimeout: composition.ProviderTimeout);

        Assert.IsTrue(result.Routing.IsProcessed);
        Assert.IsNull(result.Routing.AiIntentCandidateEvaluation);
    }
}
