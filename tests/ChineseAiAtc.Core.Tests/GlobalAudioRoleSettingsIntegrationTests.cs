using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class GlobalAudioRoleSettingsIntegrationTests
{
    [TestMethod]
    public void ConfiguredManagerAppliesRoleProfileSnapshotAtEnqueue()
    {
        var settings = new GlobalAudioSettings();
        Assert.IsTrue(settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.Captain,
            ChineseVoiceId = "zh-captain",
            EnglishVoiceId = "en-captain",
            Volume = 65,
            Speed = 1.2,
            Style = "calm",
            OutputChannel = "captain-channel"
        }).IsUpdated);
        var manager = new GlobalAudioManager(settings: settings);

        var enqueued = manager.Enqueue(Request("captain", AudioRole.Captain));
        Assert.IsTrue(enqueued.IsEnqueued, enqueued.Message);
        var started = manager.TryStartNextForChannel("captain-channel");

        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        Assert.IsNotNull(started.Request);
        Assert.AreEqual("captain-channel", started.Request.OutputChannel);
        Assert.IsNotNull(started.Request.Synthesis);
        Assert.AreEqual("zh-captain", started.Request.Synthesis.VoiceId);
        Assert.AreEqual(65, started.Request.Synthesis.Volume);
        Assert.AreEqual(1.2, started.Request.Synthesis.Speed);
        Assert.AreEqual("calm", started.Request.Synthesis.Style);
    }

    [TestMethod]
    public void LanguageSpecificVoiceOverrideIsResolvedForEachRequest()
    {
        var settings = new GlobalAudioSettings();
        Assert.IsTrue(settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.Purser,
            VoiceId = "default-voice",
            ChineseVoiceId = "zh-purser",
            EnglishVoiceId = "en-purser"
        }).IsUpdated);
        var manager = new GlobalAudioManager(settings: settings);

        Assert.IsTrue(manager.Enqueue(Request("zh", AudioRole.Purser)).IsEnqueued);
        var chinese = manager.TryStartNext();
        Assert.AreEqual("zh-purser", chinese.Request!.Synthesis!.VoiceId);
        Assert.IsTrue(manager.CompletePlayback(chinese.PlaybackId!).IsAccepted);

        Assert.IsTrue(manager.Enqueue(Request("en", AudioRole.Purser, AtcPhraseologyLanguage.English)).IsEnqueued);
        var english = manager.TryStartNext();
        Assert.AreEqual("en-purser", english.Request!.Synthesis!.VoiceId);
    }

    [TestMethod]
    public void ExplicitRequestChannelOverridesRoleChannelWithoutLosingProfile()
    {
        var settings = new GlobalAudioSettings();
        Assert.IsTrue(settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.CabinCrew,
            VoiceId = "cabin-voice",
            Volume = 40,
            Speed = 0.9,
            Style = "friendly",
            OutputChannel = "cabin-default"
        }).IsUpdated);
        var manager = new GlobalAudioManager(settings: settings);
        var request = Request("cabin", AudioRole.CabinCrew) with
        {
            OutputChannel = "explicit-channel"
        };

        manager.Enqueue(request);
        var started = manager.TryStartNextForChannel("explicit-channel");

        Assert.AreEqual("explicit-channel", started.Request!.OutputChannel);
        Assert.AreEqual("cabin-voice", started.Request.Synthesis!.VoiceId);
        Assert.AreEqual(40, started.Request.Synthesis.Volume);
        Assert.AreEqual(0.9, started.Request.Synthesis.Speed);
        Assert.AreEqual("friendly", started.Request.Synthesis.Style);
    }

    [TestMethod]
    public void EnqueuedRequestKeepsItsSnapshotAfterSettingsChange()
    {
        var settings = new GlobalAudioSettings();
        Assert.IsTrue(settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.AtcController,
            Volume = 50,
            Speed = 1.0
        }).IsUpdated);
        var manager = new GlobalAudioManager(settings: settings);
        manager.Enqueue(Request("first", AudioRole.AtcController));

        Assert.IsTrue(settings.UpdateProfile(new AudioRoleProfile
        {
            Role = AudioRole.AtcController,
            Volume = 70,
            Speed = 1.5
        }).IsUpdated);
        var first = manager.TryStartNext();
        Assert.AreEqual(50, first.Request!.Synthesis!.Volume);
        Assert.AreEqual(1.0, first.Request.Synthesis.Speed);
        Assert.IsTrue(manager.CompletePlayback(first.PlaybackId!).IsAccepted);

        manager.Enqueue(Request("second", AudioRole.AtcController));
        var second = manager.TryStartNext();
        Assert.AreEqual(70, second.Request!.Synthesis!.Volume);
        Assert.AreEqual(1.5, second.Request.Synthesis.Speed);
    }

    [TestMethod]
    public void ManagerWithoutSettingsDoesNotInjectSynthesisOrChannel()
    {
        var manager = new GlobalAudioManager();
        manager.Enqueue(Request("plain", AudioRole.SystemAlert));

        var started = manager.TryStartNext();

        Assert.IsNull(started.Request!.Synthesis);
        Assert.IsNull(started.Request.OutputChannel);
    }

    private static AudioRequest Request(
        string id,
        AudioRole role,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        new()
        {
            RequestId = id,
            Role = role,
            Text = "测试音频",
            Language = language
        };
}
