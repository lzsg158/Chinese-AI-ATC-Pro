using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Pure orthographic orbit/pan/zoom and screen projection, shared with WPF.</summary>
public sealed record AirportGround3DCamera
{
    public const double MinWidthMeters = 1;
    public const double MaxWidthMeters = 200_000;
    public const double MinElevationDegrees = 15;
    public const double MaxElevationDegrees = 90;
    public const double CameraDistanceMeters = 100_000;
    public const double NearPlaneMeters = 1;
    public const double FarPlaneMeters = 200_000;

    public double CenterEast { get; private init; }
    public double CenterNorth { get; private init; }
    public double AzimuthDegrees { get; private init; }
    public double ElevationDegrees { get; private init; } = 45;
    public double WidthMeters { get; private init; } = 100;

    private AirportGround3DCamera() { }

    public static AirportGround3DCamera Fit(AirportGround3DScene scene, double aspectRatio)
    {
        var points = scene.Meshes.SelectMany(m => m.Vertices).ToArray();
        if (points.Length == 0)
            return new();
        var minE = points.Min(p => p.East);
        var maxE = points.Max(p => p.East);
        var minN = points.Min(p => p.North);
        var maxN = points.Max(p => p.North);
        var spanE = maxE - minE;
        var spanN = maxN - minN;
        var height = points.Max(p => p.Up) - points.Min(p => p.Up);
        var radius = Math.Sqrt(spanE * spanE + spanN * spanN) / 2 + height;
        var aspect = double.IsFinite(aspectRatio) && aspectRatio > 0 ? aspectRatio : 1;
        return new()
        {
            CenterEast = (minE + maxE) / 2,
            CenterNorth = (minN + maxN) / 2,
            WidthMeters = Math.Clamp(Math.Max(1, 2.4 * radius) * Math.Max(1, aspect), MinWidthMeters, MaxWidthMeters)
        };
    }

    public AirportGround3DCamera Top() => this with { AzimuthDegrees = 0, ElevationDegrees = 90 };
    public AirportGround3DCamera Operational() => this with { AzimuthDegrees = 0, ElevationDegrees = 45 };

    public AirportGround3DCamera Orbit(double azimuthDelta, double elevationDelta)
    {
        if (!double.IsFinite(azimuthDelta) || !double.IsFinite(elevationDelta))
            return this;
        return this with
        {
            AzimuthDegrees = ((AzimuthDegrees + azimuthDelta % 360) % 360 + 360) % 360,
            ElevationDegrees = Math.Clamp(ElevationDegrees + elevationDelta, MinElevationDegrees, MaxElevationDegrees)
        };
    }

    public AirportGround3DCamera Zoom(double factor)
    {
        if (!double.IsFinite(factor) || factor <= 0)
            return this;
        return this with { WidthMeters = Math.Clamp(WidthMeters * factor, MinWidthMeters, MaxWidthMeters) };
    }

    public AirportGround3DCamera Pan(double dx, double dy, double viewportWidth)
    {
        if (!double.IsFinite(dx) || !double.IsFinite(dy) || !double.IsFinite(viewportWidth) || viewportWidth < 1)
            return this;
        var scale = WidthMeters / viewportWidth;
        var az = AzimuthDegrees * Math.PI / 180;
        var rise = Math.Sin(ElevationDegrees * Math.PI / 180);
        const double limit = 2 * AirportGroundMapProjection.MaxDistanceMeters;
        var east = CenterEast - dx * scale * Math.Cos(az) - dy * scale * Math.Sin(az) / rise;
        var north = CenterNorth - dx * scale * Math.Sin(az) + dy * scale * Math.Cos(az) / rise;
        if (!double.IsFinite(east) || !double.IsFinite(north))
            return this;
        return this with { CenterEast = Math.Clamp(east, -limit, limit), CenterNorth = Math.Clamp(north, -limit, limit) };
    }

    public AirportGround3DCameraPose Pose()
    {
        var az = AzimuthDegrees * Math.PI / 180;
        var el = ElevationDegrees * Math.PI / 180;
        var d = new AirportGround3DPoint(Math.Sin(az) * Math.Cos(el),
            -Math.Cos(az) * Math.Cos(el), Math.Sin(el));
        var up = new AirportGround3DPoint(-Math.Sin(az) * Math.Sin(el),
            Math.Cos(az) * Math.Sin(el), Math.Cos(el));
        return new(new(CenterEast + d.East * CameraDistanceMeters,
                CenterNorth + d.North * CameraDistanceMeters, d.Up * CameraDistanceMeters),
            new(-d.East * CameraDistanceMeters, -d.North * CameraDistanceMeters, -d.Up * CameraDistanceMeters), up, WidthMeters);
    }

    /// <summary>Project an ENU position exactly as the orthographic camera does. No altitude is inferred.</summary>
    public AirportGround3DScreenPoint? Project(AirportGround3DPoint point, double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0
            || !double.IsFinite(point.East) || !double.IsFinite(point.North) || !double.IsFinite(point.Up))
            return null;
        var scale = width / WidthMeters;
        var az = AzimuthDegrees * Math.PI / 180;
        var up = Pose().UpDirection;
        var east = point.East - CenterEast;
        var north = point.North - CenterNorth;
        var x = width / 2 + (east * Math.Cos(az) + north * Math.Sin(az)) * scale;
        var y = height / 2 - (east * up.East + north * up.North + point.Up * up.Up) * scale;
        return double.IsFinite(x) && double.IsFinite(y) ? new(x, y) : null;
    }
}
