using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-side adapter that turns the latest Bridge user-telemetry observation
/// into the R04.01 ownship flight strip. Parsing, throttling, freshness and
/// missing-field handling stay in the Core assembler; this class only maps
/// the Bridge snapshot into an observation and keeps the last accepted strip.
/// It never fabricates a callsign, position or phase that the source did not
/// provide, and it does not connect to MSFS, COM or any network service.
/// </summary>
public sealed class HostOwnshipStripWorkspace
{
    private readonly OwnshipFlightStripOptions? _options;
    private OwnshipFlightStripAssembler _assembler;

    public HostOwnshipStripWorkspace(OwnshipFlightStripOptions? options = null)
    {
        _options = options;
        _assembler = new OwnshipFlightStripAssembler(options);
    }

    /// <summary>Drops the accepted observation so the strip returns to Missing.</summary>
    public void Clear()
    {
        _assembler = new OwnshipFlightStripAssembler(_options);
    }

    /// <summary>Builds the current strip, degrading freshness as time passes.</summary>
    public OwnshipFlightStrip Build(DateTimeOffset nowUtc) => _assembler.Build(nowUtc);

    /// <summary>
    /// Parses one Bridge telemetry payload and feeds it to the Core assembler.
    /// Returns true only when the observation was accepted. A rejected or
    /// missing callsign leaves the previous observation in place; the strip is
    /// still returned so callers can show its age and missing fields.
    /// </summary>
    public bool Observe(
        string? telemetryJson,
        string? callsign,
        string? flightPhase,
        DateTimeOffset nowUtc,
        out OwnshipFlightStrip strip)
    {
        if (nowUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Timestamp must be UTC.", nameof(nowUtc));

        strip = _assembler.Build(nowUtc);
        if (string.IsNullOrWhiteSpace(telemetryJson))
            return false;

        // The parser requires a non-empty callsign; use a local placeholder
        // only for parsing, then keep the callsign missing when absent so the
        // strip never invents one.
        var parserCallsign = string.IsNullOrWhiteSpace(callsign) ? "本机" : callsign.Trim();
        if (!BridgeTelemetrySnapshotParser.TryParse(
                telemetryJson, parserCallsign, nowUtc, out var snapshot, out _))
            return false;

        var observation = new OwnshipObservation
        {
            Callsign = string.IsNullOrWhiteSpace(callsign) ? null : callsign.Trim(),
            Latitude = snapshot.Latitude,
            Longitude = snapshot.Longitude,
            AltitudeFeet = snapshot.AltitudeFeet,
            GroundSpeedKnots = snapshot.GroundSpeedKnots,
            HeadingDegrees = snapshot.HeadingDegrees,
            FlightPhase = string.IsNullOrWhiteSpace(flightPhase) ? null : flightPhase.Trim(),
            ObservedAtUtc = nowUtc
        };

        if (!_assembler.TryUpdate(observation))
            return false;

        strip = _assembler.Build(nowUtc);
        return true;
    }
}
