namespace ChineseAiAtc.Core.Models;

/// <summary>WGS84 longitude/latitude in degrees. The reference is a projection origin, not an airport identity claim.</summary>
public sealed record AirportGroundGeoPoint(double LatitudeDegrees, double LongitudeDegrees);

/// <summary>WGS84 local tangent-plane position (metres; north is positive).</summary>
public readonly record struct AirportGroundPoint(double EastMeters, double NorthMeters);

public enum AirportGroundShape { Point, Polyline, Polygon }

/// <summary>Only structurally valid, explicitly reliable imported geometries enter the renderable feature set.</summary>
public sealed record AirportGroundFeature(
    string FeatureId, AirportMapLayerKind Layer, string Name, AirportGroundShape Shape,
    string Source, DateTimeOffset ObservedAtUtc, bool GeometryReliable, IReadOnlyList<AirportGroundPoint> Points);

public sealed record AirportGroundLayerState(AirportMapLayerKind Layer, int ImportedCount, int PlottableCount)
{
    public bool HasMissingGeometry => PlottableCount == 0 || PlottableCount < ImportedCount;
}

public sealed record AirportGroundMap(
    string AirportRecordId,
    AirportGroundGeoPoint Reference,
    IReadOnlyList<AirportGroundFeature> Features,
    IReadOnlyList<AirportGroundLayerState> Layers,
    IReadOnlyList<AirportMapIssue> Issues)
{
    public AirportMapStatus Status => Issues.Count == 0 ? AirportMapStatus.Accepted : AirportMapStatus.Degraded;
}

public sealed record AirportGroundMapImportResult(AirportGroundMap? Map, IReadOnlyList<AirportMapIssue> Issues)
{
    public bool Succeeded => Map is not null;
}
