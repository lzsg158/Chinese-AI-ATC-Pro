using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Creates and maintains the simulator user-aircraft session from Bridge telemetry.
/// The reserved key is owned only when this tracker registered it; an existing foreign
/// session using the same key is never replaced or removed.
/// </summary>
public sealed class BridgeUserAircraftSessionTracker
{
    public const string AircraftKey = "sim:user";

    private readonly HostSessionWorkspace _workspace;
    private readonly AtcStation _initialStation;
    private bool _ownsSession;
    private string? _normalizedCallsign;
    private ulong? _flightSequence;

    public BridgeUserAircraftSessionTracker(HostSessionWorkspace workspace, AtcStation initialStation)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        if (initialStation == AtcStation.Unknown || !Enum.IsDefined(initialStation))
            throw new ArgumentOutOfRangeException(
                nameof(initialStation),
                "必须指定有效的初始管制席位。");

        _workspace = workspace;
        _initialStation = initialStation;
    }

    public string? CurrentCallsign { get; private set; }

    /// <summary>
    /// Observes fresh telemetry and returns true when the simulator user session was
    /// created or replaced due to an identity change.
    /// </summary>
    public bool Observe(BridgeTelemetryObservation? telemetry)
    {
        if (telemetry is null
            || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var flightSequence))
            return false;

        if (_flightSequence is not null && _flightSequence != flightSequence)
            Clear();
        _flightSequence = flightSequence;

        if (!BridgeTelemetryIdentity.TryReadCallsign(telemetry.Json, out var callsign))
            return false;

        var normalized = NormalizeCallsign(callsign);
        var existing = _workspace.Sessions.Any(summary => summary.AircraftKey == AircraftKey);
        if (_ownsSession && existing)
        {
            if (string.Equals(normalized, _normalizedCallsign, StringComparison.Ordinal))
                return false;

            _workspace.RemoveAircraft(AircraftKey);
            return AddOwned(callsign, normalized);
        }

        if (existing)
            return false;

        return AddOwned(callsign, normalized);
    }

    /// <summary>Removes the user session if and only if this tracker owns it.</summary>
    public bool Clear()
    {
        var removed = false;
        if (_ownsSession)
            removed = _workspace.RemoveAircraft(AircraftKey);

        _ownsSession = false;
        _normalizedCallsign = null;
        _flightSequence = null;
        CurrentCallsign = null;
        return removed;
    }

    private bool AddOwned(string callsign, string normalized)
    {
        var result = _workspace.AddAircraft(AircraftKey, callsign, _initialStation);
        _ownsSession = result.IsRegistered;
        _normalizedCallsign = _ownsSession ? normalized : null;
        CurrentCallsign = _ownsSession ? callsign : null;
        return _ownsSession;
    }

    private static string NormalizeCallsign(string callsign) =>
        string.Concat(callsign.Where(character => !char.IsWhiteSpace(character)))
            .ToUpperInvariant();
}
