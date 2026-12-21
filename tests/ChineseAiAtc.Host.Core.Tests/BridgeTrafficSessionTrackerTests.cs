using System.Diagnostics;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class BridgeTrafficSessionTrackerTests
{
    private static BridgeTrafficTarget Target(
        uint objectId,
        ulong token,
        string? callsign = "CCA1234",
        uint entry = 1) =>
        new(objectId, token, entry, callsign, "Air China", "1234", "Airbus A320",
            30, 110, 10_000, 220, 0, false, 90, 90, 0, 1.0, 0.1);

    private static BridgeTrafficObservation Traffic(
        Guid process,
        bool complete,
        params BridgeTrafficTarget[] targets) =>
        new(process, 1, 125, 1, 100_000, 1.0, 1.2,
            targets.Length + 1, targets.Length + 1, targets.Length, 1, 0, 0,
            complete, complete, false, false, complete ? "complete" : "incomplete",
            targets, Stopwatch.GetTimestamp());

    [TestMethod]
    public void Promote_RequiresCompleteSnapshotAndMemberTarget()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeTrafficSessionTracker(workspace);
        var process = Guid.NewGuid();
        var target = Target(42, 7);
        var other = Target(43, 8, "CES5678", 2);
        var incomplete = Traffic(process, false, target);
        var complete = Traffic(process, true, target);

        Assert.ThrowsException<InvalidOperationException>(
            () => tracker.Promote(incomplete, target, AtcStation.Approach));
        Assert.ThrowsException<ArgumentException>(
            () => tracker.Promote(complete, other, AtcStation.Approach));
        Assert.AreEqual(0, workspace.Sessions.Count);
    }

    [TestMethod]
    public void Promote_CreatesStableSessionKeyAndRejectsDuplicate()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeTrafficSessionTracker(workspace);
        var process = Guid.NewGuid();
        var target = Target(42, 7);

        var first = tracker.Promote(Traffic(process, true, target), target, AtcStation.Approach);
        var duplicate = tracker.Promote(Traffic(process, true, target), target, AtcStation.Approach);

        Assert.IsTrue(first.IsRegistered);
        Assert.AreEqual(
            BridgeTrafficSessionTracker.CreateSessionKey(process, 7),
            first.AircraftKey);
        Assert.AreEqual(AtcSessionRegistrationStatus.AircraftKeyAlreadyRegistered, duplicate.Status);
        var session = workspace.Sessions.Single();
        Assert.AreEqual("CCA1234", session.Callsign);
        Assert.AreEqual(AtcStation.Approach, session.ActiveStation);
    }

    [TestMethod]
    public void Promote_RejectsInvalidTrafficCallsignAndStation()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeTrafficSessionTracker(workspace);
        var process = Guid.NewGuid();
        var missingCallsign = Target(42, 7, null);
        var unknownCallsign = Target(43, 8, "未知呼号", 2);
        var valid = Target(44, 9, "CCA1234", 3);

        Assert.ThrowsException<ArgumentException>(
            () => tracker.Promote(Traffic(process, true, missingCallsign), missingCallsign, AtcStation.Approach));
        Assert.ThrowsException<ArgumentException>(
            () => tracker.Promote(Traffic(process, true, unknownCallsign), unknownCallsign, AtcStation.Approach));
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => tracker.Promote(Traffic(process, true, valid), valid, AtcStation.Unknown));
        Assert.AreEqual(0, workspace.Sessions.Count);
    }

    [TestMethod]
    public void Reconcile_OnlyCompleteSnapshotsRetireAbsentTargets()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeTrafficSessionTracker(workspace);
        var process = Guid.NewGuid();
        var first = Target(42, 7);
        var second = Target(43, 8, "CES5678", 2);
        tracker.Promote(Traffic(process, true, first, second), first, AtcStation.Approach);
        tracker.Promote(Traffic(process, true, first, second), second, AtcStation.Approach);

        Assert.AreEqual(0, tracker.Reconcile(Traffic(process, false, first)));
        Assert.AreEqual(2, workspace.Sessions.Count);

        Assert.AreEqual(1, tracker.Reconcile(Traffic(process, true, first)));
        Assert.AreEqual(1, workspace.Sessions.Count);
        Assert.AreEqual("CCA1234", workspace.Sessions.Single().Callsign);

        Assert.AreEqual(0, tracker.Reconcile(Traffic(process, true, first)));
        Assert.AreEqual(1, workspace.Sessions.Count);

        Assert.AreEqual(1, tracker.Reconcile(Traffic(Guid.NewGuid(), true, first)));
        Assert.AreEqual(0, workspace.Sessions.Count);
    }

    [TestMethod]
    public void Reconcile_NullAndIncompleteNeverRemove()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeTrafficSessionTracker(workspace);
        var process = Guid.NewGuid();
        var target = Target(42, 7);
        tracker.Promote(Traffic(process, true, target), target, AtcStation.Ground);

        Assert.AreEqual(0, tracker.Reconcile(null));
        Assert.AreEqual(0, tracker.Reconcile(Traffic(process, false)));
        Assert.AreEqual(1, workspace.Sessions.Count);
    }

    [TestMethod]
    public void Clear_RemovesOnlyOwnedSessions()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeTrafficSessionTracker(workspace);
        var process = Guid.NewGuid();
        var target = Target(42, 7);
        var key = BridgeTrafficSessionTracker.CreateSessionKey(process, 7);
        workspace.AddAircraft(key, "MANUAL1", AtcStation.Ground);

        var foreign = tracker.Promote(Traffic(process, true, target), target, AtcStation.Approach);
        Assert.AreEqual(AtcSessionRegistrationStatus.AircraftKeyAlreadyRegistered, foreign.Status);
        Assert.AreEqual(0, tracker.Clear());
        Assert.AreEqual(1, workspace.Sessions.Count);

        workspace.AddAircraft("manual-other", "CES5678", AtcStation.Ground);
        var ownedTarget = Target(43, 8, "CCA9999", 2);
        tracker.Promote(Traffic(process, true, ownedTarget), ownedTarget, AtcStation.Approach);
        Assert.AreEqual(1, tracker.Clear());
        Assert.AreEqual(2, workspace.Sessions.Count);
        Assert.IsTrue(workspace.Sessions.Any(summary => summary.AircraftKey == "manual-other"));
        Assert.IsTrue(workspace.Sessions.Any(summary => summary.AircraftKey == key));
    }

    [TestMethod]
    public void SameCallsignTargets_GetDistinctSessionsAndAmbiguousCallsignRouting()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeTrafficSessionTracker(workspace);
        var process = Guid.NewGuid();
        var first = Target(42, 7);
        var second = Target(43, 8, "CCA1234", 2);
        var snapshot = Traffic(process, true, first, second);
        var firstResult = tracker.Promote(snapshot, first, AtcStation.Approach);
        var secondResult = tracker.Promote(snapshot, second, AtcStation.Approach);

        var ambiguous = workspace.SendPilotMessageByCallsign("CCA1234，报告高度3000英尺。");
        var processed = workspace.SendPilotMessageByAircraftKey(
            firstResult.AircraftKey!, "CCA1234，报告高度3000英尺。");

        Assert.AreNotEqual(firstResult.AircraftKey, secondResult.AircraftKey);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.AmbiguousCallsign, ambiguous.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, processed.Status);
        var firstSession = workspace.Sessions.Single(summary => summary.AircraftKey == firstResult.AircraftKey);
        var secondSession = workspace.Sessions.Single(summary => summary.AircraftKey == secondResult.AircraftKey);
        Assert.AreEqual(1, firstSession.HistoryCount);
        Assert.AreEqual(0, secondSession.HistoryCount);
    }
}
