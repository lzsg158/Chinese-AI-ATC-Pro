using System.Collections.Generic;
using System.Linq;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// A single Bridge child-process lifetime. Each retry must create a new session
/// so process identity, telemetry sequence and cached observations cannot cross launches.
/// </summary>
public interface ILiveAirportBridgeSession : IAsyncDisposable
{
    Guid ProcessInstance { get; }
    Task Completion { get; }
    BridgeTelemetryObservation? LatestTelemetry { get; }
    BridgeWeatherObservation? LatestWeather { get; }
    BridgeTrafficObservation? LatestTraffic { get; }
    BridgeMetarObservation? LatestMetar { get; }
}

/// <summary>The lifecycle state of the process supervisor, not a SimConnect connection state.</summary>
public enum LiveAirportBridgeSupervisorState
{
    Starting,
    Running,
    WaitingToReconnect,
    Stopped
}

/// <summary>
/// Supervises one isolated Bridge session at a time. Unexpected process exit or
/// startup failure is retried with bounded exponential backoff. Every attempt
/// must be created by the supplied factory as a fresh LiveAirportBridgeHost.
/// </summary>
public sealed class LiveAirportBridgeSupervisor : IAsyncDisposable
{
    private static readonly TimeSpan[] DefaultRestartDelays =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromSeconds(60)
    ];

    private readonly Func<CancellationToken, ILiveAirportBridgeSession> createSession;
    private readonly TimeSpan[] restartDelays;
    private readonly CancellationTokenSource lifetime = new();
    private readonly object gate = new();
    private ILiveAirportBridgeSession? currentSession;
    private LiveAirportBridgeSupervisorState state = LiveAirportBridgeSupervisorState.Starting;
    private int restartCount;
    private string? lastFailure;
    private Task? disposeTask;

    public Task Completion { get; }

    public LiveAirportBridgeSupervisor(
        Func<CancellationToken, ILiveAirportBridgeSession> createSession,
        IReadOnlyList<TimeSpan>? restartDelays = null)
    {
        ArgumentNullException.ThrowIfNull(createSession);
        this.createSession = createSession;
        this.restartDelays = (restartDelays ?? DefaultRestartDelays).ToArray();
        if (this.restartDelays.Length == 0 || this.restartDelays.Any(x => x <= TimeSpan.Zero))
            throw new ArgumentException("At least one positive reconnect delay is required.", nameof(restartDelays));

        Completion = RunAsync(lifetime.Token);
    }

    /// <summary>
    /// Running means a child session was created. It does not prove that
    /// SimConnect has acknowledged the connection; consumers must inspect
    /// fresh telemetry/connection evidence separately.
    /// </summary>
    public LiveAirportBridgeSupervisorState State
    {
        get { lock (gate) return state; }
    }

    public ILiveAirportBridgeSession? CurrentSession
    {
        get { lock (gate) return currentSession; }
    }

    public int RestartCount
    {
        get { lock (gate) return restartCount; }
    }

    public string? LastFailure
    {
        get { lock (gate) return lastFailure; }
    }

    public BridgeTelemetryObservation? LatestTelemetry => CurrentSession?.LatestTelemetry;
    public BridgeWeatherObservation? LatestWeather => CurrentSession?.LatestWeather;
    public BridgeTrafficObservation? LatestTraffic => CurrentSession?.LatestTraffic;
    public BridgeMetarObservation? LatestMetar => CurrentSession?.LatestMetar;

    private async Task RunAsync(CancellationToken cancellation)
    {
        var consecutiveFailures = 0;
        while (!cancellation.IsCancellationRequested)
        {
            ILiveAirportBridgeSession? session = null;
            try
            {
                SetState(LiveAirportBridgeSupervisorState.Starting);
                session = createSession(cancellation)
                    ?? throw new InvalidOperationException("The Bridge session factory returned null.");

                lock (gate)
                {
                    currentSession = session;
                    state = LiveAirportBridgeSupervisorState.Running;
                }

                await session.Completion.WaitAsync(cancellation).ConfigureAwait(false);
                if (!cancellation.IsCancellationRequested)
                    SetFailure("Bridge child session ended unexpectedly.");
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                SetFailure(exception);
            }
            finally
            {
                if (session is not null)
                {
                    lock (gate)
                    {
                        if (ReferenceEquals(currentSession, session))
                            currentSession = null;
                    }

                    try
                    {
                        await session.DisposeAsync().ConfigureAwait(false);
                    }
                    catch (Exception exception)
                    {
                        SetFailure(exception);
                    }
                }
            }

            if (cancellation.IsCancellationRequested)
                break;

            var delay = restartDelays[Math.Min(consecutiveFailures, restartDelays.Length - 1)];
            consecutiveFailures++;
            lock (gate)
            {
                restartCount++;
                state = LiveAirportBridgeSupervisorState.WaitingToReconnect;
            }

            try
            {
                await Task.Delay(delay, cancellation).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                break;
            }
        }

        SetState(LiveAirportBridgeSupervisorState.Stopped);
    }

    private void SetState(LiveAirportBridgeSupervisorState value)
    {
        lock (gate) state = value;
    }

    private void SetFailure(string value)
    {
        lock (gate) lastFailure = value;
    }

    private void SetFailure(Exception exception)
    {
        var message = exception.Message;
        if (message.Length > 512)
            message = message[..512];
        SetFailure(exception.GetType().Name + ": " + message);
    }

    public ValueTask DisposeAsync()
    {
        lock (gate)
        {
            if (disposeTask is null)
            {
                lifetime.Cancel();
                disposeTask = DisposeCoreAsync();
            }
            return new ValueTask(disposeTask);
        }
    }

    private async Task DisposeCoreAsync()
    {
        try
        {
            await Completion.ConfigureAwait(false);
        }
        finally
        {
            lifetime.Dispose();
        }
    }
}
