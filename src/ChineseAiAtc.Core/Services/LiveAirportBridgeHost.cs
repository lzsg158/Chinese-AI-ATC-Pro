using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// An out-of-band approval for the current installation. The owner must
/// withdraw it on a scene, catalogue, facility, or authority change.
/// Neither stdout nor an installed package alone can establish approval.
/// </summary>
public sealed record LiveAirportScene(string AirportRecordId, string SourceScanSha256,
    string FacilityEvidenceSha256, string SceneryPackageId, string SceneEvidenceSha256);

/// <summary>Latest observed wire sample. Not authority for COM or automatic control.</summary>
public sealed record BridgeTelemetryObservation(Guid ProcessInstance, ulong Generation, ulong Sequence, string Json)
{
    public long ReceivedAtTimestamp { get; init; } = Stopwatch.GetTimestamp();
    public double CurrentAgeSeconds => Stopwatch.GetElapsedTime(ReceivedAtTimestamp).TotalSeconds;
}

/// <summary>
/// Raw ambient weather values sampled at the user aircraft position. These are
/// observations only: ambient visibility is not RVR/METAR visibility, and the
/// sample is not airport weather when the aircraft is away from that airport.
/// </summary>
public sealed record BridgeWeatherObservation(
    Guid ProcessInstance,
    ulong Generation,
    ulong Sequence,
    double SampleAgeSecondsAtReceipt,
    double SampleLatitude,
    double SampleLongitude,
    double? PressureAltitudeFt,
    double? BarometerHpa,
    double? AmbientPressureHpa,
    bool? BarometerStandard,
    double? AmbientWindVelocityKnots,
    double? AmbientWindDirectionDegreesTrue,
    double? AmbientVisibilityMeters,
    double? AmbientTemperatureCelsius,
    double? AmbientPrecipitationRateMm,
    int? AmbientPrecipitationStateMask,
    long ReceivedAtTimestamp)
{
    public double SampleElapsedSeconds { get; init; }
    public double CurrentAgeSeconds =>
        SampleAgeSecondsAtReceipt + Stopwatch.GetElapsedTime(ReceivedAtTimestamp).TotalSeconds;
}

/// <summary>A nearby aircraft sample from the SimConnect enumeration response.</summary>
public sealed record BridgeTrafficTarget(
    uint ObjectId, ulong TrafficToken, uint EntryNumber, string? Callsign, string? Airline, string? FlightNumber,
    string? Title, double Latitude, double Longitude, double AltitudeFt, double GroundSpeedKnots,
    double VerticalSpeedFpm, bool OnGround, double HeadingDegreesTrue, double TrackDegreesTrue,
    double AglFt, double SampleElapsedSeconds, double SampleAgeSecondsAtReceipt);

/// <summary>
/// A bounded nearby-aircraft enumeration. Partial targets are diagnostic/display
/// data only; IsComplete must be true before any consumer can consider the set complete.
/// </summary>
public sealed record BridgeTrafficObservation(
    Guid ProcessInstance, ulong Generation, uint RequestId, ulong BaseTelemetrySequence,
    double RadiusMeters, double RequestElapsedSeconds, double ObservedElapsedSeconds,
    int? ExpectedCount, int ReceivedCount, int TargetCount,
    int UserAircraftCount, int InvalidCount, int DuplicateCount, bool EnumerationComplete,
    bool IsComplete, bool IsTruncated, bool ProtocolError, string Reason,
    IReadOnlyList<BridgeTrafficTarget> Targets, long ReceivedAtTimestamp)
{
    public double CurrentAgeSeconds => Stopwatch.GetElapsedTime(ReceivedAtTimestamp).TotalSeconds;
}

/// <summary>
/// A syntax- and station-validated METAR received from the in-simulator panel.
/// Receipt age is not the same as report age; freshness policy is evaluated separately.
/// </summary>
public sealed record BridgeMetarObservation(
    Guid ProcessInstance, Guid RequestId, string AirportIdent, string RawReport,
    MetarObservation Observation, long ReceivedAtTimestamp)
{
    public double CurrentAgeSeconds => Stopwatch.GetElapsedTime(ReceivedAtTimestamp).TotalSeconds;
}


/// <summary>
/// Result of one host-issued active-channel tuning request. A bridge "accepted"
/// result means only that SimConnect accepted the event and a readback is still
/// pending; it is never evidence that the aircraft radio changed.
/// </summary>
public sealed record BridgeRadioTuneResult(ulong Id, ulong Generation, bool Accepted, string Reason)
{
    public static BridgeRadioTuneResult Local(string reason) => new(0, 0, false, reason);
}

/// <summary>
/// Result of one host pushback command. Accepted means the bridge submitted the
/// SimConnect toggle event; it is not proof that the aircraft is moving.
/// </summary>
public sealed record BridgePushbackResult(ulong Id, ulong Generation, bool Accepted, string Reason)
{
    public static BridgePushbackResult Local(string reason) => new(0, 0, false, reason);
}

public enum BridgeRadioCommandKind { Tune = 1, Standby = 2, Swap = 3 }

/// <summary>One Bridge command acknowledgement; accepted means submitted only.</summary>
public sealed record BridgeRadioCommandResult(ulong Id, ulong Generation, bool Accepted, string Reason)
{
    public static BridgeRadioCommandResult Local(string reason) => new(0, 0, false, reason);
}

/// <summary>
/// Independent Bridge settlement for a command. It is emitted only after fresh
/// post-command readback matches and no command remains pending.
/// </summary>
public sealed record BridgeRadioSettlement(ulong Id, ulong Generation,
    BridgeRadioCommandKind Kind, RadioUnit Radio, ulong Sequence,
    DateTimeOffset SettledAtUtc, int ActiveKhz, int StandbyKhz);

/// <summary>A point-in-time read-only diagnostic observation, not clearance evidence.</summary>
public sealed record BridgeDiagnosticSnapshot(Guid ProcessInstance, bool IsConnected,
    BridgeTelemetryObservation? Telemetry, BridgeWeatherObservation? Weather,
    BridgeTrafficObservation? Traffic, BridgeMetarObservation? Metar);

/// <summary>
/// Owns one read-only Bridge process. Supply an absolute deployment-trusted
/// path, not a user-selected filename or command. Await disposal before
/// opening another airport. Each launch has a new nonce, even on PID reuse.
/// </summary>
public sealed class LiveAirportBridgeHost : ILiveAirportBridgeSession
{
    private static readonly TimeSpan ShutdownLimit = TimeSpan.FromSeconds(2);
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly object gate = new();
    private readonly TaskCompletionSource stop = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly LiveAirportFacilityReceiver? receiver;
    private LiveAirportEvidence? evidence;
    private readonly LiveAirportScene? approved;
    private bool ended, connected;
    private readonly TaskCompletionSource opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private ulong generation, sequence;
    private ulong firstContinuousSequence;
    private BridgeTelemetryObservation? latest;
    private BridgeWeatherObservation? latestWeather;
    private BridgeTrafficObservation? latestTraffic;
    private BridgeMetarObservation? latestMetar;
    private readonly HashSet<Guid> seenMetarRequestIds = [];
    private readonly Queue<Guid> metarRequestOrder = [];
    private PendingTrafficBatch? pendingTraffic;
    private uint lastTrafficRequestId;
    private readonly Dictionary<ulong, PendingRadioTune> pendingRadioTunes = [];
    private readonly Dictionary<ulong, PendingRadioSettlement> pendingRadioSettlements = [];
    private readonly Dictionary<ulong, PendingPushback> pendingPushbacks = [];
    private ulong nextRadioRequestId = 1;
    private Stream? commandInput;
    private readonly SemaphoreSlim commandWrite = new(1, 1);

    private sealed record PendingRadioTune(ulong Id, ulong Generation, TaskCompletionSource<BridgeRadioTuneResult> Completion);
    private sealed record PendingRadioSettlement(ulong Id, ulong Generation, BridgeRadioCommandKind Kind,
        RadioUnit Unit, TaskCompletionSource<BridgeRadioSettlement?> Completion);

    private sealed record PendingPushback(ulong Id, ulong Generation, TaskCompletionSource<BridgePushbackResult> Completion);

    private sealed record PendingTrafficTarget(BridgeTrafficTarget Value, double ReceivedElapsedSeconds);

    private sealed class PendingTrafficBatch(uint requestId, ulong generation,
        ulong baseTelemetrySequence, int expectedCount)
    {
        public uint RequestId { get; } = requestId;
        public ulong Generation { get; } = generation;
        public ulong BaseTelemetrySequence { get; } = baseTelemetrySequence;
        public int ExpectedCount { get; } = expectedCount;
        public Dictionary<uint, PendingTrafficTarget> Targets { get; } = [];
        public HashSet<uint> ObjectIds { get; } = [];
        public HashSet<ulong> TrafficTokens { get; } = [];
        public int TransportErrors { get; set; }
    }

    public Guid ProcessInstance { get; } = Guid.NewGuid();
    public Task Completion { get; }
    /// <summary>True only after the Bridge receives SimConnect's open acknowledgement and before this process session ends.</summary>
    public bool IsConnected
    {
        get { lock (gate) return connected && !ended; }
    }

    public LiveAirportBridgeHost(string trustedBridgePath, AirportCatalog catalog,
        MsfsAirportMappingLedger ledger, LiveAirportScene? currentScene, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!Path.IsPathFullyQualified(trustedBridgePath)
            || !string.Equals(Path.GetFileName(trustedBridgePath), "ChineseAiAtcBridge.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Expected absolute installed ChineseAiAtcBridge.exe path.", nameof(trustedBridgePath));

        var start = new ProcessStartInfo(Path.GetFullPath(trustedBridgePath))
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        if (currentScene is { } s)
        {
            var candidate = new LiveAirportEvidence(ProcessInstance, s.AirportRecordId, s.SourceScanSha256,
                s.FacilityEvidenceSha256, s.SceneryPackageId, s.SceneEvidenceSha256);
            try
            {
                var bound = LiveAirportFacilityReceiver.TryBind(catalog, ledger, candidate);
                if (bound != null)
                {
                    var code = ledger.AirportMappings.Single(x => x.AirportRecordId == s.AirportRecordId).Facility!.Icao;
                    if (code.Length is >= 3 and <= 7 && code.All(char.IsAsciiLetterOrDigit))
                    {
                        start.ArgumentList.Add(code);
                        approved = s;
                        evidence = candidate;
                        receiver = bound;
                    }
                }
            }
            catch (Exception e) when (e is InvalidOperationException or ArgumentException
                or InvalidDataException or NullReferenceException or FormatException or OverflowException)
            {
                // An unreadable mapping must not disable plain telemetry.
            }
        }
        cancellation.ThrowIfCancellationRequested();
        var child = Process.Start(start) ?? throw new IOException("Could not launch Bridge.");
        // This stream is a private pipe owned by this host, not inherited console
        // input. It is the only channel through which the bridge accepts commands.
        commandInput = child.StandardInput.BaseStream;
        Completion = Task.Run(() => RunAsync(child, cancellation));
    }

    // No callbacks into the UI or scene provider on the pipe drain path.
    // Require an independently refreshed scene on every use. A missed
    // notification cannot expose data once the owner reports a mismatch.
    public LiveAirportFacilityBatch? CurrentFacilities(LiveAirportScene? currentScene)
    {
        lock (gate)
        {
            if (currentScene == null || currentScene != approved) WithdrawScene();
            return ended ? null : receiver?.Current(evidence);
        }
    }

    // Called under gate. A pause can expire telemetry without closing SimConnect
    // or advancing generation. Preserve sequence and replay guards across gaps.
    private void InvalidateTelemetry()
    {
        latest = null;
        latestWeather = null;
        latestTraffic = null;
        latestMetar = null;
        pendingTraffic = null;
    }

    private bool HasFreshTelemetry(long? at = null)
    {
        if (latest is null) return false;
        if (Stopwatch.GetElapsedTime(latest.ReceivedAtTimestamp, at ?? Stopwatch.GetTimestamp()).TotalSeconds < 6.0)
            return true;
        InvalidateTelemetry();
        return false;
    }

    /// <summary>Read all observations in one lock, without mixing samples across a telemetry transition.</summary>
    public BridgeDiagnosticSnapshot CaptureDiagnosticSnapshot()
    {
        lock (gate)
        {
            var at = Stopwatch.GetTimestamp();
            var isConnected = connected && !ended;
            if (!isConnected || !HasFreshTelemetry(at))
                return new(ProcessInstance, isConnected, null, null, null, null);

            var weather = latestWeather is { } w
                && w.SampleAgeSecondsAtReceipt + Stopwatch.GetElapsedTime(w.ReceivedAtTimestamp, at).TotalSeconds < 6.0
                ? w : null;
            var traffic = latestTraffic is { } t
                && Stopwatch.GetElapsedTime(t.ReceivedAtTimestamp, at).TotalSeconds < 5.0 ? t : null;
            var metar = latestMetar is { } m
                && Stopwatch.GetElapsedTime(m.ReceivedAtTimestamp, at).TotalSeconds < 60.0 ? m : null;
            return new(ProcessInstance, true, latest, weather, traffic, metar);
        }
    }

    public BridgeTelemetryObservation? LatestTelemetry
    {
        get
        {
            lock (gate)
                return HasFreshTelemetry() ? latest : null;
        }
    }

    public BridgeWeatherObservation? LatestWeather
    {
        get
        {
            lock (gate)
                return HasFreshTelemetry() && latestWeather is { } value && value.CurrentAgeSeconds < 6.0
                    ? value : null;
        }
    }

    public BridgeMetarObservation? LatestMetar
    {
        get
        {
            lock (gate)
                return HasFreshTelemetry() && latestMetar is { } value && value.CurrentAgeSeconds < 60.0
                    ? value : null;
        }
    }

    public BridgeTrafficObservation? LatestTraffic
    {
        get
        {
            lock (gate)
                return HasFreshTelemetry() && latestTraffic is { } value && value.CurrentAgeSeconds < 5.0
                    ? value : null;
        }
    }

    // Revocation is permanent for this launch. A fresh grant requires
    // another launch; no delayed output can reauthorize an older binding.
    public void WithdrawScene()
    {
        lock (gate)
        {
            evidence = null;
            receiver?.Close();
        }
    }

    /// <summary>
    /// Send one strictly formatted TUNE command over the private bridge pipe and
    /// await the bridge's framed radioResult. The host replaces the active COM
    /// frequency only through this command; the bridge still validates
    /// generation, freshness, transmitter selection and readback state.
    /// </summary>
    public async Task<BridgeRadioTuneResult> TuneActiveFrequencyAsync(
        RadioUnit unit, int expectedKhz, int targetKhz, CancellationToken cancellationToken = default)
    {
        var result = await SendRadioCommandCoreAsync(BridgeRadioCommandKind.Tune, unit,
            expectedKhz, null, targetKhz, expectSettlement: false, expectedGeneration: null, cancellationToken).ConfigureAwait(false);
        return new BridgeRadioTuneResult(result.Id, result.Generation, result.Accepted, result.Reason);
    }

    /// <summary>
    /// Sends one strict pushback START/STOP command over the private Bridge pipe.
    /// The host only forwards the operator's explicit choice; the bridge still
    /// validates generation, SimConnect state, ground state and freshness.
    /// </summary>
    public async Task<BridgePushbackResult> RequestPushbackAsync(
        bool stop, CancellationToken cancellationToken = default)
    {
        PendingPushback pending;
        Stream stream;
        lock (gate)
        {
            if (ended || !connected || generation == 0 || commandInput is null)
                return BridgePushbackResult.Local("not_connected");
            // PC-21: STOP is exempt from the telemetry-freshness gate so a
            // pushback that may still be moving can always be stopped while
            // the same Bridge generation is connected; START stays strict.
            if (!stop && (!HasFreshTelemetry() || latest!.CurrentAgeSeconds > 2.0))
                return BridgePushbackResult.Local("stale_telemetry");
            if (nextRadioRequestId > 9007199254740991UL)
                return BridgePushbackResult.Local("request_id_exhausted");
            var id = nextRadioRequestId++;
            pending = new PendingPushback(id, generation,
                new(TaskCreationOptions.RunContinuationsAsynchronously));
            pendingPushbacks.Add(id, pending);
            stream = commandInput;
        }

        var command = $"PUSHBACK {pending.Id} {pending.Generation} {(stop ? "STOP" : "START")}\n";
        try
        {
            await commandWrite.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                lock (gate)
                {
                    if (ended || !connected || generation != pending.Generation
                        || !ReferenceEquals(commandInput, stream)
                        || (!stop && (!HasFreshTelemetry()
                            || latest!.CurrentAgeSeconds > 2.0)))
                    {
                        pendingPushbacks.Remove(pending.Id);
                        return BridgePushbackResult.Local("control_changed_before_write");
                    }
                }
                await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(command), cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                commandWrite.Release();
            }
        }
        catch (OperationCanceledException)
        {
            pendingPushbacks.Remove(pending.Id);
            throw;
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException)
        {
            pendingPushbacks.Remove(pending.Id);
            return BridgePushbackResult.Local("bridge_write_failed");
        }

        try
        {
            return await pending.Completion.Task
                .WaitAsync(TimeSpan.FromSeconds(6), cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            pendingPushbacks.Remove(pending.Id);
            return new BridgePushbackResult(pending.Id, pending.Generation, false, "host_ack_timeout");
        }
        catch (OperationCanceledException)
        {
            pendingPushbacks.Remove(pending.Id);
            throw;
        }
    }

    private void ReceivePushbackResult(JsonElement item)
    {
        if (!item.TryGetProperty("id", out var idElement) || idElement.ValueKind != JsonValueKind.Number
            || !idElement.TryGetUInt64(out var id) || id == 0)
            return;
        if (!item.TryGetProperty("generation", out var generationElement)
            || generationElement.ValueKind != JsonValueKind.Number
            || !generationElement.TryGetUInt64(out var resultGeneration))
            return;
        if (!item.TryGetProperty("status", out var statusElement)
            || statusElement.ValueKind != JsonValueKind.String)
            return;
        var status = statusElement.GetString();
        if (status is not ("accepted" or "denied"))
            return;
        if (!item.TryGetProperty("reason", out var reasonElement)
            || reasonElement.ValueKind != JsonValueKind.String)
            return;
        var reason = reasonElement.GetString();
        if (string.IsNullOrEmpty(reason) || reason.Length > 64)
            return;
        if (!pendingPushbacks.TryGetValue(id, out var pending) || pending.Generation != resultGeneration)
            return;
        pendingPushbacks.Remove(id);
        pending.Completion.TrySetResult(new BridgePushbackResult(id, resultGeneration, status == "accepted", reason));
    }

    /// <summary>
    /// Send one strict V2 radio command over the private pipe. Only STANDBY/SWAP
    /// are used by the V2 handoff path; TUNE stays available for the manual
    /// active-frequency path. Accepted is a submission receipt, never settlement.
    /// </summary>
    public async Task<BridgeRadioCommandResult> SendRadioCommandAsync(
        BridgeRadioCommandKind kind, RadioUnit unit, int expectedActiveKhz,
        int? expectedStandbyKhz, int? targetKhz, ulong expectedGeneration, CancellationToken cancellationToken = default)
    {
        if (kind is not (BridgeRadioCommandKind.Standby or BridgeRadioCommandKind.Swap))
            return BridgeRadioCommandResult.Local("unsupported_command");
        return await SendRadioCommandCoreAsync(kind, unit, expectedActiveKhz,
            expectedStandbyKhz, targetKhz, expectSettlement: true, expectedGeneration, cancellationToken).ConfigureAwait(false);
    }

    private async Task<BridgeRadioCommandResult> SendRadioCommandCoreAsync(
        BridgeRadioCommandKind kind, RadioUnit unit, int expectedActiveKhz,
        int? expectedStandbyKhz, int? targetKhz, bool expectSettlement, ulong? expectedGeneration,
        CancellationToken cancellationToken)
    {
        static bool ValidKhz(int value) => value is >= 118000 and <= 136975 && value % 25 == 0;
        if (unit is not (RadioUnit.COM1 or RadioUnit.COM2))
            return BridgeRadioCommandResult.Local("unsupported_radio");
        if (!ValidKhz(expectedActiveKhz))
            return BridgeRadioCommandResult.Local("frequency_changed_or_unknown");
        if (kind == BridgeRadioCommandKind.Tune)
        {
            if (targetKhz is not { } tune || !ValidKhz(tune))
                return BridgeRadioCommandResult.Local("target_outside_supported_channels");
            if (expectedActiveKhz == tune)
                return BridgeRadioCommandResult.Local("already_tuned");
        }
        else if (kind == BridgeRadioCommandKind.Standby)
        {
            if (expectedStandbyKhz is not { } standby || !ValidKhz(standby))
                return BridgeRadioCommandResult.Local("frequency_changed_or_unknown");
            if (targetKhz is not { } target || !ValidKhz(target))
                return BridgeRadioCommandResult.Local("target_outside_supported_channels");
            if (target == expectedActiveKhz || target == standby)
                return BridgeRadioCommandResult.Local("already_tuned");
        }
        else if (kind == BridgeRadioCommandKind.Swap)
        {
            if (expectedStandbyKhz is not { } standby || !ValidKhz(standby))
                return BridgeRadioCommandResult.Local("frequency_changed_or_unknown");
            if (standby == expectedActiveKhz)
                return BridgeRadioCommandResult.Local("already_tuned");
        }
        else
        {
            return BridgeRadioCommandResult.Local("unsupported_command");
        }

        PendingRadioTune pending;
        Stream stream;
        lock (gate)
        {
            if (ended || !connected || generation == 0 || commandInput is null)
                return BridgeRadioCommandResult.Local("not_connected");
            if (!HasFreshTelemetry() || (expectSettlement && latest!.CurrentAgeSeconds > 2.0))
                return BridgeRadioCommandResult.Local("stale_readback");
            if (expectSettlement && generation != expectedGeneration)
                return BridgeRadioCommandResult.Local("wrong_generation");
            if (nextRadioRequestId > 9007199254740991UL)
                return BridgeRadioCommandResult.Local("request_id_exhausted");
            var id = nextRadioRequestId++;
            pending = new PendingRadioTune(id, generation, new(TaskCreationOptions.RunContinuationsAsynchronously));
            pendingRadioTunes.Add(id, pending);
            if (expectSettlement)
                pendingRadioSettlements.Add(id, new(id, generation, kind, unit,
                    new(TaskCreationOptions.RunContinuationsAsynchronously)));
            stream = commandInput;
        }

        var radio = unit == RadioUnit.COM1 ? 1 : 2;
        var command = kind switch
        {
            BridgeRadioCommandKind.Tune =>
                $"TUNE {pending.Id} {pending.Generation} {radio} {expectedActiveKhz} {targetKhz!.Value}\n",
            BridgeRadioCommandKind.Standby =>
                $"STANDBY {pending.Id} {pending.Generation} {radio} {expectedActiveKhz} {expectedStandbyKhz!.Value} {targetKhz!.Value}\n",
            _ =>
                $"SWAP {pending.Id} {pending.Generation} {radio} {expectedActiveKhz} {expectedStandbyKhz!.Value}\n"
        };
        try
        {
            await commandWrite.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (expectSettlement)
                {
                    lock (gate)
                    {
                        if (ended || !connected || generation != expectedGeneration
                            || !ReferenceEquals(commandInput, stream) || !HasFreshTelemetry()
                            || latest!.CurrentAgeSeconds > 2.0)
                        {
                            RemovePending(pending.Id);
                            return BridgeRadioCommandResult.Local("control_changed_before_write");
                        }
                    }
                }
                // The private wire command contains the originally authorized
                // generation. A later native generation cannot accept it.
                await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(command), cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                commandWrite.Release();
            }
        }
        catch (OperationCanceledException)
        {
            RemovePending(pending.Id);
            throw;
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException)
        {
            RemovePending(pending.Id);
            return BridgeRadioCommandResult.Local("bridge_write_failed");
        }

        try
        {
            var receipt = await pending.Completion.Task
                .WaitAsync(TimeSpan.FromSeconds(6), cancellationToken).ConfigureAwait(false);
            return new BridgeRadioCommandResult(receipt.Id, receipt.Generation, receipt.Accepted, receipt.Reason);
        }
        catch (TimeoutException)
        {
            RemovePending(pending.Id);
            return new BridgeRadioCommandResult(pending.Id, pending.Generation, false, "host_ack_timeout");
        }
        catch (OperationCanceledException)
        {
            RemovePending(pending.Id);
            throw;
        }
    }

    /// <summary>Read-only wait for the bridge's independently emitted settlement.</summary>
    public async Task<BridgeRadioSettlement?> WaitForRadioSettlementAsync(
        ulong id, CancellationToken cancellationToken = default)
    {
        Task<BridgeRadioSettlement?> completion;
        lock (gate)
        {
            if (!pendingRadioSettlements.TryGetValue(id, out var pending))
                return null;
            completion = pending.Completion.Task;
        }
        try
        {
            return await completion.WaitAsync(TimeSpan.FromSeconds(6), cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            lock (gate) pendingRadioSettlements.Remove(id);
        }
    }

    private void RemovePending(ulong id)
    {
        lock (gate)
        {
            pendingRadioTunes.Remove(id);
            pendingRadioSettlements.Remove(id);
        }
    }

    private void ReceiveRadioResult(JsonElement item)
    {
        if (!item.TryGetProperty("id", out var idElement) || idElement.ValueKind != JsonValueKind.Number
            || !idElement.TryGetUInt64(out var id) || id == 0)
            return;
        if (!item.TryGetProperty("generation", out var generationElement)
            || generationElement.ValueKind != JsonValueKind.Number
            || !generationElement.TryGetUInt64(out var resultGeneration))
            return;
        if (!item.TryGetProperty("status", out var statusElement)
            || statusElement.ValueKind != JsonValueKind.String)
            return;
        var status = statusElement.GetString();
        if (status is not ("accepted" or "denied"))
            return;
        if (!item.TryGetProperty("reason", out var reasonElement)
            || reasonElement.ValueKind != JsonValueKind.String)
            return;
        var reason = reasonElement.GetString();
        if (string.IsNullOrEmpty(reason) || reason.Length > 64)
            return;
        if (!pendingRadioTunes.TryGetValue(id, out var pending) || pending.Generation != resultGeneration)
            return;
        pendingRadioTunes.Remove(id);
        pending.Completion.TrySetResult(new(id, resultGeneration, status == "accepted", reason));
        if (status != "accepted" && pendingRadioSettlements.Remove(id, out var settlement))
            settlement.Completion.TrySetResult(null);
    }

    private void ReceiveRadioSettlement(JsonElement item)
    {
        if (!item.TryGetProperty("id", out var idElement) || idElement.ValueKind != JsonValueKind.Number
            || !idElement.TryGetUInt64(out var id) || id == 0)
            return;
        if (!item.TryGetProperty("generation", out var generationElement)
            || generationElement.ValueKind != JsonValueKind.Number
            || !generationElement.TryGetUInt64(out var resultGeneration))
            return;
        if (!item.TryGetProperty("kind", out var kindElement) || kindElement.ValueKind != JsonValueKind.String)
            return;
        var kind = kindElement.GetString() switch
        {
            "tune" => BridgeRadioCommandKind.Tune,
            "standby" => BridgeRadioCommandKind.Standby,
            "swap" => BridgeRadioCommandKind.Swap,
            _ => (BridgeRadioCommandKind?)null
        };
        if (kind is null)
            return;
        if (!item.TryGetProperty("radio", out var radioElement) || radioElement.ValueKind != JsonValueKind.Number
            || !radioElement.TryGetInt32(out var radio) || radio is not (1 or 2))
            return;
        if (!item.TryGetProperty("sequence", out var sequenceElement)
            || sequenceElement.ValueKind != JsonValueKind.Number
            || !sequenceElement.TryGetUInt64(out var sequence) || sequence == 0)
            return;
        if (!item.TryGetProperty("settledAtUtc", out var settledElement)
            || settledElement.ValueKind != JsonValueKind.String
            || !DateTimeOffset.TryParse(settledElement.GetString(), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var settledAt)
            || settledAt == default || settledAt.Offset != TimeSpan.Zero)
            return;
        if (!item.TryGetProperty("activeKhz", out var activeElement)
            || activeElement.ValueKind != JsonValueKind.Number
            || !activeElement.TryGetInt32(out var activeKhz)
            || activeKhz is < 118000 or > 136995)
            return;
        if (!item.TryGetProperty("standbyKhz", out var standbyElement)
            || standbyElement.ValueKind != JsonValueKind.Number
            || !standbyElement.TryGetInt32(out var standbyKhz)
            || standbyKhz is < 118000 or > 136995)
            return;
        if (!pendingRadioSettlements.TryGetValue(id, out var pending) || pending.Generation != resultGeneration
            || pending.Kind != kind.Value || pending.Unit != (radio == 1 ? RadioUnit.COM1 : RadioUnit.COM2))
            return;
        // A settlement may arrive before the Host starts its read-only
        // query. Keep the completed task until that query consumes it.
        pending.Completion.TrySetResult(new BridgeRadioSettlement(id, resultGeneration,
            kind.Value, pending.Unit, sequence, settledAt, activeKhz, standbyKhz));
    }

    private void Stop()
    {
        lock (gate)
        {
            ended = true;
            connected = false;
            InvalidateTelemetry();
            seenMetarRequestIds.Clear();
            metarRequestOrder.Clear();
            receiver?.Close();
            foreach (var pending in pendingRadioTunes.Values)
                pending.Completion.TrySetResult(new(pending.Id, pending.Generation, false, "bridge_stopped"));
            pendingRadioTunes.Clear();
            foreach (var pending in pendingRadioSettlements.Values)
                pending.Completion.TrySetResult(null);
            pendingRadioSettlements.Clear();
            foreach (var pending in pendingPushbacks.Values)
                pending.Completion.TrySetResult(new(pending.Id, pending.Generation, false, "bridge_stopped"));
            pendingPushbacks.Clear();
        }
        stop.TrySetResult();
    }

    public ValueTask DisposeAsync()
    {
        Stop();
        return new(Completion);
    }

    private async Task RunAsync(Process child, CancellationToken cancellation)
    {
        using (child)
        using (cancellation.Register(Stop))
        {
            Task? output = null, errors = null;
            try
            {
                // Keep the private host pipe open: it is the sole command channel.
                // The child never receives console input or any other command source.
                errors = Task.Run(() => child.StandardError.BaseStream.CopyToAsync(Stream.Null));
                output = Task.Run(() => DrainAsync(child.StandardOutput.BaseStream));
                var exited = child.WaitForExitAsync();
                var startup = Task.Delay(TimeSpan.FromSeconds(18));
                var pending = new List<Task> { stop.Task, output, exited, errors, opened.Task, startup };
                while (true)
                {
                    var first = await Task.WhenAny(pending).ConfigureAwait(false);
                    if (opened.Task.IsFaulted)
                        await opened.Task.ConfigureAwait(false);
                    await first.ConfigureAwait(false);
                    if (first == opened.Task)
                    {
                        pending.Remove(opened.Task);
                        pending.Remove(startup);
                    }
                    else if (first == errors) pending.Remove(errors);
                    else if (first == startup) throw new TimeoutException("Bridge open acknowledgement timed out.");
                    else break;
                }
            }
            finally
            {
                Stop(); // invalidate before any blocking OS operation
                try { child.StandardInput.Close(); } catch (Exception) { }
                // No command exists to request shutdown over stdin. Only
                // terminate our own child, never MSFS or other processes.
                try { if (!child.HasExited) child.Kill(); }
                catch (InvalidOperationException) when (child.HasExited) { }
                catch (Win32Exception) when (child.HasExited) { }
                await child.WaitForExitAsync().WaitAsync(ShutdownLimit).ConfigureAwait(false);
                if (output != null && errors != null)
                    await Task.WhenAll(output, errors).WaitAsync(ShutdownLimit).ConfigureAwait(false);
            }
        }
    }

    private async Task DrainAsync(Stream stream)
    {
        var chunk = new byte[4096];
        var line = new byte[16 * 1024];
        int n = 0;
        bool overflow = false;
        while (!stop.Task.IsCompleted)
        {
            int count = await stream.ReadAsync(chunk.AsMemory()).ConfigureAwait(false);
            if (count == 0) return; // never flush truncated EOF as a complete record
            for (int i = 0; i < count; ++i)
            {
                byte b = chunk[i];
                if (b != '\n')
                {
                    if (n < line.Length) line[n++] = b;
                    else if (!overflow) { overflow = true; WithdrawScene(); }
                    continue;
                }
                if (!overflow)
                {
                    try { OnLine(Utf8.GetString(line, 0, n)); }
                    catch (DecoderFallbackException) { WithdrawScene(); }
                }
                n = 0;
                overflow = false;
            }
        }
    }

    private BridgeWeatherObservation? ReadWeather(JsonElement item, ulong currentGeneration, ulong currentSequence)
    {
        var age = ReadBoundedNumber(item, "weatherAgeSeconds", 0, 6);
        var observedElapsed = ReadBoundedNumber(item, "weatherObservedElapsedSeconds", 0, double.MaxValue);
        var telemetryElapsed = ReadBoundedNumber(item, "elapsedSeconds", 0, double.MaxValue);
        var latitude = ReadBoundedNumber(item, "weatherSampleLat", -90, 90);
        var longitude = ReadBoundedNumber(item, "weatherSampleLon", -180, 180);

        if (age is null || observedElapsed is null || telemetryElapsed is null
            || observedElapsed > telemetryElapsed + 0.25
            || Math.Abs((telemetryElapsed.Value - observedElapsed.Value) - age.Value) > 0.25
            || latitude is null || longitude is null)
            return null;

        var pressureAltitude = ReadBoundedNumber(item, "pressureAltitudeFt", -2000, 100000);
        var barometer = ReadBoundedNumber(item, "barometerHpa", 800, 1100);
        var ambientPressure = ReadBoundedNumber(item, "ambientPressureHpa", 100, 1100);
        var windVelocity = ReadBoundedNumber(item, "ambientWindVelocityKt", 0, 400);
        var windDirection = ReadBoundedNumber(item, "ambientWindDirectionDegTrue", 0, 360);
        var visibility = ReadBoundedNumber(item, "ambientVisibilityM", 0, 100000);
        var temperature = ReadBoundedNumber(item, "ambientTemperatureC", -100, 80);
        var precipitationRate = ReadBoundedNumber(item, "ambientPrecipRateMm", 0, 1000);
        var barometerStandard = ReadOptionalBoolean(item, "barometerStd");
        var precipitationState = ReadOptionalInteger(item, "ambientPrecipStateMask", 2, 12);

        if (pressureAltitude is null && barometer is null && ambientPressure is null
            && barometerStandard is null && windVelocity is null && windDirection is null
            && visibility is null && temperature is null && precipitationRate is null
            && precipitationState is null)
            return null;

        return new BridgeWeatherObservation(
            ProcessInstance,
            currentGeneration,
            currentSequence,
            age.Value,
            latitude.Value,
            longitude.Value,
            pressureAltitude,
            barometer,
            ambientPressure,
            barometerStandard,
            windVelocity,
            windDirection,
            visibility,
            temperature,
            precipitationRate,
            precipitationState,
            Stopwatch.GetTimestamp())
        {
            SampleElapsedSeconds = observedElapsed.Value
        };
    }

    private static string? ReadOptionalString(JsonElement item, string name, int maxLength)
    {
        if (!item.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String) return null;
        var result = value.GetString();
        return result is not null && result.Length <= maxLength ? result : null;
    }

    private static int? ReadBoundedInteger(JsonElement item, string name, int minimum, int maximum)
    {
        if (!item.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var number)
            || number < minimum || number > maximum)
            return null;
        return number;
    }

    private static bool? ReadRequiredBoolean(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private bool AcceptsTraffic(uint requestId, ulong batchGeneration, ulong baseSequence) =>
        HasFreshTelemetry() && requestId > lastTrafficRequestId && batchGeneration == generation
        && baseSequence >= firstContinuousSequence && baseSequence <= sequence
        && sequence - baseSequence <= 10;

    private void ReceiveTrafficTarget(JsonElement item)
    {
        if (!connected || item.GetProperty("source").GetString() != "MSFS2024_SIMCONNECT") return;
        var requestId = item.GetProperty("requestId").GetUInt32();
        var nextGeneration = item.GetProperty("generation").GetUInt64();
        var baseSequence = item.GetProperty("baseTelemetrySequence").GetUInt64();
        var entry = item.GetProperty("entryNumber").GetUInt32();
        var expected = item.GetProperty("reportedCount").GetUInt32();
        var objectId = item.GetProperty("objectId").GetUInt32();
        if (!AcceptsTraffic(requestId, nextGeneration, baseSequence)
            || expected is 0 or > 256 || entry == 0 || entry > expected || objectId == 0
            || !item.TryGetProperty("trafficToken", out var tokenElement)
            || tokenElement.ValueKind != JsonValueKind.Number
            || !tokenElement.TryGetUInt64(out var trafficToken)
            || trafficToken == 0)
        {
            if (pendingTraffic is { } invalidBatch && invalidBatch.RequestId == requestId)
                invalidBatch.TransportErrors++;
            return;
        }

        var receivedElapsed = ReadBoundedNumber(item, "receivedElapsedSeconds", 0, double.MaxValue);
        var latitude = ReadBoundedNumber(item, "lat", -90, 90);
        var longitude = ReadBoundedNumber(item, "lon", -180, 180);
        var altitude = ReadBoundedNumber(item, "altitudeFt", -2000, 100000);
        var groundSpeed = ReadBoundedNumber(item, "groundSpeedKt", 0, 1500);
        var verticalSpeed = ReadBoundedNumber(item, "verticalSpeedFpm", -30000, 30000);
        var onGround = ReadRequiredBoolean(item, "onGround");
        var heading = ReadBoundedNumber(item, "headingDegTrue", 0, 360);
        var track = ReadBoundedNumber(item, "trackDegTrue", 0, 360);
        var agl = ReadBoundedNumber(item, "aglFt", -2000, 100000);
        if (receivedElapsed is null || latitude is null || longitude is null || altitude is null
            || groundSpeed is null || verticalSpeed is null || onGround is null
            || heading is null || track is null || agl is null)
        {
            if (pendingTraffic is { } current && current.RequestId == requestId)
                current.TransportErrors++;
            return;
        }

        if (pendingTraffic is null || pendingTraffic.RequestId < requestId)
            pendingTraffic = new PendingTrafficBatch(requestId, nextGeneration, baseSequence, (int)expected);
        var pending = pendingTraffic;
        if (pending is null || pending.RequestId != requestId) return;
        if (pending.Generation != nextGeneration || pending.BaseTelemetrySequence != baseSequence
            || pending.ExpectedCount != expected)
        {
            pending.TransportErrors++;
            return;
        }

        var target = new BridgeTrafficTarget(
            objectId, trafficToken, entry,
            ReadOptionalString(item, "callsign", 10),
            ReadOptionalString(item, "airline", 50),
            ReadOptionalString(item, "flightNumber", 6),
            ReadOptionalString(item, "title", 128),
            latitude.Value, longitude.Value, altitude.Value, groundSpeed.Value,
            verticalSpeed.Value, onGround.Value, heading.Value, track.Value, agl.Value,
            receivedElapsed.Value, 0);
        if (pending.Targets.ContainsKey(entry) || pending.ObjectIds.Contains(objectId)
            || pending.TrafficTokens.Contains(trafficToken))
        {
            pending.TransportErrors++;
            return;
        }
        pending.Targets.Add(entry, new PendingTrafficTarget(target, receivedElapsed.Value));
        pending.ObjectIds.Add(objectId);
        pending.TrafficTokens.Add(trafficToken);
    }

    private void ReceiveTrafficSnapshot(JsonElement item)
    {
        if (!connected || item.GetProperty("source").GetString() != "MSFS2024_SIMCONNECT") return;
        var requestId = item.GetProperty("requestId").GetUInt32();
        var nextGeneration = item.GetProperty("generation").GetUInt64();
        var baseSequence = item.GetProperty("baseTelemetrySequence").GetUInt64();
        if (!AcceptsTraffic(requestId, nextGeneration, baseSequence))
            return;

        int? expectedCount = null;
        if (!item.TryGetProperty("expectedCount", out var expectedElement)) return;
        if (expectedElement.ValueKind != JsonValueKind.Null)
        {
            if (expectedElement.ValueKind != JsonValueKind.Number
                || !expectedElement.TryGetInt32(out var expected)
                || expected < 1 || expected > 100000) return;
            expectedCount = expected;
        }

        var receivedCount = ReadBoundedInteger(item, "receivedCount", 0, 100000);
        var targetCount = ReadBoundedInteger(item, "targetCount", 0, 100000);
        var userCount = ReadBoundedInteger(item, "userAircraftCount", 0, 100000);
        var invalidCount = ReadBoundedInteger(item, "invalidCount", 0, 100000);
        var duplicateCount = ReadBoundedInteger(item, "duplicateCount", 0, 100000);
        var radius = ReadBoundedNumber(item, "radiusMeters", 1, 200000);
        var requestElapsed = ReadBoundedNumber(item, "requestElapsedSeconds", 0, double.MaxValue);
        var observedElapsed = ReadBoundedNumber(item, "observedElapsedSeconds", 0, double.MaxValue);
        var enumerationComplete = ReadRequiredBoolean(item, "enumerationComplete");
        var complete = ReadRequiredBoolean(item, "complete");
        var truncated = ReadRequiredBoolean(item, "truncated");
        var protocolError = ReadRequiredBoolean(item, "protocolError");
        if (receivedCount is null || targetCount is null || userCount is null || invalidCount is null
            || duplicateCount is null || radius is null || requestElapsed is null || observedElapsed is null
            || enumerationComplete is null || complete is null || truncated is null || protocolError is null)
            return;

        if (pendingTraffic != null && pendingTraffic.RequestId > requestId) return;
        var pending = pendingTraffic?.RequestId == requestId ? pendingTraffic : null;
        var pendingTargets = pending?.Targets.Values.OrderBy(x => x.Value.EntryNumber).ToArray()
            ?? Array.Empty<PendingTrafficTarget>();
        var targetAgesValid = observedElapsed.Value >= requestElapsed.Value;
        var targets = new List<BridgeTrafficTarget>(pendingTargets.Length);
        foreach (var pendingTarget in pendingTargets)
        {
            var age = observedElapsed.Value - pendingTarget.ReceivedElapsedSeconds;
            if (!double.IsFinite(age) || age < 0 || age > 5
                || pendingTarget.ReceivedElapsedSeconds < requestElapsed.Value
                || pendingTarget.ReceivedElapsedSeconds > observedElapsed.Value)
                targetAgesValid = false;
            targets.Add(pendingTarget.Value with {
                SampleAgeSecondsAtReceipt = double.IsFinite(age) ? Math.Max(0, age) : 0
            });
        }

        var countersConsistent = receivedCount == targetCount + userCount + invalidCount;
        var unknownEmpty = expectedCount is null && receivedCount == 0 && targetCount == 0
            && userCount == 0 && invalidCount == 0 && duplicateCount == 0
            && !enumerationComplete.Value && !complete.Value && !truncated.Value;
        var expectedShapeValid = expectedCount is null
            ? unknownEmpty
            : expectedCount.Value > 256
                ? truncated.Value && receivedCount == 0 && targetCount == 0
                    && userCount == 0 && invalidCount == 0
                : !truncated.Value && receivedCount <= expectedCount.Value;
        var bridgeEnumerationExpected = expectedCount.HasValue
            && receivedCount == expectedCount.Value && !protocolError.Value;
        var bridgeCompleteExpected = bridgeEnumerationExpected && invalidCount == 0
            && duplicateCount == 0 && !truncated.Value;
        var summaryConsistent = expectedShapeValid
            && enumerationComplete.Value == bridgeEnumerationExpected
            && complete.Value == bridgeCompleteExpected;
        var transportConsistent = pending == null
            ? targetCount == 0
            : pending.Generation == nextGeneration
                && pending.BaseTelemetrySequence == baseSequence
                && pending.ExpectedCount == (expectedCount ?? -1)
                && pending.Targets.Count == targetCount
                && pending.TransportErrors == 0;
        var effectiveEnumerationComplete = enumerationComplete.Value && summaryConsistent
            && transportConsistent && countersConsistent;
        var effectiveComplete = complete.Value && effectiveEnumerationComplete
            && targetAgesValid && transportConsistent && countersConsistent;
        var reason = ReadOptionalString(item, "reason", 64) ?? "unknown";
        if (!summaryConsistent) reason = "summary_inconsistent";
        else if (!transportConsistent) reason = "host_transport_incomplete";
        else if (!targetAgesValid) reason = "sample_age_invalid";

        latestTraffic = new BridgeTrafficObservation(
            ProcessInstance, nextGeneration, requestId, baseSequence, radius.Value,
            requestElapsed.Value, observedElapsed.Value, expectedCount, receivedCount.Value,
            targetCount.Value, userCount.Value,
            invalidCount.Value, duplicateCount.Value, effectiveEnumerationComplete,
            effectiveComplete, truncated.Value, protocolError.Value, reason,
            Array.AsReadOnly(targets.ToArray()), Stopwatch.GetTimestamp());
        lastTrafficRequestId = requestId;
        pendingTraffic = null;
    }

    private static double? ReadBoundedNumber(JsonElement item, string name, double minimum, double maximum)
    {
        if (!item.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetDouble(out var number)
            || !double.IsFinite(number)
            || number < minimum
            || number > maximum)
            return null;
        return number;
    }

    private static bool? ReadOptionalBoolean(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private static int? ReadOptionalInteger(JsonElement item, string name, int minimum, int maximum)
    {
        if (!item.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var number)
            || number < minimum
            || number > maximum
            || number is not (2 or 4 or 8 or 12))
            return null;
        return number;
    }

    private void ReceiveCoherentMetar(JsonElement item)
    {
        // The Bridge-to-Host line is a separate transport envelope from the
        // inner panel payload. Keep its shape exact as well: extra fields must
        // not be mistaken for trusted metadata by future consumers.
        var propertyCount = 0;
        foreach (var property in item.EnumerateObject())
        {
            propertyCount++;
            if (property.Name is not ("type" or "source" or "payload"))
                return;
        }

        if (propertyCount != 3
            || !connected
            || !item.TryGetProperty("source", out var source)
            || source.ValueKind != JsonValueKind.String
            || source.GetString() != "MSFS2024_COHERENT_COMMBUS"
            || !item.TryGetProperty("payload", out var payload)
            || payload.ValueKind != JsonValueKind.String)
            return;

        if (!CoherentMetarMessageParser.TryParse(payload.GetString(), out var parsed, out _)
            || parsed is null || !seenMetarRequestIds.Add(parsed.RequestId))
            return;

        metarRequestOrder.Enqueue(parsed.RequestId);
        while (metarRequestOrder.Count > 128)
            seenMetarRequestIds.Remove(metarRequestOrder.Dequeue());

        // Keep valid IDs seen during a gap in the replay window, never the report.
        if (!HasFreshTelemetry()) return;

        latestMetar = new BridgeMetarObservation(
            ProcessInstance, parsed.RequestId, parsed.AirportIdent,
            parsed.RawReport, parsed.Observation, Stopwatch.GetTimestamp());
    }

    private void OnLine(string line)
    {
        lock (gate)
        {
            if (ended) return;
            receiver?.Receive(ProcessInstance, evidence, line);
            try
            {
                using var doc = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth = 4 });
                var item = doc.RootElement;
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var field in item.EnumerateObject())
                    if (!names.Add(field.Name)) return;
                var type = item.GetProperty("type").GetString();
                if (type == "pushbackResult") { ReceivePushbackResult(item); return; }
                if (type == "radioResult") { ReceiveRadioResult(item); return; }
                if (type == "radioSettlement") { ReceiveRadioSettlement(item); return; }
                if (type == "trafficTarget") { ReceiveTrafficTarget(item); return; }
                if (type == "trafficSnapshot") { ReceiveTrafficSnapshot(item); return; }
                if (type == "coherentMetar") { ReceiveCoherentMetar(item); return; }
                if (type is not ("telemetry" or "connection")) return;
                if (type == "connection")
                {
                    switch (item.GetProperty("status").GetString())
                    {
                        case "connected": connected = true; opened.TrySetResult(); break;
                        case "telemetry_stale":
                            InvalidateTelemetry();
                            break;
                        case "simconnect_runtime_missing":
                            // Preserve the native loader's own failure through
                            // the startup acknowledgement and supervisor.
                            opened.TrySetException(new InvalidOperationException("simconnect_runtime_missing"));
                            Stop(); break;
                        case "closed" or "open_failed" or "open_ack_timeout" or "telemetry_registration_failed":
                            Stop(); break;
                    }
                    return;
                }
                if (!connected || item.GetProperty("source").GetString() != "MSFS2024_SIMCONNECT") return;
                var next = item.GetProperty("generation").GetUInt64();
                var seq = item.GetProperty("seq").GetUInt64();
                if (next == 0 || next < generation || seq <= sequence) return;
                if (item.GetProperty("lat").GetDouble() is not (>= -90 and <= 90)
                    || item.GetProperty("lon").GetDouble() is not (>= -180 and <= 180)) return;
                // Check expiry even when no consumer polled during the gap.
                if (next > generation) InvalidateTelemetry();
                if (!HasFreshTelemetry()) firstContinuousSequence = seq;
                generation = next;
                sequence = seq;
                latestWeather = ReadWeather(item, next, seq);
                latest = new(ProcessInstance, next, seq, line);
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException
                or ArgumentException or KeyNotFoundException)
            {
                // Untrusted data is not allowed to stop the independent stream.
            }
        }
    }
}
