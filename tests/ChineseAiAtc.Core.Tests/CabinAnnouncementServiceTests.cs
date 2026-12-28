using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CabinAnnouncementServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void DeviceModeCabinSegmentsAdvanceOnlyAfterConfirmedOutput()
    {
        var manager = new GlobalAudioManager();
        var owner = manager.AttachDeviceOutput();
        var service = new CabinAnnouncementService(manager);
        Assert.IsTrue(service.StartManual(CabinAnnouncementKind.Welcome, CabinAnnouncementLanguage.Both).IsStarted);
        var reserved = owner.StartNext(Start);
        Assert.AreEqual(CabinAnnouncementRunStatus.Queued, service.Snapshot().Status);
        Assert.AreEqual(CabinAnnouncementSegmentStatus.Queued, service.Snapshot().Segments[0].Status);
        Assert.IsTrue(owner.ConfirmStarted(reserved.PlaybackId!));
        Assert.AreEqual(CabinAnnouncementRunStatus.Playing, service.Snapshot().Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.DeviceManaged, manager.CompletePlayback(reserved.PlaybackId!).Status);
        Assert.AreEqual(0, service.Snapshot().CurrentSegmentIndex);
        Assert.AreEqual(AudioPlaybackOperationStatus.Completed, owner.Finish(reserved.PlaybackId!, AudioPlaybackOperationStatus.Completed, Start).Status);
        Assert.AreEqual(1, service.Snapshot().CurrentSegmentIndex);
        Assert.AreEqual(1, manager.PendingCount);
        var next = owner.StartNext(Start);
        Assert.IsTrue(owner.ConfirmStarted(next.PlaybackId!));
        var stopped = service.Stop();
        StringAssert.Contains(stopped.Message, "等待设备终态");
        Assert.AreEqual(AudioPlaybackOperationStatus.PlaybackAlreadyActive, owner.StartNext(Start).Status);
        Assert.AreEqual(AudioPlaybackOperationStatus.Cancelled, owner.Finish(next.PlaybackId!, AudioPlaybackOperationStatus.Completed, Start).Status);
        Assert.AreEqual(CabinAnnouncementRunStatus.Cancelled, service.Snapshot().Status);
        Assert.AreEqual(1, service.Snapshot().Segments.Count(segment => segment.Status == CabinAnnouncementSegmentStatus.Completed));
    }

    [TestMethod]
    public void BilingualRunOrdersSegmentsAndPlaysOneRequestAtATime()
    {
        var manager = new GlobalAudioManager();
        var service = new CabinAnnouncementService(manager);

        var started = service.StartManual(CabinAnnouncementKind.Welcome, CabinAnnouncementLanguage.Both);

        Assert.AreEqual(CabinAnnouncementStartStatus.Started, started.Status);
        Assert.IsFalse(string.IsNullOrWhiteSpace(started.BroadcastId));
        Assert.AreEqual(1, manager.PendingCount);
        var initial = service.Snapshot();
        Assert.AreEqual(CabinAnnouncementRunStatus.Queued, initial.Status);
        Assert.AreEqual(4, initial.Segments.Count);
        Assert.AreEqual(CabinAnnouncementSpeaker.Purser, initial.Segments[0].Speaker);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, initial.Segments[0].Language);
        Assert.AreEqual(CabinAnnouncementSpeaker.CabinCrew, initial.Segments[1].Speaker);
        Assert.AreEqual(CabinAnnouncementSpeaker.Purser, initial.Segments[2].Speaker);
        Assert.AreEqual(AtcPhraseologyLanguage.English, initial.Segments[2].Language);
        Assert.AreEqual(CabinAnnouncementSpeaker.CabinCrew, initial.Segments[3].Speaker);

        var expectedSpeakers = new[]
        {
            AudioRole.Purser,
            AudioRole.CabinCrew,
            AudioRole.Purser,
            AudioRole.CabinCrew
        };
        var expectedLanguages = new[]
        {
            AtcPhraseologyLanguage.Chinese,
            AtcPhraseologyLanguage.Chinese,
            AtcPhraseologyLanguage.English,
            AtcPhraseologyLanguage.English
        };

        for (var index = 0; index < 4; index++)
        {
            Assert.AreEqual(1, manager.PendingCount, $"segment {index} should be the only queued request");
            var playback = manager.TryStartNext(Start);
            Assert.IsTrue(playback.IsAccepted, $"segment {index} failed to start: {playback.Message}");
            Assert.IsNotNull(playback.Request);
            Assert.AreEqual(expectedSpeakers[index], playback.Request!.Role);
            Assert.AreEqual(expectedLanguages[index], playback.Request.Language);
            Assert.IsTrue(playback.Request.RequestId.StartsWith(started.BroadcastId, StringComparison.Ordinal));
            Assert.AreEqual(0, manager.PendingCount);

            service.Refresh();
            var playing = service.Snapshot();
            Assert.AreEqual(CabinAnnouncementRunStatus.Playing, playing.Status);
            Assert.AreEqual(index, playing.CurrentSegmentIndex);
            Assert.AreEqual(CabinAnnouncementSegmentStatus.Playing, playing.Segments[index].Status);
            Assert.AreEqual(playback.Request.RequestId, playing.CurrentRequestId);

            Assert.IsTrue(manager.CompletePlayback(playback.PlaybackId!, Start).IsAccepted);
            service.Refresh();
        }

        var completed = service.Snapshot();
        Assert.AreEqual(CabinAnnouncementRunStatus.Completed, completed.Status);
        Assert.AreEqual(4, completed.CurrentSegmentIndex);
        Assert.AreEqual(0, manager.PendingCount);
        Assert.IsTrue(completed.Segments.All(segment => segment.Status == CabinAnnouncementSegmentStatus.Completed));
    }

    [TestMethod]
    public void AutomaticPhaseMappingIsDeduplicatedAndSkipsUnknownPhases()
    {
        var manager = new GlobalAudioManager();
        var service = new CabinAnnouncementService(manager);

        var first = service.NotifyPhase(FlightPhase.Parked);
        var duplicate = service.NotifyPhase(FlightPhase.Parked);
        var unsupported = service.NotifyPhase(FlightPhase.Approach);
        var invalid = service.NotifyPhase(FlightPhase.Unknown);

        Assert.AreEqual(CabinAnnouncementStartStatus.Started, first.Status);
        Assert.AreEqual(CabinAnnouncementKind.Welcome, first.Kind);
        Assert.AreEqual(CabinAnnouncementStartStatus.AlreadyAnnounced, duplicate.Status);
        Assert.AreEqual(CabinAnnouncementStartStatus.NoAnnouncementForPhase, unsupported.Status);
        Assert.AreEqual(CabinAnnouncementStartStatus.InvalidPhase, invalid.Status);
        Assert.AreEqual(1, manager.PendingCount);
        Assert.IsFalse(service.CurrentPhaseAnnounced);
    }

    [TestMethod]
    public void AutomaticDisabledDoesNotQueueButManualStartIsAllowed()
    {
        var manager = new GlobalAudioManager();
        var service = new CabinAnnouncementService(manager) { AutoPhaseEnabled = false };

        var automatic = service.NotifyPhase(FlightPhase.Parked);
        var manual = service.StartManual(CabinAnnouncementKind.Welcome, CabinAnnouncementLanguage.Chinese);
        var duplicate = service.NotifyPhase(FlightPhase.Parked);

        Assert.AreEqual(CabinAnnouncementStartStatus.AutomaticDisabled, automatic.Status);
        Assert.AreEqual(CabinAnnouncementStartStatus.Started, manual.Status);
        Assert.AreEqual(CabinAnnouncementStartStatus.AlreadyAnnounced, duplicate.Status);
        Assert.AreEqual(1, manager.PendingCount);
        Assert.IsTrue(service.CurrentPhaseAnnounced);
    }

    [TestMethod]
    public void BusyAndInvalidInputsDoNotQueueAnotherBroadcast()
    {
        var manager = new GlobalAudioManager();
        var service = new CabinAnnouncementService(manager);

        var invalidKind = service.StartManual((CabinAnnouncementKind)999);
        var invalidLanguage = service.StartManual(CabinAnnouncementKind.Welcome, (CabinAnnouncementLanguage)999);
        Assert.AreEqual(CabinAnnouncementStartStatus.InvalidKind, invalidKind.Status);
        Assert.AreEqual(CabinAnnouncementStartStatus.InvalidLanguage, invalidLanguage.Status);
        Assert.AreEqual(0, manager.PendingCount);

        var first = service.StartManual(CabinAnnouncementKind.Welcome, CabinAnnouncementLanguage.Chinese);
        var second = service.StartManual(CabinAnnouncementKind.SafetyBriefing, CabinAnnouncementLanguage.Chinese);
        Assert.AreEqual(CabinAnnouncementStartStatus.Started, first.Status);
        Assert.AreEqual(CabinAnnouncementStartStatus.Busy, second.Status);
        Assert.AreEqual(1, manager.PendingCount);
    }

    [TestMethod]
    public void InterruptedSegmentResumesFromRemainingValidSection()
    {
        var manager = new GlobalAudioManager();
        var service = new CabinAnnouncementService(manager);
        var started = service.StartManual(CabinAnnouncementKind.SafetyBriefing, CabinAnnouncementLanguage.Both);

        var first = manager.TryStartNext(Start);
        Assert.IsTrue(first.IsAccepted);
        service.Refresh();
        Assert.IsTrue(manager.CompletePlayback(first.PlaybackId!, Start).IsAccepted);
        service.Refresh();

        var interrupted = manager.TryStartNext(Start);
        Assert.IsTrue(interrupted.IsAccepted);
        service.Refresh();
        Assert.AreEqual(1, service.Snapshot().CurrentSegmentIndex);
        Assert.IsTrue(manager.CancelPlayback(interrupted.PlaybackId!).IsAccepted);
        service.Refresh();

        var suspended = service.Snapshot();
        Assert.AreEqual(CabinAnnouncementRunStatus.Suspended, suspended.Status);
        Assert.AreEqual(1, suspended.CurrentSegmentIndex);
        Assert.AreEqual(CabinAnnouncementSegmentStatus.Completed, suspended.Segments[0].Status);
        Assert.AreEqual(CabinAnnouncementSegmentStatus.Pending, suspended.Segments[1].Status);
        Assert.AreEqual(CabinAnnouncementSegmentStatus.Pending, suspended.Segments[2].Status);
        Assert.AreEqual(CabinAnnouncementSegmentStatus.Pending, suspended.Segments[3].Status);
        Assert.AreEqual(0, manager.PendingCount);

        var resume = service.ResumeInterrupted();
        Assert.AreEqual(CabinAnnouncementControlStatus.Restored, resume.Status);
        Assert.AreEqual(1, manager.PendingCount);

        var remainingRoles = new[] { AudioRole.CabinCrew, AudioRole.Purser, AudioRole.CabinCrew };
        for (var index = 0; index < remainingRoles.Length; index++)
        {
            var playback = manager.TryStartNext(Start);
            Assert.IsTrue(playback.IsAccepted);
            Assert.AreEqual(remainingRoles[index], playback.Request!.Role);
            Assert.AreEqual(
                index == 0 ? AtcPhraseologyLanguage.Chinese : AtcPhraseologyLanguage.English,
                playback.Request.Language);
            service.Refresh();
            Assert.IsTrue(manager.CompletePlayback(playback.PlaybackId!, Start).IsAccepted);
            service.Refresh();
        }

        var completed = service.Snapshot();
        Assert.AreEqual(CabinAnnouncementRunStatus.Completed, completed.Status);
        Assert.AreEqual(started.BroadcastId, completed.BroadcastId);
        Assert.IsTrue(completed.Segments.All(segment => segment.Status == CabinAnnouncementSegmentStatus.Completed));
        Assert.AreEqual(0, manager.PendingCount);
    }

    [TestMethod]
    public void PauseResumeStopAndRepeatUseTheSameSequentialRun()
    {
        var manager = new GlobalAudioManager();
        var service = new CabinAnnouncementService(manager);

        var started = service.StartManual(CabinAnnouncementKind.Welcome, CabinAnnouncementLanguage.Chinese);
        Assert.AreEqual(CabinAnnouncementStartStatus.Started, started.Status);
        var first = manager.TryStartNext(Start);
        Assert.IsTrue(first.IsAccepted);
        service.Refresh();
        Assert.AreEqual(CabinAnnouncementControlStatus.Paused, service.Pause().Status);
        Assert.IsTrue(manager.IsActivePlaybackPaused);
        Assert.IsTrue(service.Snapshot().IsPaused);
        Assert.AreEqual(CabinAnnouncementControlStatus.Resumed, service.Resume().Status);
        Assert.IsFalse(manager.IsActivePlaybackPaused);
        Assert.IsTrue(manager.CompletePlayback(first.PlaybackId!, Start).IsAccepted);
        service.Refresh();

        var second = manager.TryStartNext(Start);
        Assert.IsTrue(second.IsAccepted);
        service.Refresh();
        Assert.IsTrue(manager.CompletePlayback(second.PlaybackId!, Start).IsAccepted);
        service.Refresh();
        Assert.AreEqual(CabinAnnouncementRunStatus.Completed, service.Snapshot().Status);

        var replay = service.Repeat();
        Assert.AreEqual(CabinAnnouncementControlStatus.Replayed, replay.Status);
        var replayed = service.Snapshot();
        Assert.AreNotEqual(started.BroadcastId, replayed.BroadcastId);
        Assert.AreEqual(1, manager.PendingCount);
        var playing = manager.TryStartNext(Start);
        Assert.IsTrue(playing.IsAccepted);
        service.Refresh();

        var stop = service.Stop();
        Assert.AreEqual(CabinAnnouncementControlStatus.Stopped, stop.Status);
        Assert.AreEqual(0, manager.PendingCount);
        Assert.AreEqual(0, manager.ActivePlaybacks.Count);
        var cancelled = service.Snapshot();
        Assert.AreEqual(CabinAnnouncementRunStatus.Cancelled, cancelled.Status);
        Assert.IsTrue(cancelled.Segments.All(segment => segment.Status == CabinAnnouncementSegmentStatus.Cancelled));

        var replayAgain = service.Repeat();
        Assert.AreEqual(CabinAnnouncementControlStatus.Replayed, replayAgain.Status);
        Assert.AreEqual(1, manager.PendingCount);
    }

    [TestMethod]
    public void EnglishOnlyRunHasTwoSegmentsAndSupportsManualInterruption()
    {
        var manager = new GlobalAudioManager();
        var service = new CabinAnnouncementService(manager);

        var started = service.StartManual(CabinAnnouncementKind.InFlightService, CabinAnnouncementLanguage.English);
        Assert.AreEqual(CabinAnnouncementStartStatus.Started, started.Status);
        var snapshot = service.Snapshot();
        Assert.AreEqual(2, snapshot.Segments.Count);
        Assert.IsTrue(snapshot.Segments.All(segment => segment.Language == AtcPhraseologyLanguage.English));

        var playback = manager.TryStartNext(Start);
        Assert.IsTrue(playback.IsAccepted);
        service.Refresh();
        var interrupted = service.Interrupt();
        Assert.AreEqual(CabinAnnouncementControlStatus.Interrupted, interrupted.Status);
        Assert.AreEqual(0, manager.PendingCount);
        Assert.AreEqual(CabinAnnouncementRunStatus.Suspended, service.Snapshot().Status);

        var restored = service.ResumeInterrupted();
        Assert.AreEqual(CabinAnnouncementControlStatus.Restored, restored.Status);
        Assert.AreEqual(1, manager.PendingCount);
        var replayed = manager.TryStartNext(Start);
        Assert.IsTrue(replayed.IsAccepted);
        Assert.AreEqual(AudioRole.Purser, replayed.Request!.Role);
        Assert.AreEqual(AtcPhraseologyLanguage.English, replayed.Request.Language);
    }
}
