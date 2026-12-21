using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class BridgeUserAircraftSessionTrackerTests
{
    private static BridgeTelemetryObservation Telemetry(string json) =>
        new(Guid.NewGuid(), 1, 1, json);

    private static string CallsignTelemetry(string? callsign) =>
        "{\"type\":\"telemetry\",\"source\":\"MSFS2024_SIMCONNECT\",\"callsign\":" +
        (callsign is null ? "null" : System.Text.Json.JsonSerializer.Serialize(callsign)) + "}";

    [TestMethod]
    public void TryReadCallsign_ReadsValidCallsignAndRejectsInvalidPayloads()
    {
        Assert.IsTrue(BridgeTelemetryIdentity.TryReadCallsign(
            CallsignTelemetry("  cca1234  "), out var trimmed));
        Assert.AreEqual("cca1234", trimmed);
        Assert.IsTrue(BridgeTelemetryIdentity.TryReadCallsign(
            CallsignTelemetry("CCA 1234"), out var spaced));
        Assert.AreEqual("CCA 1234", spaced);

        var invalid = new[]
        {
            null,
            "",
            "not-json",
            "{}",
            CallsignTelemetry(null),
            CallsignTelemetry(""),
            CallsignTelemetry("   "),
            CallsignTelemetry("未知呼号"),
            CallsignTelemetry(new string('A', 33)),
            CallsignTelemetry("CCA\u0001"),
            "{\"callsign\":1234}",
            "{\"callsign\":[\"CCA1234\"]}"
        };
        foreach (var payload in invalid)
            Assert.IsFalse(BridgeTelemetryIdentity.TryReadCallsign(payload, out _), payload ?? "<null>");

    }

    [TestMethod]
    public void Observe_ValidTelemetryCreatesOwnedUserSession()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeUserAircraftSessionTracker(workspace, AtcStation.Approach);

        var changed = tracker.Observe(Telemetry(CallsignTelemetry("CCA1234")));

        Assert.IsTrue(changed);
        Assert.AreEqual("CCA1234", tracker.CurrentCallsign);
        var session = workspace.Sessions.Single();
        Assert.AreEqual(BridgeUserAircraftSessionTracker.AircraftKey, session.AircraftKey);
        Assert.AreEqual("CCA1234", session.Callsign);
        Assert.AreEqual(AtcStation.Approach, session.ActiveStation);
    }

    [TestMethod]
    public void Observe_SameCallsignDoesNotResetHistory()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeUserAircraftSessionTracker(workspace, AtcStation.Ground);
        tracker.Observe(Telemetry(CallsignTelemetry("CCA1234")));
        workspace.SendPilotMessageByAircraftKey(
            BridgeUserAircraftSessionTracker.AircraftKey,
            "报告高度3000英尺。");

        var changed = tracker.Observe(Telemetry(CallsignTelemetry("cca 1234")));

        Assert.IsFalse(changed);
        var session = workspace.Sessions.Single();
        Assert.AreEqual(1, session.HistoryCount);
        Assert.AreEqual("CCA1234", tracker.CurrentCallsign);
    }

    [TestMethod]
    public void Observe_CallsignChangeReplacesSessionAndHistory()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeUserAircraftSessionTracker(workspace, AtcStation.Ground);
        tracker.Observe(Telemetry(CallsignTelemetry("CCA1234")));
        workspace.SendPilotMessageByAircraftKey(
            BridgeUserAircraftSessionTracker.AircraftKey,
            "报告高度3000英尺。");

        var changed = tracker.Observe(Telemetry(CallsignTelemetry("CES5678")));

        Assert.IsTrue(changed);
        Assert.AreEqual("CES5678", tracker.CurrentCallsign);
        var session = workspace.Sessions.Single();
        Assert.AreEqual("CES5678", session.Callsign);
        Assert.AreEqual(0, session.HistoryCount);
        Assert.IsNull(session.LastControllerResponse);
    }

    [TestMethod]
    public void Clear_RemovesOnlyOwnedSession()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeUserAircraftSessionTracker(workspace, AtcStation.Ground);
        tracker.Observe(Telemetry(CallsignTelemetry("CCA1234")));

        Assert.IsTrue(tracker.Clear());
        Assert.IsNull(tracker.CurrentCallsign);
        Assert.AreEqual(0, workspace.Sessions.Count);
        Assert.IsFalse(tracker.Clear());
    }

    [TestMethod]
    public void Observe_DoesNotTakeOverForeignReservedSession()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft(BridgeUserAircraftSessionTracker.AircraftKey, "MANUAL1", AtcStation.Ground);
        var tracker = new BridgeUserAircraftSessionTracker(workspace, AtcStation.Approach);

        var changed = tracker.Observe(Telemetry(CallsignTelemetry("CCA1234")));

        Assert.IsFalse(changed);
        Assert.IsNull(tracker.CurrentCallsign);
        Assert.IsFalse(tracker.Clear());
        Assert.AreEqual("MANUAL1", workspace.Sessions.Single().Callsign);
    }

    [TestMethod]
    public void Observe_IgnoresEmptyAndInvalidTelemetry()
    {
        var workspace = new HostSessionWorkspace();
        var tracker = new BridgeUserAircraftSessionTracker(workspace, AtcStation.Ground);

        Assert.IsFalse(tracker.Observe(null));
        Assert.IsFalse(tracker.Observe(Telemetry("[]")));
        Assert.IsFalse(tracker.Observe(Telemetry(CallsignTelemetry(null))));
        Assert.AreEqual(0, workspace.Sessions.Count);
    }

    [TestMethod]
    public void Constructor_RejectsUnknownStation()
    {
        var workspace = new HostSessionWorkspace();
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => new BridgeUserAircraftSessionTracker(workspace, AtcStation.Unknown));
    }
}
