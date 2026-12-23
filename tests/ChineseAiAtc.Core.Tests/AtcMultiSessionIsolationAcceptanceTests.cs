using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// R01.04 acceptance: multi-session isolation boundaries not already
// covered by AtcSessionManagerTests / AtcAiIntentCandidateTests.
[TestClass]
public sealed class AtcMultiSessionIsolationAcceptanceTests
{
    private static AtcSession NewSession(
        string callsign = "CCA1234",
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = callsign },
            phraseologyLanguage: language);
        session.SetActiveStation(AtcStation.Ground);
        return session;
    }

    private static FrequencyAssignment TowerFrequency() => new()
    {
        FrequencyMHz = 118.025m,
        SpacingKHz = 25m,
        Enabled = true,
        RadioUnit = RadioUnit.COM1
    };

    private static void AdvanceToTakeoff(AtcSession session)
    {
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);
        session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff);
    }

    [TestMethod]
    public void SameCallsign_ExplicitKeysProcessIndependently_AmbiguousCallsignMutatesNeither()
    {
        var manager = new AtcSessionManager();
        var first = NewSession();
        var second = NewSession();
        manager.RegisterSession("ac-a", first);
        manager.RegisterSession("ac-b", second);

        var a = manager.ProcessPilotMessage("ac-a", "CCA1234，申请滑行。");
        var b = manager.ProcessPilotMessage("ac-b", "CCA1234，报告高度三千英尺。");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, a.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, b.Status);
        Assert.AreEqual(1, first.History.Count);
        Assert.AreEqual(1, second.History.Count);
        Assert.AreNotEqual(first.History[0].Text, second.History[0].Text);

        var firstEvents = first.EventJournal.Count;
        var secondEvents = second.EventJournal.Count;
        var ambiguous = manager.ProcessPilotMessageByCallsign("CCA1234，申请滑行。");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.AmbiguousCallsign, ambiguous.Status);
        Assert.AreEqual(1, first.History.Count);
        Assert.AreEqual(1, second.History.Count);
        Assert.AreEqual(firstEvents, first.EventJournal.Count);
        Assert.AreEqual(secondEvents, second.EventJournal.Count);
    }

    [TestMethod]
    public void EventDedupe_DoesNotCrossSessions_AndReplayKeepsState()
    {
        var manager = new AtcSessionManager();
        var first = NewSession();
        var second = NewSession("CES5678");
        manager.RegisterSession("ac-a", first);
        manager.RegisterSession("ac-b", second);

        var sent = manager.ProcessPilotMessage(
            "ac-a", "CCA1234，申请滑行。", eventId: "evt-1");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, sent.Status);

        // Same event ID aimed at another session is a conflict, not a replay,
        // and must not touch that session.
        var crossed = manager.ProcessPilotMessage(
            "ac-b", "CCA1234，申请滑行。", eventId: "evt-1");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.EventConflict, crossed.Status);
        Assert.AreEqual(0, second.History.Count);

        // Other traffic in between does not break replay detection.
        manager.ProcessPilotMessage("ac-b", "CES5678，申请滑行。", eventId: "evt-2");
        var replay = manager.ProcessPilotMessage(
            "ac-a", "CCA1234，申请滑行。", eventId: "evt-1");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.DuplicateEvent, replay.Status);
        Assert.AreEqual(1, first.History.Count);
        Assert.AreEqual(1, second.History.Count);
    }

    [TestMethod]
    public void PhaseTransitions_AreIsolated_IllegalTransitionChangesNeither()
    {
        var manager = new AtcSessionManager();
        var first = NewSession();
        var second = NewSession("CES5678");
        manager.RegisterSession("ac-a", first);
        manager.RegisterSession("ac-b", second);

        AdvanceToTakeoff(first);
        Assert.AreEqual(FlightPhase.Takeoff, first.CurrentFlightPhase);
        Assert.AreEqual(FlightPhase.Unknown, second.CurrentFlightPhase);
        Assert.AreEqual(AtcStation.Tower, first.ExpectedNextStation);
        Assert.IsNull(second.ExpectedNextStation);

        var illegal = second.TryTransitionFlightPhase(
            FlightPhase.Unknown, FlightPhase.Cruise);
        Assert.IsFalse(illegal.IsAccepted);
        Assert.AreEqual(FlightPhase.Unknown, second.CurrentFlightPhase);
        Assert.AreEqual(FlightPhase.Takeoff, first.CurrentFlightPhase);

        var stale = first.TryTransitionFlightPhase(
            FlightPhase.Parked, FlightPhase.Taxi);
        Assert.IsFalse(stale.IsAccepted);
        Assert.AreEqual(FlightPhase.Takeoff, first.CurrentFlightPhase);
        Assert.AreEqual(FlightPhase.Unknown, second.CurrentFlightPhase);
    }

    [TestMethod]
    public void ReadbackAndHandoffState_DoNotLeakAcrossSessions()
    {
        var manager = new AtcSessionManager();
        var first = NewSession();
        var second = NewSession("CES5678");
        manager.RegisterSession("ac-a", first);
        manager.RegisterSession("ac-b", second);
        AdvanceToTakeoff(first);
        AdvanceToTakeoff(second);

        first.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "ins-a",
            Callsign = "CCA1234",
            Runway = "36L",
            AltitudeFeet = 3000
        });
        Assert.IsNotNull(first.PendingReadbackInstruction);
        Assert.IsNull(second.PendingReadbackInstruction);

        // Pending readback blocks only the owning session's handoff.
        var blocked = first.TryBeginControllerHandoff(
            AtcStation.Tower, TowerFrequency());
        Assert.AreEqual(ControllerHandoffStatus.ReadbackPending, blocked.Status);
        var begun = second.TryBeginControllerHandoff(
            AtcStation.Tower, TowerFrequency());
        Assert.AreEqual(
            ControllerHandoffStatus.PendingRadioVerification, begun.Status);
        Assert.IsNull(first.PendingHandoffStation);
        Assert.AreEqual(AtcStation.Tower, second.PendingHandoffStation);

        var confirmed = second.TryConfirmControllerHandoff(AtcStation.Tower,
            new RadioState
            {
                RadioUnit = RadioUnit.COM1,
                IsAvailable = true,
                ActiveFrequencyMHz = 118.025m,
                ObservedAt = DateTimeOffset.UtcNow
            });
        Assert.AreEqual(ControllerHandoffStatus.Completed, confirmed.Status);
        Assert.AreEqual(AtcStation.Tower, second.ActiveStation);
        Assert.AreEqual(AtcStation.Ground, first.ActiveStation);
        Assert.IsNotNull(first.PendingReadbackInstruction);
    }

    [TestMethod]
    public void LanguageSwitch_OneSessionDoesNotAffectOtherOrHistory()
    {
        var manager = new AtcSessionManager();
        var first = NewSession();
        var second = NewSession("CES5678");
        manager.RegisterSession("ac-a", first);
        manager.RegisterSession("ac-b", second);

        manager.ProcessPilotMessage("ac-a", "CCA1234，地面你好。");
        var historyBefore = first.History.Select(h => h.Text).ToArray();

        first.SetPhraseologyLanguage(AtcPhraseologyLanguage.English);
        var english = manager.ProcessPilotMessage("ac-a", "CCA1234 ground hello");
        var chinese = manager.ProcessPilotMessage("ac-b", "CES5678，地面你好。");

        Assert.AreEqual(AtcPhraseologyLanguage.English, english.Response!.Language);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, chinese.Response!.Language);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, second.PhraseologyLanguage);
        CollectionAssert.AreEqual(historyBefore,
            first.History.Take(historyBefore.Length).Select(h => h.Text).ToArray());
    }

    [TestMethod]
    public async Task ClearanceReview_EventsStayInOwningSession()
    {
        var manager = new AtcSessionManager();
        var first = NewSession();
        var second = NewSession("CES5678");
        manager.RegisterSession("ac-a", first);
        manager.RegisterSession("ac-b", second);
        var secondEvents = second.EventJournal.Count;

        var result = await first.ReviewOperationalClearanceAsync(
            new OperationalClearanceProposal
            {
                SessionId = first.SessionId,
                Callsign = "CCA1234",
                AirportId = "CN-APT-0001",
                Intent = AtcIntent.RequestTakeoff,
                RequestedByStation = AtcStation.Tower,
                Runway = "36L"
            },
            "CN-APT-0001");

        Assert.IsFalse(result.CanPresentForControllerReview);
        Assert.AreEqual(secondEvents, second.EventJournal.Count);
        Assert.AreEqual(0, second.History.Count);
    }

    [TestMethod]
    public void ConcurrentDistinctSessions_ResultsLandInOwnHistory()
    {
        var manager = new AtcSessionManager();
        var sessions = new Dictionary<string, AtcSession>();
        for (var i = 0; i < 8; i++)
        {
            var session = NewSession($"CCA{1000 + i}");
            sessions[$"ac-{i}"] = session;
            manager.RegisterSession($"ac-{i}", session);
        }

        Parallel.For(0, 8, i =>
        {
            for (var round = 0; round < 10; round++)
            {
                var result = manager.ProcessPilotMessage(
                    $"ac-{i}",
                    $"CCA{1000 + i}，报告高度三千英尺。",
                    eventId: $"evt-{i}-{round}");
                Assert.AreEqual(
                    AtcPilotMessageRoutingStatus.Processed, result.Status);
                Assert.AreEqual($"ac-{i}", result.AircraftKey);
            }
        });

        foreach (var (key, session) in sessions)
        {
            Assert.AreEqual(10, session.History.Count, key);
            Assert.IsTrue(session.History.All(h =>
                h.Callsign == session.Aircraft.Callsign), key);
        }
    }

    private sealed class DelayedProvider : IAiIntentCandidateProvider
    {
        public string ProviderId => "delayed-test";
        public async Task<AiIntentCandidate?> TryGetCandidateAsync(
            AiIntentCandidateContext context,
            CancellationToken cancellationToken = default)
        {
            await Task.Delay(50, cancellationToken);
            return new AiIntentCandidate
            {
                Callsign = context.AircraftCallsign,
                Intent = AtcIntent.CheckIn,
                Confidence = 0.95
            };
        }
    }

    [TestMethod]
    public async Task ConcurrentAiCandidates_ResultsLandInOwnSession()
    {
        var manager = new AtcSessionManager();
        var first = NewSession();
        var second = NewSession("CES5678");
        manager.RegisterSession("ac-a", first);
        manager.RegisterSession("ac-b", second);
        var provider = new DelayedProvider();

        var results = await Task.WhenAll(
            manager.ProcessPilotMessageWithAiCandidateAsync(
                "ac-a", "CCA1234，今天天气不错。", provider),
            manager.ProcessPilotMessageWithAiCandidateAsync(
                "ac-b", "CES5678，今天天气不错。", provider));

        Assert.IsTrue(results.All(r =>
            r.Status == AtcPilotMessageRoutingStatus.Processed));
        Assert.AreEqual("ac-a", results[0].AircraftKey);
        Assert.AreEqual("ac-b", results[1].AircraftKey);
        Assert.AreEqual(1, first.History.Count);
        Assert.AreEqual(1, second.History.Count);
        Assert.AreEqual("CCA1234", first.History[0].Callsign);
        Assert.AreEqual("CES5678", second.History[0].Callsign);
    }

    [TestMethod]
    public async Task SessionRemovedDuringAi_RoutingFailsCleanly_OtherUnaffected()
    {
        var manager = new AtcSessionManager();
        var first = NewSession();
        var second = NewSession("CES5678");
        manager.RegisterSession("ac-a", first);
        manager.RegisterSession("ac-b", second);

        var pending = manager.ProcessPilotMessageWithAiCandidateAsync(
            "ac-a", "CCA1234，今天天气不错。", new DelayedProvider());
        Assert.IsTrue(manager.TryUnregisterSession("ac-a"));
        var result = await pending;

        Assert.AreEqual(AtcPilotMessageRoutingStatus.AircraftNotFound, result.Status);
        Assert.AreEqual(0, first.History.Count);
        Assert.AreEqual(0, second.History.Count);

        var afterRemoval = manager.ProcessPilotMessage("ac-a", "CCA1234，申请滑行。");
        Assert.AreEqual(
            AtcPilotMessageRoutingStatus.AircraftNotFound, afterRemoval.Status);
        var other = manager.ProcessPilotMessage("ac-b", "CES5678，申请滑行。");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, other.Status);
        Assert.AreEqual(1, second.History.Count);
    }

    [TestMethod]
    public void UnregisterAndReregister_NewSessionIsClean_OldEventIdConflicts()
    {
        var manager = new AtcSessionManager();
        var first = NewSession();
        manager.RegisterSession("ac-a", first);
        manager.ProcessPilotMessage("ac-a", "CCA1234，申请滑行。", eventId: "evt-9");

        Assert.IsTrue(manager.TryUnregisterSession("ac-a"));
        Assert.IsFalse(manager.TryUnregisterSession("ac-a"));

        var replacement = NewSession();
        var registered = manager.RegisterSession("ac-a", replacement);
        Assert.AreEqual(
            AtcSessionRegistrationStatus.Registered, registered.Status);
        Assert.AreEqual(0, replacement.History.Count);

        // The remembered event belongs to the removed session; replaying it
        // into the replacement must not silently process or dedupe.
        var replay = manager.ProcessPilotMessage(
            "ac-a", "CCA1234，申请滑行。", eventId: "evt-9");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.EventConflict, replay.Status);
        Assert.AreEqual(0, replacement.History.Count);

        var fresh = manager.ProcessPilotMessage(
            "ac-a", "CCA1234，申请滑行。", eventId: "evt-10");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, fresh.Status);
        Assert.AreEqual(1, replacement.History.Count);
        Assert.AreEqual(1, first.History.Count);
    }
}
