// Arrival stand filtering adapted from WilcoATC taxi.py plan_arrival (AGPL-3.0).
// See THIRD_PARTY_NOTICES.md. Candidates are geometry/observed-traffic only.
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

internal static class WilcoArrivalStandAdvisor
{
    // Display constraints, not real aviation separation/performance standards.
    // Reserve coverage for motion between request and latest telemetry. Stands
    // remain candidates only; aircraft absent from enumeration cannot be inferred.
    internal static HashSet<TaxiNodeId> Eligible(AirportGroundMap map,
        IEnumerable<LocalTcTaxiPreviewNode> stands, IReadOnlyDictionary<string, double> widths,
        AirportGroundPoint position, BridgeDiagnosticSnapshot? bridge)
    {
        var result = new HashSet<TaxiNodeId>();
        if (bridge is not { IsConnected: true, Telemetry: { } user, Traffic: { } traffic }
            || bridge.ProcessInstance == Guid.Empty || user.ProcessInstance != bridge.ProcessInstance
            || traffic.ProcessInstance != user.ProcessInstance || traffic.Generation != user.Generation
            || user.Generation == 0 || traffic.BaseTelemetrySequence == 0
            || user.Sequence < traffic.BaseTelemetrySequence || user.Sequence - traffic.BaseTelemetrySequence > 10
            || traffic.CurrentAgeSeconds is not (>= 0 and <= 5)
            || !traffic.IsComplete || !traffic.EnumerationComplete || traffic.IsTruncated || traffic.ProtocolError
            || traffic.ExpectedCount != traffic.ReceivedCount || traffic.ReceivedCount != traffic.TargetCount + 1
            || traffic.UserAircraftCount != 1 || traffic.InvalidCount != 0 || traffic.DuplicateCount != 0
            || traffic.TargetCount != traffic.Targets.Count || traffic.TargetCount is < 0 or > 255
            || !double.IsFinite(traffic.RequestElapsedSeconds) || traffic.RequestElapsedSeconds < 0
            || traffic.ObservedElapsedSeconds - traffic.RequestElapsedSeconds is not (>= 0 and <= 5)
            || !double.IsFinite(traffic.RadiusMeters) || traffic.RadiusMeters is < 2000 or > 200000)
            return result;
        var targets = new List<AirportGroundPoint>();
        var ids = new HashSet<uint>();
        foreach (var target in traffic.Targets)
        {
            var geo = new AirportGroundGeoPoint(target.Latitude, target.Longitude);
            if (!ids.Add(target.ObjectId) || !AirportGroundMapProjection.IsValid(geo)
                || target.SampleAgeSecondsAtReceipt + traffic.CurrentAgeSeconds is not (>= 0 and <= 5))
                return result;
            // Even airborne aircraft inside the parking footprint count as
            // observed obstructions. Distant positions outside the 20 km map
            // cannot overlap a stand inside the inner 10 km bound below.
            if (AirportGroundMapProjection.TryProject(map.Reference, geo, out var point))
                targets.Add(point);
        }
        foreach (var stand in stands)
        {
            if (!widths.TryGetValue($"stand-{stand.Id.Index}", out var diameter)
                || diameter is not (> 0 and <= 1000)
                || Distance(stand.Point, default) > 10000
                || Distance(stand.Point, position) + diameter / 2 + 1000 > traffic.RadiusMeters
                || targets.Any(p => Distance(p, stand.Point) <= diameter / 2 + 15)) continue;
            result.Add(stand.Id);
        }
        return result;
    }

    private static double Distance(AirportGroundPoint a, AirportGroundPoint b) =>
        Math.Sqrt(Math.Pow(a.EastMeters - b.EastMeters, 2) + Math.Pow(a.NorthMeters - b.NorthMeters, 2));
}
