using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host implementation of <see cref="IPc01BridgeFacilitySource"/> over the
/// Bridge process: nearby via <c>--airport-nearby</c> (protocol v1 lines,
/// parsed fail-closed by Core), by-ident via <c>--airport-facility</c>
/// (facility airport row + facilityResult terminal). Any launch failure,
/// timeout or malformed output returns a non-complete query; nothing is
/// guessed. The process runner is injectable for tests.
/// </summary>
public sealed class HostPc01BridgeFacilitySource : IPc01BridgeFacilitySource
{
    public delegate Task<IReadOnlyList<string>> BridgeRunner(
        string bridgePath, IReadOnlyList<string> arguments,
        CancellationToken cancellationToken);

    // Immutable path resolved by the connection launcher on the UI thread.
    // Queries can resume on worker threads; never retain a UI-control callback.
    private readonly string? _bridgePath;
    private readonly BridgeRunner _runner;

    public HostPc01BridgeFacilitySource(
        string? bridgePath, BridgeRunner? runner = null)
    {
        _bridgePath = bridgePath?.Trim();
        _runner = runner ?? RunBridgeProcessAsync;
    }

    public async Task<Pc01BridgeFacilityQuery> QueryNearbyAsync(
        double latitude, double longitude, double radiusNauticalMiles,
        CancellationToken cancellationToken = default)
    {
        var path = UsablePath();
        if (path is null)
            return Pc01BridgeFacilityQuery.Failed("bridge-unavailable",
                "Bridge path not configured or not usable.");
        try
        {
            var lines = await _runner(path,
            [
                "--airport-nearby",
                latitude.ToString("R", CultureInfo.InvariantCulture),
                longitude.ToString("R", CultureInfo.InvariantCulture),
                radiusNauticalMiles.ToString("R", CultureInfo.InvariantCulture)
            ], cancellationToken).ConfigureAwait(false);
            return Pc01RuntimeAirportIdentification.ParseBridgeNearbyLines(lines);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return Pc01BridgeFacilityQuery.Failed("bridge-unavailable", ex.Message);
        }
    }

    public async Task<Pc01BridgeFacilityQuery> QueryByIdentAsync(
        string ident, CancellationToken cancellationToken = default)
    {
        var path = UsablePath();
        if (path is null)
            return Pc01BridgeFacilityQuery.Failed("bridge-unavailable",
                "Bridge path not configured or not usable.");
        if (string.IsNullOrWhiteSpace(ident))
            return Pc01BridgeFacilityQuery.Failed("invalid-ident", "Ident empty.");
        try
        {
            var lines = await _runner(path,
                ["--airport-facility", ident.Trim().ToUpperInvariant()],
                cancellationToken).ConfigureAwait(false);
            return ParseByIdentLines(lines, ident.Trim());
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return Pc01BridgeFacilityQuery.Failed("bridge-unavailable", ex.Message);
        }
    }

    /// <summary>Fail-closed parse of --airport-facility JSON lines.</summary>
    public static Pc01BridgeFacilityQuery ParseByIdentLines(
        IEnumerable<string> lines, string wantedIdent)
    {
        Pc01BridgeFacility? facility = null;
        string? terminal = null;
        var connected = false;
        try
        {
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                var type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
                if (terminal is not null)
                    return Pc01BridgeFacilityQuery.Failed("protocol-mismatch", "Message after facility terminal.");
                if (type == "connection")
                {
                    if (connected || facility is not null || Str(root, "status") != "connected")
                        return Pc01BridgeFacilityQuery.Failed("bridge-unavailable",
                            $"Bridge connection status: {Str(root, "status")}.");
                    connected = true;
                    continue;
                }
                if (type == "facility"
                    && root.TryGetProperty("kind", out var kind)
                    && kind.GetString() == "airport")
                {
                    var icao = Str(root, "icao") ?? "";
                    var lat = Num(root, "latitude") ?? Num(root, "lat");
                    var lon = Num(root, "longitude") ?? Num(root, "lon");
                    var reported = Str(root, "reportedIcao");
                    if (facility is not null
                        || !string.Equals(icao, wantedIdent, StringComparison.OrdinalIgnoreCase)
                        || (reported is not null && !string.Equals(reported, icao, StringComparison.OrdinalIgnoreCase))
                        || string.IsNullOrWhiteSpace(icao) || lat is null || lon is null
                        || !double.IsFinite(lat.Value) || !double.IsFinite(lon.Value)
                        || lat is < -90 or > 90 || lon is < -180 or > 180)
                        return Pc01BridgeFacilityQuery.Failed("invalid-facility-row",
                            "Bridge facility row has invalid ident or coordinates.");
                    facility = new Pc01BridgeFacility(
                        icao.Trim().ToUpperInvariant(), Str(root, "name64") ?? Str(root, "airportName") ?? Str(root, "name"),
                        Str(root, "region"), lat.Value, lon.Value,
                        Num(root, "elevationM"), Count(root, "runways"),
                        Count(root, "taxiPaths"), Count(root, "parkingSpots") ?? Count(root, "stands"), "unknown");
                }
                else if (type == "facilityResult")
                {
                    if (!string.Equals(Str(root, "icao"), wantedIdent, StringComparison.OrdinalIgnoreCase)
                        || (Str(root, "region") is { } terminalRegion && facility is not null
                            && !string.Equals(terminalRegion, facility.Region, StringComparison.OrdinalIgnoreCase)))
                        return Pc01BridgeFacilityQuery.Failed("protocol-mismatch", "Facility terminal identity mismatch.");
                    terminal = Str(root, "status");
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException
            or KeyNotFoundException or FormatException)
        {
            return Pc01BridgeFacilityQuery.Failed("invalid-bridge-output", ex.Message);
        }
        if (terminal != "complete")
            return Pc01BridgeFacilityQuery.Failed(terminal ?? "incomplete-bridge-output",
                "Bridge facility query did not complete.");
        if (facility is null
            || !string.Equals(facility.Ident, wantedIdent, StringComparison.OrdinalIgnoreCase))
            return Pc01BridgeFacilityQuery.Failed("facility-unavailable",
                "Bridge returned no matching facility for this ident.");
        return new Pc01BridgeFacilityQuery("complete", [facility], "",
            Pc01RuntimeAirportIdentification.ProtocolVersion,
            "Bridge by-ident facility query complete.");
    }

    private string? UsablePath()
    {
        return HostBridgeConnectionSettingsStore.IsUsableBridgePath(_bridgePath) ? _bridgePath : null;
    }

    private static async Task<IReadOnlyList<string>> RunBridgeProcessAsync(
        string bridgePath, IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(bridgePath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Bridge process did not start.");
        var lines = new List<string>();
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync(cancellationToken)
                       .ConfigureAwait(false)) is not null)
                lines.Add(line);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            await stderr.ConfigureAwait(false);
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"Bridge facility query exited with code {process.ExitCode}.");
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch { /* already gone */ }
            throw;
        }
        return lines;
    }

    private static string? Str(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;

    private static double? Num(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
        && v.TryGetDouble(out var n) && double.IsFinite(n) ? n : null;

    private static int? Count(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
        && v.TryGetInt32(out var n) && n >= 0 ? n : null;
}

/// <summary>
/// Host linkage for PC-01 runtime identification: one shared service,
/// throttled current-airport identification from live coordinates,
/// flight-plan ident resolution, scenery-change and reconnect cache
/// invalidation. Results are reported as-is; failures never guess.
/// </summary>
public sealed class HostPc01RuntimeLinkage
{
    private readonly Pc01RuntimeAirportIdentification _service;
    private readonly TimeSpan _minInterval;
    private DateTimeOffset _lastIdentifyUtc = DateTimeOffset.MinValue;
    private bool _identifyInFlight;

    public HostPc01RuntimeLinkage(
        Pc01RuntimeAirportIdentification service, TimeSpan? minInterval = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _minInterval = minInterval ?? TimeSpan.FromSeconds(30);
    }

    public Pc01RuntimeAirportIdentification.RuntimeIdentification? LastCurrent { get; private set; }
    public Pc01RuntimeAirportIdentification.RuntimeIdentification? LastFlightPlan { get; private set; }

    public async Task<Pc01RuntimeAirportIdentification.RuntimeIdentification?>
        IdentifyCurrentThrottledAsync(
            double latitude, double longitude, DateTimeOffset now,
            CancellationToken cancellationToken = default)
    {
        if (_identifyInFlight || now - _lastIdentifyUtc < _minInterval)
            return null;
        _identifyInFlight = true;
        _lastIdentifyUtc = now;
        try
        {
            LastCurrent = await _service.IdentifyCurrentAsync(
                latitude, longitude, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return LastCurrent;
        }
        finally { _identifyInFlight = false; }
    }

    public async Task<Pc01RuntimeAirportIdentification.RuntimeIdentification>
        ResolveFlightPlanIdentAsync(
            string? ident, CancellationToken cancellationToken = default)
    {
        LastFlightPlan = await _service.ResolveFlightPlanIdentAsync(
            ident, cancellationToken: cancellationToken).ConfigureAwait(false);
        return LastFlightPlan;
    }

    public void NotifySceneryChanged(string sceneryVersion) =>
        _service.NotifySceneryChanged(sceneryVersion);

    /// <summary>Bridge reconnect: cached facilities may be stale.</summary>
    public void OnBridgeReconnected()
    {
        _service.InvalidateFacilityCache();
        _lastIdentifyUtc = DateTimeOffset.MinValue;
    }
}
