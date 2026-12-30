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
    private Func<bool, Task<BridgePushbackResult>>? _sendOverride;
    private static readonly Guid Process = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private DateTimeOffset _observationAt = Start;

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
            if (_sendOverride is not null)
                return _sendOverride(stop);
            return _sendThrows
                ? Task.FromException<BridgePushbackResult>(new IOException("pipe"))
                : Task.FromResult(_result);
        },
        () => _now,
        _ => (_now - _observationAt).TotalSeconds);

    private static AtcSessionSummary Summary(FlightPhase phase = FlightPhase.Parked,
        bool pendingReadback = false, bool pendingHandoff = false) => new()
    {
        AircraftKey = BridgeUserAircraftSessionTracker.AircraftKey,
        SessionId = "session-1",
        Callsign = "CCA1234",
        CurrentFlightPhase = phase,
        HasPendingReadback = pendingReadback,
        PendingHandoffStation = pendingHandoff ? AtcStation.Tower : null
    };

    private static HostClearanceReadback Readback(string approval = "approval-1") => new(
        "session-1", AtcPhraseologyScenario.PushbackInstruction, approval, Start);

    private static string TelemetryJson(int generation, bool onGround, double speed, double heading,
        bool paused = false, int flightSequence = 1, string? pausedJson = null) =>
        $$"""{"generation":{{generation}},"flightSequence":{{flightSequence}},"onGround":{{(onGround ? "true" : "false")}},"groundSpeedKt":{{speed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}},"headingDeg":{{heading.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}},"paused":{{pausedJson ?? (paused ? "true" : "false")}}}""";

    private void Advance(double seconds, string? json = null, ulong generation = 1,
        Guid? process = null)
    {
        _now = _now.AddSeconds(seconds);
        if (json is not null)
        {
            _observationAt = _now;
            _observation = new BridgeTelemetryObservation(
                process ?? Process, generation,
                (ulong)Interlocked.Increment(ref _sequence), json);
        }
    }

    [TestInitialize]
    public void SetUp()
    {
        _now = Start;
        _sequence = 0;
        _observationAt = Start;
        _observation = new BridgeTelemetryObservation(
            Process, 1, 1, TelemetryJson(1, true, 0, 10));
        _summary = Summary();
        _readbackToUse = null;
        _takeover = false;
        _speechBusy = false;
        _commands = [];
        _result = new(1, 1, true, "submitted");
        _sendThrows = false;
        _sendOverride = null;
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
        Advance(1, TelemetryJson(2, true, 0, 10), generation: 2);
        var result = workspace.Observe();
        Assert.AreEqual(HostPushbackState.Failed, result.State);
        Assert.AreEqual(1, _commands.Count);
    }

    // ---- PC-21: shared instance, manual/auto split, revocation, strict gates ----

    [TestMethod]
    public async Task ManualStartNeedsNoAutoModeButOtherGatesStillBlock()
    {
        _readbackToUse = Readback();
        _takeover = true;
        var workspace = Workspace();
        Assert.IsFalse(workspace.Status.AutoEnabled);
        Assert.IsFalse(workspace.Status.CanStart);
        var blocked = await workspace.StartAsync();
        Assert.AreNotEqual(HostPushbackState.Started, blocked.State);
        Assert.AreEqual(0, _commands.Count);

        _takeover = false;
        var ready = workspace.Observe();
        Assert.IsTrue(ready.CanStart);
        var started = await workspace.StartAsync();
        Assert.AreEqual(HostPushbackState.Started, started.State);
        Assert.IsFalse(started.AutoEnabled);
        CollectionAssert.AreEqual(new[] { "START" }, _commands);
    }

    [TestMethod]
    public async Task SharedInstanceSameApprovalNeverRestartsAndStopWorksOnce()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        await workspace.ObserveAndAutoStartAsync();
        // Simulated window close/reopen: same shared instance observed again.
        workspace.Observe();
        await workspace.ObserveAndAutoStartAsync();
        await workspace.StartAsync();
        CollectionAssert.AreEqual(new[] { "START" }, _commands);
        Assert.IsTrue(workspace.Status.CanStop);

        var stopped = await workspace.StopAsync();
        Assert.AreEqual(HostPushbackState.Stopped, stopped.State);
        await workspace.StopAsync();
        CollectionAssert.AreEqual(new[] { "START", "STOP" }, _commands);
    }

    [TestMethod]
    public async Task TerminalStateReturnsToReadyOnlyForNewApproval()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        await workspace.ObserveAndAutoStartAsync();
        await workspace.StopAsync();
        var old = workspace.Observe();
        Assert.AreEqual(HostPushbackState.Stopped, old.State);
        Assert.IsFalse(old.CanStart);
        await workspace.ObserveAndAutoStartAsync();
        Assert.AreEqual(2, _commands.Count);

        _readbackToUse = Readback("approval-2");
        var ready = workspace.Observe();
        Assert.AreEqual(HostPushbackState.Ready, ready.State);
        var started = await workspace.ObserveAndAutoStartAsync();
        Assert.AreEqual(HostPushbackState.Started, started.State);
        CollectionAssert.AreEqual(new[] { "START", "STOP", "START" }, _commands);
    }

    [TestMethod]
    public async Task GenerationAndTelemetryInterruptNeverReviveOldApproval()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        await workspace.ObserveAndAutoStartAsync();
        await workspace.StopAsync();

        Advance(1, TelemetryJson(2, true, 0, 10), generation: 2);
        var afterGeneration = workspace.Observe();
        Assert.AreNotEqual(HostPushbackState.Ready, afterGeneration.State);
        Assert.IsFalse(afterGeneration.CanStart);

        _observation = null;
        workspace.Observe();
        Advance(1, TelemetryJson(1, true, 0, 10));
        var revived = workspace.Observe();
        Assert.AreNotEqual(HostPushbackState.Ready, revived.State);
        Assert.IsFalse(revived.CanStart);
        await workspace.ObserveAndAutoStartAsync();
        await workspace.StartAsync();
        CollectionAssert.AreEqual(new[] { "START", "STOP" }, _commands);
    }

    [TestMethod]
    public async Task TakeoverDuringPushbackRevokesWithoutBlindStop()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        await workspace.ObserveAndAutoStartAsync();
        Advance(1, TelemetryJson(1, true, 3.0, 15));
        Assert.AreEqual(HostPushbackState.Moving, workspace.Observe().State);

        _takeover = true;
        var revoked = workspace.Observe();
        Assert.AreEqual(HostPushbackState.Failed, revoked.State);
        Assert.IsTrue(revoked.CanStop);
        CollectionAssert.AreEqual(new[] { "START" }, _commands);

        _takeover = false;
        var stopped = await workspace.StopAsync();
        Assert.AreEqual(HostPushbackState.Stopped, stopped.State);
        await workspace.StopAsync();
        CollectionAssert.AreEqual(new[] { "START", "STOP" }, _commands);
    }

    [TestMethod]
    public async Task DisablingAutoDuringMotionKeepsCompletionDetection()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        await workspace.ObserveAndAutoStartAsync();
        Advance(1, TelemetryJson(1, true, 3.0, 15));
        Assert.AreEqual(HostPushbackState.Moving, workspace.Observe().State);
        workspace.SetAutoEnabled(false);
        Advance(1, TelemetryJson(1, true, 0.1, 15));
        workspace.Observe();
        Advance(2, TelemetryJson(1, true, 0.1, 15));
        workspace.Observe();
        Advance(1, TelemetryJson(1, true, 0.1, 15));
        var completed = workspace.Observe();
        Assert.AreEqual(HostPushbackState.Completed, completed.State);
        Assert.IsFalse(completed.CanStop);
    }

    [TestMethod]
    public async Task StopQueuedDuringStartInFlightRunsOnceAfterAcceptance()
    {
        _readbackToUse = Readback();
        var startCompletion = new TaskCompletionSource<BridgePushbackResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _sendOverride = stop => stop
            ? Task.FromResult(new BridgePushbackResult(2, 1, true, "submitted"))
            : startCompletion.Task;
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);

        var startTask = workspace.StartAsync();
        Assert.AreEqual(HostPushbackState.Requesting, workspace.Status.State);
        Assert.IsTrue(workspace.Status.CanStop);
        var queued = await workspace.StopAsync();
        Assert.AreEqual(HostPushbackState.Requesting, queued.State);
        CollectionAssert.AreEqual(new[] { "START" }, _commands);

        startCompletion.SetResult(new BridgePushbackResult(1, 1, true, "submitted"));
        var finished = await startTask;
        Assert.AreEqual(HostPushbackState.Stopped, finished.State);
        CollectionAssert.AreEqual(new[] { "START", "STOP" }, _commands);
    }

    [TestMethod]
    public async Task SendExceptionIsUnknownOutcomeWithStopAndNoRetry()
    {
        _readbackToUse = Readback();
        _sendThrows = true;
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        var failed = await workspace.ObserveAndAutoStartAsync();
        Assert.AreEqual(HostPushbackState.Failed, failed.State);
        Assert.IsTrue(failed.CanStop);
        await workspace.ObserveAndAutoStartAsync();
        CollectionAssert.AreEqual(new[] { "START" }, _commands);

        _sendThrows = false;
        var stopped = await workspace.StopAsync();
        Assert.AreEqual(HostPushbackState.Stopped, stopped.State);
        CollectionAssert.AreEqual(new[] { "START", "STOP" }, _commands);
    }

    [TestMethod]
    public async Task AckTimeoutIsUnknownOutcomeWithStopAvailable()
    {
        _readbackToUse = Readback();
        _result = new(5, 1, false, "host_ack_timeout");
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        var failed = await workspace.ObserveAndAutoStartAsync();
        Assert.AreEqual(HostPushbackState.Failed, failed.State);
        Assert.IsTrue(failed.CanStop);
        _result = new(6, 1, true, "submitted");
        var stopped = await workspace.StopAsync();
        Assert.AreEqual(HostPushbackState.Stopped, stopped.State);
    }

    [TestMethod]
    public async Task PreWriteRejectionAutoNeverRetriesButManualCan()
    {
        _readbackToUse = Readback();
        _result = BridgePushbackResult.Local("not_connected");
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        var rejected = await workspace.ObserveAndAutoStartAsync();
        Assert.AreEqual(HostPushbackState.WaitingForConditions, rejected.State);
        Assert.IsTrue(rejected.CanStart);
        await workspace.ObserveAndAutoStartAsync();
        CollectionAssert.AreEqual(new[] { "START" }, _commands);

        _result = new(7, 1, true, "submitted");
        var started = await workspace.StartAsync();
        Assert.AreEqual(HostPushbackState.Started, started.State);
        CollectionAssert.AreEqual(new[] { "START", "START" }, _commands);
    }

    [TestMethod]
    public async Task BindingChangeDuringAwaitReceiptDoesNotSetStarted()
    {
        _readbackToUse = Readback();
        var startCompletion = new TaskCompletionSource<BridgePushbackResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _sendOverride = _ => startCompletion.Task;
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        var startTask = workspace.StartAsync();

        Advance(1, TelemetryJson(2, true, 0, 10), generation: 2);
        workspace.Observe();
        startCompletion.SetResult(new BridgePushbackResult(1, 1, true, "submitted"));
        var finished = await startTask;
        Assert.AreEqual(HostPushbackState.Failed, finished.State);
        Assert.IsFalse(finished.CanStop);
        CollectionAssert.AreEqual(new[] { "START" }, _commands);
    }

    [TestMethod]
    public async Task ExpiredReadbackBlocksAutoButManualStillWorks()
    {
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        Advance(121, TelemetryJson(1, true, 0, 10));
        var expired = workspace.Observe();
        Assert.AreNotEqual(HostPushbackState.Ready, expired.State);
        Assert.IsTrue(expired.CanStart);
        await workspace.ObserveAndAutoStartAsync();
        Assert.AreEqual(0, _commands.Count);
        var started = await workspace.StartAsync();
        Assert.AreEqual(HostPushbackState.Started, started.State);
    }

    [TestMethod]
    public void StrictBindingAndTelemetryGatesNeverReady()
    {
        // Readback from another session.
        _readbackToUse = new HostClearanceReadback("session-2",
            AtcPhraseologyScenario.PushbackInstruction, "approval-1", Start);
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        Assert.AreEqual(HostPushbackState.WaitingForClearance, workspace.Status.State);
        Assert.IsFalse(workspace.Status.CanStart);

        // Readback verified in the future.
        _readbackToUse = new HostClearanceReadback("session-1",
            AtcPhraseologyScenario.PushbackInstruction, "approval-1",
            Start.AddSeconds(30));
        var future = workspace.Observe();
        Assert.AreNotEqual(HostPushbackState.Ready, future.State);
        Assert.IsFalse(future.CanStart);

        // paused must be an explicit JSON false; null fails closed.
        _readbackToUse = Readback();
        Advance(1, TelemetryJson(1, true, 0, 10, pausedJson: "null"));
        var pausedNull = workspace.Observe();
        Assert.AreNotEqual(HostPushbackState.Ready, pausedNull.State);
        Assert.IsFalse(pausedNull.CanStart);

        // paused=true blocks and CanStart reflects the real paused value.
        Advance(1, TelemetryJson(1, true, 0, 10, paused: true));
        var paused = workspace.Observe();
        Assert.AreEqual(HostPushbackState.WaitingForConditions, paused.State);
        Assert.IsFalse(paused.CanStart);

        // Telemetry older than 2 s (CurrentAgeSeconds) is not fresh.
        Advance(1, TelemetryJson(1, true, 0, 10));
        Assert.AreEqual(HostPushbackState.Ready, workspace.Observe().State);
        Advance(3);
        var stale = workspace.Observe();
        Assert.AreNotEqual(HostPushbackState.Ready, stale.State);
        Assert.IsFalse(stale.CanStart);

        // JSON generation must match the observation generation.
        Advance(1, TelemetryJson(9, true, 0, 10), generation: 1);
        var mismatched = workspace.Observe();
        Assert.AreNotEqual(HostPushbackState.Ready, mismatched.State);
        Assert.IsFalse(mismatched.CanStart);
    }

    [TestMethod]
    public void NonUserAircraftKeyNeverReady()
    {
        _summary = Summary() with { AircraftKey = "CCA1234" };
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        Assert.AreNotEqual(HostPushbackState.Ready, workspace.Status.State);
        Assert.IsFalse(workspace.Status.CanStart);
    }

    [TestMethod]
    public async Task HeadingWrapDoesNotFakeMovement()
    {
        Advance(0, TelemetryJson(1, true, 0, 359));
        _readbackToUse = Readback();
        var workspace = Workspace();
        workspace.SetAutoEnabled(true);
        await workspace.ObserveAndAutoStartAsync();
        Advance(1, TelemetryJson(1, true, 0, 1));
        Assert.AreEqual(HostPushbackState.Started, workspace.Observe().State);
        Advance(1, TelemetryJson(1, true, 0, 3));
        Assert.AreEqual(HostPushbackState.Moving, workspace.Observe().State);
    }

    [TestMethod]
    public async Task LinkageTicksOnceReportsTransitionsAndRevokes()
    {
        _readbackToUse = Readback();
        var transitions = new List<HostPushbackState>();
        var linkage = new HostPushbackLinkage(Workspace(),
            status => transitions.Add(status.State));
        linkage.Workspace.SetAutoEnabled(true);
        var started = await linkage.TickAsync();
        Assert.AreEqual(HostPushbackState.Started, started.State);
        await linkage.TickAsync();
        CollectionAssert.AreEqual(new[] { "START" }, _commands);
        Assert.AreEqual(1, transitions.Count(state => state == HostPushbackState.Started));

        var revoked = linkage.Revoke("Bridge 已断开，推出自动控制撤销。");
        Assert.AreEqual(HostPushbackState.Failed, revoked.State);
        Assert.IsTrue(revoked.CanStop);
        CollectionAssert.AreEqual(new[] { "START" }, _commands);
    }
}
