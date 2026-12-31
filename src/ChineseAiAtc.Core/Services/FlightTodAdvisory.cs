using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>SimBrief planning estimate, not an altitude instruction or a clearance.</summary>
public sealed record FlightTodAdvisory(double DistanceNm, int Minutes)
{
    public string Text(AtcPhraseologyLanguage language) => language == AtcPhraseologyLanguage.English
        ? $"Estimated top of descent in {Minutes} minute{(Minutes == 1 ? "" : "s")}, prepare for descent. This is a planning advisory, not descent clearance."
        : $"预计距离计划下降点还有约{Minutes}分钟，请做好下降准备，此为下降预告，并非下降许可。";
}

/// <summary>Projects actual simulator position onto the OFP geometry, including
/// the calculated TOD marker. No native FMS cycle or waypoint verification is
/// inferred. Ambiguous, incomplete and off-route geometry suppresses notices.</summary>
public static class FlightTodAdvisoryService
{
    private const double EarthNm = 3440.065;
    private const double Rad = Math.PI / 180;
    private readonly record struct Point(double Lat, double Lon);
    private readonly record struct Projection(double Along, double Cross, double HeadingError);

    public static FlightTodAdvisory? Estimate(ActiveFlightPlan? active, AircraftSnapshot aircraft,
        FlightPhase phase)
    {
        if (DistanceToTod(active, aircraft, phase) is not double remaining || remaining <= 0 || remaining > 200) return null;
        var minutes = (int)Math.Ceiling(remaining / aircraft.GroundSpeedKnots * 60);
        return minutes is >= 1 and <= 5 ? new(remaining, minutes) : null;
    }

    /// <summary>Signed route distance, rather than straight-line airport distance.
    /// The trigger is only a request to evaluate operational evidence.</summary>
    public static bool IsAtDescentWindow(ActiveFlightPlan? active, AircraftSnapshot aircraft, FlightPhase phase)
    {
        if (DistanceToTod(active, aircraft, phase) is not double remaining) return false;
        var seconds = remaining / aircraft.GroundSpeedKnots * 3600;
        // Review at most 30 seconds before and 60 seconds after the planned TOD.
        return seconds is >= -60 and <= 30;
    }

    private static double? DistanceToTod(ActiveFlightPlan? active, AircraftSnapshot aircraft, FlightPhase phase)
    {
        if (active is null || !active.Plan.IsAccepted || !active.RouteSyntaxValid
            || phase != FlightPhase.Cruise || aircraft.IsOnGround
            || !double.IsFinite(aircraft.GroundSpeedKnots)
            || aircraft.GroundSpeedKnots is < 80 or > 1000
            || !double.IsFinite(aircraft.HeadingDegrees)
            || aircraft.HeadingDegrees is < 0 or > 360
            || !Valid(aircraft.Latitude, aircraft.Longitude)) return null;
        var fixes = active.Plan.Navlog;
        if (fixes.Count < 3 || fixes.Count > SimBriefNavlogParser.MaximumFixes
            || active.Plan.Issues.Any(i => i.Code.StartsWith("SIMBRIEF_NAVLOG_", StringComparison.Ordinal)))
            return null;
        var tod = -1;
        var points = new Point[fixes.Count];
        for (var i = 0; i < fixes.Count; i++)
        {
            var fix = fixes[i];
            if (fix is null || fix.LatitudeDegrees is not double lat || fix.LongitudeDegrees is not double lon
                || !Valid(lat, lon)) return null;
            points[i] = new(lat, lon);
            if (!string.Equals(fix.Identifier, "TOD", StringComparison.OrdinalIgnoreCase)) continue;
            if (tod != -1) return null;
            tod = i;
        }
        if (tod <= 0 || tod >= points.Length - 1) return null;

        var own = new Point(aircraft.Latitude, aircraft.Longitude);
        var candidates = new List<Projection>();
        double cumulative = 0, todDistance = 0;
        for (var i = 0; i < points.Length - 1; i++)
        {
            var a = points[i]; var b = points[i + 1];
            var length = Distance(a, b);
            // Repeated identical procedure points can occur; they contribute zero length.
            if (length < 0.001)
            {
                if (i + 1 == tod) todDistance = cumulative;
                continue;
            }
            if (length > Math.PI * EarthNm - 1) return null; // undefined antipodal bearing
            var route = Bearing(a, b);
            var d = Distance(a, own) / EarthNm;
            var angle = Bearing(a, own) - route;
            var along = EarthNm * Math.Atan2(Math.Sin(d) * Math.Cos(angle), Math.Cos(d));
            // A projection outside this segment is assigned to its endpoint.
            // This also detects positions already beyond the TOD.
            var clamped = Math.Clamp(along, 0, length);
            var cross = along < 0 ? Distance(a, own) : along > length ? Distance(b, own)
                : EarthNm * Math.Abs(Math.Asin(Math.Clamp(Math.Sin(d) * Math.Sin(angle), -1, 1)));
            if (cross <= 5)
            {
                // Great-circle direction at ownship: for a long leg use bearing to its end.
                var direction = Distance(own, b) > 0.01 ? Bearing(own, b) : route;
                var error = Math.Abs(Math.IEEERemainder(aircraft.HeadingDegrees - direction / Rad, 360));
                candidates.Add(new(cumulative + clamped, cross, error));
            }
            cumulative += length;
            if (i + 1 == tod) todDistance = cumulative;
        }
        if (candidates.Count == 0 || todDistance <= 0) return null;
        var nearest = candidates.OrderBy(c => c.Cross).ThenBy(c => c.HeadingError).First();
        // Do not choose between crossing/repeated route segments based on proximity alone.
        if (nearest.HeadingError > 90 || candidates.Any(c =>
            c.Cross <= nearest.Cross + 0.5 && Math.Abs(c.Along - nearest.Along) > 5)) return null;
        return todDistance - nearest.Along;
    }

    private static bool Valid(double lat, double lon) => double.IsFinite(lat) && double.IsFinite(lon)
        && lat is > -89.9 and < 89.9 && lon is >= -180 and <= 180;
    private static double Distance(Point a, Point b)
    {
        var lat = (b.Lat - a.Lat) * Rad;
        var lon = Math.IEEERemainder(b.Lon - a.Lon, 360) * Rad;
        var h = Math.Pow(Math.Sin(lat / 2), 2)
            + Math.Cos(a.Lat * Rad) * Math.Cos(b.Lat * Rad) * Math.Pow(Math.Sin(lon / 2), 2);
        return 2 * EarthNm * Math.Asin(Math.Sqrt(Math.Clamp(h, 0, 1)));
    }
    private static double Bearing(Point a, Point b)
    {
        var lon = Math.IEEERemainder(b.Lon - a.Lon, 360) * Rad;
        return Math.Atan2(Math.Sin(lon) * Math.Cos(b.Lat * Rad),
            Math.Cos(a.Lat * Rad) * Math.Sin(b.Lat * Rad)
            - Math.Sin(a.Lat * Rad) * Math.Cos(b.Lat * Rad) * Math.Cos(lon));
    }
}
