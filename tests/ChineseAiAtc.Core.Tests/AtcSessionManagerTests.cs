using System.Collections.Concurrent;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcSessionManagerTests
{
    private static AtcSession CreateSession(string callsign, AtcStation station = AtcStation.Ground)
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = callsign });
        session.SetActiveStation(station);
        return session;
    }

    [TestMethod]
    public void RegisterSession_RejectsDuplicateKeyAndReusedSession()
    {
        var manager = new AtcSessionManager();
        var first = CreateSession("CCA1234");
        var second = CreateSession("CES5678");

        var registered = manager.RegisterSession("aircraft-a", first);
        Assert.AreEqual(AtcSessionRegistrationStatus.Registered, registered.Status);
        Assert.IsTrue(registered.IsRegistered);
        Assert.AreEqual(1, manager.Count);

        var duplicateKey = manager.RegisterSession("aircraft-a", second);
        Assert.AreEqual(AtcSessionRegistrationStatus.AircraftKeyAlreadyRegistered, duplicateKey.Status);
        Assert.IsFalse(duplicateKey.IsRegistered);

        var reusedSession = manager.RegisterSession("aircraft-b", first);
        Assert.AreEqual(AtcSessionRegistrationStatus.SessionAlreadyRegistered, reusedSession.Status);
        Assert.AreEqual(1, manager.Count);

        Assert.IsTrue(manager.TryGetSession("aircraft-a", out var stored));
        Assert.AreSame(first, stored);
        Assert.IsFalse(manager.TryGetSession("aircraft-b", out _));
        CollectionAssert.AreEqual(new[] { "aircraft-a" }, manager.AircraftKeys.ToArray());
        Assert.AreSame(first, manager.Sessions.Single());

        Assert.IsTrue(manager.TryUnregisterSession("aircraft-a"));
        Assert.IsFalse(manager.TryUnregisterSession("aircraft-a"));
        Assert.AreEqual(0, manager.Count);
    }

    [TestMethod]
    public void GetSessionSummaries_ReflectsStateInStableKeyOrderAsCopiedValues()
    {
        var manager = new AtcSessionManager();
        var first = CreateSession("CCA1234", AtcStation.Approach);
        var second = CreateSession("CES5678", AtcStation.Ground);
        manager.RegisterSession("aircraft-b", second);
        manager.RegisterSession("aircraft-a", first);

        var before = manager.GetSessionSummaries();
        CollectionAssert.AreEqual(
            new[] { "aircraft-a", "aircraft-b" },
            before.Select(summary => summary.AircraftKey).ToArray());
        Assert.AreEqual("CCA1234", before[0].Callsign);
        Assert.AreEqual(AtcStation.Approach, before[0].ActiveStation);
        Assert.AreEqual(0, before[0].HistoryCount);
        Assert.IsNull(before[0].LastControllerResponse);
        Assert.AreEqual(AtcSessionEventJournalPersistenceStatus.NotConfigured,
            before[0].EventJournalPersistenceStatus);
        Assert.IsNull(before[0].EventJournalPersistenceErrorCode);

        manager.ProcessPilotMessage("aircraft-a", "报告高度3000英尺。");

        var after = manager.GetSessionSummaries();
        var changed = after.Single(summary => summary.AircraftKey == "aircraft-a");
        Assert.AreEqual(1, changed.HistoryCount);
        Assert.IsNotNull(changed.LastControllerResponse);
        StringAssert.Contains(changed.LastControllerResponse!, "3,000");
        Assert.AreEqual(3, changed.EventJournalCount);
        Assert.AreEqual("aircraft-a", changed.AircraftKey);
        Assert.AreEqual(0, before[0].HistoryCount);

        var unchanged = after.Single(summary => summary.AircraftKey == "aircraft-b");
        Assert.AreEqual(0, unchanged.HistoryCount);
        Assert.IsNull(unchanged.LastControllerResponse);
    }

    [TestMethod]
    public void ProcessPilotMessage_RoutesByAircraftKeyWithoutCrossSessionMutation()
    {
        var manager = new AtcSessionManager();
        var first = CreateSession("CCA1234", AtcStation.Approach);
        var second = CreateSession("CES5678", AtcStation.Approach);
        manager.RegisterSession("aircraft-a", first);
        manager.RegisterSession("aircraft-b", second);
        var secondEventsBefore = second.EventJournal.Count;

        var firstResult = manager.ProcessPilotMessage("aircraft-a", "报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, firstResult.Status);
        Assert.IsTrue(firstResult.IsProcessed);
        Assert.AreEqual("aircraft-a", firstResult.AircraftKey);
        Assert.AreEqual("CCA1234", firstResult.Callsign);
        Assert.IsNotNull(firstResult.Response);
        Assert.AreEqual(AtcIntent.ReportAltitude, firstResult.Response!.RecognizedIntent);
        Assert.AreEqual(AtcStation.Approach, firstResult.Response.Station);
        Assert.AreEqual(1, first.History.Count);
        Assert.AreEqual(0, second.History.Count);
        Assert.AreEqual(secondEventsBefore, second.EventJournal.Count);

        var secondResult = manager.ProcessPilotMessage("aircraft-b", "报告高度5000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, secondResult.Status);
        Assert.AreEqual("aircraft-b", secondResult.AircraftKey);
        Assert.AreEqual("CES5678", secondResult.Callsign);
        Assert.AreEqual(1, first.History.Count);
        Assert.AreEqual(1, second.History.Count);
        StringAssert.Contains(first.History[0].Text, "3,000");
        StringAssert.Contains(second.History[0].Text, "5,000");
    }

    [TestMethod]
    public void ProcessPilotMessageByCallsign_AmbiguousSameCallsignRequiresStableKeyOrClarification()
    {
        var manager = new AtcSessionManager();
        var first = CreateSession("CCA1234", AtcStation.Approach);
        var second = CreateSession("CCA1234", AtcStation.Approach);
        manager.RegisterSession("aircraft-a", first);
        manager.RegisterSession("aircraft-b", second);
        var firstEventsBefore = first.EventJournal.Count;
        var secondEventsBefore = second.EventJournal.Count;

        var ambiguous = manager.ProcessPilotMessageByCallsign("CCA1234，报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.AmbiguousCallsign, ambiguous.Status);
        Assert.IsFalse(ambiguous.IsProcessed);
        Assert.IsNull(ambiguous.Response);
        CollectionAssert.AreEqual(
            new[] { "aircraft-a", "aircraft-b" },
            ambiguous.MatchingAircraftKeys.ToArray());
        Assert.AreEqual(0, first.History.Count);
        Assert.AreEqual(0, second.History.Count);
        Assert.AreEqual(firstEventsBefore, first.EventJournal.Count);
        Assert.AreEqual(secondEventsBefore, second.EventJournal.Count);

        var explicitRoute = manager.ProcessPilotMessage("aircraft-a", "CCA1234，报告高度3000英尺。");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, explicitRoute.Status);
        Assert.AreEqual(1, first.History.Count);
        Assert.AreEqual(0, second.History.Count);

        second.UpdateAircraft(new AircraftSnapshot { Callsign = "CES5678" });
        var resolved = manager.ProcessPilotMessageByCallsign("CCA1234，报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, resolved.Status);
        Assert.AreEqual("aircraft-a", resolved.AircraftKey);
        Assert.IsNotNull(resolved.Response);
        Assert.AreEqual(AtcStation.Approach, resolved.Response!.Station);
        Assert.AreEqual(2, first.History.Count);
        Assert.AreEqual(0, second.History.Count);
    }

    [TestMethod]
    public void ProcessPilotMessageByCallsign_RejectsMissingConflictingAndUnknownCallsigns()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("CCA1234", AtcStation.Approach);
        manager.RegisterSession("aircraft-a", session);

        var missing = manager.ProcessPilotMessageByCallsign("报告高度3000英尺。");
        var conflicting = manager.ProcessPilotMessageByCallsign(
            "CCA1234，CES5678，报告高度3000英尺。");
        var noMatch = manager.ProcessPilotMessageByCallsign("CES9999，报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.CallsignNotUsable, missing.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.CallsignNotUsable, conflicting.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.AircraftNotFound, noMatch.Status);
        Assert.AreEqual(0, session.History.Count);
        Assert.AreEqual("CES9999", noMatch.Callsign);
        Assert.AreEqual(1, session.EventJournal.Count);
    }

    [TestMethod]
    public void ProcessPilotMessage_RejectsMismatchedOrConflictingCallsignWithoutMutation()
    {
        var manager = new AtcSessionManager();
        var first = CreateSession("CCA1234", AtcStation.Approach);
        var second = CreateSession("CES5678", AtcStation.Approach);
        manager.RegisterSession("aircraft-a", first);
        manager.RegisterSession("aircraft-b", second);
        var firstEventsBefore = first.EventJournal.Count;
        var secondEventsBefore = second.EventJournal.Count;

        var mismatch = manager.ProcessPilotMessage("aircraft-a", "CES5678，报告高度3000英尺。");
        var conflicting = manager.ProcessPilotMessage(
            "aircraft-a",
            "CCA1234，CES5678，报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.CallsignMismatch, mismatch.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.CallsignNotUsable, conflicting.Status);
        Assert.IsNull(mismatch.Response);
        Assert.IsNull(conflicting.Response);
        Assert.AreEqual(0, first.History.Count);
        Assert.AreEqual(0, second.History.Count);
        Assert.AreEqual(firstEventsBefore, first.EventJournal.Count);
        Assert.AreEqual(secondEventsBefore, second.EventJournal.Count);

        var accepted = manager.ProcessPilotMessage("aircraft-a", "CCA1234，报告高度3000英尺。");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, accepted.Status);
        Assert.AreEqual(1, first.History.Count);
        Assert.AreEqual(0, second.History.Count);
    }

    [TestMethod]
    public void ProcessPilotMessage_IsIdempotentForDuplicateEventsAndRejectsConflicts()
    {
        var manager = new AtcSessionManager();
        var first = CreateSession("CCA1234");
        var second = CreateSession("CES5678");
        manager.RegisterSession("aircraft-a", first);
        manager.RegisterSession("aircraft-b", second);
        const string message = "CCA1234，申请滑行。";

        var processed = manager.ProcessPilotMessage("aircraft-a", message, "event-1");
        var duplicate = manager.ProcessPilotMessage("aircraft-a", message, "event-1");
        var duplicateByCallsign = manager.ProcessPilotMessageByCallsign(message, "event-1");
        var conflict = manager.ProcessPilotMessage(
            "aircraft-a",
            "CCA1234，报告高度3000英尺。",
            "event-1");
        var crossSessionConflict = manager.ProcessPilotMessage(
            "aircraft-b",
            "CES5678，申请滑行。",
            "event-1");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, processed.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.DuplicateEvent, duplicate.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.DuplicateEvent, duplicateByCallsign.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.EventConflict, conflict.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.EventConflict, crossSessionConflict.Status);
        Assert.IsNull(duplicate.Response);
        Assert.IsNull(conflict.Response);
        Assert.AreEqual(1, first.History.Count);
        Assert.AreEqual(0, second.History.Count);

        var next = manager.ProcessPilotMessage("aircraft-b", "CES5678，申请滑行。", "event-2");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, next.Status);
        Assert.AreEqual(1, second.History.Count);
    }

    [TestMethod]
    public void ProcessPilotMessage_MatchesVerifiedAirlineAliasesForSameSession()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("CCA1234", AtcStation.Approach);
        manager.RegisterSession("aircraft-a", session);

        var viaKey = manager.ProcessPilotMessage("aircraft-a", "国航1234，报告高度3000英尺。");
        var viaCallsign = manager.ProcessPilotMessageByCallsign(
            "Air China 1234，申请滑行。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, viaKey.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, viaCallsign.Status);
        Assert.AreEqual("CCA1234", viaKey.Callsign);
        Assert.AreEqual("CCA1234", viaCallsign.Callsign);
        Assert.AreEqual(2, session.History.Count);
    }

    [TestMethod]
    public void ProcessPilotMessage_AliasesMatchChineseRegisteredCallsign()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("国航1234", AtcStation.Approach);
        manager.RegisterSession("aircraft-a", session);

        var result = manager.ProcessPilotMessageByCallsign("CCA1234，报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
        Assert.AreEqual("国航1234", result.Callsign);
        Assert.AreEqual("aircraft-a", result.AircraftKey);
        Assert.AreEqual(1, session.History.Count);
    }

    [TestMethod]
    public void ProcessPilotMessage_DoesNotTreatIataPrefixAsIcaoAlias()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("CCA1234", AtcStation.Approach);
        manager.RegisterSession("aircraft-a", session);

        var mismatch = manager.ProcessPilotMessage(
            "aircraft-a", "CA1234，报告高度3000英尺。");
        var noMatch = manager.ProcessPilotMessageByCallsign("CA1234，报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.CallsignMismatch, mismatch.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.AircraftNotFound, noMatch.Status);
        Assert.AreEqual(0, session.History.Count);
    }

    [TestMethod]
    public void ProcessPilotMessageByCallsign_MatchesCallsignIgnoringCaseAndWhitespace()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("cca 1234", AtcStation.Approach);
        manager.RegisterSession("aircraft-a", session);

        var result = manager.ProcessPilotMessageByCallsign("CCA1234，报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
        Assert.AreEqual("aircraft-a", result.AircraftKey);
        Assert.AreEqual(1, session.History.Count);
    }

    [TestMethod]
    public void ProcessPilotMessage_SerializesConcurrentSubmissionsForOneEvent()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("CCA1234", AtcStation.Approach);
        manager.RegisterSession("aircraft-a", session);
        const string message = "CCA1234，报告高度3000英尺。";
        var results = new ConcurrentBag<AtcPilotMessageRoutingResult>();
        using var start = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() =>
            {
                start.Wait();
                results.Add(manager.ProcessPilotMessage("aircraft-a", message, "event-concurrent"));
            }))
            .ToArray();

        start.Set();
        Task.WaitAll(tasks);

        Assert.AreEqual(1, results.Count(result => result.Status == AtcPilotMessageRoutingStatus.Processed));
        Assert.AreEqual(7, results.Count(result => result.Status == AtcPilotMessageRoutingStatus.DuplicateEvent));
        Assert.AreEqual(1, session.History.Count);
    }

    [TestMethod]
    public void InputValidation_RejectsBlankKeysAndEventIds()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("CCA1234");

        Assert.ThrowsException<ArgumentException>(() => manager.RegisterSession(" ", session));
        Assert.ThrowsException<ArgumentNullException>(() => manager.RegisterSession("aircraft-a", null!));
        Assert.ThrowsException<ArgumentException>(
            () => manager.ProcessPilotMessage("aircraft-a", "报告高度3000英尺。", " "));
        Assert.ThrowsException<ArgumentNullException>(
            () => manager.ProcessPilotMessage("aircraft-a", null!));
        Assert.ThrowsException<ArgumentException>(
            () => manager.ProcessPilotMessageByCallsign("CCA1234，报告高度3000英尺。", new string('x', 129)));

        Assert.IsFalse(manager.TryGetSession(" ", out _));
        Assert.IsFalse(manager.TryUnregisterSession(" "));

        var missing = manager.ProcessPilotMessage("missing-aircraft", "报告高度3000英尺。", "event-missing");
        Assert.AreEqual(AtcPilotMessageRoutingStatus.AircraftNotFound, missing.Status);
        Assert.AreEqual("event-missing", missing.EventId);
        Assert.IsNull(missing.Response);
    }
}
