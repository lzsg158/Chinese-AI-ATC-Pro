using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class DoubaoTtsSettingsStoreTests
{
    private string _directory = string.Empty;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "dsh-doubao-tts-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private static DoubaoTtsSettings ValidApiKey() => new()
    {
        ResourceId = "volc.bigasr.sauc.duration",
        AuthMode = DoubaoTtsAuthMode.ApiKey,
        ApiKeyEnvironmentVariable = DoubaoTtsSettings.DefaultApiKeyEnvironmentVariable
    };

    [TestMethod]
    public void ValidSettingsForBothAuthModesValidate()
    {
        CollectionAssert.AreEqual(Array.Empty<string>(),
            DoubaoTtsSettingsValidator.Validate(ValidApiKey()).ToArray());

        var legacy = ValidApiKey() with
        {
            AuthMode = DoubaoTtsAuthMode.AppKeyAndAccessKey,
            AppKeyEnvironmentVariable = DoubaoTtsSettings.DefaultAppKeyEnvironmentVariable,
            AccessKeyEnvironmentVariable = DoubaoTtsSettings.DefaultAccessKeyEnvironmentVariable
        };
        CollectionAssert.AreEqual(Array.Empty<string>(),
            DoubaoTtsSettingsValidator.Validate(legacy).ToArray());
    }

    [TestMethod]
    public void OnlyOfficialEndpointIsAccepted()
    {
        Assert.IsTrue(DoubaoTtsSettingsValidator.IsOfficialEndpoint(DoubaoTtsSettings.DefaultEndpoint));
        Assert.IsFalse(DoubaoTtsSettingsValidator.IsOfficialEndpoint(
            "wss://openspeech.bytedance.com/api/v3/tts/bidirection?token=oops"));
        Assert.IsFalse(DoubaoTtsSettingsValidator.IsOfficialEndpoint(
            "wss://user:pass@openspeech.bytedance.com/api/v3/tts/bidirection"));
        Assert.IsFalse(DoubaoTtsSettingsValidator.IsOfficialEndpoint(
            "wss://attacker.example/api/v3/tts/bidirection"));
        Assert.IsFalse(DoubaoTtsSettingsValidator.IsOfficialEndpoint(
            "https://openspeech.bytedance.com/api/v3/tts/bidirection"));
        Assert.IsFalse(DoubaoTtsSettingsValidator.IsOfficialEndpoint(null));
    }

    [TestMethod]
    public void RawCredentialInEnvironmentFieldIsRejected()
    {
        var settings = ValidApiKey() with { ApiKeyEnvironmentVariable = "sk-live-very-secret" };
        var issues = DoubaoTtsSettingsValidator.Validate(settings);
        Assert.IsTrue(issues.Count > 0);
        Assert.IsTrue(issues.Any(i => i.Contains("DOUBAO_TTS_", StringComparison.Ordinal)));
        Assert.IsFalse(issues.Any(i => i.Contains("sk-live", StringComparison.Ordinal)));

        var same = ValidApiKey() with
        {
            AuthMode = DoubaoTtsAuthMode.AppKeyAndAccessKey,
            AppKeyEnvironmentVariable = "DOUBAO_TTS_SHARED",
            AccessKeyEnvironmentVariable = "DOUBAO_TTS_SHARED"
        };
        Assert.IsTrue(DoubaoTtsSettingsValidator.Validate(same).Count > 0);
    }

    [TestMethod]
    public void SaveAndLoadKeepOnlyNonSecretSettings()
    {
        var store = new DoubaoTtsSettingsStore();
        var path = Path.Combine(_directory, "doubao-tts.json");
        var settings = ValidApiKey() with { ResourceId = "volc.test.resource" };

        var saved = store.Save(path, settings);
        Assert.IsTrue(saved.IsSaved);
        var text = File.ReadAllText(path);
        StringAssert.Contains(text, "volc.test.resource");
        StringAssert.Contains(text, "DOUBAO_TTS_API_KEY");
        Assert.IsFalse(text.Contains("sk-", StringComparison.OrdinalIgnoreCase));

        var loaded = store.Load(path);
        Assert.IsTrue(loaded.IsLoaded);
        Assert.IsNotNull(loaded.Settings);
        Assert.AreEqual(settings.ResourceId, loaded.Settings!.ResourceId);
        Assert.AreEqual(DoubaoTtsAuthMode.ApiKey, loaded.Settings.AuthMode);
        Assert.AreEqual("DOUBAO_TTS_API_KEY", loaded.Settings.ApiKeyEnvironmentVariable);
    }

    [TestMethod]
    public void MissingMalformedOversizedAndInvalidFilesAreRejectedSafely()
    {
        var store = new DoubaoTtsSettingsStore();
        var missing = store.Load(Path.Combine(_directory, "missing.json"));
        Assert.IsFalse(missing.IsLoaded);
        StringAssert.Contains(missing.Message, "尚未配置");

        var malformed = Path.Combine(_directory, "malformed.json");
        File.WriteAllText(malformed, "{ this is not json");
        Assert.IsFalse(store.Load(malformed).IsLoaded);

        var unknownField = Path.Combine(_directory, "unknown.json");
        File.WriteAllText(unknownField,
            "{\"version\":1,\"endpoint\":\"wss://openspeech.bytedance.com/api/v3/tts/bidirection\",\"resourceId\":\"volc.test\",\"authMode\":\"apiKey\",\"apiKeyEnvironmentVariable\":\"DOUBAO_TTS_API_KEY\",\"secretValue\":\"do-not-accept\"}");
        Assert.IsFalse(store.Load(unknownField).IsLoaded);

        var oversized = Path.Combine(_directory, "oversized.json");
        File.WriteAllText(oversized, new string('x', DoubaoTtsSettingsStore.MaxFileBytes + 1));
        Assert.IsFalse(store.Load(oversized).IsLoaded);

        var invalidPath = Path.Combine(_directory, "invalid.json");
        var invalid = store.Save(invalidPath, ValidApiKey() with { ApiKeyEnvironmentVariable = "sk-not-an-env-name" });
        Assert.IsFalse(invalid.IsSaved);
        Assert.IsFalse(File.Exists(invalidPath));
    }

    [TestMethod]
    public void AuthorizedVoiceTypesAreValidatedAndPersisted()
    {
        var settings = ValidApiKey() with
        {
            AuthorizedVoiceTypes = new[] { "zh_female_test", "zh_male_test" }
        };
        CollectionAssert.AreEqual(Array.Empty<string>(), DoubaoTtsSettingsValidator.Validate(settings).ToArray());

        var file = Path.Combine(_directory, "tts.json");
        Assert.IsTrue(new DoubaoTtsSettingsStore().Save(file, settings).IsSaved);
        var loaded = new DoubaoTtsSettingsStore().Load(file);
        Assert.IsTrue(loaded.IsLoaded);
        CollectionAssert.AreEqual(settings.AuthorizedVoiceTypes, loaded.Settings!.AuthorizedVoiceTypes);

        var invalid = settings with { AuthorizedVoiceTypes = new[] { "bad voice" } };
        Assert.IsTrue(DoubaoTtsSettingsValidator.Validate(invalid).Any(i => i.Contains("音色 ID", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void SeatAssignmentsRequireAllowedVoicesAndUniqueKeys()
    {
        var settings = ValidApiKey() with
        {
            AuthorizedVoiceTypes = new[] { "zh_female_test", "zh_male_test" },
            VoiceAssignments = new[]
            {
                new TtsVoiceAssignment { Role = AudioRole.AtcController, Station = AtcStation.ClearanceDelivery, VoiceType = "zh_female_test", Volume = 85, Speed = 1.1, Style = "calm" },
                new TtsVoiceAssignment { Role = AudioRole.AtcController, Station = AtcStation.Tower, VoiceType = "zh_male_test", Volume = 90, Speed = 1.0 },
                new TtsVoiceAssignment { Role = AudioRole.Purser, Station = AtcStation.Unknown, VoiceType = "zh_female_test", Volume = 75, Speed = 1.0 }
            }
        };
        CollectionAssert.AreEqual(Array.Empty<string>(), DoubaoTtsSettingsValidator.Validate(settings).ToArray());

        var file = Path.Combine(_directory, "tts.json");
        Assert.IsTrue(new DoubaoTtsSettingsStore().Save(file, settings).IsSaved);
        var loaded = new DoubaoTtsSettingsStore().Load(file);
        Assert.IsTrue(loaded.IsLoaded);
        Assert.AreEqual(3, loaded.Settings!.VoiceAssignments.Length);
        Assert.AreEqual(AtcStation.Tower, loaded.Settings.VoiceAssignments[1].Station);
        Assert.AreEqual(1.1, loaded.Settings.VoiceAssignments[0].Speed);

        var unknownVoice = settings with
        {
            VoiceAssignments = new[] { settings.VoiceAssignments[0] with { VoiceType = "not_allowed" } }
        };
        Assert.IsTrue(DoubaoTtsSettingsValidator.Validate(unknownVoice).Any(i => i.Contains("授权清单", StringComparison.Ordinal)));

        var duplicate = settings with
        {
            VoiceAssignments = new[] { settings.VoiceAssignments[0], settings.VoiceAssignments[0] with { VoiceType = "zh_male_test" } }
        };
        Assert.IsTrue(DoubaoTtsSettingsValidator.Validate(duplicate).Any(i => i.Contains("重复", StringComparison.Ordinal)));

        var stationOnCabin = settings with
        {
            VoiceAssignments = new[] { settings.VoiceAssignments[2] with { Station = AtcStation.Tower } }
        };
        Assert.IsTrue(DoubaoTtsSettingsValidator.Validate(stationOnCabin).Any(i => i.Contains("非管制角色", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void StatusNeverClaimsCloudAvailabilityFromLocalConfiguration()
    {
        var valid = ValidApiKey() with
        {
            AuthorizedVoiceTypes = new[] { "zh_female_test" },
            VoiceAssignments = new[]
            {
                new TtsVoiceAssignment { Role = AudioRole.AtcController, Station = AtcStation.Tower, VoiceType = "zh_female_test" }
            }
        };
        var status = DoubaoTtsStatusEvaluator.Evaluate(valid, credentialsPresent: true);
        Assert.IsTrue(status.IsLocallyValid);
        Assert.IsTrue(status.CredentialsPresent);
        Assert.AreEqual(1, status.AuthorizedVoiceCount);
        Assert.AreEqual(1, status.AssignmentCount);
        Assert.AreEqual("未验证", status.ModelAvailability);
        Assert.AreEqual("未验证", status.VoiceAvailability);
        Assert.AreEqual("未知", status.QuotaStatus);
        Assert.IsTrue(status.Message.Contains("未验证", StringComparison.Ordinal));

        var invalid = valid with { Endpoint = "wss://evil.example/api/v3/tts/bidirection" };
        var rejected = DoubaoTtsStatusEvaluator.Evaluate(invalid, credentialsPresent: false);
        Assert.IsFalse(rejected.IsLocallyValid);
        Assert.AreEqual("未知", rejected.QuotaStatus);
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
