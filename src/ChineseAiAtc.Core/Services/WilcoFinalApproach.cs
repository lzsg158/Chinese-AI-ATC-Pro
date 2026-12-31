// Adapted from WilcoATC contributors (AGPL-3.0), wilcoatc/atc/final.py,
// revision b793f1359b7b87a244b876ecd538b1bb382b57e3.
// A geometric trigger only; the independent clearance gate remains authoritative.
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed record SimulatorFinalRunway(string Airport, string Runway,
    double StartLatitude, double StartLongitude, double CenterLatitude, double CenterLongitude);

public static class WilcoFinalApproach
{
    private const double Rad = Math.PI / 180;
    private static bool Valid(double lat,double lon) =>
        double.IsFinite(lat) && double.IsFinite(lon) && Math.Abs(lat)<=90 && Math.Abs(lon)<=180;
    private static double Angle(double a,double b) => Math.Abs((a-b+540)%360-180);
    private static double Bearing(double a,double b,double c,double d)
    {
        var delta=(d-b)*Rad;
        return (Math.Atan2(Math.Sin(delta)*Math.Cos(c*Rad),
            Math.Cos(a*Rad)*Math.Sin(c*Rad)-Math.Sin(a*Rad)*Math.Cos(c*Rad)*Math.Cos(delta))/Rad+360)%360;
    }
    private static double Distance(double a,double b,double c,double d)
    {
        var x=Math.Sin((c-a)*Rad/2); var y=Math.Sin((d-b)*Rad/2);
        return 6880.13*Math.Asin(Math.Sqrt(Math.Clamp(x*x+Math.Cos(a*Rad)*Math.Cos(c*Rad)*y*y,0,1)));
    }

    public static bool IsOnFinal(SimulatorFinalRunway runway, AircraftSnapshot aircraft)
    {
        if (aircraft.IsOnGround || !Valid(aircraft.Latitude,aircraft.Longitude)
            || !Valid(runway.StartLatitude,runway.StartLongitude) || !Valid(runway.CenterLatitude,runway.CenterLongitude)
            || !double.IsFinite(aircraft.HeadingDegrees) || aircraft.HeadingDegrees is <0 or >360
            || !double.IsFinite(aircraft.GroundSpeedKnots) || aircraft.GroundSpeedKnots<=0
            || !double.IsFinite(aircraft.VerticalSpeedFpm) || aircraft.VerticalSpeedFpm>0) return false;
        var half=Distance(runway.StartLatitude,runway.StartLongitude,runway.CenterLatitude,runway.CenterLongitude);
        if (half is <0.02 or >3) return false;
        var course=Bearing(runway.StartLatitude,runway.StartLongitude,runway.CenterLatitude,runway.CenterLongitude);
        var distance=Distance(runway.StartLatitude,runway.StartLongitude,aircraft.Latitude,aircraft.Longitude);
        var offset=Angle(Bearing(runway.StartLatitude,runway.StartLongitude,aircraft.Latitude,aircraft.Longitude),
            (course+180)%360);
        // WilcoATC final cone, adapted to the available true heading rather than
        // an invented ground track. Distance/angle limits are simulator policy.
        return distance is >0.05 and <=6 && offset<=30 && Angle(aircraft.HeadingDegrees,course)<=45;
    }
}
