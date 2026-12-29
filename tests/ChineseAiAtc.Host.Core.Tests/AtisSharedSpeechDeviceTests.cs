using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class AtisSharedSpeechDeviceTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static AtisSnapshot Snapshot() => new()
    {
        AirportId = "CN-APT-0001",
        AirportNameZh = "模拟机场",
        AirportNameEn = "Simulated Airport",
        ObservedAt = Now,
        ValidFrom = Now,
        ValidUntil = Now.AddHours(1),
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
            KnownRunways = ["36L"]
        }
    };

    [TestMethod]
    public async Task AtisQueuedThroughSharedSpeechDeviceAndReplayableAfterCompletion()
    {
        var device = new OfflineHostSpeechDevice();
        var audio = new GlobalAudioManager();
        var atis = new AtisInformationManager(() => Now);
        Assert.IsTrue(atis.Sample(Snapshot(), Now).IsBroadcastableAt(Now));
        var workspace = new HostAtisPlaybackWorkspace(atis, audio, clock: () => Now);
        var sessions = new HostSessionWorkspace();
        var speech = new HostSpeechWorkspace(sessions, audio, device.Adapters, _ => null);

        var request = workspace.RequestManual(AtcPhraseologyLanguage.Chinese);
        Assert.AreEqual(HostAtisPlaybackOutcome.NotPlayedNoAdapter, request.Outcome, request.Message);
        Assert.AreEqual(1, audio.PendingCount);

        var pump = speech.PumpOnceAsync();
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (!device.Playing && DateTime.UtcNow < deadline)
            await Task.Delay(10);
        Assert.IsTrue(device.Playing, speech.Status.Message);
        Assert.AreEqual(1, device.SynthesisRequests.Count);
        Assert.AreEqual(AudioRole.Atis, device.SynthesisRequests[0].Role);
        speech.Poll();
        device.Finish(HostAudioTerminal.Completed);
        await pump;

        Assert.AreEqual(0, audio.PendingCount);
        Assert.IsNull(audio.ActivePlayback);
        // Automatic repetition is still deduplicated, but a manual replay is allowed.
        Assert.AreEqual(HostAtisPlaybackOutcome.Deduplicated,
            workspace.RequestAutomatic(AtcPhraseologyLanguage.Chinese).Outcome);
        Assert.AreEqual(HostAtisPlaybackOutcome.NotPlayedNoAdapter,
            workspace.RequestManual(AtcPhraseologyLanguage.Chinese).Outcome);
        Assert.AreEqual(1, audio.PendingCount);
    }
}
