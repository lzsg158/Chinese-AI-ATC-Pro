using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostReadbackTriggerSettingsStoreTests
{
    private static string TempFile() =>
        Path.Combine(Path.GetTempPath(), "ChineseAiAtc.Tests", Guid.NewGuid().ToString("N"), "readback-trigger.json");

    [TestMethod]
    public void MissingFile_UsesAutomaticAndF8Defaults()
    {
        var store = new HostReadbackTriggerSettingsStore(TempFile());

        var settings = store.EnsureLoaded();

        Assert.AreEqual(ReadbackMode.Automatic, settings.Mode);
        Assert.AreEqual(FrequencyTransferMode.Automatic, settings.FrequencyTransferMode);
        Assert.AreEqual("F8", settings.PttKey);
        Assert.IsFalse(store.HadLoadWarning);
    }

    [TestMethod]
    public void SaveThenLoad_RoundTripsModesAndKey()
    {
        var path = TempFile();
        try
        {
            var store = new HostReadbackTriggerSettingsStore(path);
            store.Save(new HostReadbackTriggerSettings
            {
                Mode = ReadbackMode.PushToTalk,
                FrequencyTransferMode = FrequencyTransferMode.Manual,
                PttKey = "F10"
            });

            var reloaded = new HostReadbackTriggerSettingsStore(path);
            var settings = reloaded.EnsureLoaded();

            Assert.AreEqual(ReadbackMode.PushToTalk, settings.Mode);
            Assert.AreEqual(FrequencyTransferMode.Manual, settings.FrequencyTransferMode);
            Assert.AreEqual("F10", settings.PttKey);
            Assert.IsFalse(reloaded.HadLoadWarning);
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [TestMethod]
    public void VersionOneFile_DefaultsToAutomaticTransferMode()
    {
        var path = TempFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{\"version\":1,\"mode\":\"PushToTalk\",\"pttKey\":\"F10\"}");
            var store = new HostReadbackTriggerSettingsStore(path);

            var settings = store.EnsureLoaded();

            Assert.IsFalse(store.HadLoadWarning);
            Assert.AreEqual(ReadbackMode.PushToTalk, settings.Mode);
            Assert.AreEqual(FrequencyTransferMode.Automatic, settings.FrequencyTransferMode);
            Assert.AreEqual("F10", settings.PttKey);
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [TestMethod]
    public void InvalidTransferMode_FallsBackWithWarning()
    {
        var path = TempFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{\"version\":2,\"mode\":\"Automatic\",\"frequencyTransferMode\":99,\"pttKey\":\"F8\"}");
            var store = new HostReadbackTriggerSettingsStore(path);

            var settings = store.EnsureLoaded();

            Assert.IsTrue(store.HadLoadWarning);
            Assert.AreEqual(FrequencyTransferMode.Automatic, settings.FrequencyTransferMode);
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [TestMethod]
    public void MalformedJson_FallsBackWithWarning()
    {
        var path = TempFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{ not-json");
            var store = new HostReadbackTriggerSettingsStore(path);

            var settings = store.EnsureLoaded();

            Assert.IsTrue(store.HadLoadWarning);
            Assert.AreEqual(ReadbackMode.Automatic, settings.Mode);
            Assert.AreEqual("F8", settings.PttKey);
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [TestMethod]
    public void UnsupportedVersion_FallsBackWithWarning()
    {
        var path = TempFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{\"version\":99,\"mode\":\"PushToTalk\",\"pttKey\":\"F9\"}");
            var store = new HostReadbackTriggerSettingsStore(path);

            var settings = store.EnsureLoaded();

            Assert.IsTrue(store.HadLoadWarning);
            Assert.AreEqual("F8", settings.PttKey);
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [TestMethod]
    public void InvalidPttKey_IsRejectedAndNotSaved()
    {
        var path = TempFile();
        var store = new HostReadbackTriggerSettingsStore(path);

        Assert.ThrowsException<ArgumentException>(
            () => store.Save(new HostReadbackTriggerSettings { PttKey = "F8；命令" }));
        Assert.IsFalse(File.Exists(path));
    }

    [TestMethod]
    public void InvalidMode_IsRejected()
    {
        var store = new HostReadbackTriggerSettingsStore(TempFile());

        Assert.ThrowsException<ArgumentException>(
            () => store.Save(new HostReadbackTriggerSettings { Mode = (ReadbackMode)99 }));
    }

    [TestMethod]
    public void InvalidTransferMode_IsRejected()
    {
        var store = new HostReadbackTriggerSettingsStore(TempFile());

        Assert.ThrowsException<ArgumentException>(
            () => store.Save(new HostReadbackTriggerSettings
            {
                FrequencyTransferMode = (FrequencyTransferMode)99
            }));
    }
}
