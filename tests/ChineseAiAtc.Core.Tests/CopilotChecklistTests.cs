using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CopilotChecklistTests
{
    [TestMethod]
    public void LibraryDefinesUniqueCompleteChecklistsForEveryClassAndPhase()
    {
        var library = CopilotChecklistLibrary.Default;
        var allIds = new HashSet<string>();

        foreach (var aircraftClass in Enum.GetValues<ChecklistAircraftClass>())
        {
            foreach (var phase in Enum.GetValues<CopilotChecklistPhase>())
            {
                var definition = library.Find(aircraftClass, phase);
                Assert.IsNotNull(definition, $"{aircraftClass}/{phase}");
                Assert.AreEqual(4, definition.Items.Count, $"{aircraftClass}/{phase}");

                foreach (var item in definition.Items)
                {
                    Assert.IsTrue(allIds.Add(item.Id), $"duplicate checklist item id: {item.Id}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(item.Prompt));
                    if (phase is CopilotChecklistPhase.Approach or CopilotChecklistPhase.Landing)
                    {
                        Assert.IsTrue(item.IsLandingConfiguration, item.Id);
                    }
                    else
                    {
                        Assert.IsFalse(item.IsLandingConfiguration, item.Id);
                    }
                }
            }
        }

        Assert.AreEqual(4 * 10 * 4, allIds.Count);
    }

    [TestMethod]
    public void ReadingItemDoesNotConfirmItAndManualConfirmationAdvances()
    {
        var session = new CopilotChecklistSession();
        var firstId = session.Snapshot().CurrentItemId;
        Assert.IsNotNull(firstId);

        var read = session.ReadCurrent();
        Assert.AreEqual(CopilotChecklistActionStatus.Read, read.Status);
        Assert.AreEqual(firstId, read.Snapshot.CurrentItemId);
        Assert.AreEqual(CopilotChecklistItemStatus.ReadOut, read.Snapshot.Items[0].Status);
        Assert.AreEqual(0, read.Snapshot.Items.Count(i => i.Status == CopilotChecklistItemStatus.Confirmed));

        var confirm = session.ConfirmCurrent();
        Assert.AreEqual(CopilotChecklistActionStatus.Confirmed, confirm.Status);
        Assert.AreEqual(CopilotChecklistItemStatus.Confirmed, confirm.Snapshot.Items[0].Status);
        Assert.AreNotEqual(firstId, confirm.Snapshot.CurrentItemId);
        Assert.IsFalse(confirm.Snapshot.IsPhaseComplete);
    }

    [TestMethod]
    public void ManualConfirmationIsAllowedWithoutReading()
    {
        var session = new CopilotChecklistSession();

        var confirm = session.ConfirmCurrent();

        Assert.AreEqual(CopilotChecklistActionStatus.Confirmed, confirm.Status);
        Assert.AreEqual(CopilotChecklistItemStatus.Confirmed, confirm.Snapshot.Items[0].Status);
    }

    [TestMethod]
    public void ConfirmingAllItemsCompletesPhaseAndLeavesNoCurrentItem()
    {
        var session = new CopilotChecklistSession();

        CopilotChecklistActionResult result;
        do
        {
            result = session.ConfirmCurrent();
        }
        while (result.Status == CopilotChecklistActionStatus.Confirmed);

        Assert.AreEqual(CopilotChecklistActionStatus.PhaseComplete, result.Status);
        Assert.IsTrue(result.Snapshot.IsPhaseComplete);
        Assert.IsNull(result.Snapshot.CurrentItemId);
        Assert.AreEqual(CopilotChecklistActionStatus.PhaseComplete, session.ReadCurrent().Status);
    }

    [TestMethod]
    public void ForwardPhaseKeepsEarlierConfirmationsWhileRollbackResetsAffectedPhases()
    {
        var session = new CopilotChecklistSession();
        session.SetPhase(CopilotChecklistPhase.Takeoff);
        session.ConfirmCurrent();
        Assert.AreEqual(CopilotChecklistItemStatus.Confirmed, session.Snapshot().Items[0].Status);

        var forward = session.SetPhase(CopilotChecklistPhase.Cruise);
        Assert.AreEqual(CopilotChecklistActionStatus.PhaseChanged, forward.Status);
        var rollback = session.SetPhase(CopilotChecklistPhase.Takeoff);
        Assert.AreEqual(CopilotChecklistActionStatus.PhaseChanged, rollback.Status);
        Assert.IsTrue(session.Snapshot().Items.All(i => i.Status == CopilotChecklistItemStatus.Pending));
        Assert.IsNotNull(session.Snapshot().CurrentItemId);

        // Returning to Takeoff invalidated Takeoff and all later phases.
        var climb = session.SetPhase(CopilotChecklistPhase.Climb);
        Assert.AreEqual(CopilotChecklistActionStatus.PhaseChanged, climb.Status);
        Assert.IsTrue(session.Snapshot().Items.All(i => i.Status == CopilotChecklistItemStatus.Pending));
    }

    [TestMethod]
    public void GoAroundResetsApproachAndLandingAndReturnsToApproach()
    {
        var session = new CopilotChecklistSession();
        session.SetPhase(CopilotChecklistPhase.Approach);
        while (session.Snapshot().CurrentItemId is not null)
        {
            session.ConfirmCurrent();
        }

        session.SetPhase(CopilotChecklistPhase.Landing);
        session.ConfirmCurrent();
        var goAround = session.ReportGoAround();

        Assert.AreEqual(CopilotChecklistActionStatus.Reset, goAround.Status);
        Assert.AreEqual(CopilotChecklistPhase.Approach, goAround.Snapshot.Phase);
        Assert.IsTrue(goAround.Snapshot.Items.All(i => i.Status == CopilotChecklistItemStatus.Pending));
        Assert.IsNotNull(goAround.Snapshot.LandingConfigurationReminder);
        Assert.AreEqual(CopilotChecklistPhase.Approach, goAround.Snapshot.Phase);

        // Landing was invalidated too and must be reviewed again on the next approach.
        session.SetPhase(CopilotChecklistPhase.Landing);
        Assert.IsTrue(session.Snapshot().Items.All(i => i.Status == CopilotChecklistItemStatus.Pending));
    }

    [TestMethod]
    public void LandingConfigurationReminderClearsOnlyWhenAllLandingItemsAreConfirmed()
    {
        var session = new CopilotChecklistSession();
        session.SetPhase(CopilotChecklistPhase.Approach);
        Assert.IsNotNull(session.Snapshot().LandingConfigurationReminder);

        while (session.Snapshot().Items.Count(i => i.Status != CopilotChecklistItemStatus.Confirmed) > 1)
        {
            session.ConfirmCurrent();
        }

        Assert.IsNotNull(session.Snapshot().LandingConfigurationReminder);
        session.ConfirmCurrent();
        Assert.IsNull(session.Snapshot().LandingConfigurationReminder);
    }

    [TestMethod]
    public void ChangingAircraftClassResetsAllPhasesAndSwitchesTemplates()
    {
        var session = new CopilotChecklistSession(ChecklistAircraftClass.SinglePiston);
        session.SetPhase(CopilotChecklistPhase.Takeoff);
        session.ConfirmCurrent();
        var before = session.Snapshot();
        Assert.AreEqual(ChecklistAircraftClass.SinglePiston, before.AircraftClass);

        var changed = session.SetAircraftClass(ChecklistAircraftClass.Jet);

        Assert.AreEqual(CopilotChecklistActionStatus.Reset, changed.Status);
        Assert.AreEqual(ChecklistAircraftClass.Jet, changed.Snapshot.AircraftClass);
        Assert.AreEqual(CopilotChecklistPhase.Preflight, changed.Snapshot.Phase);
        StringAssert.Contains(changed.Snapshot.Title, "喷气");
        Assert.IsTrue(changed.Snapshot.Items.All(i => i.Status == CopilotChecklistItemStatus.Pending));
        Assert.AreNotEqual(before.Items[0].Definition.Id, changed.Snapshot.Items[0].Definition.Id);
    }

    [TestMethod]
    public void RevalidatingForAircraftChangeResetsEvenWhenClassIsUnchanged()
    {
        var session = new CopilotChecklistSession(ChecklistAircraftClass.Jet);
        session.SetPhase(CopilotChecklistPhase.Takeoff);
        session.ConfirmCurrent();

        var sameClass = session.RevalidateForAircraftChange(ChecklistAircraftClass.Jet);
        Assert.AreEqual(CopilotChecklistActionStatus.Reset, sameClass.Status);
        Assert.AreEqual(ChecklistAircraftClass.Jet, sameClass.Snapshot.AircraftClass);
        Assert.AreEqual(CopilotChecklistPhase.Preflight, sameClass.Snapshot.Phase);
        Assert.IsTrue(sameClass.Snapshot.Items.All(i => i.Status == CopilotChecklistItemStatus.Pending));

        session.SetPhase(CopilotChecklistPhase.Taxi);
        session.ConfirmCurrent();
        var changedClass = session.RevalidateForAircraftChange(ChecklistAircraftClass.Turboprop);
        Assert.AreEqual(ChecklistAircraftClass.Turboprop, changedClass.Snapshot.AircraftClass);
        Assert.AreEqual(CopilotChecklistPhase.Preflight, changedClass.Snapshot.Phase);
        Assert.IsTrue(changedClass.Snapshot.Items.All(i => i.Status == CopilotChecklistItemStatus.Pending));

        var noClass = session.RevalidateForAircraftChange();
        Assert.AreEqual(CopilotChecklistActionStatus.Reset, noClass.Status);
        Assert.AreEqual(ChecklistAircraftClass.Turboprop, noClass.Snapshot.AircraftClass);
    }

    [TestMethod]
    public void UnknownPhaseAndClassAreRejectedWithoutChangingState()
    {
        var session = new CopilotChecklistSession();
        session.SetPhase(CopilotChecklistPhase.Taxi);
        session.ConfirmCurrent();

        var badPhase = session.SetPhase((CopilotChecklistPhase)999);
        var badClass = session.SetAircraftClass((ChecklistAircraftClass)999);

        Assert.AreEqual(CopilotChecklistActionStatus.Rejected, badPhase.Status);
        Assert.AreEqual(CopilotChecklistActionStatus.Rejected, badClass.Status);
        Assert.AreEqual(CopilotChecklistPhase.Taxi, badPhase.Snapshot.Phase);
        Assert.AreEqual(ChecklistAircraftClass.SinglePiston, badClass.Snapshot.AircraftClass);
        Assert.AreEqual(CopilotChecklistItemStatus.Confirmed, badPhase.Snapshot.Items[0].Status);
    }
}
