using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAudioSettingsWorkspaceTests
{
    private static string NewFile() =>
        Path.Combine(
            Directory.CreateTempSubdirectory("ATC audio settings ").FullName,
            HostAudioSettingsWorkspace.FileName);

    private static void DeleteDirectory(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (directory is not null && Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public void Load_MissingFile_UsesDefaultsWithoutWarning()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostAudioSettingsWorkspace(path);

            workspace.Load();

            Assert.IsFalse(workspace.HadLoadWarning);
            Assert.IsFalse(File.Exists(path));
            StringAssert.Contains(workspace.LoadStatus, "默认值");
            foreach (var profile in workspace.Settings.Snapshot())
            {
                Assert.IsNull(profile.VoiceId);
                Assert.AreEqual(80, profile.Volume);
                Assert.AreEqual(1.0, profile.Speed);
            }
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void SaveThenLoad_RoundTripsPerRoleProfiles()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostAudioSettingsWorkspace(path);
            Assert.IsTrue(workspace.Settings.UpdateProfile(new AudioRoleProfile
            {
                Role = AudioRole.AtcController,
                VoiceId = "atc-voice",
                ChineseVoiceId = "atc-zh",
                EnglishVoiceId = "atc-en",
                Volume = 92,
                Speed = 1.1,
                Style = "calm",
                OutputChannel = "  radio-a  "
            }).IsUpdated);
            Assert.IsTrue(workspace.Settings.UpdateProfile(new AudioRoleProfile
            {
                Role = AudioRole.CabinCrew,
                VoiceId = "cabin-voice",
                Volume = 55,
                Speed = 0.9,
                Style = "warm"
            }).IsUpdated);

            workspace.Save();

            Assert.IsTrue(File.Exists(path));
            var reopened = new HostAudioSettingsWorkspace(path);
            reopened.Load();

            Assert.IsFalse(reopened.HadLoadWarning);
            StringAssert.Contains(reopened.LoadStatus, "已读取");
            var atc = reopened.Settings.GetProfile(AudioRole.AtcController)!;
            var cabin = reopened.Settings.GetProfile(AudioRole.CabinCrew)!;
            Assert.AreEqual("atc-voice", atc.VoiceId);
            Assert.AreEqual("atc-zh", atc.ChineseVoiceId);
            Assert.AreEqual("atc-en", atc.EnglishVoiceId);
            Assert.AreEqual(92, atc.Volume);
            Assert.AreEqual(1.1, atc.Speed);
            Assert.AreEqual("calm", atc.Style);
            Assert.AreEqual("radio-a", atc.OutputChannel);
            Assert.AreEqual("cabin-voice", cabin.VoiceId);
            Assert.AreEqual(55, cabin.Volume);
            Assert.AreEqual(0.9, cabin.Speed);
            Assert.AreEqual("warm", cabin.Style);
            Assert.IsNull(reopened.Settings.GetProfile(AudioRole.Captain)!.VoiceId);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Load_InvalidJson_UsesDefaultsAndWarns()
    {
        var path = NewFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{ this is not valid json");
            var workspace = new HostAudioSettingsWorkspace(path);

            workspace.Load();

            Assert.IsTrue(workspace.HadLoadWarning);
            StringAssert.Contains(workspace.LoadStatus, "读取音频设置失败");
            Assert.IsNull(workspace.Settings.GetProfile(AudioRole.AtcController)!.VoiceId);
            Assert.AreEqual(80, workspace.Settings.GetProfile(AudioRole.AtcController)!.Volume);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [TestMethod]
    public void Load_InvalidProfile_IsSkippedWhileValidProfilesLoad()
    {
        var path = NewFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, """
                {
                  "version": 1,
                  "profiles": [
                    {
                      "role": "AtcController",
                      "voiceId": "atc-voice",
                      "volume": 95,
                      "speed": 1.1,
                      "style": "calm"
                    },
                    {
                      "role": "Captain",
                      "voiceId": "captain-voice",
                      "volume": 200,
                      "speed": 1.0,
                      "style": null
                    }
                  ]
                }
                """);
            var workspace = new HostAudioSettingsWorkspace(path);

            workspace.Load();

            Assert.IsTrue(workspace.HadLoadWarning);
            StringAssert.Contains(workspace.LoadStatus, "Captain");
            Assert.AreEqual("atc-voice", workspace.Settings.GetProfile(AudioRole.AtcController)!.VoiceId);
            Assert.IsNull(workspace.Settings.GetProfile(AudioRole.Captain)!.VoiceId);
            Assert.AreEqual(80, workspace.Settings.GetProfile(AudioRole.Captain)!.Volume);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }
}
