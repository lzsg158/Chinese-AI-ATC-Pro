using System.IO;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostSessionWorkspaceTests
{
    [TestMethod]
    public void AddAircraft_PopulatesSummariesAndRejectsDuplicateWithoutReplacing()
    {
        var workspace = new HostSessionWorkspace();

        var first = workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Approach);
        var duplicate = workspace.AddAircraft("aircraft-a", "CES5678", AtcStation.Ground);
        var other = workspace.AddAircraft("aircraft-b", "CES5678", AtcStation.Ground);

        Assert.IsTrue(first.IsRegistered);
        Assert.AreEqual(AtcSessionRegistrationStatus.AircraftKeyAlreadyRegistered, duplicate.Status);
        Assert.IsTrue(other.IsRegistered);
        Assert.AreEqual(2, workspace.Sessions.Count);
        CollectionAssert.AreEqual(
            new[] { "aircraft-a", "aircraft-b" },
            workspace.Sessions.Select(summary => summary.AircraftKey).ToArray());
        Assert.AreEqual("CCA1234", workspace.Sessions[0].Callsign);
        Assert.AreEqual(AtcStation.Approach, workspace.Sessions[0].ActiveStation);
        Assert.AreEqual(0, workspace.Sessions[0].HistoryCount);
        Assert.IsNull(workspace.Sessions[0].LastControllerResponse);
    }

    [TestMethod]
    public void SendByAircraftKey_UpdatesOnlySelectedSessionSummary()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Approach);
        workspace.AddAircraft("aircraft-b", "CES5678", AtcStation.Approach);

        var result = workspace.SendPilotMessageByAircraftKey("aircraft-a", "报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
        var first = workspace.Sessions.Single(summary => summary.AircraftKey == "aircraft-a");
        var second = workspace.Sessions.Single(summary => summary.AircraftKey == "aircraft-b");
        Assert.AreEqual(1, first.HistoryCount);
        Assert.IsNotNull(first.LastControllerResponse);
        StringAssert.Contains(first.LastControllerResponse!, "3,000");
        Assert.AreEqual(0, second.HistoryCount);
        Assert.IsNull(second.LastControllerResponse);
    }

    [TestMethod]
    public void SendByCallsign_AmbiguousSameCallsignReturnsClarificationWithoutMutation()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Approach);
        workspace.AddAircraft("aircraft-b", "CCA1234", AtcStation.Approach);

        var result = workspace.SendPilotMessageByCallsign("CCA1234，报告高度3000英尺。");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.AmbiguousCallsign, result.Status);
        Assert.IsNull(result.Response);
        CollectionAssert.AreEqual(
            new[] { "aircraft-a", "aircraft-b" },
            result.MatchingAircraftKeys.ToArray());
        Assert.IsTrue(workspace.Sessions.All(summary => summary.HistoryCount == 0));
    }

    [TestMethod]
    public void SendWithEventId_IsIdempotentThroughTheWorkspace()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        const string message = "CCA1234，申请滑行。";

        var first = workspace.SendPilotMessageByAircraftKey("aircraft-a", message, "event-1");
        var duplicate = workspace.SendPilotMessageByAircraftKey("aircraft-a", message, "event-1");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, first.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.DuplicateEvent, duplicate.Status);
        Assert.AreEqual(1, workspace.Sessions.Single().HistoryCount);
    }

    [TestMethod]
    public void SetPhraseologyLanguage_AppliesToExistingAndNewSessions()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Tower);

        workspace.SetPhraseologyLanguage(AtcPhraseologyLanguage.English);
        var existingResponse = workspace.SendPilotMessageByAircraftKey(
            "aircraft-a", "报告高度3000英尺。");

        Assert.AreEqual(AtcPhraseologyLanguage.English, workspace.PhraseologyLanguage);
        Assert.AreEqual(AtcPhraseologyLanguage.English, existingResponse.Response!.Language);
        StringAssert.Contains(existingResponse.Response.Text, "altitude report recorded");
        Assert.IsTrue(workspace.Sessions.All(summary =>
            summary.PhraseologyLanguage == AtcPhraseologyLanguage.English));

        workspace.AddAircraft("aircraft-b", "CES5678", AtcStation.Ground);
        var newResponse = workspace.SendPilotMessageByAircraftKey(
            "aircraft-b", "报告高度3000英尺。");

        Assert.AreEqual(AtcPhraseologyLanguage.English, newResponse.Response!.Language);
        Assert.IsTrue(workspace.Sessions.All(summary =>
            summary.PhraseologyLanguage == AtcPhraseologyLanguage.English));
    }

    [TestMethod]
    public void RemoveAircraft_RemovesSummaryAndRejectsMissingKey()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);

        Assert.IsTrue(workspace.RemoveAircraft("aircraft-a"));
        Assert.IsFalse(workspace.RemoveAircraft("aircraft-a"));
        Assert.AreEqual(0, workspace.Sessions.Count);
    }

    [TestMethod]
    public void ActiveSessionIds_TrackRegisteredSessions()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        var sessionId = workspace.Sessions.Single().SessionId;

        CollectionAssert.AreEqual(new[] { sessionId }, workspace.ActiveSessionIds.ToArray());
        Assert.IsTrue(workspace.RemoveAircraft("aircraft-a"));
        Assert.AreEqual(0, workspace.ActiveSessionIds.Count);
    }

    [TestMethod]
    public void TransitionFlightPhase_UpdatesOnlyTargetSummaryAndRejectsStaleAction()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        workspace.AddAircraft("aircraft-b", "CES5678", AtcStation.Ground);

        var accepted = workspace.TransitionFlightPhase(
            "aircraft-a",
            FlightPhase.Unknown,
            FlightPhase.Parked);

        Assert.AreEqual(FlightPhaseTransitionStatus.Accepted, accepted.Status);
        var first = workspace.Sessions.Single(summary => summary.AircraftKey == "aircraft-a");
        var second = workspace.Sessions.Single(summary => summary.AircraftKey == "aircraft-b");
        Assert.AreEqual(FlightPhase.Parked, first.CurrentFlightPhase);
        Assert.AreEqual(FlightPhase.Unknown, second.CurrentFlightPhase);

        var stale = workspace.TransitionFlightPhase(
            "aircraft-a",
            FlightPhase.Unknown,
            FlightPhase.Taxi);

        Assert.AreEqual(FlightPhaseTransitionStatus.StaleState, stale.Status);
        Assert.AreEqual(
            FlightPhase.Parked,
            workspace.Sessions.Single(summary => summary.AircraftKey == "aircraft-a").CurrentFlightPhase);
    }

    [TestMethod]
    public void TransitionFlightPhase_MissingAircraftReturnsAircraftNotFound()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);

        var result = workspace.TransitionFlightPhase(
            "missing-aircraft",
            FlightPhase.Unknown,
            FlightPhase.Parked);

        Assert.AreEqual(FlightPhaseTransitionStatus.AircraftNotFound, result.Status);
        Assert.AreEqual(FlightPhase.Unknown, workspace.Sessions.Single().CurrentFlightPhase);
    }

    [TestMethod]
    public void InvalidCallsignOrStation_IsRejectedWithoutAddingSession()
    {
        var workspace = new HostSessionWorkspace();

        Assert.ThrowsException<ArgumentException>(
            () => workspace.AddAircraft("aircraft-a", " ", AtcStation.Ground));
        Assert.ThrowsException<ArgumentException>(
            () => workspace.AddAircraft("aircraft-a", "未知呼号", AtcStation.Ground));
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Unknown));
        Assert.AreEqual(0, workspace.Sessions.Count);
    }

    [TestMethod]
    public void PersistentProcessedEventStore_RejectsDuplicateAfterWorkspaceRestart()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "ChineseAiAtcHostDedupe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "processed-events.jsonl");
            var first = new HostSessionWorkspace(manager: new AtcSessionManager(
                new AtcProcessedEventJournalFileStore(path)));
            first.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
            const string message = "CCA1234，申请滑行。";
            Assert.AreEqual(
                AtcPilotMessageRoutingStatus.Processed,
                first.SendPilotMessageByAircraftKey("aircraft-a", message, "event-1").Status);

            var second = new HostSessionWorkspace(manager: new AtcSessionManager(
                new AtcProcessedEventJournalFileStore(path)));
            second.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);

            var repeated = second.SendPilotMessageByAircraftKey("aircraft-a", message, "event-1");

            Assert.AreEqual(AtcPilotMessageRoutingStatus.EventConflict, repeated.Status);
            Assert.AreEqual(0, second.Sessions.Single().HistoryCount);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
