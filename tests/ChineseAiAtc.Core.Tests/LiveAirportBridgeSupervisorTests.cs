using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class LiveAirportBridgeSupervisorTests
{
    private sealed class FakeSession : ILiveAirportBridgeSession
    {
        private readonly TaskCompletionSource<bool> completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int disposeCount;

        public Guid ProcessInstance { get; } = Guid.NewGuid();
        public Task Completion => completion.Task;
        public BridgeTelemetryObservation? LatestTelemetry { get; set; }
        public BridgeWeatherObservation? LatestWeather { get; set; }
        public BridgeTrafficObservation? LatestTraffic { get; set; }
        public BridgeMetarObservation? LatestMetar { get; set; }
        public int DisposeCount => Volatile.Read(ref disposeCount);

        public void End() => completion.TrySetResult(true);

        public ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref disposeCount);
            completion.TrySetResult(true);
            return ValueTask.CompletedTask;
        }
    }

    private static async Task Until(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }

    [TestMethod]
    public async Task UnexpectedExitStartsFreshSessionAndDoesNotLeakPreviousTelemetry()
    {
        var sessions = new ConcurrentQueue<FakeSession>();
        await using var supervisor = new LiveAirportBridgeSupervisor(_ =>
        {
            var session = new FakeSession();
            sessions.Enqueue(session);
            return session;
        }, [TimeSpan.FromMilliseconds(10)]);

        await Until(() => sessions.Count == 1 && supervisor.CurrentSession is not null);
        Assert.IsTrue(sessions.TryPeek(out var first));
        first!.LatestTelemetry = new BridgeTelemetryObservation(
            first.ProcessInstance, 1, 1,
            """{"type":"telemetry","source":"MSFS2024_SIMCONNECT","seq":1,"generation":1,"lat":30,"lon":110}""");
        Assert.AreEqual(first.LatestTelemetry, supervisor.LatestTelemetry);

        first.End();
        await Until(() => sessions.Count >= 2 &&
            supervisor.CurrentSession is { } active &&
            active.ProcessInstance != first.ProcessInstance);

        Assert.IsNull(supervisor.LatestTelemetry);
        Assert.AreEqual(1, first.DisposeCount);
        Assert.AreEqual(1, supervisor.RestartCount);
        Assert.AreEqual(LiveAirportBridgeSupervisorState.Running, supervisor.State);
    }

    [TestMethod]
    public async Task FactoryFailureIsRetriedWithoutTerminatingTheSupervisor()
    {
        var attempts = 0;
        var recovered = new FakeSession();
        await using var supervisor = new LiveAirportBridgeSupervisor(_ =>
        {
            if (Interlocked.Increment(ref attempts) == 1)
                throw new IOException("temporary Bridge startup failure");
            return recovered;
        }, [TimeSpan.FromMilliseconds(10)]);

        await Until(() => ReferenceEquals(supervisor.CurrentSession, recovered));

        Assert.AreEqual(2, attempts);
        Assert.AreEqual(1, supervisor.RestartCount);
        StringAssert.Contains(supervisor.LastFailure ?? string.Empty, nameof(IOException));
        Assert.AreEqual(LiveAirportBridgeSupervisorState.Running, supervisor.State);
    }

    [TestMethod]
    public async Task CancellationDuringReconnectDelayPreventsAnotherLaunch()
    {
        var attempts = 0;
        var first = new FakeSession();
        await using var supervisor = new LiveAirportBridgeSupervisor(_ =>
        {
            Interlocked.Increment(ref attempts);
            return first;
        }, [TimeSpan.FromSeconds(2)]);

        await Until(() => ReferenceEquals(supervisor.CurrentSession, first));
        first.End();
        await Until(() => supervisor.State == LiveAirportBridgeSupervisorState.WaitingToReconnect);
        Assert.IsNull(supervisor.CurrentSession);
        Assert.IsNull(supervisor.LatestTelemetry);

        await supervisor.DisposeAsync();

        Assert.AreEqual(1, attempts);
        Assert.AreEqual(1, first.DisposeCount);
        Assert.AreEqual(LiveAirportBridgeSupervisorState.Stopped, supervisor.State);
        Assert.IsNull(supervisor.CurrentSession);
    }

    [TestMethod]
    public void RejectsEmptyOrNonPositiveReconnectSchedules()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            new LiveAirportBridgeSupervisor(_ => new FakeSession(), Array.Empty<TimeSpan>()));
        Assert.ThrowsException<ArgumentException>(() =>
            new LiveAirportBridgeSupervisor(_ => new FakeSession(), [TimeSpan.Zero]));
        Assert.ThrowsException<ArgumentException>(() =>
            new LiveAirportBridgeSupervisor(_ => new FakeSession(), [TimeSpan.FromMilliseconds(-1)]));
    }
}
