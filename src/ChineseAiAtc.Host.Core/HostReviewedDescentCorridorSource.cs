using System.Security.Cryptography;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// An independently reviewed simulation corridor. The deployment authority must
/// establish terrain and applicable procedure coverage before registering it.
/// A matching hash is a binding to reviewed inputs, not proof of the review.
/// No records are generated from OFP planned altitudes or local terrain samples.
/// </summary>
public sealed record HostReviewedDescentCorridor(
    string PlanSha256, string RouteId, int SegmentIndex, string SegmentId,
    int TargetAltitudeFeet, int MinimumSafeAltitudeFeet,
    double EntryLatitude, double EntryLongitude, double EntryRadiusNm,
    string TerrainEvidenceId, string ProcedureEvidenceId,
    DateTimeOffset ReviewedAtUtc, DateTimeOffset ExpiresAtUtc)
{
    internal bool IsValid =>
        PlanSha256 is { Length: 64 } && PlanSha256.All(Uri.IsHexDigit)
        && new DescentClearanceValues(1, RouteId, SegmentIndex, TargetAltitudeFeet).IsValid
        && ValidId(SegmentId) && MinimumSafeAltitudeFeet > 0
        && TargetAltitudeFeet >= MinimumSafeAltitudeFeet
        && double.IsFinite(EntryLatitude) && EntryLatitude is > -89.9 and < 89.9
        && double.IsFinite(EntryLongitude) && EntryLongitude is >= -180 and <= 180
        && double.IsFinite(EntryRadiusNm) && EntryRadiusNm is > 0 and <= 5
        && ValidId(TerrainEvidenceId) && ValidId(ProcedureEvidenceId)
        && TerrainEvidenceId != ProcedureEvidenceId
        && ReviewedAtUtc != default && ReviewedAtUtc.Offset == TimeSpan.Zero
        && ExpiresAtUtc.Offset == TimeSpan.Zero && ExpiresAtUtc > ReviewedAtUtc;

    private static bool ValidId(string? id) => id is { Length: >= 1 and <= 64 }
        && id == id.Trim() && !id.Any(char.IsControl);
}

/// <summary>
/// Read-only producer for explicitly approved corridor records. Does not load
/// arbitrary files, perform a review, query terrain, or promote an OFP into
/// safety evidence. Capture and the clearance gate both recheck live binding.
/// </summary>
public sealed class HostReviewedDescentCorridorSource
{
    public const string SourceName = "ReviewedDescentCorridor";
    private readonly HostReviewedDescentCorridor[] _corridors;

    public HostReviewedDescentCorridorSource(IEnumerable<HostReviewedDescentCorridor> approvedCorridors)
    {
        ArgumentNullException.ThrowIfNull(approvedCorridors);
        _corridors = approvedCorridors.ToArray();
        if (_corridors.Any(c => c is null || !c.IsValid))
            throw new ArgumentException("Invalid reviewed descent corridor.", nameof(approvedCorridors));
    }

    /// <summary>Stable exact binding for the reviewed route and procedure inputs.
    /// Excludes mutable flight/session identity and does not assert navigation validity.</summary>
    public static string? ComputePlanSha256(ActiveFlightPlan? active)
    {
        if (active is not { RouteSyntaxValid: true } || !active.Plan.IsAccepted) return null;
        var plan = active.Plan;
        if (plan.Navlog.Count is < 3 or > SimBriefNavlogParser.MaximumFixes
            || plan.Navlog.Any(f => f is null || string.IsNullOrWhiteSpace(f.Identifier)
                || f.LatitudeDegrees is not double lat || !double.IsFinite(lat) || lat is <= -89.9 or >= 89.9
                || f.LongitudeDegrees is not double lon || !double.IsFinite(lon) || lon is < -180 or > 180)
            || plan.Navlog.Count(f => string.Equals(f.Identifier, "TOD", StringComparison.OrdinalIgnoreCase)) != 1)
            return null;
        var routeInput = new
        {
            schema = 1, plan.OriginIcao, plan.DestinationIcao, plan.OriginAirportRecordId,
            plan.DestinationAirportRecordId, plan.AircraftType, plan.AiracCycle,
            plan.Sid, plan.Star, plan.PlannedDepartureRunway, plan.PlannedArrivalRunway,
            plan.RouteTokens, plan.CruiseAltitudeFeet, plan.Navlog
        };
        try { return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(routeInput))); }
        catch (ArgumentException) { return null; }
    }

    public HostDescentClearanceObservation? Capture(HostClearanceSessionSnapshot session,
        BridgeTelemetryObservation? telemetry, RealAtcRouteResolution resolution, DateTimeOffset now)
    {
        var plan = session.ActiveFlightPlan;
        var hash = ComputePlanSha256(plan);
        if (hash is null || plan is null || session.ActivePlanVersion != plan.PreviewVersion
            || session.ActiveStation != AtcStation.Center || session.CurrentFlightPhase != FlightPhase.Cruise
            || now == default || now.Offset != TimeSpan.Zero || !resolution.IsAvailable
            || telemetry is null || telemetry.ProcessInstance == Guid.Empty || telemetry.Generation == 0
            || !(telemetry.CurrentAgeSeconds is >= 0 and <= 2)
            || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var flight)
            || !BridgeTelemetryIdentity.TryReadCallsign(telemetry.Json, out var callsign)
            || !BridgeTelemetryIdentity.CallsignsMatch(callsign, session.Callsign)
            || !BridgeTelemetrySnapshotParser.TryParse(telemetry.Json, session.Callsign, now, out var own, out _)
            || !FlightTodAdvisoryService.IsAtDescentWindow(plan, own, session.CurrentFlightPhase))
            return null;

        var matches = _corridors.Where(c =>
            string.Equals(c.PlanSha256, hash, StringComparison.OrdinalIgnoreCase)
            && c.ReviewedAtUtc <= now && now < c.ExpiresAtUtc
            && c.RouteId == resolution.RouteId && c.SegmentIndex < resolution.Segments.Count
            && resolution.Segments[c.SegmentIndex].SegmentId == c.SegmentId
            && resolution.Segments[c.SegmentIndex].UnitKind == AtcAirspaceUnitKind.AreaControl
            && DistanceNm(c.EntryLatitude, c.EntryLongitude, own.Latitude, own.Longitude) <= c.EntryRadiusNm
            && c.TargetAltitudeFeet < own.AltitudeFeet).ToArray();
        if (matches.Length != 1) return null;
        var match = matches[0];
        return new HostDescentClearanceObservation(SourceName, session.SessionId,
            telemetry.ProcessInstance, telemetry.Generation, flight, now,
            new DescentClearanceValues(plan.PreviewVersion, match.RouteId, match.SegmentIndex,
                match.TargetAltitudeFeet), match.MinimumSafeAltitudeFeet)
        {
            EvidenceDetail = $"terrain={match.TerrainEvidenceId};procedure={match.ProcedureEvidenceId};planSha256={hash}"
        };
    }

    private static double DistanceNm(double lat1, double lon1, double lat2, double lon2)
    {
        const double rad = Math.PI / 180;
        var a = Math.Pow(Math.Sin((lat2 - lat1) * rad / 2), 2)
            + Math.Cos(lat1 * rad) * Math.Cos(lat2 * rad)
            * Math.Pow(Math.Sin(Math.IEEERemainder(lon2 - lon1, 360) * rad / 2), 2);
        return 3440.065 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }
}
