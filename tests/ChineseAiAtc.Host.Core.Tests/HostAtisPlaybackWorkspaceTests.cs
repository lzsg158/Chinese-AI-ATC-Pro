using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// R14.04 host entry integration: real AtisInformationManager +
// GlobalAudioManager + Core coordinator through HostAtisPlaybackWorkspace.
[TestClass]
public sealed class HostAtisPlaybackWorkspaceTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);

    private sealed class FakeClock
    {
        public DateTimeOffset Now { get; set; } = T0;
    }

    private static AtisSnapshot Snapshot(DateTimeOffset? validUntil = null) => new()
    {
        AirportId = "CN-APT-0001",
        AirportNameZh = "模拟机场",
        AirportNameEn = "Simulated Airport",
        ObservedAt = T0,
        ValidFrom = T0,
        ValidUntil = validUntil ?? T0.AddHours(1),
        Weather = new AtisWeatherSnapshot
        {
            WindDirectionDegrees = 270,
            WindSpeedKnots = 10,
            VisibilityMeters = 8000,
            TemperatureCelsius = 20,
            DewPointCelsius = 12,
            QnhHectopascals = 1013
        },
        Runways = new AtisRunwayInfo
        {
            ArrivalRunway = "36L",
            DepartureRunway = "36L",
            KnownRunways = ["36L", "18R"]
        }
    };

    private static (HostAtisPlaybackWorkspace Workspace, FakeClock Clock, GlobalAudioManager Audio)
        Setup(bool sample = true)
    {
        var clock = new FakeClock();
        var atis = new AtisInformationManager(() => clock.Now);
        if (sample) atis.Sample(Snapshot(), T0);
        var audio = new GlobalAudioManager();
        return (new HostAtisPlaybackWorkspace(atis, audio, clock: () => clock.Now),
            clock, audio);
    }

    [TestMethod]
    public void ManualTrigger_QueuesOffline_NeverClaimsPlayed()
    {
        var (workspace, _, audio) = Setup();
        var result = workspace.RequestManual(AtcPhraseologyLanguage.Chinese);
        Assert.IsTrue(result.CoreResult.IsQueued);
        Assert.AreEqual(HostAtisPlaybackOutcome.NotPlayedNoAdapter, result.Outcome);
        Assert.IsFalse(result.ActuallyPlayed);
        Assert.AreEqual(1, audio.PendingCount);
        Assert.AreEqual(1, workspace.AuditEvents.Count);
    }

    [TestMethod]
    public void AutomaticAndVoiceTriggers_DeduplicateSameEdition()
    {
        var (workspace, _, audio) = Setup();
        var automatic = workspace.RequestAutomatic(AtcPhraseologyLanguage.Chinese);
        var voice = workspace.RequestFromRecognizedVoice(
            new AtisVoiceRequestInput("请求ATIS", AtisRecognizedIntent.RequestAtis),
            AtcPhraseologyLanguage.Chinese);
        Assert.IsTrue(automatic.CoreResult.IsQueued);
        Assert.AreEqual(HostAtisPlaybackOutcome.Deduplicated, voice.Outcome);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void NoEditionOrExpired_RejectedNotExtended()
    {
        var (empty, _, _) = Setup(sample: false);
        var rejected = empty.RequestManual(AtcPhraseologyLanguage.Chinese);
        Assert.AreEqual(HostAtisPlaybackOutcome.Rejected, rejected.Outcome);

        var (workspace, clock, _) = Setup();
        clock.Now = T0.AddHours(2);
        var expired = workspace.RequestManual(AtcPhraseologyLanguage.Chinese);
        Assert.AreEqual(HostAtisPlaybackOutcome.Rejected, expired.Outcome);
        Assert.IsNull(workspace.CurrentBroadcastable);
    }

    [TestMethod]
    public void InvalidVoiceInputAndLanguage_Rejected()
    {
        var (workspace, _, _) = Setup();
        var voice = workspace.RequestFromRecognizedVoice(null,
            AtcPhraseologyLanguage.Chinese);
        Assert.AreEqual(HostAtisPlaybackOutcome.Rejected, voice.Outcome);
        var language = workspace.RequestManual((AtcPhraseologyLanguage)99);
        Assert.AreEqual(HostAtisPlaybackOutcome.Rejected, language.Outcome);
    }
}
