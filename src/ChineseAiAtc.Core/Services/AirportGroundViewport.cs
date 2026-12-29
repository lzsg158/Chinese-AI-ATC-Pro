using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Pure 2D camera math; screen units are WPF DIPs, not physical pavement widths.</summary>
public sealed record AirportGroundViewport(double CenterEast, double CenterNorth, double UnitsPerMeter)
{
    public const double MinUnitsPerMeter = 0.001;
    public const double MaxUnitsPerMeter = 20;

    public static AirportGroundViewport Fit(AirportGroundMap map, double width, double height)
    {
        var points = map.Features.Where(f => f.GeometryReliable).SelectMany(f => f.Points).ToArray();
        if (points.Length == 0)
            return new(0, 0, 1);
        var minEast = points.Min(p => p.EastMeters);
        var maxEast = points.Max(p => p.EastMeters);
        var minNorth = points.Min(p => p.NorthMeters);
        var maxNorth = points.Max(p => p.NorthMeters);
        var scale = Math.Min(Math.Max(1, width - 100) / Math.Max(100, maxEast - minEast),
            Math.Max(1, height - 100) / Math.Max(100, maxNorth - minNorth));
        return new((minEast + maxEast) / 2, (minNorth + maxNorth) / 2,
            Math.Clamp(scale, MinUnitsPerMeter, MaxUnitsPerMeter));
    }

    public (double X, double Y) ToScreen(AirportGroundPoint position, double width, double height) =>
        (width / 2 + (position.EastMeters - CenterEast) * UnitsPerMeter,
            height / 2 - (position.NorthMeters - CenterNorth) * UnitsPerMeter);

    public AirportGroundViewport Pan(double dx, double dy) =>
        WithCenter(CenterEast - dx / UnitsPerMeter, CenterNorth + dy / UnitsPerMeter, UnitsPerMeter);

    /// <summary>The world point under the cursor remains fixed while zooming, except at pan limits.</summary>
    public AirportGroundViewport ZoomAt(double factor, double x, double y, double width, double height)
    {
        var newScale = Math.Clamp(UnitsPerMeter * factor, MinUnitsPerMeter, MaxUnitsPerMeter);
        return WithCenter(CenterEast + (x - width / 2) * (1 / UnitsPerMeter - 1 / newScale),
            CenterNorth - (y - height / 2) * (1 / UnitsPerMeter - 1 / newScale), newScale);
    }

    public double ScaleBarMeters
    {
        get
        {
            var target = 120 / UnitsPerMeter;
            var magnitude = Math.Pow(10, Math.Floor(Math.Log10(target)));
            var ratio = target / magnitude;
            return (ratio >= 5 ? 5 : ratio >= 2 ? 2 : 1) * magnitude;
        }
    }

    private static AirportGroundViewport WithCenter(double east, double north, double scale)
    {
        const double panLimit = 2 * AirportGroundMapProjection.MaxDistanceMeters;
        return new(Math.Clamp(east, -panLimit, panLimit), Math.Clamp(north, -panLimit, panLimit), scale);
    }
}
