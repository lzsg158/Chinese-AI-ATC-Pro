using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// A bounded WGS84 ECEF-to-local east/north tangent plane at ellipsoidal height zero.
/// Both imported geometry and Bridge lat/lon use the same projection. No inferred altitude,
/// runway width or airport position. This is a local display, not navigation guidance.
/// </summary>
public static class AirportGroundMapProjection
{
    public const double MaxDistanceMeters = 20_000;
    private const double SemiMajor = 6378137.0;
    private const double EccentricitySquared = 0.0066943799901413165;
    private const double Radians = Math.PI / 180;

    public static bool IsValid(AirportGroundGeoPoint? point) =>
        point is not null
        && double.IsFinite(point.LatitudeDegrees) && point.LatitudeDegrees is >= -90 and <= 90
        && double.IsFinite(point.LongitudeDegrees) && point.LongitudeDegrees is >= -180 and <= 180;

    public static bool TryProject(AirportGroundGeoPoint? reference, AirportGroundGeoPoint? position,
        out AirportGroundPoint point)
    {
        point = default;
        if (!IsValid(reference) || !IsValid(position))
            return false;

        var originPoint = reference!;
        var origin = Ecef(originPoint);
        var target = Ecef(position!);
        var x = target.X - origin.X;
        var y = target.Y - origin.Y;
        var z = target.Z - origin.Z;
        // Check the full chord, not just east/north: an antipodal position cannot
        // collapse onto a small local map. Longitude wrap needs no special handling.
        if (x * x + y * y + z * z > MaxDistanceMeters * MaxDistanceMeters)
            return false;

        var lat = originPoint.LatitudeDegrees * Radians;
        var lon = originPoint.LongitudeDegrees * Radians;
        point = new AirportGroundPoint(
            -Math.Sin(lon) * x + Math.Cos(lon) * y,
            -Math.Sin(lat) * Math.Cos(lon) * x - Math.Sin(lat) * Math.Sin(lon) * y + Math.Cos(lat) * z);
        return true;
    }

    private static (double X, double Y, double Z) Ecef(AirportGroundGeoPoint point)
    {
        var lat = point.LatitudeDegrees * Radians;
        var lon = point.LongitudeDegrees * Radians;
        var sin = Math.Sin(lat);
        var radius = SemiMajor / Math.Sqrt(1 - EccentricitySquared * sin * sin);
        return (radius * Math.Cos(lat) * Math.Cos(lon), radius * Math.Cos(lat) * Math.Sin(lon),
            radius * (1 - EccentricitySquared) * sin);
    }
}
