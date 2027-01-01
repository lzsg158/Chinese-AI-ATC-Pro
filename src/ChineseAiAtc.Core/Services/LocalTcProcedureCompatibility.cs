// Adapted from LocalTC contributors, src/localtc/atc_core/procedures.py
// revision 217479b62e18241f15a4b31107f39654c029a858; AGPL-3.0-or-later.
// Stricter adaptation: ambiguous/revised names are candidates, not clearances.
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed record SimulatorProcedureLeg(string Fix, string Region, int FixType,
    int LegType, double Latitude, double Longitude)
{
    public ProcedureLimit? AltitudeLimit { get; init; }
    public ProcedureLimit? SpeedLimit { get; init; }
}
public sealed record SimulatorProcedureTransition(string Name, IReadOnlyList<SimulatorProcedureLeg> Legs);
public sealed record SimulatorTerminalProcedure(string Name,
    IReadOnlyList<SimulatorProcedureTransition> Runways,
    IReadOnlyList<SimulatorProcedureTransition> Enroute,
    IReadOnlyList<SimulatorProcedureLeg> Common);
/// <summary>Unique observed simulator procedure path for independent review,
/// not an approved route or a terrain/obstacle safety altitude.</summary>
public sealed record SimulatorProcedureReviewPath(string PlannedName, string GameName, string Runway,
    bool IsArrival, IReadOnlyList<SimulatorProcedureLeg> Legs, IReadOnlyList<int> MatchedLegIndices);

public sealed record ProcedureComparison(string Message, IReadOnlyList<string> Candidates)
{
    public SimulatorProcedureReviewPath? ReviewPath { get; init; }
    public ProcedureConstraintReport Constraints { get; init; } = ProcedureConstraintReport.Unavailable;
}

public static class LocalTcProcedureCompatibility
{
    private static readonly Regex Revision = new(@"^([A-Z]{3,})(\d)([A-Z]?)$",
        RegexOptions.CultureInvariant);
    private static string Normal(string value) => value.Trim().ToUpperInvariant();

    // LocalTC _same_sid: tolerate a truncated stem only if the final identifier
    // is preserved. Never silently select a fuzzy match.
    public static bool SameName(string left, string right)
    {
        left = Normal(left); right = Normal(right);
        if (left == right) return left.Length > 0;
        if (left.Length < 3 || right.Length < 3 || left[^1] != right[^1]
            || !char.IsAsciiLetterOrDigit(left[^1])) return false;
        var a = left[..^1]; var b = right[..^1];
        return a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal);
    }

    // LocalTC _revision: only the procedure revision digit may differ.
    public static bool DifferentRevision(string left, string right)
    {
        var a = Revision.Match(Normal(left)); var b = Revision.Match(Normal(right));
        return a.Success && b.Success && a.Groups[1].Value == b.Groups[1].Value
            && a.Groups[3].Value == b.Groups[3].Value && a.Groups[2].Value != b.Groups[2].Value;
    }

    private static string Runway(string value)
    {
        value = Normal(value);
        if (value.StartsWith("RW", StringComparison.Ordinal)) value = value[2..];
        return value.TrimStart('0');
    }

    private static bool Serves(string actual, string planned)
    {
        var a = Runway(actual); var b = Runway(planned);
        // The SDK has literal A/B designators, not LocalTC synthetic
        // wildcard runway strings. Do not treat them as parallel runway proof.
        return a.Length > 0 && a == b;
    }

    private static double DistanceNm(double a, double b, double c, double d)
    {
        const double rad = Math.PI / 180;
        var x = Math.Sin((c - a) * rad / 2);
        var y = Math.Sin((d - b) * rad / 2);
        var h = x * x + Math.Cos(a * rad) * Math.Cos(c * rad) * y * y;
        return 3440.065 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(h, 0, 1)));
    }

    public static ProcedureComparison Compare(string planned, string? runway, bool arrival,
        IReadOnlyList<SimulatorTerminalProcedure> procedures, IReadOnlyList<SimBriefNavlogFix> navlog)
    {
        var original = Normal(planned);
        var compatible = procedures.Where(x => string.IsNullOrWhiteSpace(runway) || x.Runways.Count == 0
            || x.Runways.Any(r => Serves(r.Name, runway))).ToArray();
        var exact = compatible.Where(x => Normal(x.Name) == original).ToArray();
        var candidates = exact.Length > 0 ? exact : compatible.Where(x =>
            SameName(x.Name, original) || DifferentRevision(x.Name, original)).ToArray();
        var names = candidates.Select(x => x.Name).Distinct(StringComparer.Ordinal).OrderBy(x => x).ToArray();
        var label = arrival ? "STAR" : "SID";
        if (candidates.Length == 0)
            return new($"{label} {planned} 不在当前游戏的适用程序中；保留原计划，不能自动替换。", names);
        if (candidates.Length != 1)
            return new($"{label} {planned} 有多个游戏候选（{string.Join("、", names)}）；不自动选取。", names);
        var procedure = candidates[0];
        // Compare OFP fixes tagged with the actual filed procedure, not
        // arbitrary same-name enroute points. Count coordinate-supported
        // evidence in ordered paths separately from mere identifier matches.
        var ofp = navlog.Where(f => !f.IsPlanningMarker && f.IsProcedure != false
            && string.Equals(f.ViaAirway?.Trim(), planned.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
        var runwayPaths = procedure.Runways.Where(t => string.IsNullOrWhiteSpace(runway)
            || Serves(t.Name, runway)).Select(t => t.Legs).ToArray();
        if (runwayPaths.Length == 0) runwayPaths = [Array.Empty<SimulatorProcedureLeg>()];
        var enroutePaths = procedure.Enroute.Select(t => t.Legs).ToArray();
        if (enroutePaths.Length == 0) enroutePaths = [Array.Empty<SimulatorProcedureLeg>()];
        if ((long)runwayPaths.Length * enroutePaths.Length > 10000)
            return new($"{label} {planned} 游戏程序 {procedure.Name} 过渡组合过多；不自动替换。", names);

        int completePaths = 0, best = 0;
        SimulatorProcedureLeg[]? uniquePath = null;
        foreach (var r in runwayPaths)
        foreach (var e in enroutePaths)
        {
            var path = arrival ? e.Concat(procedure.Common).Concat(r) : r.Concat(procedure.Common).Concat(e);
            int matched = 0;
            foreach (var leg in path)
            {
                if (matched == ofp.Length) break;
                if (Matches(leg, ofp[matched])) matched++;
            }
            best = Math.Max(best, matched);
            if (ofp.Length > 0 && matched == ofp.Length)
            {
                completePaths++;
                uniquePath = completePaths == 1 ? path.ToArray() : null;
            }
        }
        var constraints = ProcedureConstraintReport.Unavailable;
        SimulatorProcedureReviewPath? reviewPath = null;
        if (completePaths == 1 && uniquePath is not null && !string.IsNullOrWhiteSpace(runway)
            && UniqueAlignment(uniquePath, ofp) is { } indices)
        {
            constraints = SimulatorProcedureConstraintComparer.Compare(uniquePath, ofp, indices);
            // The unmatched legs must also carry valid geometry if retained as review material.
            if (constraints.UniquePath && uniquePath.All(leg =>
                double.IsFinite(leg.Latitude) && Math.Abs(leg.Latitude) <= 90
                && double.IsFinite(leg.Longitude) && Math.Abs(leg.Longitude) <= 180))
                reviewPath = new(planned, procedure.Name, runway, arrival,
                    Array.AsReadOnly(uniquePath), Array.AsReadOnly(indices));
        }
        var nameStatus = exact.Length == 1 ? "同名" : "旧/新版本或截短名称候选";
        return new($"{label} {planned} → 游戏 {procedure.Name}（{nameStatus}）；"
            + $"程序航点坐标顺序匹配 {best}/{ofp.Length}，符合的过渡组合 {completePaths}；"
            + constraints.Message + " 未确认机载 FMS，保留原计划，不自动签发程序许可。", names)
            { Constraints = constraints, ReviewPath = reviewPath };
    }

    private static bool Matches(SimulatorProcedureLeg leg, SimBriefNavlogFix fix)
    {
        if (string.IsNullOrWhiteSpace(leg.Fix) || !string.Equals(leg.Fix, fix.Identifier, StringComparison.OrdinalIgnoreCase)
            || fix.LatitudeDegrees is not double lat || fix.LongitudeDegrees is not double lon
            || !double.IsFinite(lat) || !double.IsFinite(lon)
            || !double.IsFinite(leg.Latitude) || !double.IsFinite(leg.Longitude)
            || Math.Abs(lat)>90 || Math.Abs(lon)>180 || Math.Abs(leg.Latitude)>90 || Math.Abs(leg.Longitude)>180)
            return false;
        var expectedType = fix.PointType?.Trim().ToUpperInvariant() switch
        {
            "WPT" or "WAYPOINT" or "FIX" or "INT" or "INTERSECTION" => 'W',
            "VOR" or "VORDME" or "VOR/DME" => 'V',
            "NDB" => 'N',
            "APT" or "AIRPORT" => 'A',
            _ => '\0'
        };
        return (expectedType == '\0' || leg.FixType==expectedType)
            && DistanceNm(lat,lon,leg.Latitude,leg.Longitude)<=1;
    }

    // The earliest and latest possible ordered embedding must agree. A fix
    // repeated on a procedure can otherwise bind its plan value to the wrong leg.
    private static int[]? UniqueAlignment(IReadOnlyList<SimulatorProcedureLeg> path,
        IReadOnlyList<SimBriefNavlogFix> fixes)
    {
        var first = new int[fixes.Count];
        int next=0;
        for (int i=0; i<path.Count && next<fixes.Count; i++)
            if (Matches(path[i],fixes[next])) first[next++]=i;
        if (next!=fixes.Count) return null;
        next=fixes.Count-1;
        for (int i=path.Count-1; i>=0 && next>=0; i--)
            if (Matches(path[i],fixes[next]))
            {
                if (first[next]!=i) return null;
                next--;
            }
        return next == -1 ? first : null;
    }
}
