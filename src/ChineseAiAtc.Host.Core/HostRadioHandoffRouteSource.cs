using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Production route source for Host V2 handoffs. It resolves only the current
/// confirmed plan, validated project airspace/frequency data, live verified
/// station/phase and real radio telemetry. Missing or ambiguous data returns null.
/// </summary>
public sealed class HostRadioHandoffRouteSource
{
    private readonly HostSessionWorkspace sessions;
    private readonly AirportCatalog catalog;
    private readonly IReadOnlyDictionary<string, string> mapping;
    private readonly HostLivePlanAirportIdentity? liveAirportIdentity;
    private readonly AtcAirspacePlan airspace;
    private readonly FrequencyPlan frequency;
    private readonly HostControllerAvailabilityAuthority availability;
    private readonly Func<BridgeTelemetryObservation?> telemetrySource;
    private readonly Func<HostHandoffControl?> controlSource;
    private readonly TimeProvider clock;
    private HostRadioHandoffWorkspace? workspace;

    public HostRadioHandoffRouteSource(HostSessionWorkspace sessions, AirportCatalog catalog,
        IReadOnlyDictionary<string, string> mapping, AtcAirspacePlan airspace, FrequencyPlan frequency,
        HostControllerAvailabilityAuthority availability,
        Func<BridgeTelemetryObservation?> telemetrySource,
        Func<HostHandoffControl?> controlSource, TimeProvider? clock = null,
        HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        this.sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
        this.liveAirportIdentity = liveAirportIdentity;
        this.airspace = airspace ?? throw new ArgumentNullException(nameof(airspace));
        this.frequency = frequency ?? throw new ArgumentNullException(nameof(frequency));
        this.availability = availability ?? throw new ArgumentNullException(nameof(availability));
        this.telemetrySource = telemetrySource ?? throw new ArgumentNullException(nameof(telemetrySource));
        this.controlSource = controlSource ?? throw new ArgumentNullException(nameof(controlSource));
        this.clock = clock ?? TimeProvider.System;
    }

    public void AttachWorkspace(HostRadioHandoffWorkspace value) =>
        workspace = value ?? throw new ArgumentNullException(nameof(value));

    public HostHandoffRouteObservation? Observe(HostClearanceSessionSnapshot snapshot)
    {
        try
        {
            if (snapshot?.ActiveFlightPlan is not { } plan || plan.PreviewVersion <= 0
                || snapshot.ActivePlanVersion != plan.PreviewVersion
                || !Enum.IsDefined(snapshot.ActiveStation) || snapshot.ActiveStation == AtcStation.Unknown
                || !Enum.IsDefined(snapshot.CurrentFlightPhase) || snapshot.CurrentFlightPhase == FlightPhase.Unknown
                || !sessions.TryGetSession(snapshot.AircraftKey, out var session) || session is null
                || session.SessionId != snapshot.SessionId
                || !ReferenceEquals(session.ActiveFlightPlan, plan)
                || session.ActiveStation != snapshot.ActiveStation
                || session.CurrentFlightPhase != snapshot.CurrentFlightPhase)
                return null;

            var control = controlSource();
            if (control is not { Connected: true })
                return null;

            string originId, destinationId;
            if (liveAirportIdentity is not null)
            {
                if (liveAirportIdentity.Get(session.SessionId, plan) is not { } pair) return null;
                originId = pair.Origin.RecordId;
                destinationId = pair.Destination.RecordId;
                if (catalog.AirportRecords.Count(r => r.Id == originId) != 1
                    || catalog.AirportRecords.Count(r => r.Id == destinationId) != 1) return null;
            }
            else if (!TryResolveAirport(plan.Plan.OriginIcao, out originId)
                || !TryResolveAirport(plan.Plan.DestinationIcao, out destinationId)) return null;
            if (originId == destinationId) return null;

            var route = RealAtcRouteResolver.Resolve(airspace, originId, destinationId, frequency);
            if (!route.IsAvailable || string.IsNullOrWhiteSpace(route.RouteId)
                || route.Segments.Count < 2)
                return null;

            int index;
            var verified = workspace?.GetVerifiedHostSegmentIndex(session.SessionId, plan);
            if (verified is int existing)
            {
                index = existing;
            }
            else
            {
                // Only the declared origin segment can be the initial position.
                // Once a handoff exists, its verified HostSegmentIndex is used;
                // mid-flight ambiguity never falls back to segment zero.
                if (session.HandoffHistory.Count != 0 || session.PendingHandoffId is not null
                    || session.PendingReadbackInstruction is not null
                    || session.ActiveReadbackPlaybackId is not null
                    || indexFromOrigin(route, session.ActiveStation) is not int initial)
                    return null;
                index = initial;
            }
            if (index < 0 || index + 1 >= route.Segments.Count)
                return null;
            var sourceSegment = route.Segments[index];
            var nextSegment = route.Segments[index + 1];
            if (string.IsNullOrWhiteSpace(sourceSegment.SegmentId)
                || Station(sourceSegment.UnitKind) != snapshot.ActiveStation)
                return null;
            if (sourceSegment.HandoffToNextSegmentId is { } nextId
                && nextId != nextSegment.SegmentId)
                return null;

            var latest = telemetrySource();
            if (latest is null || latest.CurrentAgeSeconds is < 0 or > 2.0)
                return null;
            var now = clock.GetUtcNow();
            if (now.Offset != TimeSpan.Zero
                || !BridgeRadioTelemetryParser.TryParseV2(latest.Json, now, out var parsed)
                || parsed.TransmitRadio is not RadioUnit unit
                || unit is not (RadioUnit.COM1 or RadioUnit.COM2)
                || parsed.ConnectionGeneration is not { } rawGeneration || rawGeneration <= 0
                || latest.Generation != (ulong)rawGeneration)
                return null;
            var state = unit == RadioUnit.COM1 ? parsed.Com1 : parsed.Com2;
            if (state.Available != true || state.Status != 0 || state.SpacingMode != 0)
                return null;

            return new HostHandoffRouteObservation(snapshot.SessionId, plan.PreviewVersion,
                route.RouteId, airspace.PlanVersion, frequency.PlanVersion, index, sourceSegment.SegmentId,
                snapshot.ActiveStation, snapshot.CurrentFlightPhase, unit, now,
                availability.CreateSource());
        }
        catch (Exception)
        {
            return null;
        }
    }

    private int? indexFromOrigin(RealAtcRouteResolution route, AtcStation station)
    {
        if (route.Segments.Count < 2 || Station(route.Segments[0].UnitKind) != station)
            return null;
        return 0;
    }

    private bool TryResolveAirport(string? icao, out string recordId)
    {
        recordId = string.Empty;
        if (string.IsNullOrWhiteSpace(icao))
            return false;
        if (!mapping.TryGetValue(icao.Trim(), out var mapped) || string.IsNullOrWhiteSpace(mapped))
            return false;
        var matches = catalog.AirportRecords
            .Where(record => string.Equals(record.Id, mapped.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (matches.Length != 1)
            return false;
        recordId = matches[0].Id;
        return true;
    }

    private static AtcStation Station(AtcAirspaceUnitKind kind) => kind switch
    {
        AtcAirspaceUnitKind.ClearanceDelivery => AtcStation.ClearanceDelivery,
        AtcAirspaceUnitKind.Ground => AtcStation.Ground,
        AtcAirspaceUnitKind.Tower => AtcStation.Tower,
        AtcAirspaceUnitKind.Departure => AtcStation.Departure,
        AtcAirspaceUnitKind.Approach => AtcStation.Approach,
        AtcAirspaceUnitKind.AreaControl => AtcStation.Center,
        _ => AtcStation.Unknown
    };
}
