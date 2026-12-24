using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAircraftProfileWorkspaceTests
{
    private static string NewFile() =>
        Path.Combine(
            Directory.CreateTempSubdirectory("ATC aircraft profiles ").FullName,
            HostAircraftProfileWorkspace.FileName);

    private static void DeleteDirectory(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (directory is not null && Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private static AircraftCapabilityProfile SampleProfile() => new()
    {
        AircraftType = "B738",
        Category = AircraftAddonCategory.Paid,
        PaidLicenceConfirmed = true,
        ModifiedCompatibilityVerified = true,
        Capabilities = new Dictionary<AircraftCapability, AircraftCapabilityState>
        {
            [AircraftCapability.Fms] = AircraftCapabilityState.Available,
            [AircraftCapability.Radio] = AircraftCapabilityState.Unavailable,
            [AircraftCapability.Autopilot] = AircraftCapabilityState.Available
        },
        GenericCapabilities = new Dictionary<AircraftCapability, AircraftCapabilityState>
        {
            [AircraftCapability.Fms] = AircraftCapabilityState.Unavailable,
            [AircraftCapability.Radio] = AircraftCapabilityState.Available
        }
    };

    [TestMethod]
    public void SaveThenLoad_RoundTripsDeclarationWithoutPersistingAuthorizationFlags()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostAircraftProfileWorkspace(path);
            workspace.Load();
            workspace.Save("  PMDG 737  ", SampleProfile());

            StringAssert.Contains(workspace.LoadStatus, "未保存付费授权");
            var json = File.ReadAllText(path);
            Assert.IsFalse(json.Contains("paidLicenceConfirmed", StringComparison.Ordinal));
            Assert.IsFalse(json.Contains("modifiedCompatibilityVerified", StringComparison.Ordinal));

            var reopened = new HostAircraftProfileWorkspace(path);
            reopened.Load();
            var loaded = reopened.Find("pmdg 737");

            Assert.IsNotNull(loaded);
            Assert.AreEqual("B738", loaded.AircraftType);
            Assert.AreEqual(AircraftAddonCategory.Paid, loaded.Category);
            Assert.IsFalse(loaded.PaidLicenceConfirmed);
            Assert.IsFalse(loaded.ModifiedCompatibilityVerified);
            Assert.AreEqual(AircraftCapabilityState.Available, loaded.Capabilities![AircraftCapability.Fms]);
            Assert.AreEqual(AircraftCapabilityState.Unavailable, loaded.Capabilities[AircraftCapability.Radio]);
            Assert.AreEqual(AircraftCapabilityState.Unavailable, loaded.GenericCapabilities![AircraftCapability.Fms]);
            Assert.AreEqual(AircraftCapabilityState.Available, loaded.GenericCapabilities[AircraftCapability.Radio]);
            Assert.IsTrue(reopened.HasProfile("PMDG 737"));
            Assert.AreEqual(1, reopened.ProfileCount);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Load_InvalidOrOversizedEntries_AreIgnored()
    {
        var path = NewFile();
        try
        {
            File.WriteAllText(path, """
                {
                  "version": 1,
                  "profiles": [
                    { "title": "Valid", "category": "Default", "capabilities": [] },
                    { "title": "BadCategory", "category": 99, "capabilities": [] },
                    { "title": "BadState", "category": "Default",
                      "capabilities": [{ "capability": "Fms", "specific": 99, "generic": "Unknown" }] },
                    { "title": "BadDuplicate", "category": "Default",
                      "capabilities": [
                        { "capability": "Fms", "specific": "Available", "generic": "Unknown" },
                        { "capability": "Fms", "specific": "Unavailable", "generic": "Unknown" }
                      ] },
                    { "title": "TooLong", "category": "Default", "aircraftType": "CONTROL\u0001",
                      "capabilities": [] }
                  ]
                }
                """);
            var workspace = new HostAircraftProfileWorkspace(path);
            workspace.Load();

            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.AreEqual(1, workspace.ProfileCount);
            Assert.IsNotNull(workspace.Find("Valid"));
            Assert.IsNull(workspace.Find("BadCategory"));
            Assert.IsNull(workspace.Find("BadState"));
            Assert.IsNull(workspace.Find("BadDuplicate"));
            Assert.IsNull(workspace.Find("TooLong"));

            File.WriteAllText(path, new string(' ', 300 * 1024));
            workspace.Load();
            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.AreEqual(0, workspace.ProfileCount);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Load_UnknownMembers_AreRejected()
    {
        var path = NewFile();
        try
        {
            File.WriteAllText(path, """
                { "version": 1, "profiles": [], "unexpected": true }
                """);
            var workspace = new HostAircraftProfileWorkspace(path);
            workspace.Load();

            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.AreEqual(0, workspace.ProfileCount);
            StringAssert.Contains(workspace.LoadStatus, "读取机模档案失败");
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Save_RejectsInvalidInputAndProfileLimit()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostAircraftProfileWorkspace(path);
            workspace.Load();

            Assert.ThrowsException<ArgumentException>(() => workspace.Save(" ", SampleProfile()));
            Assert.ThrowsException<ArgumentException>(() => workspace.Save(new string('x', 257), SampleProfile()));
            Assert.ThrowsException<ArgumentException>(() => workspace.Save("BadCategory",
                SampleProfile() with { Category = (AircraftAddonCategory)99 }));
            Assert.ThrowsException<ArgumentException>(() => workspace.Save("BadCapability",
                SampleProfile() with
                {
                    Capabilities = new Dictionary<AircraftCapability, AircraftCapabilityState>
                    {
                        [(AircraftCapability)99] = AircraftCapabilityState.Available
                    }
                }));

            for (var i = 0; i < HostAircraftProfileWorkspace.MaxProfiles; i++)
                workspace.Save($"Aircraft {i}", SampleProfile());

            Assert.ThrowsException<InvalidOperationException>(() =>
                workspace.Save("OneTooMany", SampleProfile()));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Delete_RemovesPersistedProfile()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostAircraftProfileWorkspace(path);
            workspace.Load();
            workspace.Save("ToDelete", SampleProfile());

            Assert.IsTrue(workspace.Delete("todelete"));
            Assert.IsFalse(workspace.HasProfile("ToDelete"));
            Assert.IsFalse(workspace.Delete("ToDelete"));

            var reopened = new HostAircraftProfileWorkspace(path);
            reopened.Load();
            Assert.AreEqual(0, reopened.ProfileCount);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }
}
