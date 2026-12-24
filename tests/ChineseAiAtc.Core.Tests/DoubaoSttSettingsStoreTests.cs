using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class DoubaoSttSettingsStoreTests
{
    private string _directory = string.Empty;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "dsh-doubao-stt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private static DoubaoSttSettings ValidApiKey() => new()
    {
        ResourceId = "volc.bigasr.sauc.duration",
        AuthMode = DoubaoSttAuthMode.ApiKey,
        ApiKeyEnvironmentVariable = DoubaoSttSettings.DefaultApiKeyEnvironmentVariable
    };

    [TestMethod]
    public void ValidSettingsForBothAuthModesValidate()
    {
        CollectionAssert.AreEqual(Array.Empty<string>(),
            DoubaoSttSettingsValidator.Validate(ValidApiKey()).ToArray());

        var legacy = ValidApiKey() with
        {
            AuthMode = DoubaoSttAuthMode.AppKeyAndAccessKey,
            AppKeyEnvironmentVariable = DoubaoSttSettings.DefaultAppKeyEnvironmentVariable,
            AccessKeyEnvironmentVariable = DoubaoSttSettings.DefaultAccessKeyEnvironmentVariable
        };
        CollectionAssert.AreEqual(Array.Empty<string>(),
            DoubaoSttSettingsValidator.Validate(legacy).ToArray());
    }

    [TestMethod]
    public void OnlyOfficialEndpointIsAccepted()
    {
        Assert.IsTrue(DoubaoSttSettingsValidator.IsOfficialEndpoint(DoubaoSttSettings.DefaultEndpoint));
        Assert.IsFalse(DoubaoSttSettingsValidator.IsOfficialEndpoint(
            "wss://openspeech.bytedance.com/api/v3/sauc/bigmodel_async?token=oops"));
        Assert.IsFalse(DoubaoSttSettingsValidator.IsOfficialEndpoint(
            "wss://user:pass@openspeech.bytedance.com/api/v3/sauc/bigmodel_async"));
        Assert.IsFalse(DoubaoSttSettingsValidator.IsOfficialEndpoint(
            "wss://attacker.example/api/v3/sauc/bigmodel_async"));
        Assert.IsFalse(DoubaoSttSettingsValidator.IsOfficialEndpoint(
            "https://openspeech.bytedance.com/api/v3/sauc/bigmodel_async"));
        Assert.IsFalse(DoubaoSttSettingsValidator.IsOfficialEndpoint(null));
    }

    [TestMethod]
    public void RawCredentialInEnvironmentFieldIsRejected()
    {
        var settings = ValidApiKey() with { ApiKeyEnvironmentVariable = "sk-live-very-secret" };
        var issues = DoubaoSttSettingsValidator.Validate(settings);
        Assert.IsTrue(issues.Count > 0);
        Assert.IsTrue(issues.Any(i => i.Contains("DOUBAO_STT_", StringComparison.Ordinal)));
        Assert.IsFalse(issues.Any(i => i.Contains("sk-live", StringComparison.Ordinal)));

        var same = ValidApiKey() with
        {
            AuthMode = DoubaoSttAuthMode.AppKeyAndAccessKey,
            AppKeyEnvironmentVariable = "DOUBAO_STT_SHARED",
            AccessKeyEnvironmentVariable = "DOUBAO_STT_SHARED"
        };
        Assert.IsTrue(DoubaoSttSettingsValidator.Validate(same).Count > 0);
    }

    [TestMethod]
    public void SaveAndLoadKeepOnlyNonSecretSettings()
    {
        var store = new DoubaoSttSettingsStore();
        var path = Path.Combine(_directory, "doubao-stt.json");
        var settings = ValidApiKey() with { ResourceId = "volc.test.resource" };

        var saved = store.Save(path, settings);
        Assert.IsTrue(saved.IsSaved);
        var text = File.ReadAllText(path);
        StringAssert.Contains(text, "volc.test.resource");
        StringAssert.Contains(text, "DOUBAO_STT_API_KEY");
        Assert.IsFalse(text.Contains("sk-", StringComparison.OrdinalIgnoreCase));

        var loaded = store.Load(path);
        Assert.IsTrue(loaded.IsLoaded);
        Assert.IsNotNull(loaded.Settings);
        Assert.AreEqual(settings.ResourceId, loaded.Settings!.ResourceId);
        Assert.AreEqual(DoubaoSttAuthMode.ApiKey, loaded.Settings.AuthMode);
        Assert.AreEqual("DOUBAO_STT_API_KEY", loaded.Settings.ApiKeyEnvironmentVariable);
    }

    [TestMethod]
    public void MissingMalformedOversizedAndInvalidFilesAreRejectedSafely()
    {
        var store = new DoubaoSttSettingsStore();
        var missing = store.Load(Path.Combine(_directory, "missing.json"));
        Assert.IsFalse(missing.IsLoaded);
        StringAssert.Contains(missing.Message, "尚未配置");

        var malformed = Path.Combine(_directory, "malformed.json");
        File.WriteAllText(malformed, "{ this is not json");
        Assert.IsFalse(store.Load(malformed).IsLoaded);

        var unknownField = Path.Combine(_directory, "unknown.json");
        File.WriteAllText(unknownField,
            "{\"version\":1,\"endpoint\":\"wss://openspeech.bytedance.com/api/v3/sauc/bigmodel_async\",\"resourceId\":\"volc.test\",\"authMode\":\"apiKey\",\"apiKeyEnvironmentVariable\":\"DOUBAO_STT_API_KEY\",\"secretValue\":\"do-not-accept\"}");
        Assert.IsFalse(store.Load(unknownField).IsLoaded);

        var oversized = Path.Combine(_directory, "oversized.json");
        File.WriteAllText(oversized, new string('x', DoubaoSttSettingsStore.MaxFileBytes + 1));
        Assert.IsFalse(store.Load(oversized).IsLoaded);

        var invalidPath = Path.Combine(_directory, "invalid.json");
        var invalid = store.Save(invalidPath, ValidApiKey() with { ApiKeyEnvironmentVariable = "sk-not-an-env-name" });
        Assert.IsFalse(invalid.IsSaved);
        Assert.IsFalse(File.Exists(invalidPath));
    }

    [TestMethod]
    public void RedactorRemovesKnownCredentialsHeadersAndQuerySecrets()
    {
        var text = "Authorization: Bearer abcdef123456 X-Api-Key=sk-live-123456 "
                 + "apiKey=\"sk-live-123456\" url=https://x.test/?token=tok-123456 "
                 + "known=super-secret-value ordinary=kept";
        var redacted = SpeechSecretRedactor.Redact(text, ["super-secret-value"]);
        Assert.IsFalse(redacted.Contains("abcdef123456", StringComparison.Ordinal));
        Assert.IsFalse(redacted.Contains("sk-live-123456", StringComparison.Ordinal));
        Assert.IsFalse(redacted.Contains("tok-123456", StringComparison.Ordinal));
        Assert.IsFalse(redacted.Contains("super-secret-value", StringComparison.Ordinal));
        StringAssert.Contains(redacted, "ordinary=kept");
        StringAssert.Contains(redacted, "[REDACTED]");
    }

    [TestMethod]
    public void RedactorPreservesTextWithoutCredentials()
    {
        const string text = "语音通道启动失败：连接超时，未收到首个音频包。";
        Assert.AreEqual(text, SpeechSecretRedactor.Redact(text));
        Assert.AreEqual(string.Empty, SpeechSecretRedactor.Redact(null));
    }
}
