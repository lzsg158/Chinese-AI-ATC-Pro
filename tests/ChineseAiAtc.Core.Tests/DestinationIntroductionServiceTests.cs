using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class DestinationIntroductionServiceTests
{
    [TestMethod]
    public void DescentQueuesOnceAndFirstPlaybackMarksIntroduced()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(audio);

        var queued = service.Sync(FlightPhase.Descent, "ZBAA");
        Assert.AreEqual(DestinationIntroductionStatus.Queued, queued.Status);
        Assert.AreEqual(1, audio.PendingCount);
        Assert.IsFalse(service.IsIntroduced);
        Assert.IsNotNull(service.Snapshot().PendingRequestId);

        var duplicate = service.Sync(FlightPhase.Descent, "ZBAA");
        Assert.AreEqual(DestinationIntroductionStatus.AlreadyQueued, duplicate.Status);
        Assert.AreEqual(1, audio.PendingCount);

        var started = audio.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        Assert.IsTrue(service.IsIntroduced);
        Assert.AreEqual(started.Request!.RequestId, service.Snapshot().ActiveRequestId);

        audio.CompletePlayback(started.PlaybackId!);
        Assert.AreEqual(DestinationIntroductionStatus.WindowClosed,
            service.Sync(FlightPhase.Approach, "ZBAA").Status);
        Assert.AreEqual(DestinationIntroductionStatus.AlreadyIntroduced,
            service.Sync(FlightPhase.Descent, "ZBAA").Status);
        Assert.AreEqual(0, audio.PendingCount);
    }

    [TestMethod]
    public void DestinationChangeCancelsPendingOldCopyAndQueuesNew()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(audio);
        Assert.AreEqual(DestinationIntroductionStatus.Queued,
            service.Sync(FlightPhase.Descent, "ZBAA").Status);

        var changed = service.Sync(FlightPhase.Descent, "ZSPD");
        Assert.AreEqual(DestinationIntroductionStatus.Queued, changed.Status);
        Assert.AreEqual(1, audio.PendingCount);

        var started = audio.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        Assert.IsTrue(started.Request!.Text.Contains("上海", StringComparison.Ordinal));
        Assert.AreEqual("ZSPD", service.Snapshot().DestinationIcao);
    }

    [TestMethod]
    public void EnteringApproachWithdrawsPendingAndRemainingDelivery()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(audio);
        service.Sync(FlightPhase.Descent, "ZGGG");
        Assert.AreEqual(1, audio.PendingCount);

        var closed = service.Sync(FlightPhase.Approach, "ZGGG");
        Assert.AreEqual(DestinationIntroductionStatus.WindowClosed, closed.Status);
        Assert.AreEqual(0, audio.PendingCount);
        Assert.AreEqual(DestinationIntroductionStatus.WindowClosed, service.LastResult!.Status);

        var restarted = service.Sync(FlightPhase.Descent, "ZGGG");
        Assert.AreEqual(DestinationIntroductionStatus.Queued, restarted.Status);
        var started = audio.TryStartNext();
        var approached = service.Sync(FlightPhase.Approach, "ZGGG");
        Assert.AreEqual(DestinationIntroductionStatus.WindowClosed, approached.Status);
        Assert.AreEqual(0, audio.ActivePlaybacks.Count);
        Assert.IsTrue(service.IsIntroduced);
    }

    [TestMethod]
    public void GoAroundDoesNotResetIntroducedFlag()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(audio);
        service.Sync(FlightPhase.Descent, "ZLXY");
        audio.TryStartNext();
        Assert.IsTrue(service.IsIntroduced);

        Assert.AreEqual(DestinationIntroductionStatus.WindowClosed,
            service.Sync(FlightPhase.GoAround, "ZLXY").Status);
        Assert.IsTrue(service.IsIntroduced);
        Assert.AreEqual(DestinationIntroductionStatus.AlreadyIntroduced,
            service.Sync(FlightPhase.Descent, "ZLXY").Status);
        Assert.AreEqual(0, audio.PendingCount);
    }

    [TestMethod]
    public void MissingDestinationAndUnavailableCopyAreSkipped()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(audio);
        Assert.AreEqual(DestinationIntroductionStatus.DestinationUnknown,
            service.Sync(FlightPhase.Descent, null).Status);
        Assert.AreEqual(DestinationIntroductionStatus.CopyUnavailable,
            service.Sync(FlightPhase.Descent, "ZZZZ").Status);
        Assert.AreEqual(0, audio.PendingCount);
    }

    [TestMethod]
    public void EnglishSelectionUsesPurserRequestAndEnglishCopy()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(audio);
        var result = service.Sync(FlightPhase.Descent, "ZSPD", AtcPhraseologyLanguage.English);
        Assert.AreEqual(DestinationIntroductionStatus.Queued, result.Status);
        var started = audio.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        Assert.AreEqual(AudioRole.Purser, started.Request!.Role);
        Assert.AreEqual(AtcPhraseologyLanguage.English, started.Request.Language);
        Assert.IsTrue(started.Request.Text.StartsWith("Ladies and gentlemen", StringComparison.Ordinal));
    }

    [TestMethod]
    public void InvalidPhaseAndLanguageAreRejected()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(audio);
        Assert.AreEqual(DestinationIntroductionStatus.InvalidPhase,
            service.Sync(FlightPhase.Unknown, "ZBAA").Status);
        Assert.AreEqual(DestinationIntroductionStatus.InvalidLanguage,
            service.Sync(FlightPhase.Descent, "ZBAA", (AtcPhraseologyLanguage)999).Status);
        Assert.AreEqual(0, audio.PendingCount);
    }

    [TestMethod]
    public void FirstPlaybackSignalAfterCancelDoesNotMarkIntroduced()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(audio);
        service.Sync(FlightPhase.Descent, "ZBAA");
        var oldRequest = service.Snapshot().PendingRequestId!;
        service.Sync(FlightPhase.Descent, "ZSPD");
        audio.TryStartNext();
        Assert.IsTrue(service.IsIntroduced);
        Assert.AreNotEqual(oldRequest, service.Snapshot().ActiveRequestId);
    }
}
