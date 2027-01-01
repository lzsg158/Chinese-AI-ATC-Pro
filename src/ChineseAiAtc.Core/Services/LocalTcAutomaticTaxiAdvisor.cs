// Adapted from LocalTC, AGPL-3.0-or-later (see THIRD_PARTY_NOTICES).
// 4524c4493dd02745eb5ec9721b21d8f532bb8af5:
// atis/runway_use.py: pick/cost; airport/taxi_guide.py: point_at/marks.
// The application intentionally uses only geometry candidates, never a clearance.
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed record LocalTcRunwayHoldCandidate(string RunwayEnd, TaxiNodeId Hold,
    AirportGroundPoint HoldPosition, AirportGroundPoint StartPosition, double RunwayLengthMeters);

public sealed record LocalTcAutomaticTaxiPlan(LocalTcRunwayHoldCandidate Candidate,
    LocalTcTaxiRoutePreview Route);

public enum LocalTcTaxiMarkKind { Arrow, HoldBar, Parking }
public sealed record LocalTcTaxiMark(LocalTcTaxiMarkKind Kind, double AlongMeters,
    AirportGroundPoint Position, double HeadingDegrees);

public static class LocalTcAutomaticTaxiAdvisor
{
    /// <summary>Rank only explicit scenery-supported departure candidates. Unlike
    /// upstream, no wake-category default, unverified active-runway list, length
    /// fallback, traffic-balancing guess or assertion of wind/performance suitability.
    /// Use connected route length rather than straight-line distance from the gate.
    /// </summary>
    public static LocalTcAutomaticTaxiPlan? Pick(LocalTcTaxiPreviewGraph graph, TaxiNodeId stand,
        IReadOnlyList<LocalTcRunwayHoldCandidate> candidates)
    {
        if (candidates.Count is < 1 or > 32 || !graph.Stands.Any(s => s.Id == stand)
            || candidates.GroupBy(c => c.Hold).Any(g => g.Count() != 1)) return null;
        var plans = new List<(LocalTcAutomaticTaxiPlan Plan, double Cost)>();
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate.RunwayEnd) || !Finite(candidate.HoldPosition)
                || !Finite(candidate.StartPosition) || candidate.RunwayLengthMeters is <= 0 or > 15000
                || !double.IsFinite(candidate.RunwayLengthMeters)
                || !graph.Holds.Any(h => h.Id == candidate.Hold && h.Point == candidate.HoldPosition)) continue;
            var route = graph.Plan(stand, candidate.Hold);
            if (route is null || route.Points[^1] != candidate.HoldPosition) continue;
            plans.Add((new(candidate, route), route.LengthMeters + Distance(candidate.HoldPosition, candidate.StartPosition)));
        }
        return plans.OrderBy(p => p.Cost).ThenByDescending(p => p.Plan.Candidate.RunwayLengthMeters)
            .ThenBy(p => p.Plan.Candidate.RunwayEnd, StringComparer.Ordinal)
            .ThenBy(p => p.Plan.Candidate.Hold.Index).Select(p => p.Plan).FirstOrDefault();
    }

    // Stable 12 m intervals, first visible arrow 25 m ahead, 320 m look-ahead;
    // upstream point_at/marks. Use already ambiguity-checked Storm progress.
    // No synthetic rejoin curve or inferred stop line: stop is the selected,
    // actual scenery hold node. These are Host map graphics, not game objects.
    public static IReadOnlyList<LocalTcTaxiMark> Marks(LocalTcTaxiRoutePreview route, StormTaxiRouteProgress progress)
    {
        if (progress.Kind != StormTaxiProgressKind.OnRoute
            || progress.RemainingMeters is not { } remaining || !double.IsFinite(remaining)
            || route.Points.Count is < 2 or > 20001 || route.Points.Any(p => !Finite(p))) return [];
        var lengths = new double[route.Points.Count - 1];
        for (int i = 0; i < lengths.Length; ++i)
        {
            lengths[i] = Distance(route.Points[i], route.Points[i + 1]);
            if (lengths[i] <= 0) return [];
        }
        var total = lengths.Sum();
        if (remaining < 0 || remaining > total + 0.001) return [];
        var along = Math.Clamp(total - remaining, 0, total);
        var end = Math.Min(along + 320, total - 6);
        var marks = new List<LocalTcTaxiMark>();
        // Walk each segment once. At an exact vertex use the following segment
        // for arrows and the preceding one for the stop bar.
        var index = 0;
        var run = 0.0;
        LocalTcTaxiMark At(double s, LocalTcTaxiMarkKind kind)
        {
            while (index < lengths.Length - 1 && run + lengths[index] <= s)
                run += lengths[index++];
            var a = route.Points[index]; var b = route.Points[index + 1];
            var u = Math.Clamp((s - run) / lengths[index], 0, 1);
            return new(kind, s, new(a.EastMeters + (b.EastMeters - a.EastMeters) * u,
                a.NorthMeters + (b.NorthMeters - a.NorthMeters) * u),
                (Math.Atan2(b.EastMeters - a.EastMeters, b.NorthMeters - a.NorthMeters) * 180 / Math.PI + 360) % 360);
        }
        if (!progress.AtHold)
            for (var s = Math.Ceiling((along + 25) / 12) * 12; s <= end; s += 12)
                marks.Add(At(s, LocalTcTaxiMarkKind.Arrow));
        if (total <= along + 320) marks.Add(At(total, route.IsArrival ? LocalTcTaxiMarkKind.Parking : LocalTcTaxiMarkKind.HoldBar));
        return marks.AsReadOnly();
    }

    private static bool Finite(AirportGroundPoint p) => double.IsFinite(p.EastMeters) && double.IsFinite(p.NorthMeters)
        && Math.Abs(p.EastMeters) <= 40000 && Math.Abs(p.NorthMeters) <= 40000;
    internal static double Distance(AirportGroundPoint a, AirportGroundPoint b) =>
        Math.Sqrt(Math.Pow(a.EastMeters - b.EastMeters, 2) + Math.Pow(a.NorthMeters - b.NorthMeters, 2));
}
