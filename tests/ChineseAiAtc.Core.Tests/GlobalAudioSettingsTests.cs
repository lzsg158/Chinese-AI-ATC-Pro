using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class GlobalAudioSettingsTests
{
    [TestMethod]
    public void Constructor_ProvidesDefaultsForEveryRole()
    {
        var settings = new GlobalAudioSettings();

        var snapshot = settings.Snapshot();

        Assert.AreEqual(Enum.GetValues<AudioRole>().Length, snapshot.Count);
        CollectionAssert.AreEquivalent(
            Enum.GetValues<AudioRole>().ToArray(),
            snapshot.Select(profile => profile.Role).ToArray());
        foreach (var profile in snapshot)
        {
            Assert.IsNull(profile.VoiceId);
            Assert.IsNull(profile.ChineseVoiceId);
            Assert.IsNull(profile.EnglishVoiceId);
            Assert.IsNull(profile.Style);
            Assert.IsNull(profile.OutputChannel);
            Assert.AreEqual(GlobalAudioSettings.DefaultVolume, profile.Volume);
            Assert.AreEqual(GlobalAudioSettings.DefaultSpeed, profile.Speed);
        }
    }

    [TestMethod]
    public void UpdateProfile_NormalizesOptionalTextAndIsolatesRoles()
    {
        var settings = new GlobalAudioSettings();
        var originalCaptain = settings.GetProfile(AudioRole.Captain);

        var result = settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.AtcController,
            VoiceId = "  authorized-voice-id  ",
            ChineseVoiceId = "  zh-voice  ",
            EnglishVoiceId = "  en-voice  ",
            Volume = 95,
            Speed = 1.15,
            Style = "  calm  ",
            OutputChannel = "  cabin  "
        });

        Assert.IsTrue(result.IsUpdated);
        Assert.AreEqual(AudioSettingsUpdateStatus.Updated, result.Status);
        Assert.AreEqual("authorized-voice-id", result.Profile!.VoiceId);
        Assert.AreEqual("zh-voice", result.Profile.ChineseVoiceId);
        Assert.AreEqual("en-voice", result.Profile.EnglishVoiceId);
        Assert.AreEqual("calm", result.Profile.Style);
        Assert.AreEqual("cabin", result.Profile.OutputChannel);
        Assert.AreEqual("authorized-voice-id", settings.GetProfile(AudioRole.AtcController)!.VoiceId);
        Assert.AreEqual(95, settings.GetProfile(AudioRole.AtcController)!.Volume);
        Assert.AreEqual(originalCaptain, settings.GetProfile(AudioRole.Captain));

        var cleared = settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.AtcController,
            VoiceId = "   ",
            ChineseVoiceId = " ",
            EnglishVoiceId = "  ",
            Volume = 95,
            Speed = 1.15,
            Style = " ",
            OutputChannel = "   "
        });
        Assert.IsTrue(cleared.IsUpdated);
        Assert.IsNull(cleared.Profile!.VoiceId);
        Assert.IsNull(cleared.Profile.ChineseVoiceId);
        Assert.IsNull(cleared.Profile.EnglishVoiceId);
        Assert.IsNull(cleared.Profile.Style);
        Assert.IsNull(cleared.Profile.OutputChannel);
    }

    [TestMethod]
    public void UpdateProfile_AcceptsBoundaryValues()
    {
        var settings = new GlobalAudioSettings();
        const string maxVoice = "v";
        var maxVoiceId = new string('v', GlobalAudioSettings.MaxVoiceIdLength);
        var maxStyle = new string('s', GlobalAudioSettings.MaxStyleLength);
        var maxChannel = new string('c', GlobalAudioQueue.MaxOutputChannelLength);

        Assert.IsTrue(settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.Captain,
            VoiceId = maxVoiceId,
            Volume = 0,
            Speed = GlobalAudioSettings.MinSpeed,
            Style = maxStyle
        }).IsUpdated);
        Assert.IsTrue(settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.Captain,
            VoiceId = maxVoice,
            Volume = 100,
            Speed = GlobalAudioSettings.MaxSpeed,
            Style = maxStyle,
            OutputChannel = maxChannel
        }).IsUpdated);
    }

    [TestMethod]
    public void UpdateProfile_RejectsInvalidValuesWithoutMutatingExistingProfile()
    {
        var settings = new GlobalAudioSettings();
        settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.CabinCrew,
            VoiceId = "cabin-voice",
            Volume = 75,
            Speed = 1.1,
            Style = "friendly"
        });
        var before = settings.GetProfile(AudioRole.CabinCrew);

        var invalidRole = settings.UpdateProfile(new AudioRoleProfile
        {
            Role = (AudioRole)999
        });
        Assert.AreEqual(AudioSettingsUpdateStatus.InvalidRole, invalidRole.Status);

        Assert.AreEqual(
            AudioSettingsUpdateStatus.InvalidVolume,
            settings.UpdateProfile(new AudioRoleProfile { Role = AudioRole.CabinCrew, Volume = -1 }).Status);
        Assert.AreEqual(
            AudioSettingsUpdateStatus.InvalidVolume,
            settings.UpdateProfile(new AudioRoleProfile { Role = AudioRole.CabinCrew, Volume = 101 }).Status);

        foreach (var speed in new[] { 0.49, 2.01, double.NaN, double.PositiveInfinity })
        {
            Assert.AreEqual(
                AudioSettingsUpdateStatus.InvalidSpeed,
                settings.UpdateProfile(new AudioRoleProfile
                {
                    Role = AudioRole.CabinCrew,
                    Speed = speed
                }).Status);
        }

        Assert.AreEqual(
            AudioSettingsUpdateStatus.InvalidVoiceId,
            settings.UpdateProfile(new AudioRoleProfile
            {
                Role = AudioRole.CabinCrew,
                VoiceId = new string('v', GlobalAudioSettings.MaxVoiceIdLength + 1)
            }).Status);
        Assert.AreEqual(
            AudioSettingsUpdateStatus.InvalidVoiceId,
            settings.UpdateProfile(new AudioRoleProfile
            {
                Role = AudioRole.CabinCrew,
                ChineseVoiceId = new string('v', GlobalAudioSettings.MaxVoiceIdLength + 1)
            }).Status);
        Assert.AreEqual(
            AudioSettingsUpdateStatus.InvalidVoiceId,
            settings.UpdateProfile(new AudioRoleProfile
            {
                Role = AudioRole.CabinCrew,
                EnglishVoiceId = new string('v', GlobalAudioSettings.MaxVoiceIdLength + 1)
            }).Status);
        Assert.AreEqual(
            AudioSettingsUpdateStatus.InvalidStyle,
            settings.UpdateProfile(new AudioRoleProfile
            {
                Role = AudioRole.CabinCrew,
                Style = new string('s', GlobalAudioSettings.MaxStyleLength + 1)
            }).Status);
        Assert.AreEqual(
            AudioSettingsUpdateStatus.InvalidOutputChannel,
            settings.UpdateProfile(new AudioRoleProfile
            {
                Role = AudioRole.CabinCrew,
                OutputChannel = new string('c', GlobalAudioQueue.MaxOutputChannelLength + 1)
            }).Status);

        Assert.AreEqual(before, settings.GetProfile(AudioRole.CabinCrew));
        Assert.IsNull(settings.GetProfile((AudioRole)999));
        Assert.ThrowsException<ArgumentNullException>(() => settings.UpdateProfile(null));
    }

    [TestMethod]
    public void GetEffectiveVoiceId_UsesLanguageOverrideThenDefault()
    {
        var settings = new GlobalAudioSettings();
        settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.AtcController,
            VoiceId = "default-voice",
            ChineseVoiceId = "zh-voice",
            EnglishVoiceId = "  "
        });

        Assert.AreEqual("zh-voice",
            settings.GetEffectiveVoiceId(AudioRole.AtcController, AtcPhraseologyLanguage.Chinese));
        Assert.AreEqual("default-voice",
            settings.GetEffectiveVoiceId(AudioRole.AtcController, AtcPhraseologyLanguage.English));
        Assert.IsNull(settings.GetEffectiveVoiceId(AudioRole.Captain,
            AtcPhraseologyLanguage.Chinese));
        Assert.IsNull(settings.GetEffectiveVoiceId((AudioRole)999,
            AtcPhraseologyLanguage.English));

        settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.AtcController,
            VoiceId = "default-voice",
            ChineseVoiceId = "zh-voice",
            EnglishVoiceId = "en-voice"
        });
        Assert.AreEqual("en-voice",
            settings.GetEffectiveVoiceId(AudioRole.AtcController, AtcPhraseologyLanguage.English));
    }

    [TestMethod]
    public void Reset_RestoresAllDefaults()
    {
        var settings = new GlobalAudioSettings();
        settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.Purser,
            VoiceId = "purser-voice",
            Volume = 40,
            Speed = 1.3,
            Style = "warm",
            OutputChannel = "cabin"
        });

        var resetCount = settings.Reset();

        Assert.AreEqual(Enum.GetValues<AudioRole>().Length, resetCount);
        foreach (var profile in settings.Snapshot())
        {
            Assert.IsNull(profile.VoiceId);
            Assert.IsNull(profile.Style);
            Assert.IsNull(profile.OutputChannel);
            Assert.AreEqual(GlobalAudioSettings.DefaultVolume, profile.Volume);
            Assert.AreEqual(GlobalAudioSettings.DefaultSpeed, profile.Speed);
        }
    }
}
