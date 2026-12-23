using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-07 / R04.08 adversarial tests: Chinese guidance text into the shared
// audio queue with priority/expiry/anti-overlap, fail-closed on source,
// freshness and vector legality, queued never reported as played.
[TestClass]
public sealed class VoiceRadarGuidanceServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);

    private static RadarVectorRequest Vector() => new()
    {
        Callsign = "国航1234",
        CurrentHeadingDegrees = 90,
        CurrentAltitudeMeters = 3000,
        CurrentSpeedKnots = 250,
        Components =
        [
            new RadarVectorComponent { Kind = RadarVectorComponentKind.TurnRightToHeading, Value = 180 },
            new RadarVectorComponent { Kind = RadarVectorComponentKind.DescendToAltitude, Value = 1800 },
            new RadarVectorComponent { Kind = RadarVectorComponentKind.DecreaseSpeedTo, Value = 200 }
        ]
    };

    private static VoiceRadarGuidanceRequest Request(
        string? requestId = "voice-1",
        RadarVectorRequest? vector = null,
        string? source = RunwayEvidenceSources.TrustedSimulator,
        DateTimeOffset? observed = null,
        DateTimeOffset? evaluation = null,
        AudioPriority? priority = null,
        DateTimeOffset? expires = null,
        bool omitVector = false,
        bool omitObserved = false,
        bool omitEvaluation = false) => new()
        {
            RequestId = requestId,
            Vector = omitVector ? null : vector ?? Vector(),
            Source = source,
            ObservedAtUtc = omitObserved ? null : observed ?? Now.AddSeconds(-5),
            EvaluationTimeUtc = omitEvaluation ? null : evaluation ?? Now,
            Priority = priority,
            ExpiresAtUtc = expires
        };

    [TestMethod]
    public void ValidGuidanceQueuesChineseTextWithDefaultsAndNotPlayed()
    {
        var audio = new GlobalAudioManager();
        var service = new VoiceRadarGuidanceService(audio);
        var result = service.EnqueueGuidance(Request());
        Assert.IsTrue(result.IsQueued);
        Assert.IsFalse(result.ActuallyPlayed);
        StringAssert.Contains(result.Message, "未真实播放");
        Assert.AreEqual(1, audio.PendingCount);
        var queued = result.AudioRequest!;
        Assert.AreEqual(AudioRole.AtcController, queued.Role);
        Assert.AreEqual(AudioPriority.High, queued.Priority);
        Assert.AreEqual(AudioInterruptionPolicy.Cancel, queued.InterruptionPolicy);
        Assert.AreEqual(Now.AddSeconds(30), queued.ExpiresAtUtc);
        StringAssert.Contains(queued.Text, "国航1234");
        StringAssert.Contains(queued.Text, "右转航向180");
        StringAssert.Contains(queued.Text, "下降到1800米");
    }

    [TestMethod]
    public void GuidanceOutranksRoutineInSharedQueueAndExpires()
    {
        var audio = new GlobalAudioManager();
        audio.Enqueue(new AudioRequest
        {
            RequestId = "atis-1", Role = AudioRole.Atis, Text = "通播。",
            Priority = AudioPriority.Routine
        });
        var service = new VoiceRadarGuidanceService(audio);
        Assert.IsTrue(service.EnqueueGuidance(Request()).IsQueued);
        var started = audio.TryStartNext(Now);
        Assert.AreEqual("voice-1", started.Request!.RequestId);
        // Same channel: a second guidance cannot overlap the active one.
        Assert.IsTrue(service.EnqueueGuidance(Request(requestId: "voice-2")).IsQueued);
        var overlap = audio.TryStartNext(Now);
        Assert.AreNotEqual(AudioPlaybackOperationStatus.Started, overlap.Status);
        // Expired pending guidance is pruned, never played late.
        audio.CompletePlayback(started.PlaybackId!, Now);
        Assert.AreEqual(1, audio.PruneExpiredPending(Now.AddSeconds(31)));
        // Only the routine ATIS request (no expiry) remains.
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void DuplicateRequestIdRejected()
    {
        var service = new VoiceRadarGuidanceService(new GlobalAudioManager());
        Assert.IsTrue(service.EnqueueGuidance(Request()).IsQueued);
        var duplicate = service.EnqueueGuidance(Request());
        Assert.IsFalse(duplicate.IsQueued);
        Assert.IsTrue(duplicate.Issues.Any(i => i.Code == "AUDIO_QUEUE_REJECTED"));
    }

    [TestMethod]
    public void UntrustedOrMissingSourceRejected()
    {
        var audio = new GlobalAudioManager();
        var service = new VoiceRadarGuidanceService(audio);
        foreach (var source in new string?[] { null, "", "InventedSource", "trustedSimulator" })
        {
            var result = service.EnqueueGuidance(Request(source: source));
            Assert.IsFalse(result.IsQueued, source ?? "<null>");
            Assert.IsTrue(result.Issues.Any(i => i.Code == "SOURCE_UNTRUSTED"));
        }
        Assert.AreEqual(0, audio.PendingCount);
    }

    [TestMethod]
    public void StaleFutureMissingOrNonUtcEvidenceRejected()
    {
        var service = new VoiceRadarGuidanceService(new GlobalAudioManager());
        Assert.IsFalse(service.EnqueueGuidance(
            Request(observed: Now.AddSeconds(-31))).IsQueued);
        Assert.IsFalse(service.EnqueueGuidance(
            Request(observed: Now.AddSeconds(1))).IsQueued);
        Assert.IsFalse(service.EnqueueGuidance(Request(omitObserved: true)).IsQueued);
        Assert.IsFalse(service.EnqueueGuidance(Request(omitEvaluation: true)).IsQueued);
        Assert.IsFalse(service.EnqueueGuidance(Request(
            observed: new DateTimeOffset(2026, 12, 24, 14, 0, 0, TimeSpan.FromHours(8)))).IsQueued);
        // Exactly at the 30 s boundary is still fresh.
        Assert.IsTrue(service.EnqueueGuidance(
            Request(observed: Now.AddSeconds(-30))).IsQueued);
    }

    [TestMethod]
    public void IllegalVectorRejectedAndNothingQueued()
    {
        var audio = new GlobalAudioManager();
        var service = new VoiceRadarGuidanceService(audio);
        var nan = Vector() with
        {
            Components = [new RadarVectorComponent
            {
                Kind = RadarVectorComponentKind.TurnRightToHeading, Value = double.NaN
            }]
        };
        var undefined = Vector() with
        {
            Components = [new RadarVectorComponent { Kind = (RadarVectorComponentKind)999, Value = 90 }]
        };
        var nullElement = Vector() with
        {
            Components = new RadarVectorComponent[] { null! }
        };
        var conflict = Vector() with
        {
            Components =
            [
                new RadarVectorComponent { Kind = RadarVectorComponentKind.TurnLeftToHeading, Value = 10 },
                new RadarVectorComponent { Kind = RadarVectorComponentKind.TurnRightToHeading, Value = 180 }
            ]
        };
        foreach (var vector in new[] { nan, undefined, nullElement, conflict })
            Assert.IsFalse(service.EnqueueGuidance(Request(vector: vector)).IsQueued);
        Assert.IsFalse(service.EnqueueGuidance(Request(omitVector: true)).IsQueued);
        Assert.AreEqual(0, audio.PendingCount);
    }

    [TestMethod]
    public void InvalidPriorityExpiryAndRequestIdRejected()
    {
        var service = new VoiceRadarGuidanceService(new GlobalAudioManager());
        Assert.IsFalse(service.EnqueueGuidance(
            Request(priority: (AudioPriority)999)).IsQueued);
        Assert.IsFalse(service.EnqueueGuidance(
            Request(expires: Now)).IsQueued);
        Assert.IsFalse(service.EnqueueGuidance(
            Request(expires: Now.AddSeconds(121))).IsQueued);
        Assert.IsFalse(service.EnqueueGuidance(Request(requestId: null)).IsQueued);
        Assert.IsFalse(service.EnqueueGuidance(Request(requestId: "  ")).IsQueued);
        // Safety-critical priority is reserved for safety alerts.
        Assert.IsFalse(service.EnqueueGuidance(
            Request(priority: AudioPriority.SafetyCritical)).IsQueued);
        Assert.IsTrue(service.EnqueueGuidance(Request(
            priority: AudioPriority.Normal,
            expires: Now.AddSeconds(120))).IsQueued);
    }

    [TestMethod]
    public void DefaultResultIsRejectedAndRemovePendingWorks()
    {
        var fallback = new VoiceRadarGuidanceResult();
        Assert.AreEqual(VoiceRadarGuidanceStatus.Rejected, fallback.Status);
        Assert.IsNull(fallback.Instruction);
        Assert.IsFalse(fallback.ActuallyPlayed);

        var audio = new GlobalAudioManager();
        var service = new VoiceRadarGuidanceService(audio);
        Assert.IsTrue(service.EnqueueGuidance(Request()).IsQueued);
        Assert.IsTrue(service.RemovePendingGuidance("voice-1"));
        Assert.IsFalse(service.RemovePendingGuidance("voice-1"));
        Assert.IsFalse(service.RemovePendingGuidance(null));
        Assert.AreEqual(0, audio.PendingCount);
    }
}
