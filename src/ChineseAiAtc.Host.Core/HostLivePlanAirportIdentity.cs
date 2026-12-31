using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record HostLiveAirportBinding(string Icao, string RecordId, double Latitude, double Longitude);
public sealed record HostLivePlanAirportPair(HostLiveAirportBinding Origin, HostLiveAirportBinding Destination);

/// <summary>One in-memory identity source for the active ownship plan. The
/// simulator result is not a reviewed ledger entry, a route/sector anchor or
/// a clearance. Exact plan/session/connection binding and whole-pair publication
/// prevent different consumers from resolving the same ICAO via different sources.</summary>
public sealed class HostLivePlanAirportIdentity
{
    private readonly Func<BridgeTelemetryObservation?>? _latestTelemetry;
    public HostLivePlanAirportIdentity(Func<BridgeTelemetryObservation?>? latestTelemetry = null) =>
        _latestTelemetry = latestTelemetry;
    public sealed record Request(Guid Process, ulong Generation, ulong Flight, string SessionId, ActiveFlightPlan Plan);
    private readonly object _gate = new();
    private Request? _scope;
    private Request? _pending;
    private HostLivePlanAirportPair? _pair;
    private DateTimeOffset _retryUtc;

    public void Invalidate()
    {
        lock (_gate) { _scope = null; _pending = null; _pair = null; _retryUtc = default; }
    }

    public Request? TryBegin(Guid process, ulong generation, ulong flight, string sessionId,
        ActiveFlightPlan plan, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (_scope is not { } s || s.Process != process || s.Generation != generation
                || s.Flight != flight || s.SessionId != sessionId || !ReferenceEquals(s.Plan, plan))
            {
                _scope = new(process, generation, flight, sessionId, plan);
                _pending = null; _pair = null; _retryUtc = default;
            }
            if (process == Guid.Empty || generation == 0 || flight == 0 || string.IsNullOrWhiteSpace(sessionId)
                || string.IsNullOrWhiteSpace(plan.Plan.OriginIcao) || string.IsNullOrWhiteSpace(plan.Plan.DestinationIcao)
                || !plan.Plan.IsAccepted || _pair is not null || _pending is not null || now < _retryUtc)
                return null;
            _pending = new(process, generation, flight, sessionId, plan);
            _retryUtc = now.AddSeconds(30);
            return _pending;
        }
    }

    /// <summary>Commit only the exact outstanding request. A partial or ambiguous
    /// pair is not published. No historical mapping fallback is permitted.</summary>
    public bool Complete(Request request, Pc01RuntimeAirportIdentification.RuntimeIdentification? origin,
        Pc01RuntimeAirportIdentification.RuntimeIdentification? destination)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_pending, request)) return false;
            _pending = null;
            if (!Current(request)) return false;
            var plan = request.Plan.Plan;
            var a = Bind(plan.OriginIcao, plan.OriginAirportRecordId, origin);
            var b = Bind(plan.DestinationIcao, plan.DestinationAirportRecordId, destination);
            if (a is null || b is null || a.RecordId == b.RecordId
                || string.Equals(a.Icao, b.Icao, StringComparison.OrdinalIgnoreCase))
            {
                _pair = null;
                return false;
            }
            _pair = new(a, b);
            return true;
        }
    }

    public HostLivePlanAirportPair? Get(string sessionId, ActiveFlightPlan plan)
    {
        lock (_gate)
            return _scope is { } s && s.SessionId == sessionId && ReferenceEquals(s.Plan, plan) && Current(s) ? _pair : null;
    }

    public HostLivePlanAirportPair? Get(string sessionId, SimBriefPlanResult plan)
    {
        lock (_gate)
            return _scope is { } s && s.SessionId == sessionId && ReferenceEquals(s.Plan.Plan, plan) && Current(s) ? _pair : null;
    }

    private bool Current(Request scope)
    {
        if (_latestTelemetry is null) return true; // explicit test/offline construction
        var latest = _latestTelemetry();
        return latest is { CurrentAgeSeconds: >= 0 and <= 2 }
            && latest.ProcessInstance == scope.Process && latest.Generation == scope.Generation
            && BridgeTelemetryIdentity.TryReadFlightSequence(latest.Json, out var flight)
            && flight == scope.Flight;
    }

    private static HostLiveAirportBinding? Bind(string? requestedIdent, string? selectedRecordId,
        Pc01RuntimeAirportIdentification.RuntimeIdentification? result)
    {
        if (string.IsNullOrWhiteSpace(requestedIdent)
            || result is not { Status: "identified", Airport: { } airport, Facility: { } facility }
            || !string.Equals(requestedIdent.Trim(), facility.Ident, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(airport.AirportRecordId) || !facility.HasUsableRunway
            || !double.IsFinite(facility.Latitude) || facility.Latitude is < -90 or > 90
            || !double.IsFinite(facility.Longitude) || facility.Longitude is < -180 or > 180
            || (!string.IsNullOrWhiteSpace(selectedRecordId) && selectedRecordId != airport.AirportRecordId))
            return null;
        return new(facility.Ident.Trim().ToUpperInvariant(), airport.AirportRecordId, facility.Latitude, facility.Longitude);
    }
}
