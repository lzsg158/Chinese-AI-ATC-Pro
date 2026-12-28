using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAutoPushbackWorkspaceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);
    private DateTimeOffset _now = Start;
    private long _sequence;
    private BridgeTelemetryObservation? _observation;
    private AtcSessionSummary _summary = Summary();
    private HostClearanceReadback? _readbackToUse;
    private bool _takeover;
    private bool _speechBusy;
    private List<string> _commands = [];
    private BridgePushbackResult _result = new(1, 1, true, "submitted");
    private bool _sendThrows;

    private HostAutoPushbackWorkspace Workspace() => new(
        () => _summary.AircraftKey,
        key => string.Equals(key, _summary.AircraftKey, StringComparison.Ordinal) ? _summary : null,
        key => string.Equals(key, _summary.AircraftKey, StringComparison.Ordinal) ? _readbackToUse : null,
        () => _observation,
        _ => _takeover,
        _ => _speechBusy,
        (stop, _) =>
        {
            _commands.Add(stop ? "STOP" : "START");
            return _sendThrows
                ? Task.FromException<BridgePushbackResult>(new IOException("pipe"))
                : Task.FromResult(_result);
        },
        () => _now);

    private static AtcSessionSummary Summary(FlightPhase phase = FlightPhase.Parked,
        bool pendingReadback = false, bool pendingHandoff = false) => new()
    {
        AircraftKey = "CCA1234",
        SessionId = "session-1",
        Callsign = "CCA1234",
        CurrentFlightPhase = phase,
        HasPendingReadback = pendingReadback,
        PendingHandoffStation = pendingHandoff ? AtcStation.Tower : null
    };

    private static HostClearanceReadback Readback(string approval = "approval-1") => new(
        "session-1", AtcPhraseologyScenario.PushbackInstruction, approval, Start);

    private static string TelemetryJson(int generation, bool onGround, double speed, double heading,
        bool paused = false) =>
        $$"""{"generation":{{generation}},"onGround":{{(onGround ? "true" : "false")}},"groundSpeedKt":{{speed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}},"headingDeg":{{heading.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}},"paused":{{(paused ? "true" : "false")}}}""";

    private void Advance(double seconds, string? json = null)
    {
        _now = _now.AddSeconds(seconds);
        if (json is not null)
            _observation = new BridgeTelemetryObservation(
                Guid.NewGuid(), 1, (ulong)Interlocked.Increment(ref _sequence), json);
    }

    [TestInitialize]
    public void SetUp()
    {
        _now = Start;
        _sequence = 0;
        _observation = new BridgeTelemetryObservation(
            Guid.NewGuid(), 1, 1, TelemetryJson(1, true, 0, 10));
        _summary = Summary();
        _readbackToUse = null;
        _takeover = false;
        _speechBusy = false;
        _commands = [];
        _result = new(1, 1, true, "submitted");
        _sendThrows = false;
    }

    [TestMethod]
    public void DefaultOffAndMissingClearanceNeverStarts()
    {
        var workspace = Workspace();
        Assert.AreEqual(HostPushbackState.Disabled, workspace.Status.State);
        Assert.IsFalse(workspace.Status.AutoEnabled);
        Assert.IsFalse(workspace.Status.CanStart);
        workspace.SetAutoEnabled(true);
        Assert.AreEqual(HostPushbackState.WaitingForClearance, workspace.Status.State);
        Assert.IsFalse(workspace.Status.CanStart);
    }

    [TestMethod]
    public void VerifiedPushbackReadbackAndOptInStartsExactlyOnce()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        Assert.AreEqual(HostPushbackState.Ready, workspace.Status.State);
        Assert.IsTrue(workspace.Status.CanStart);
        var first = workspace.StartAsync().GetAwaiter().GetResult();
        Assert.AreEqual(HostPushbackState.Started, first.State);
        Assert.AreEqual(1, _commands.Count);
        Assert.AreEqual("START", _commands[0]);
        // A second observation with the same approval must not send another START.
        workspace.Observe();
        workspace.Observe();
        Assert.AreEqual(1, _commands.Count);
    }

    [TestMethod]
    public async Task AutoModeStartsOnceWithoutManualClick()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);

        var started = await workspace.ObserveAndAutoStartAsync();

        Assert.AreEqual(HostPushbackState.Started, started.State);
        Assert.AreEqual(1, _commands.Count);
        await workspace.ObserveAndAutoStartAsync();
        Assert.AreEqual(1, _commands.Count);
    }

    [TestMethod]
    public void SafetyGatesBlockUntilTheyClear()
    {
        _readbackToUse = Readback();
        _summary = Summary(pendingHandoff: true);
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        Assert.AreEqual(HostPushbackState.WaitingForConditions, workspace.Status.State);
        Assert.IsFalse(workspace.Status.CanStart);
        _summary = Summary(pendingReadback: true);
        workspace.Observe();
        Assert.AreEqual(HostPushbackState.WaitingForClearance, workspace.Status.State);
        _summary = Summary();
        _speechBusy = true;
        workspace.Observe();
        Assert.AreEqual(HostPushbackState.WaitingForConditions, workspace.Status.State);
        Assert.IsFalse(workspace.Status.CanStart);
        _speechBusy = false;
        _takeover = true;
        workspace.Observe();
        Assert.AreEqual(HostPushbackState.WaitingForConditions, workspace.Status.State);
        _takeover = false;
        Advance(1, TelemetryJson(1, false, 0, 10));
        workspace.Observe();
        Assert.AreEqual(HostPushbackState.WaitingForConditions, workspace.Status.State);
        Advance(1, TelemetryJson(1, true, 3.0, 10));
        workspace.Observe();
        Assert.AreEqual(HostPushbackState.WaitingForConditions, workspace.Status.State);
    }

    [TestMethod]
    public void MovementCompletesAfterStoppingAndStopButtonCloses()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        workspace.StartAsync().GetAwaiter().GetResult();
        Advance(2, TelemetryJson(1, true, 3.0, 15));
        var moving = workspace.Observe();
        Assert.AreEqual(HostPushbackState.Moving, moving.State);
        Assert.IsTrue(moving.CanStop);
        Advance(1, TelemetryJson(1, true, 0.1, 15));
        workspace.Observe();
        Advance(1, TelemetryJson(1, true, 0.1, 15));
        workspace.Observe();
        Advance(1, TelemetryJson(1, true, 0.1, 15));
        workspace.Observe();
        Advance(1, TelemetryJson(1, true, 0.1, 15));
        var completed = workspace.Observe();
        Assert.AreEqual(HostPushbackState.Completed, completed.State);
        Assert.IsFalse(completed.CanStop);
        var noStop = workspace.StopAsync().GetAwaiter().GetResult();
        Assert.AreEqual(HostPushbackState.Completed, noStop.State);
        Assert.AreEqual(1, _commands.Count);
    }

    [TestMethod]
    public void BridgeDenialAndTelemetryLossFailWithoutRetry()
    {
        _readbackToUse = Readback();
        _result = new(2, 1, false, "not_on_ground");
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        var failed = workspace.StartAsync().GetAwaiter().GetResult();
        Assert.AreEqual(HostPushbackState.Failed, failed.State);
        Assert.AreEqual(1, _commands.Count);
        workspace.Observe();
        Assert.AreEqual(1, _commands.Count);

        _readbackToUse = Readback("approval-2");
        _result = new(3, 1, true, "submitted");
        var second = Workspace();
        second.SetAutoEnabled(true);
        second.StartAsync().GetAwaiter().GetResult();
        // Let telemetry expire without a new sample: the started pushback must fail closed.
        Advance(5);
        var expired = second.Observe();
        Assert.AreEqual(HostPushbackState.Failed, expired.State);
    }

    [TestMethod]
    public void SessionGenerationChangeDuringPushbackFailsClosed()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        workspace.StartAsync().GetAwaiter().GetResult();
        Advance(1, TelemetryJson(2, true, 0, 10));
        var result = workspace.Observe();
        Assert.AreEqual(HostPushbackState.Failed, result.State);
        Assert.AreEqual(1, _commands.Count);
    }
}
