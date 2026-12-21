using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class ReadbackPlaybackLifecycleTests
{
    private static AtcSession CreateDispatchedSession(AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = "CCA1234" },
            phraseologyLanguage: language);
        session.SetActiveStation(AtcStation.Tower);
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "playback-readback-001",
            Callsign = "CCA1234",
            Runway = "36",
            AltitudeFeet = 3000
        });
        var dispatch = session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, dispatch.Status);
        return session;
    }

    [TestMethod]
    public void StartComplete_UsesPlaybackIdAndLeavesReadbackVerificationPending()
    {
        var session = CreateDispatchedSession();
        Assert.IsNull(session.ActiveReadbackPlaybackId);
        Assert.IsNull(session.LastReadbackPlaybackStatus);

        var started = session.StartReadbackPlayback();
        var duplicate = session.StartReadbackPlayback();

        Assert.AreEqual(ReadbackPlaybackOperationStatus.Started, started.Status);
        Assert.IsTrue(started.IsAccepted);
        Assert.AreEqual("playback-readback-001", started.InstructionId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(started.PlaybackId));
        StringAssert.Contains(started.Text, "跑道36号");
        Assert.AreEqual(started.PlaybackId, session.ActiveReadbackPlaybackId);
        Assert.AreEqual(ReadbackPlaybackStatus.Playing, session.LastReadbackPlaybackStatus);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.PlaybackAlreadyActive, duplicate.Status);
        Assert.IsFalse(duplicate.IsAccepted);

        var wrong = session.CompleteReadbackPlayback("not-this-playback");
        Assert.AreEqual(ReadbackPlaybackOperationStatus.PlaybackNotFound, wrong.Status);
        Assert.AreEqual(started.PlaybackId, session.ActiveReadbackPlaybackId);

        var completed = session.CompleteReadbackPlayback(started.PlaybackId!);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Completed, completed.Status);
        Assert.IsTrue(completed.IsAccepted);
        Assert.AreEqual(started.PlaybackId, completed.PlaybackId);
        Assert.IsNull(session.ActiveReadbackPlaybackId);
        Assert.AreEqual(ReadbackPlaybackStatus.Completed, session.LastReadbackPlaybackStatus);
        Assert.IsNotNull(session.PendingReadbackInstruction);
        Assert.IsNull(session.LastReadbackCorrection);

        var afterCompletion = session.CompleteReadbackPlayback(started.PlaybackId!);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.PlaybackNotFound, afterCompletion.Status);

        var playbackEvents = session.EventJournal
            .Where(item => item.Type is AtcSessionEventType.ReadbackPlaybackStarted
                or AtcSessionEventType.ReadbackPlaybackCompleted)
            .ToArray();
        CollectionAssert.AreEqual(
            new[]
            {
                AtcSessionEventType.ReadbackPlaybackStarted,
                AtcSessionEventType.ReadbackPlaybackCompleted
            },
            playbackEvents.Select(item => item.Type).ToArray());
        Assert.IsTrue(playbackEvents.All(item =>
            item.CorrelationId == started.PlaybackId
            && item.InstructionId == "playback-readback-001"
            && item.Callsign == "CCA1234"));
        Assert.AreEqual(ReadbackPlaybackStatus.Playing, playbackEvents[0].ReadbackPlaybackStatus);
        Assert.AreEqual(ReadbackPlaybackStatus.Completed, playbackEvents[1].ReadbackPlaybackStatus);
    }

    [TestMethod]
    public void FailureCanBeRetriedWithoutRedispatches()
    {
        var session = CreateDispatchedSession();
        var started = session.StartReadbackPlayback();

        var failed = session.FailReadbackPlayback(started.PlaybackId!, "TTS device disconnected");
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Failed, failed.Status);
        Assert.IsTrue(failed.IsAccepted);
        Assert.AreEqual("TTS device disconnected", failed.Message);
        Assert.AreEqual(ReadbackPlaybackStatus.Failed, session.LastReadbackPlaybackStatus);
        Assert.IsNull(session.ActiveReadbackPlaybackId);
        Assert.IsNotNull(session.PendingReadbackInstruction);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.PlaybackNotFound,
            session.CompleteReadbackPlayback(started.PlaybackId!).Status);

        var retry = session.StartReadbackPlayback();
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Started, retry.Status);
        Assert.AreNotEqual(started.PlaybackId, retry.PlaybackId);
        StringAssert.Contains(retry.Text, "跑道36号");
        Assert.AreEqual(1, session.EventJournal.Count(item =>
            item.Type == AtcSessionEventType.ReadbackDispatched));
        Assert.AreEqual(1, session.EventJournal.Count(item =>
            item.Type == AtcSessionEventType.ReadbackPlaybackFailed));
        Assert.AreEqual(2, session.EventJournal.Count(item =>
            item.Type == AtcSessionEventType.ReadbackPlaybackStarted));
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Completed,
            session.CompleteReadbackPlayback(retry.PlaybackId!).Status);
    }

    [TestMethod]
    public void CancellationKeepsInstructionPendingAndRejectsStaleCompletion()
    {
        var session = CreateDispatchedSession();
        var started = session.StartReadbackPlayback();

        var cancelled = session.CancelReadbackPlayback(started.PlaybackId!, "controller interrupted");
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Cancelled, cancelled.Status);
        Assert.IsTrue(cancelled.IsAccepted);
        Assert.AreEqual("controller interrupted", cancelled.Message);
        Assert.AreEqual(ReadbackPlaybackStatus.Cancelled, session.LastReadbackPlaybackStatus);
        Assert.IsNull(session.ActiveReadbackPlaybackId);
        Assert.IsNotNull(session.PendingReadbackInstruction);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.PlaybackNotFound,
            session.CompleteReadbackPlayback(started.PlaybackId!).Status);

        var handoff = session.TryBeginControllerHandoff(AtcStation.Approach, new FrequencyAssignment
        {
            FrequencyMHz = 119.1m,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        });
        Assert.AreEqual(ControllerHandoffStatus.ReadbackPending, handoff.Status);
    }

    [TestMethod]
    public void NewInstructionCancelsActivePlaybackAndOldIdCannotAffectNewAttempt()
    {
        var session = CreateDispatchedSession();
        var oldPlayback = session.StartReadbackPlayback();

        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "playback-readback-002",
            Callsign = "CCA1234",
            Runway = "18",
            AltitudeFeet = 4000
        });

        Assert.AreEqual(ReadbackPlaybackOperationStatus.Cancelled, session.LastReadbackPlayback!.Status);
        Assert.IsNull(session.ActiveReadbackPlaybackId);
        Assert.AreEqual("playback-readback-002", session.PendingReadbackInstruction!.Id);
        Assert.AreEqual(1, session.EventJournal.Count(item =>
            item.Type == AtcSessionEventType.ReadbackPlaybackCancelled
            && item.CorrelationId == oldPlayback.PlaybackId));

        var dispatch = session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);
        Assert.AreEqual(ReadbackDispatchStatus.ReadyToSpeak, dispatch.Status);
        var newPlayback = session.StartReadbackPlayback();
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Started, newPlayback.Status);
        Assert.AreNotEqual(oldPlayback.PlaybackId, newPlayback.PlaybackId);
        StringAssert.Contains(newPlayback.Text, "跑道18号");

        var stale = session.CompleteReadbackPlayback(oldPlayback.PlaybackId!);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.PlaybackNotFound, stale.Status);
        Assert.AreEqual(newPlayback.PlaybackId, session.ActiveReadbackPlaybackId);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Completed,
            session.CompleteReadbackPlayback(newPlayback.PlaybackId!).Status);
    }

    [TestMethod]
    public void StartWithoutDispatchedTextIsRejectedWithoutPlaybackEvent()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Tower);
        session.ConfigureReadbackMode(ReadbackMode.ManualClick);
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "undispatched-readback",
            Callsign = "CCA1234",
            Runway = "36"
        });

        var result = session.StartReadbackPlayback();

        Assert.AreEqual(ReadbackPlaybackOperationStatus.NoDispatchedText, result.Status);
        Assert.IsFalse(result.IsAccepted);
        Assert.IsNull(session.ActiveReadbackPlaybackId);
        Assert.IsNull(session.LastReadbackPlaybackStatus);
        Assert.IsFalse(session.EventJournal.Any(item => item.Type is
            AtcSessionEventType.ReadbackPlaybackStarted
            or AtcSessionEventType.ReadbackPlaybackCompleted
            or AtcSessionEventType.ReadbackPlaybackFailed
            or AtcSessionEventType.ReadbackPlaybackCancelled));
    }

    [TestMethod]
    public void PlaybackMessagesFollowSessionLanguage()
    {
        var session = CreateDispatchedSession(AtcPhraseologyLanguage.English);
        var started = session.StartReadbackPlayback();

        Assert.AreEqual(ReadbackPlaybackOperationStatus.Started, started.Status);
        Assert.AreEqual(AtcPhraseologyLanguage.English, started.Language);
        Assert.AreEqual("Readback playback started.", started.Message);
        Assert.AreEqual(ReadbackPlaybackOperationStatus.Completed,
            session.CompleteReadbackPlayback(started.PlaybackId!).Status);

        var second = session.StartReadbackPlayback();
        var failed = session.FailReadbackPlayback(second.PlaybackId!);
        Assert.AreEqual("Playback failed.", failed.Message);
        Assert.AreEqual(AtcPhraseologyLanguage.English, failed.Language);
        Assert.AreEqual(ReadbackPlaybackStatus.Failed, session.LastReadbackPlaybackStatus);
    }

    [TestMethod]
    public void PlaybackLifecyclePersistsToJsonlHistory()
    {
        var directory = Directory.CreateTempSubdirectory("ATC playback history ").FullName;
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var session = new AtcSession(
                new AircraftSnapshot { Callsign = "CCA1234" },
                eventJournalSink: store);
            session.SetActiveStation(AtcStation.Tower);
            session.ConfigureReadbackMode(ReadbackMode.ManualClick);
            session.SetPendingReadbackInstruction(new ReadbackInstruction
            {
                Id = "persisted-playback-001",
                Callsign = "CCA1234",
                Runway = "36"
            });
            session.TryDispatchPendingReadback(ReadbackTrigger.ManualClick);

            var first = session.StartReadbackPlayback();
            session.FailReadbackPlayback(first.PlaybackId!, "audio device lost");
            var second = session.StartReadbackPlayback();
            session.CompleteReadbackPlayback(second.PlaybackId!);

            var reopened = new AtcSessionEventJournalFileStore(directory);
            var history = reopened.ReadReadbackHistory(session.SessionId);
            var playback = history.Where(item => item.Type is
                AtcSessionEventType.ReadbackPlaybackStarted
                or AtcSessionEventType.ReadbackPlaybackCompleted
                or AtcSessionEventType.ReadbackPlaybackFailed
                or AtcSessionEventType.ReadbackPlaybackCancelled).ToArray();

            CollectionAssert.AreEqual(
                new[]
                {
                    AtcSessionEventType.ReadbackPlaybackStarted,
                    AtcSessionEventType.ReadbackPlaybackFailed,
                    AtcSessionEventType.ReadbackPlaybackStarted,
                    AtcSessionEventType.ReadbackPlaybackCompleted
                },
                playback.Select(item => item.Type).ToArray());
            Assert.AreEqual(first.PlaybackId, playback[0].CorrelationId);
            Assert.AreEqual(first.PlaybackId, playback[1].CorrelationId);
            Assert.AreEqual(second.PlaybackId, playback[2].CorrelationId);
            Assert.AreEqual(second.PlaybackId, playback[3].CorrelationId);
            Assert.AreEqual("audio device lost", playback[1].Text);
            Assert.AreEqual(ReadbackPlaybackStatus.Playing, playback[0].ReadbackPlaybackStatus);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void FreshPlaybackIsNotAvailableWithoutADispatchedInstruction()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Tower);
        var result = session.StartReadbackPlayback();

        Assert.AreEqual(ReadbackPlaybackOperationStatus.NoDispatchedText, result.Status);
        Assert.IsNull(session.ActiveReadbackPlaybackId);
    }
}
