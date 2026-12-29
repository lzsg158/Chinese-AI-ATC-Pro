namespace ChineseAiAtc.Core.Models;

/// <summary>Operator-entered display dimensions, never surveyed widths/heights or an elevation source.</summary>
public sealed record AirportGround3DParameters(
    double? RunwayWidthMeters = null, double? TaxiwayWidthMeters = null,
    double? StandPointSideMeters = null, double? VisualThicknessMeters = null);

/// <summary>Local ENU metric display coordinates. Up=0 is the map plane, not airport elevation.</summary>
public readonly record struct AirportGround3DPoint(double East, double North, double Up);

public sealed record AirportGround3DMesh(
    string FeatureId, AirportMapLayerKind Layer, string Name, string GeometrySource,
    DateTimeOffset ObservedAtUtc, double? AppliedWidthMeters, double VisualThicknessMeters,
    string DimensionSource, IReadOnlyList<AirportGround3DPoint> Vertices, IReadOnlyList<int> TriangleIndices);

public sealed record AirportGround3DScene(
    IReadOnlyList<AirportGround3DMesh> Meshes, IReadOnlyList<AirportMapIssue> Issues)
{
    public bool HasGeometry => Meshes.Count > 0;
}

public sealed record AirportGround3DCameraPose(
    AirportGround3DPoint Position, AirportGround3DPoint LookDirection, AirportGround3DPoint UpDirection,
    double WidthMeters);

public readonly record struct AirportGround3DScreenPoint(double X, double Y);
