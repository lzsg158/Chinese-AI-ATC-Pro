namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Reserved external real-world flight traffic input (MOD-38 / R04.10, R16.04).
/// These targets are read-only observations and are never merged with simulator
/// traffic or used to create ATC sessions.
/// </summary>
public sealed record ExternalFlightTarget
{
    public string SourceId { get; init; } = string.Empty;
    public string TargetKey { get; init; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; init; }
    public string? Callsign { get; init; }
    public string? AircraftType { get; init; }
    public double? LatitudeDegrees { get; init; }
    public double? LongitudeDegrees { get; init; }
    public double? AltitudeFeet { get; init; }
    public double? GroundSpeedKnots { get; init; }
    public double? HeadingDegrees { get; init; }
    public string? OriginAirportId { get; init; }
    public string? DestinationAirportId { get; init; }
}

/// <summary>
/// One complete or partial snapshot from an external real-flight source.
/// The source and observation time are required; callers must not fill missing
/// targets from simulator observation or any other lane.
/// </summary>
public sealed record ExternalFlightTrafficSnapshot
{
    public string SourceId { get; init; } = string.Empty;
    public string SourceLabel { get; init; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; init; }
    public IReadOnlyList<ExternalFlightTarget> Targets { get; init; } = [];
    public bool IsComplete { get; init; } = true;
    public string? StatusMessage { get; init; }
}

/// <summary>
/// Stable identity helpers for the two separate traffic lanes. These keys are
/// for display/trace separation only and must never be used as ATC session keys.
/// </summary>
public static class FlightTrafficLaneKeys
{
    public static string Simulator(Guid processInstance, ulong trafficToken) =>
        $"sim:{processInstance:N}:{trafficToken}";

    public static string ExternalReal(string sourceId, string targetKey) =>
        $"external:{sourceId.Trim()}:{targetKey.Trim()}";
}

/// <summary>
/// Optional external real-flight data provider. Implementations may poll a
/// service later; no implementation is registered by the current Host.
/// </summary>
public interface IExternalFlightTrafficSource
{
    string SourceId { get; }
    string SourceLabel { get; }

    Task<ExternalFlightTrafficSnapshot> GetSnapshotAsync(
        CancellationToken cancellationToken = default);
}
