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
    public sealed record Request(Guid Process, ulong Generation, ulong Flight, string SessionId, ActiveFlightPlan Plan,
        string OriginIdent, string DestinationIdent);
    private (Guid Process, ulong Generation, ulong Flight)? _observedScope;
    private readonly Dictionary<string, HostLiveAirportBinding> _observed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _ambiguousRecords = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private Request? _scope;
    private Request? _pending;
    private HostLivePlanAirportPair? _pair;
    private DateTimeOffset _retryUtc;

    public void Invalidate()
    {
        lock (_gate)
        {
            ClearPlan();
            _observedScope = null;
            _observed.Clear();
            _ambiguousRecords.Clear();
        }
    }

    // No active plan is not the same as a lost simulator connection. Keep
    // current-flight observations for a subsequent manual preview only.
    public void ClearPlan()
    {
        lock (_gate) { _scope = null; _pending = null; _pair = null; _retryUtc = default; }
    }

    /// <summary>Only call with a runtime result accepted for the current
    /// ownship flight. These identifiers are lookup hints, never bindings.</summary>
    public void ObserveCurrent(Guid process, ulong generation, ulong flight,
        Pc01RuntimeAirportIdentification.RuntimeIdentification result)
    {
        lock (_gate)
        {
            if (!Current(process, generation, flight)) return;
            SetObservedScope(process, generation, flight);
            if (result is not { Status: "identified", Airport: { } airport, Facility: { } facility }
                || Bind(facility.Ident, airport.AirportRecordId, result) is not { } binding) return;
            RememberBinding(binding);
            // Conflicting runtime hints may indicate old/new airport sites.
            // Revoke even a manually declared code if current evidence conflicts.
            if (_scope is { } scope && scope.Plan.Plan.Source == SimBriefPlanSource.ManualInput
                && (Conflicts(scope.Plan.Plan.OriginAirportRecordId, scope.Plan.Plan.OriginIcao)
                    || Conflicts(scope.Plan.Plan.DestinationAirportRecordId, scope.Plan.Plan.DestinationIcao)))
                ClearPlan();
        }
    }

    public string? GetObservedIdent(string? recordId)
    {
        lock (_gate)
            return _observedScope is { } s && Current(s.Process, s.Generation, s.Flight)
                ? UniqueObservedIdent(recordId) : null;
    }

    private string? UniqueObservedIdent(string? recordId) =>
        recordId is not null && !_ambiguousRecords.Contains(recordId)
            && _observed.TryGetValue(recordId, out var prior) ? prior.Icao : null;

    private void RememberBinding(HostLiveAirportBinding binding)
    {
        if (_observed.TryGetValue(binding.RecordId, out var prior))
        {
            if (!string.Equals(prior.Icao, binding.Icao, StringComparison.OrdinalIgnoreCase)
                || HostCurrentAirportWorkspace.DistanceNauticalMiles(prior.Latitude, prior.Longitude,
                    binding.Latitude, binding.Longitude) > 1.0)
                _ambiguousRecords.Add(binding.RecordId);
        }
        else _observed.Add(binding.RecordId, binding);
        foreach (var other in _observed.Values)
            if (other.RecordId != binding.RecordId
                && string.Equals(other.Icao, binding.Icao, StringComparison.OrdinalIgnoreCase))
            {
                _ambiguousRecords.Add(other.RecordId);
                _ambiguousRecords.Add(binding.RecordId);
            }
    }

    private bool Conflicts(string? recordId, string? declaredIdent) =>
        recordId is not null && (_ambiguousRecords.Contains(recordId)
            || (_observed.TryGetValue(recordId, out var prior) && declaredIdent is not null
                && !string.Equals(prior.Icao, declaredIdent, StringComparison.OrdinalIgnoreCase)));

    private void SetObservedScope(Guid process, ulong generation, ulong flight)
    {
        if (_observedScope == (process, generation, flight)) return;
        _observedScope = (process, generation, flight);
        _observed.Clear();
        _ambiguousRecords.Clear();
    }

    public Request? TryBegin(Guid process, ulong generation, ulong flight, string sessionId,
        ActiveFlightPlan plan, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!Current(process, generation, flight)) return null;
            SetObservedScope(process, generation, flight);
            var manual = plan.Plan.Source == SimBriefPlanSource.ManualInput;
            var origin = plan.Plan.OriginIcao ?? (manual ? UniqueObservedIdent(plan.Plan.OriginAirportRecordId) : null);
            var destination = plan.Plan.DestinationIcao ?? (manual ? UniqueObservedIdent(plan.Plan.DestinationAirportRecordId) : null);
            if (_scope is not { } s || s.Process != process || s.Generation != generation
                || s.Flight != flight || s.SessionId != sessionId || !ReferenceEquals(s.Plan, plan))
            {
                _scope = new(process, generation, flight, sessionId, plan, origin ?? "", destination ?? "");
                _pending = null; _pair = null; _retryUtc = default;
            }
            if (process == Guid.Empty || generation == 0 || flight == 0 || string.IsNullOrWhiteSpace(sessionId)
                || string.IsNullOrWhiteSpace(origin) || string.IsNullOrWhiteSpace(destination)
                || string.Equals(origin, destination, StringComparison.OrdinalIgnoreCase)
                || (manual && (string.IsNullOrWhiteSpace(plan.Plan.OriginAirportRecordId)
                    || string.IsNullOrWhiteSpace(plan.Plan.DestinationAirportRecordId)
                    || Conflicts(plan.Plan.OriginAirportRecordId, plan.Plan.OriginIcao)
                    || Conflicts(plan.Plan.DestinationAirportRecordId, plan.Plan.DestinationIcao)))
                || !plan.Plan.IsAccepted || _pair is not null || _pending is not null || now < _retryUtc)
                return null;
            _pending = new(process, generation, flight, sessionId, plan, origin, destination);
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
            var a = Bind(request.OriginIdent, plan.OriginAirportRecordId, origin);
            var b = Bind(request.DestinationIdent, plan.DestinationAirportRecordId, destination);
            if (a is null || b is null || a.RecordId == b.RecordId
                || string.Equals(a.Icao, b.Icao, StringComparison.OrdinalIgnoreCase))
            {
                _pair = null;
                return false;
            }
            RememberBinding(a);
            RememberBinding(b);
            if (plan.Source == SimBriefPlanSource.ManualInput
                && (Conflicts(a.RecordId, a.Icao) || Conflicts(b.RecordId, b.Icao)))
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

    private bool Current(Request scope) => Current(scope.Process, scope.Generation, scope.Flight);

    private bool Current(Guid process, ulong generation, ulong flight)
    {
        if (process == Guid.Empty || generation == 0 || flight == 0) return false;
        if (_latestTelemetry is null) return true; // explicit test/offline construction
        var latest = _latestTelemetry();
        return latest is { CurrentAgeSeconds: >= 0 and <= 2 }
            && latest.ProcessInstance == process && latest.Generation == generation
            && BridgeTelemetryIdentity.TryReadFlightSequence(latest.Json, out var currentFlight)
            && currentFlight == flight;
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
