using System.ComponentModel;
using System.Diagnostics;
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
public sealed record BridgeTelemetryObservation(Guid ProcessInstance, ulong Generation, ulong Sequence, string Json);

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
    public double CurrentAgeSeconds =>
        SampleAgeSecondsAtReceipt + Stopwatch.GetElapsedTime(ReceivedAtTimestamp).TotalSeconds;
}

/// <summary>
/// Owns one read-only Bridge process. Supply an absolute deployment-trusted
/// path, not a user-selected filename or command. Await disposal before
/// opening another airport. Each launch has a new nonce, even on PID reuse.
/// </summary>
public sealed class LiveAirportBridgeHost : IAsyncDisposable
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
    private long receivedAt;
    private BridgeTelemetryObservation? latest;
    private BridgeWeatherObservation? latestWeather;

    public Guid ProcessInstance { get; } = Guid.NewGuid();
    public Task Completion { get; }

    public LiveAirportBridgeHost(string trustedBridgePath, AirportCatalog catalog,
        MsfsAirportMappingLedger ledger, LiveAirportScene? currentScene, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!Path.IsPathFullyQualified(trustedBridgePath)
            || !string.Equals(Path.GetFileName(trustedBridgePath), "YunjiSimConnect.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Expected absolute installed YunjiSimConnect.exe path.", nameof(trustedBridgePath));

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

    public BridgeTelemetryObservation? LatestTelemetry
    {
        get
        {
            lock (gate)
                return latest != null && Stopwatch.GetElapsedTime(receivedAt) < TimeSpan.FromSeconds(6)
                    ? latest : null;
        }
    }

    public BridgeWeatherObservation? LatestWeather
    {
        get
        {
            lock (gate)
                return latestWeather is { } value && value.CurrentAgeSeconds < 6.0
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

    private void Stop()
    {
        lock (gate)
        {
            ended = true;
            latest = null;
            latestWeather = null;
            receiver?.Close();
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
                child.StandardInput.Close(); // Never inherit a writable command source.
                errors = Task.Run(() => child.StandardError.BaseStream.CopyToAsync(Stream.Null));
                output = Task.Run(() => DrainAsync(child.StandardOutput.BaseStream));
                var exited = child.WaitForExitAsync();
                var startup = Task.Delay(TimeSpan.FromSeconds(18));
                var pending = new List<Task> { stop.Task, output, exited, errors, opened.Task, startup };
                while (true)
                {
                    var first = await Task.WhenAny(pending).ConfigureAwait(false);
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
            Stopwatch.GetTimestamp());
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
                var type = item.GetProperty("type").GetString();
                if (type is not ("telemetry" or "connection")) return;
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var field in item.EnumerateObject())
                    if (!names.Add(field.Name)) return;
                if (type == "connection")
                {
                    switch (item.GetProperty("status").GetString())
                    {
                        case "connected": connected = true; opened.TrySetResult(); break;
                        case "telemetry_stale": latest = null; latestWeather = null; break;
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
                if (next > generation) latestWeather = null;
                generation = next;
                sequence = seq;
                latestWeather = ReadWeather(item, next, seq);
                latest = new(ProcessInstance, next, seq, line);
                receivedAt = Stopwatch.GetTimestamp();
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException
                or ArgumentException or KeyNotFoundException)
            {
                // Untrusted data is not allowed to stop the independent stream.
            }
        }
    }
}
