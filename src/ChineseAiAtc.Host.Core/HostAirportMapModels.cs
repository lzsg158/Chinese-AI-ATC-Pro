using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>Host updates for MOD-09; evaluation time comes from the host clock.</summary>
public sealed record HostAirportMapUpdate
{
    public string? AirportRecordId { get; init; }
    public IReadOnlyList<AirportMapFeatureRecord?>? Features { get; init; }
    public bool? FeatureSetComplete { get; init; }
    public IReadOnlyList<AirportMapLayerKind>? VisibleLayers { get; init; }
    public double? ZoomLevel { get; init; }
    public long? CenterEastMm { get; init; }
    public long? CenterNorthMm { get; init; }
}

public sealed record HostSceneryUpdate
{
    public string? AirportRecordId { get; init; }
    public IReadOnlyList<SceneryObservationRecord?>? Observations { get; init; }
    public bool? ObservationSetComplete { get; init; }
}

public enum HostAirportMapStatus { Rejected, Accepted, Degraded, ManualAccepted, ManualDegraded }

public sealed record HostAirportMapResult
{
    public HostAirportMapStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public AirportMapViewResult? Map { get; init; }
    public SceneryIdentificationResult? Scenery { get; init; }
    public GeometryRecalculationResult? Recalculation { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool IsAccepted => Status is HostAirportMapStatus.Accepted
        or HostAirportMapStatus.ManualAccepted;
}

public sealed record HostAirportMapAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
