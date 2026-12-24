using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostSimBriefSettingsWorkspaceTests
{
    private static string NewFile() =>
        Path.Combine(
            Directory.CreateTempSubdirectory("ATC simbrief settings ").FullName,
            HostSimBriefSettingsWorkspace.FileName);

    private static void DeleteDirectory(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (directory is not null && Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public void Load_MissingFile_UsesEmptyWithoutWarning()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostSimBriefSettingsWorkspace(path);

            workspace.Load();

            Assert.IsFalse(workspace.HadLoadWarning);
            Assert.IsFalse(workspace.HasStoredUsername);
            Assert.AreEqual(string.Empty, workspace.Username);
            Assert.IsFalse(File.Exists(path));
            StringAssert.Contains(workspace.LoadStatus, "未发现");
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void SaveThenLoad_RoundTripsUsername()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostSimBriefSettingsWorkspace(path);
            workspace.SaveUsername("  pilot-01  ");

            Assert.AreEqual("pilot-01", workspace.Username);
            Assert.IsTrue(File.Exists(path));

            var reopened = new HostSimBriefSettingsWorkspace(path);
            reopened.Load();

            Assert.IsFalse(reopened.HadLoadWarning);
            Assert.IsTrue(reopened.HasStoredUsername);
            Assert.AreEqual("pilot-01", reopened.Username);
            StringAssert.Contains(reopened.LoadStatus, "已读取");
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Save_OnlyWritesUsernameAndNeverStoresSecretsOrConsent()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostSimBriefSettingsWorkspace(path);
            workspace.SaveUsername("pilot-01");

            var json = File.ReadAllText(path);

            StringAssert.Contains(json, "\"version\": 1");
            StringAssert.Contains(json, "\"username\": \"pilot-01\"");
            Assert.IsFalse(json.Contains("password", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(json.Contains("authorization", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(json.Contains("consent", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Save_RejectsBlankControlAndOverlongUsername()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostSimBriefSettingsWorkspace(path);

            Assert.ThrowsException<ArgumentException>(() => workspace.SaveUsername("   "));
            Assert.ThrowsException<ArgumentException>(() => workspace.SaveUsername("pi\nlot"));
            Assert.ThrowsException<ArgumentException>(
                () => workspace.SaveUsername(new string('a', 129)));
            Assert.IsFalse(File.Exists(path));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Clear_RemovesSavedUsername()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostSimBriefSettingsWorkspace(path);
            workspace.SaveUsername("pilot-01");

            workspace.Clear();

            Assert.IsFalse(workspace.HasStoredUsername);
            Assert.AreEqual(string.Empty, workspace.Username);
            Assert.IsFalse(File.Exists(path));
            StringAssert.Contains(workspace.LoadStatus, "已清除");
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Load_InvalidJson_IgnoresUsernameAndWarns()
    {
        var path = NewFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{ not valid json");
            var workspace = new HostSimBriefSettingsWorkspace(path);

            workspace.Load();

            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.IsFalse(workspace.HasStoredUsername);
            StringAssert.Contains(workspace.LoadStatus, "读取 SimBrief 账号设置失败");
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Load_UnsupportedVersion_IgnoresUsernameAndWarns()
    {
        var path = NewFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, """{ "version": 99, "username": "pilot-01" }""");
            var workspace = new HostSimBriefSettingsWorkspace(path);

            workspace.Load();

            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.IsFalse(workspace.HasStoredUsername);
            StringAssert.Contains(workspace.LoadStatus, "版本不受支持");
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Load_InvalidUsername_IgnoresItAndWarns()
    {
        var path = NewFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, $$"""{ "version": 1, "username": "{{new string('a', 129)}}" }""");
            var workspace = new HostSimBriefSettingsWorkspace(path);

            workspace.Load();

            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.IsFalse(workspace.HasStoredUsername);
            StringAssert.Contains(workspace.LoadStatus, "用户名无效");
        }
        finally
        {
            DeleteDirectory(path);
        }
    }
}
