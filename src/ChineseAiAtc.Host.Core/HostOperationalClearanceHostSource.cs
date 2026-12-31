using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Explicit, read-only Host composition for the clearance data source. Every live
/// feed is optional and fail-closed: absent, stale or ambiguous data remains
/// missing and never receives a synthetic value. The Host supplies the already
/// loaded data files and the trusted ground/facility sources; this class never
/// searches the filesystem, guesses an airport or installs an approval source.
/// </summary>
public sealed class HostOperationalClearanceHostSource
{
    private readonly HostSessionWorkspace _workspace;
    private readonly AirportCatalog _catalog;
    private readonly HostLivePlanAirportIdentity? _liveAirportIdentity;
    private readonly IReadOnlyDictionary<string, string>? _airportRecordIdsByIcao;
    private readonly AtcAirspacePlan? _airspacePlan;
    private readonly FrequencyPlan? _frequencyPlan;
    private readonly Func<HostCurrentAirportObservation?>? _currentAirport;
    private readonly Func<BridgeTelemetryObservation?>? _telemetry;
    private readonly Func<BridgeTrafficObservation?>? _traffic;
    private readonly Func<BridgeWeatherObservation?>? _weather;
    private readonly Func<BridgeMetarObservation?>? _metar;
    private readonly Func<BridgeRadioTelemetry?>? _radio;
    private readonly Func<string, HostClearanceGroundObservation?>? _ground;
    private readonly Func<string, HostDepartureClearanceObservation?>? _departureClearance;
    private readonly Func<string, HostDescentClearanceObservation?>? _descentClearance;
    private readonly HostReviewedDescentCorridorSource? _reviewedDescentCorridors;
    private readonly Func<string, LiveAirportFacilityReceiver?>? _facilityReceiver;
    private readonly Func<string, LiveAirportEvidence?>? _facilityEvidence;
    private readonly HostWeatherWorkspace _weatherWorkspace = new();
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly Func<HostClearanceSessionSnapshot, bool>? _sessionAllowed;

    public HostOperationalClearanceHostSource(
        HostSessionWorkspace workspace,
        AirportCatalog catalog,
        AtcAirspacePlan? airspacePlan,
        FrequencyPlan? frequencyPlan,
        IReadOnlyDictionary<string, string>? airportRecordIdsByIcao = null,
        Func<HostCurrentAirportObservation?>? currentAirport = null,
        Func<BridgeTelemetryObservation?>? telemetry = null,
        Func<BridgeTrafficObservation?>? traffic = null,
        Func<BridgeWeatherObservation?>? weather = null,
        Func<BridgeMetarObservation?>? metar = null,
        Func<BridgeRadioTelemetry?>? radio = null,
        Func<string, HostClearanceGroundObservation?>? ground = null,
        Func<string, LiveAirportFacilityReceiver?>? facilityReceiver = null,
        Func<string, LiveAirportEvidence?>? facilityEvidence = null,
        Func<DateTimeOffset>? utcNow = null,
        Func<HostClearanceSessionSnapshot, bool>? sessionAllowed = null,
        Func<string, HostDepartureClearanceObservation?>? departureClearance = null,
        Func<string, HostDescentClearanceObservation?>? descentClearance = null,
        HostReviewedDescentCorridorSource? reviewedDescentCorridors = null,
        HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _liveAirportIdentity = liveAirportIdentity;
        _airspacePlan = airspacePlan;
        _frequencyPlan = frequencyPlan;
        _airportRecordIdsByIcao = airportRecordIdsByIcao;
        _currentAirport = currentAirport;
        _telemetry = telemetry;
        _traffic = traffic;
        _weather = weather;
        _metar = metar;
        _radio = radio;
        _ground = ground;
        _departureClearance = departureClearance;
        if (descentClearance is not null && reviewedDescentCorridors is not null)
            throw new ArgumentException("Only one trusted descent source may be registered.");
        _descentClearance = descentClearance;
        _reviewedDescentCorridors = reviewedDescentCorridors;
        _facilityReceiver = facilityReceiver;
        _facilityEvidence = facilityEvidence;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _sessionAllowed = sessionAllowed;
    }

    /// <summary>
    /// Captures one live session by exact session id. It does not accept an
    /// aircraft key or callsign fallback, and returns null when the planned
    /// endpoints cannot be mapped unambiguously to project airport records.
    /// </summary>
    public HostOperationalClearanceInputs? CaptureBySessionId(string sessionId)
    {
        try
        {
            var session = _workspace.GetClearanceSessionSnapshotBySessionId(sessionId);
            var plan = session?.ActiveFlightPlan?.Plan;
            if (session is null || plan is null || (_sessionAllowed is not null && !_sessionAllowed(session)))
                return null;

            string originId, destinationId;
            if (_liveAirportIdentity is not null)
            {
                if (_liveAirportIdentity.Get(session.SessionId, session.ActiveFlightPlan!) is not { } pair)
                    return null;
                originId = pair.Origin.RecordId;
                destinationId = pair.Destination.RecordId;
                if (_catalog.AirportRecords.Count(r => r.Id == originId) != 1
                    || _catalog.AirportRecords.Count(r => r.Id == destinationId) != 1) return null;
            }
            else if (!TryResolveAirport(plan.OriginIcao, out originId)
                || !TryResolveAirport(plan.DestinationIcao, out destinationId)) return null;
            if (string.Equals(originId, destinationId, StringComparison.Ordinal)) return null;

            var now = _utcNow();
            if (now == default || now.Offset != TimeSpan.Zero)
                return null;

            var weatherSnapshot = _weatherWorkspace.Build(
                Invoke(_weather), Invoke(_metar), now, source: HostWeatherWorkspace.DefaultSource);
            var receiver = _facilityReceiver?.Invoke(sessionId);
            var evidence = _facilityEvidence?.Invoke(sessionId);
            var telemetry = Invoke(_telemetry);
            var descent = _descentClearance?.Invoke(sessionId);
            if (_reviewedDescentCorridors is not null && _airspacePlan is not null && _frequencyPlan is not null)
            {
                var route = RealAtcRouteResolver.Resolve(_airspacePlan, originId, destinationId, _frequencyPlan);
                descent = _reviewedDescentCorridors.Capture(session, telemetry, route, now);
            }
            return new HostOperationalClearanceInputs
            {
                Session = session,
                CurrentAirport = Invoke(_currentAirport),
                OriginAirportRecordId = originId,
                DestinationAirportRecordId = destinationId,
                AirspacePlan = _airspacePlan,
                FrequencyPlan = _frequencyPlan,
                Ground = _ground?.Invoke(sessionId),
                DepartureClearance = _departureClearance?.Invoke(sessionId),
                DescentClearance = descent,
                Weather = weatherSnapshot,
                Telemetry = telemetry,
                Traffic = Invoke(_traffic),
                FacilityReceiver = receiver,
                FacilityEvidence = evidence,
                Radio = Invoke(_radio)
            };
        }
        catch (Exception)
        {
            return null;
        }
    }

    internal bool BelongsTo(HostSessionWorkspace workspace) => ReferenceEquals(_workspace, workspace);

    private bool TryResolveAirport(string? icao, out string recordId)
    {
        recordId = string.Empty;
        if (string.IsNullOrWhiteSpace(icao))
            return false;

        if (_airportRecordIdsByIcao is not null
            && _airportRecordIdsByIcao.TryGetValue(icao.Trim(), out var mappedId))
        {
            var mappedMatches = _catalog.AirportRecords
                .Where(record => string.Equals(record.Id, mappedId?.Trim(),
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (mappedMatches.Length != 1)
                return false;
            recordId = mappedMatches[0].Id;
            return true;
        }

        var matches = _catalog.AirportRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.Id)
                && !string.IsNullOrWhiteSpace(record.SimulatorAirportIdent)
                && string.Equals(record.SimulatorAirportIdent.Trim(), icao.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (matches.Length != 1)
            return false;

        recordId = matches[0].Id;
        return true;
    }

    private static T? Invoke<T>(Func<T?>? read) where T : class
    {
        if (read is null)
            return null;
        try
        {
            return read();
        }
        catch (Exception)
        {
            return null;
        }
    }
}
