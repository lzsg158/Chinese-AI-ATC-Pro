using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostDoubaoSttSettingsWorkspaceTests
{
    private string _directory = string.Empty;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "atc-host-doubao-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private static DoubaoSttSettings Settings() => new()
    {
        ResourceId = "volc.test.stt",
        AuthMode = DoubaoSttAuthMode.ApiKey,
        ApiKeyEnvironmentVariable = "DOUBAO_STT_API_KEY"
    };

    [TestMethod]
    public void WorkspaceUsesExpectedDefaultPath()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(root))
            Assert.Inconclusive("当前环境没有本地应用数据目录。");

        var path = HostDoubaoSttSettingsWorkspace.DefaultFilePath;
        StringAssert.EndsWith(path, Path.Combine("ChineseAiAtcPro", "doubao-stt-settings.json"));
        Assert.IsTrue(Path.IsPathFullyQualified(path));
    }

    [TestMethod]
    public void SaveLoadAndCredentialPresenceNeverExposeSecretValues()
    {
        var path = Path.Combine(_directory, "settings.json");
        var workspace = new HostDoubaoSttSettingsWorkspace(path);
        var variableName = "DOUBAO_STT_TEST_" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        var settings = Settings() with { ApiKeyEnvironmentVariable = variableName };

        var saved = workspace.Save(settings);
        Assert.IsTrue(saved.IsSaved);
        Assert.IsFalse(File.ReadAllText(path).Contains("very-secret-value", StringComparison.Ordinal));

        var loaded = workspace.Load();
        Assert.IsTrue(loaded.IsLoaded);
        Assert.AreEqual(variableName, loaded.Settings!.ApiKeyEnvironmentVariable);

        var previous = Environment.GetEnvironmentVariable(variableName);
        try
        {
            Environment.SetEnvironmentVariable(variableName, "very-secret-value");
            var presence = workspace.CheckCredentialPresence(settings);
            Assert.AreEqual(1, presence.Count);
            Assert.AreEqual(variableName, presence[0].EnvironmentVariable);
            Assert.IsTrue(presence[0].IsSet);
            Assert.IsFalse(presence[0].ToString().Contains("very-secret-value", StringComparison.Ordinal));

            Environment.SetEnvironmentVariable(variableName, null);
            Assert.IsFalse(workspace.CheckCredentialPresence(settings)[0].IsSet);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variableName, previous);
        }
    }

    [TestMethod]
    public void LegacyModeReportsBothDistinctVariablesOnly()
    {
        var workspace = new HostDoubaoSttSettingsWorkspace(Path.Combine(_directory, "settings.json"));
        var settings = Settings() with
        {
            AuthMode = DoubaoSttAuthMode.AppKeyAndAccessKey,
            AppKeyEnvironmentVariable = "DOUBAO_STT_LEGACY_APP",
            AccessKeyEnvironmentVariable = "DOUBAO_STT_LEGACY_ACCESS"
        };

        var presence = workspace.CheckCredentialPresence(settings);
        Assert.AreEqual(2, presence.Count);
        CollectionAssert.AreEqual(
            new[] { "DOUBAO_STT_LEGACY_APP", "DOUBAO_STT_LEGACY_ACCESS" },
            presence.Select(p => p.EnvironmentVariable).ToArray());
    }
}
