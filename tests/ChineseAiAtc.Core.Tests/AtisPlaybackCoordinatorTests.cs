using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// R14.04 offline orchestration only: no STT/TTS/player, no state changes.
[TestClass]
public sealed class AtisPlaybackCoordinatorTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);

    private sealed class Fixture
    {
        public DateTimeOffset Now = T0;
        public AtisInformationManager Atis = null!;
        public GlobalAudioManager Audio = null!;
        public AtisPlaybackCoordinator Coordinator = null!;

        public static Fixture Create(bool publish = true)
        {
            var f = new Fixture();
            f.Atis = new AtisInformationManager(() => f.Now);
            f.Audio = new GlobalAudioManager();
            f.Coordinator = new AtisPlaybackCoordinator(
                f.Atis, f.Audio, () => f.Now);
            if (publish) f.Publish(270);
            return f;
        }

        public void Publish(int windDirection) =>
            Atis.Sample(new AtisSnapshot
            {
                AirportId = "CN-APT-0001",
                AirportNameZh = "模拟机场",
                AirportNameEn = "Simulated Airport",
                ObservedAt = Now,
                ValidFrom = Now,
                ValidUntil = Now.AddHours(1),
                Weather = new AtisWeatherSnapshot
                {
                    WindDirectionDegrees = windDirection,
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
            }, Now);
    }

    [TestMethod]
    public void Automatic_QueuesCurrentEditionWithStableId()
    {
        var f = Fixture.Create();
        var result = f.Coordinator.RequestAutomatic(
            AtcPhraseologyLanguage.Chinese, "atis-out");

        Assert.AreEqual(AtisPlaybackRequestStatus.Queued, result.Status);
        Assert.AreEqual("CN-APT-0001", result.Request!.AirportId);
        Assert.AreEqual(1, result.Request.EditionSequence);
        Assert.AreEqual('A', result.Request.InformationCode);
        Assert.AreEqual(AudioRole.Atis, result.Request.Role);
        Assert.AreEqual("atis-out", result.Request.OutputChannel);
        Assert.AreEqual(1, f.Audio.PendingCount);

        var started = f.Audio.TryStartNextForChannel("atis-out", f.Now);
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        Assert.AreEqual(result.Request.RequestId, started.Request!.RequestId);
        Assert.AreEqual(AudioPriority.Routine, started.Request.Priority);
        StringAssert.Contains(started.Request.Text, "情报代码A");
    }

    [TestMethod]
    public void ManualAndVoice_QueueSameEditionEnglish()
    {
        var f = Fixture.Create();
        var manual = f.Coordinator.RequestManual(AtcPhraseologyLanguage.English);
        Assert.AreEqual(AtisPlaybackRequestStatus.Queued, manual.Status);

        var started = f.Audio.TryStartNext(f.Now);
        StringAssert.Contains(started.Request!.Text, "information Alfa");
        Assert.AreEqual(AtisPlaybackRequestStatus.Completed,
            f.Coordinator.Complete(manual.Request!.RequestId).Status);

        var voice = f.Coordinator.RequestFromRecognizedVoice(
            new AtisVoiceRequestInput("请求通波", AtisRecognizedIntent.RequestAtis),
            AtcPhraseologyLanguage.English);
        Assert.AreEqual(AtisPlaybackRequestStatus.Queued, voice.Status);
        Assert.AreEqual(AtisPlaybackTrigger.VoiceRequest, voice.Request!.Trigger);
        Assert.AreEqual(manual.Request.RequestId, voice.Request.RequestId);
    }

    [TestMethod]
    public void SameEdition_RepeatRequestsDeduplicate()
    {
        var f = Fixture.Create();
        var first = f.Coordinator.RequestAutomatic(AtcPhraseologyLanguage.Chinese);
        var second = f.Coordinator.RequestManual(AtcPhraseologyLanguage.Chinese);
        var third = f.Coordinator.RequestFromRecognizedVoice(
            new AtisVoiceRequestInput("通波", AtisRecognizedIntent.RequestAtis),
            AtcPhraseologyLanguage.Chinese);

        Assert.AreEqual(AtisPlaybackRequestStatus.Queued, first.Status);
        Assert.AreEqual(AtisPlaybackRequestStatus.Deduplicated, second.Status);
        Assert.AreEqual(AtisPlaybackRequestStatus.Deduplicated, third.Status);
        Assert.AreEqual(1, f.Audio.PendingCount);
    }

    [TestMethod]
    public void Automatic_DoesNotReplayFinishedEdition_ManualCan()
    {
        var f = Fixture.Create();
        var first = f.Coordinator.RequestAutomatic(AtcPhraseologyLanguage.Chinese);
        f.Audio.TryStartNext(f.Now);
        f.Coordinator.Complete(first.Request!.RequestId);

        Assert.AreEqual(AtisPlaybackRequestStatus.Deduplicated,
            f.Coordinator.RequestAutomatic(AtcPhraseologyLanguage.Chinese).Status);
        Assert.AreEqual(AtisPlaybackRequestStatus.Queued,
            f.Coordinator.RequestManual(AtcPhraseologyLanguage.Chinese).Status);
    }

    [TestMethod]
    public void NewEdition_SupersedesPendingOldEdition()
    {
        var f = Fixture.Create();
        var old = f.Coordinator.RequestAutomatic(AtcPhraseologyLanguage.Chinese);
        f.Publish(280); // edition B
        var fresh = f.Coordinator.RequestAutomatic(AtcPhraseologyLanguage.Chinese);

        Assert.AreEqual(AtisPlaybackRequestStatus.SupersededPending, fresh.Status);
        Assert.AreEqual(2, fresh.Request!.EditionSequence);
        Assert.AreEqual('B', fresh.Request.InformationCode);
        Assert.AreEqual(1, f.Audio.PendingCount);

        var started = f.Audio.TryStartNext(f.Now);
        Assert.AreEqual(fresh.Request.RequestId, started.Request!.RequestId);
        Assert.AreNotEqual(old.Request!.RequestId, started.Request.RequestId);
    }

    [TestMethod]
    public void StaleOrExpiredEdition_NeverQueued()
    {
        var f = Fixture.Create();
        f.Publish(280); // edition B current
        Assert.AreEqual(AtisPlaybackRequestStatus.RejectedStaleEdition,
            f.Coordinator.RequestManual(
                AtcPhraseologyLanguage.Chinese, null, expectedEditionSequence: 1)
                .Status);
        Assert.AreEqual(0, f.Audio.PendingCount);

        f.Now = T0.AddHours(2); // edition expired
        Assert.AreEqual(
            AtisPlaybackRequestStatus.RejectedNoBroadcastableEdition,
            f.Coordinator.RequestAutomatic(AtcPhraseologyLanguage.Chinese).Status);
    }

    [TestMethod]
    public void NoEdition_AndInvalidInputRejected()
    {
        var f = Fixture.Create(publish: false);
        Assert.AreEqual(
            AtisPlaybackRequestStatus.RejectedNoBroadcastableEdition,
            f.Coordinator.RequestManual(AtcPhraseologyLanguage.Chinese).Status);

        var g = Fixture.Create();
        Assert.AreEqual(AtisPlaybackRequestStatus.RejectedInvalid,
            g.Coordinator.RequestManual((AtcPhraseologyLanguage)99).Status);
        Assert.AreEqual(AtisPlaybackRequestStatus.RejectedInvalid,
            g.Coordinator.RequestManual(AtcPhraseologyLanguage.Chinese,
                new string('x', 65)).Status);
        Assert.AreEqual(AtisPlaybackRequestStatus.RejectedInvalid,
            g.Coordinator.RequestFromRecognizedVoice(null,
                AtcPhraseologyLanguage.Chinese).Status);
        Assert.AreEqual(AtisPlaybackRequestStatus.RejectedInvalid,
            g.Coordinator.RequestFromRecognizedVoice(
                new AtisVoiceRequestInput("请求起飞", AtisRecognizedIntent.Other),
                AtcPhraseologyLanguage.Chinese).Status);
        Assert.AreEqual(AtisPlaybackRequestStatus.RejectedInvalid,
            g.Coordinator.RequestFromRecognizedVoice(
                new AtisVoiceRequestInput(" ", AtisRecognizedIntent.RequestAtis),
                AtcPhraseologyLanguage.Chinese).Status);
        Assert.AreEqual(0, g.Audio.PendingCount);
    }

    [TestMethod]
    public void PruneExpired_RemovesPendingExpiredAtis()
    {
        var f = Fixture.Create();
        f.Coordinator.RequestAutomatic(AtcPhraseologyLanguage.Chinese);
        Assert.AreEqual(1, f.Audio.PendingCount);

        f.Now = T0.AddHours(1).AddSeconds(1);
        Assert.AreEqual(1, f.Coordinator.PruneExpired());
        Assert.AreEqual(0, f.Audio.PendingCount);
        Assert.AreEqual(AudioPlaybackOperationStatus.NoPendingRequest,
            f.Audio.TryStartNext(f.Now).Status);
    }

    [TestMethod]
    public void Priority_AtisYieldsToSafetyAndHigherRoles()
    {
        var f = Fixture.Create();
        f.Coordinator.RequestAutomatic(AtcPhraseologyLanguage.Chinese);
        f.Audio.Enqueue(new AudioRequest
        {
            RequestId = "safety-1",
            Role = AudioRole.SystemAlert,
            Text = "安全提示",
            Priority = AudioPriority.SafetyCritical
        });
        f.Audio.Enqueue(new AudioRequest
        {
            RequestId = "atc-1",
            Role = AudioRole.AtcController,
            Text = "管制指令",
            Priority = AudioPriority.Normal
        });

        Assert.AreEqual("safety-1",
            f.Audio.TryStartNext(f.Now).Request!.RequestId);
        f.Audio.CompletePlayback(
            f.Audio.ActivePlayback!.PlaybackId, f.Now);
        Assert.AreEqual("atc-1",
            f.Audio.TryStartNext(f.Now).Request!.RequestId);
        f.Audio.CompletePlayback(
            f.Audio.ActivePlayback!.PlaybackId, f.Now);
        Assert.AreEqual(AudioRole.Atis,
            f.Audio.TryStartNext(f.Now).Request!.Role);
    }

    [TestMethod]
    public void Priority_AtisNeverPreemptsActivePlayback()
    {
        var f = Fixture.Create();
        f.Audio.Enqueue(new AudioRequest
        {
            RequestId = "atc-active",
            Role = AudioRole.AtcController,
            Text = "管制指令",
            Priority = AudioPriority.Normal
        });
        f.Audio.TryStartNext(f.Now);

        f.Coordinator.RequestManual(AtcPhraseologyLanguage.Chinese);
        var attempt = f.Audio.TryStartNext(f.Now);
        Assert.AreEqual(
            AudioPlaybackOperationStatus.PlaybackAlreadyActive, attempt.Status);
        Assert.IsFalse(f.Audio.IsStopConfirmationPending);
    }

    [TestMethod]
    public void CancelAndFail_PendingAndActive()
    {
        var f = Fixture.Create();
        var pending = f.Coordinator.RequestManual(AtcPhraseologyLanguage.Chinese);
        Assert.AreEqual(AtisPlaybackRequestStatus.Cancelled,
            f.Coordinator.Cancel(pending.Request!.RequestId).Status);
        Assert.AreEqual(0, f.Audio.PendingCount);
        Assert.AreEqual(AtisPlaybackRequestStatus.NotFound,
            f.Coordinator.Cancel(pending.Request.RequestId).Status);

        var active = f.Coordinator.RequestManual(AtcPhraseologyLanguage.Chinese);
        f.Audio.TryStartNext(f.Now);
        Assert.AreEqual(AtisPlaybackRequestStatus.Failed,
            f.Coordinator.Fail(active.Request!.RequestId, "输出设备不可用").Status);
        Assert.IsNull(f.Audio.ActivePlayback);
        Assert.AreEqual(1, f.Audio.PlaybackHistory.Count);
        Assert.AreEqual(AudioPlaybackOperationStatus.Failed,
            f.Audio.PlaybackHistory[0].Status);

        Assert.AreEqual(AtisPlaybackRequestStatus.RejectedInvalid,
            f.Coordinator.Cancel(" ").Status);
        Assert.AreEqual(AtisPlaybackRequestStatus.NotFound,
            f.Coordinator.Fail("atis:unknown").Status);
    }

    [TestMethod]
    public void DeviceCompletedPlayback_StopsBlockingManualReplayButNotAutomaticDedup()
    {
        var f = Fixture.Create();
        var first = f.Coordinator.RequestManual(AtcPhraseologyLanguage.Chinese);
        Assert.AreEqual(AtisPlaybackRequestStatus.Queued, first.Status);
        var started = f.Audio.TryStartNext(f.Now);
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed,
            f.Audio.CompletePlayback(started.PlaybackId!, f.Now).Status);

        // The shared audio output completed the request without the coordinator
        // being told. The same edition stays deduplicated for automatic calls,
        // but an operator can request it again manually.
        Assert.AreEqual(AtisPlaybackRequestStatus.Deduplicated,
            f.Coordinator.RequestAutomatic(AtcPhraseologyLanguage.Chinese).Status);
        var replay = f.Coordinator.RequestManual(AtcPhraseologyLanguage.Chinese);
        Assert.AreEqual(AtisPlaybackRequestStatus.Queued, replay.Status);
        Assert.AreEqual(1, f.Audio.PendingCount);
    }

}
