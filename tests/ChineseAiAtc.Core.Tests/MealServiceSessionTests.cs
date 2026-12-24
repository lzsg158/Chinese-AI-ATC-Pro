using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MealServiceSessionTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 11, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void AutomaticCruiseStartAndManualEntriesShareState()
    {
        var audio = new GlobalAudioManager();
        var service = new MealServiceSession(audio, () => Start);

        var taxi = service.NotifyPhase(FlightPhase.Taxi);
        var cruise = service.NotifyPhase(FlightPhase.Cruise);
        var manual = service.Start(MealServiceStartSource.Manual);

        Assert.AreEqual(MealServiceOperationStatus.NoAutomaticAction, taxi.Status);
        Assert.AreEqual(MealServiceOperationStatus.Started, cruise.Status);
        Assert.AreEqual(MealServiceStartSource.Automatic, cruise.Snapshot.StartSource);
        Assert.AreEqual(MealServiceOperationStatus.AlreadyStarted, manual.Status);
        Assert.AreEqual(MealServiceStatus.InService, service.Snapshot().Status);
        Assert.AreEqual(1, audio.PendingCount);
        Assert.IsTrue(audio.TryStartNext(Start).Request!.Text.Contains("送餐", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ContentKindsAndLanguageQueueWithoutSynthesis()
    {
        var audio = new GlobalAudioManager();
        var service = new MealServiceSession(audio, () => Start);
        Assert.AreEqual(MealServiceOperationStatus.Started,
            service.Start(MealServiceStartSource.Manual).Status);

        var meal = service.QueueContent(MealServiceContent.Meal, AtcPhraseologyLanguage.Chinese);
        var beverage = service.QueueContent(MealServiceContent.Beverage, AtcPhraseologyLanguage.English);
        var special = service.QueueContent(MealServiceContent.SpecialMeal, AtcPhraseologyLanguage.Chinese);
        var snapshot = service.Snapshot();

        Assert.AreEqual(MealServiceOperationStatus.ContentQueued, meal.Status);
        Assert.AreEqual(MealServiceOperationStatus.ContentQueued, beverage.Status);
        Assert.AreEqual(MealServiceOperationStatus.ContentQueued, special.Status);
        Assert.AreEqual(4, audio.PendingCount);
        Assert.AreEqual(MealServiceContent.SpecialMeal, snapshot.LastContent);
        CollectionAssert.AreEquivalent(
            new[]
            {
                MealServiceContent.Meal,
                MealServiceContent.Beverage,
                MealServiceContent.SpecialMeal
            },
            snapshot.AnnouncedContents.ToArray());
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, snapshot.Language);
    }

    [TestMethod]
    public void PauseBlocksContentAndResumeRestoresManualService()
    {
        var audio = new GlobalAudioManager();
        var service = new MealServiceSession(audio, () => Start);
        service.Start(MealServiceStartSource.Manual);
        service.QueueContent(MealServiceContent.Meal);
        var before = audio.PendingCount;

        var paused = service.Pause(MealServicePauseReason.Manual);
        var blocked = service.QueueContent(MealServiceContent.Beverage);
        var resumed = service.Resume();

        Assert.AreEqual(MealServiceOperationStatus.Paused, paused.Status);
        Assert.AreEqual(MealServiceStatus.Paused, paused.Snapshot.Status);
        Assert.AreEqual(MealServicePauseReason.Manual, paused.Snapshot.PauseReasons);
        Assert.AreEqual(MealServiceOperationStatus.BlockedWhilePaused, blocked.Status);
        Assert.AreEqual(MealServiceOperationStatus.Resumed, resumed.Status);
        Assert.AreEqual(MealServiceStatus.InService, service.Snapshot().Status);
        Assert.AreEqual(MealServicePauseReason.None, service.Snapshot().PauseReasons);
        Assert.AreEqual(1, audio.PendingCount);
        Assert.AreEqual(2, before);
    }

    [TestMethod]
    public void TurbulenceAndSafetyBlockResumeUntilManuallyCleared()
    {
        var audio = new GlobalAudioManager();
        var service = new MealServiceSession(audio, () => Start);
        service.Start(MealServiceStartSource.Manual);

        var turbulence = service.SetTurbulence(true);
        var safety = service.SetSafetyEvent(true);
        var earlyResume = service.Resume();
        var clearedTurbulence = service.ClearReason(MealServicePauseReason.Turbulence);
        var stillBlocked = service.Resume();
        var clearedSafety = service.ClearReason(MealServicePauseReason.Safety);
        var stillPaused = service.Snapshot();
        var resumed = service.Resume();

        Assert.AreEqual(MealServiceOperationStatus.Paused, turbulence.Status);
        Assert.AreEqual(MealServiceOperationStatus.Paused, safety.Status);
        Assert.AreEqual(MealServiceOperationStatus.BlockedBySafety, earlyResume.Status);
        Assert.AreEqual(MealServiceOperationStatus.ReasonCleared, clearedTurbulence.Status);
        Assert.AreEqual(MealServiceOperationStatus.BlockedBySafety, stillBlocked.Status);
        Assert.AreEqual(MealServiceOperationStatus.ReasonCleared, clearedSafety.Status);
        Assert.AreEqual(MealServiceStatus.Paused, stillPaused.Status);
        Assert.AreEqual(MealServicePauseReason.None, stillPaused.PauseReasons);
        Assert.AreEqual(MealServiceOperationStatus.Resumed, resumed.Status);
        Assert.AreEqual(MealServiceStatus.InService, service.Snapshot().Status);
    }

    [TestMethod]
    public void EndIsTerminalAndResetCreatesNextFlightService()
    {
        var audio = new GlobalAudioManager();
        var service = new MealServiceSession(audio, () => Start);
        service.Start(MealServiceStartSource.Manual);
        service.QueueContent(MealServiceContent.Meal);

        var ended = service.End();
        var lateResume = service.Resume();
        var lateContent = service.QueueContent(MealServiceContent.Beverage);
        var automaticAfterEnd = service.NotifyPhase(FlightPhase.Cruise);
        var reset = service.ResetForNextFlight();
        var nextFlight = service.Start(MealServiceStartSource.Manual);

        Assert.AreEqual(MealServiceOperationStatus.Ended, ended.Status);
        Assert.AreEqual(MealServiceOperationStatus.AlreadyEnded, lateResume.Status);
        Assert.AreEqual(MealServiceOperationStatus.AlreadyEnded, lateContent.Status);
        Assert.AreEqual(MealServiceOperationStatus.AlreadyEnded, automaticAfterEnd.Status);
        Assert.AreEqual(MealServiceOperationStatus.Reset, reset.Status);
        Assert.AreEqual(MealServiceOperationStatus.Started, nextFlight.Status);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void InvalidInputsDoNotQueueOrChangeState()
    {
        var audio = new GlobalAudioManager();
        var service = new MealServiceSession(audio, () => Start);

        Assert.AreEqual(MealServiceOperationStatus.NotInService, service.Pause(MealServicePauseReason.Manual).Status);
        Assert.AreEqual(MealServiceOperationStatus.NotInService, service.Resume().Status);
        Assert.AreEqual(MealServiceOperationStatus.InvalidSource,
            service.Start((MealServiceStartSource)77).Status);
        Assert.AreEqual(MealServiceOperationStatus.InvalidLanguage,
            service.Start(MealServiceStartSource.Manual, (AtcPhraseologyLanguage)77).Status);
        Assert.AreEqual(MealServiceOperationStatus.InvalidPhase,
            service.NotifyPhase(FlightPhase.Unknown).Status);
        Assert.AreEqual(MealServiceOperationStatus.InvalidContent,
            service.QueueContent((MealServiceContent)77).Status);
        Assert.AreEqual(MealServiceOperationStatus.InvalidReason,
            service.Pause(MealServicePauseReason.None).Status);
        Assert.AreEqual(MealServiceOperationStatus.InvalidReason,
            service.Pause(MealServicePauseReason.Manual | MealServicePauseReason.Safety).Status);
        Assert.AreEqual(MealServiceOperationStatus.InvalidReason,
            service.ClearReason(MealServicePauseReason.Manual).Status);
        Assert.AreEqual(MealServiceOperationStatus.InvalidContent,
            service.QueueContent((MealServiceContent)77, (AtcPhraseologyLanguage)77).Status);
        Assert.AreEqual(MealServiceStatus.NotStarted, service.Snapshot().Status);
        Assert.AreEqual(0, audio.PendingCount);
    }

    [TestMethod]
    public void AutomaticDisabledStillAllowsManualStartAndPhaseTracking()
    {
        var audio = new GlobalAudioManager();
        var service = new MealServiceSession(audio, () => Start) { AutoStartOnCruise = false };

        var automatic = service.NotifyPhase(FlightPhase.Cruise);
        var manual = service.Start(MealServiceStartSource.Manual);
        var descent = service.NotifyPhase(FlightPhase.Descent);

        Assert.AreEqual(MealServiceOperationStatus.AutomaticDisabled, automatic.Status);
        Assert.AreEqual(MealServiceOperationStatus.Started, manual.Status);
        Assert.AreEqual(FlightPhase.Descent, descent.Snapshot.CurrentPhase);
        Assert.AreEqual(MealServiceOperationStatus.NoAutomaticAction, descent.Status);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void SafetyPauseUsesSafetyPriorityAndReplacesPendingContent()
    {
        var audio = new GlobalAudioManager();
        var service = new MealServiceSession(audio, () => Start);
        service.Start(MealServiceStartSource.Manual);
        service.QueueContent(MealServiceContent.Meal);
        Assert.AreEqual(2, audio.PendingCount);

        var paused = service.SetTurbulence(true, AtcPhraseologyLanguage.English);
        Assert.AreEqual(MealServiceOperationStatus.Paused, paused.Status);
        Assert.AreEqual(1, audio.PendingCount);
        var started = audio.TryStartNext(Start);

        Assert.AreEqual(0, audio.PendingCount);
        Assert.IsTrue(started.IsAccepted);
        Assert.IsNotNull(started.Request);
        Assert.AreEqual(AudioPriority.SafetyCritical, started.Request!.Priority);
        Assert.AreEqual(AudioRole.CabinCrew, started.Request.Role);
        Assert.AreEqual(AtcPhraseologyLanguage.English, started.Request.Language);
        Assert.IsTrue(started.Request.Text.Contains("turbulence", StringComparison.Ordinal));
    }
}
