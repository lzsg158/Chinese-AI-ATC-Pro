using System.Diagnostics;
using System.Runtime.CompilerServices;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Snapshot of the one live session a clearance candidate/evidence may use.</summary>
public sealed record HostClearanceSessionSnapshot(
    string AircraftKey,
    string SessionId,
    string Callsign,
    AtcStation ActiveStation,
    FlightPhase CurrentFlightPhase,
    long? ActivePlanVersion,
    ActiveFlightPlan? ActiveFlightPlan);

/// <summary>
/// Trusted, host-supplied ground/stand observation for one session and one airport.
/// The source must be the explicitly trusted source named in the policy; values are
/// observations, never inferred from the pilot or AI.
/// </summary>
public sealed record HostClearanceGroundObservation
{
    public string Source { get; init; } = string.Empty;
    public string SessionId { get; init; } = string.Empty;
    public string AirportRecordId { get; init; } = string.Empty;
    public string AirportIcao { get; init; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; init; }
    public string? Runway { get; init; }
    public string? Stand { get; init; }
    public string? TaxiRoute { get; init; }
    public string? HoldShortPoint { get; init; }
    public string? GroundRouteId { get; init; }
    public GroundAreaSafetyStatus StandAreaStatus { get; init; }
    public GroundRouteValidationStatus GroundRouteStatus { get; init; }
    public RunwayCrossingAuthorizationStatus RunwayCrossingStatus { get; init; }
}

/// <summary>
/// Explicit trust and limits for the production clearance data source. Defaults
/// trust nothing, so a partially composed host cannot accidentally use bridge data.
/// </summary>
public sealed record HostDepartureClearanceObservation(
    string Source, string SessionId, string AirportRecordId, DateTimeOffset ObservedAtUtc,
    DepartureClearanceValues Values);

/// <summary>Independent controller source must verify the descent corridor, including
/// terrain and applicable procedure constraints. The production source independently
/// evaluates native traffic through the proposed altitude band; OFP TOD alone is insufficient.</summary>
public sealed record HostDescentClearanceObservation(string Source, string SessionId,
    Guid ProcessInstance, ulong Generation, ulong FlightSequence, DateTimeOffset ObservedAtUtc,
    DescentClearanceValues Values, int MinimumSafeAltitudeFeet)
{
    public string? EvidenceDetail { get; init; }
}

public sealed record HostOperationalClearancePolicy
{
    public bool TrustDescentClearanceSource { get; init; }
    public string? TrustedDescentClearanceSource { get; init; }
    public TrafficSeparationPolicy? DescentTrafficSeparation { get; init; }
    public bool TrustDepartureClearanceSource { get; init; }
    public string? TrustedDepartureClearanceSource { get; init; }
    public bool TrustGroundSource { get; init; }
    public string? TrustedGroundSource { get; init; }
    public bool TrustRadioObservation { get; init; }
    public bool TrustWeatherObservation { get; init; }
    public bool TrustRunwayObservation { get; init; }
    public bool TrustTrafficProjection { get; init; }

    public TimeSpan MaximumInputAge { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan MaximumWeatherAge { get; init; } = TimeSpan.FromMinutes(90);
    public TimeSpan MaximumRadioAge { get; init; } = TimeSpan.FromSeconds(2);

    public double? MinimumVisibilityMeters { get; init; }
    public double? MaximumWindSpeedKnots { get; init; }
    public double? MaximumGustKnots { get; init; }
    public RunwayOccupancyPolicy? RunwayOccupancy { get; init; }
    public TrafficSeparationPolicy? TrafficSeparation { get; init; }

    public bool IsValid
    {
        get
        {
            if (!PositiveAge(MaximumInputAge, TimeSpan.FromMinutes(1))
                || !PositiveAge(MaximumWeatherAge, TimeSpan.FromHours(6))
                || !PositiveAge(MaximumRadioAge, TimeSpan.FromMinutes(1)))
                return false;

            if (!PositiveOrNull(MinimumVisibilityMeters, 100_000)
                || !PositiveOrNull(MaximumWindSpeedKnots, 300)
                || !PositiveOrNull(MaximumGustKnots, 300))
                return false;

            if (DescentTrafficSeparation is { IsValid: false }) return false;

            if (TrustDescentClearanceSource
                && (string.IsNullOrWhiteSpace(TrustedDescentClearanceSource)
                    || TrustedDescentClearanceSource.Length > 128
                    || DescentTrafficSeparation is not { IsValid: true }))
                return false;

            if (TrustDepartureClearanceSource
                && (string.IsNullOrWhiteSpace(TrustedDepartureClearanceSource)
                    || TrustedDepartureClearanceSource.Length > 128))
                return false;

            if (TrustGroundSource
                && (string.IsNullOrWhiteSpace(TrustedGroundSource)
                    || TrustedGroundSource.Length > 128))
                return false;

            if (TrustWeatherObservation
                && (MinimumVisibilityMeters is null || MaximumWindSpeedKnots is null))
                return false;

            if (RunwayOccupancy is not null && !RunwayOccupancy.IsValid)
                return false;
            if (TrafficSeparation is not null && !TrafficSeparation.IsValid)
                return false;
            if (TrustRunwayObservation && RunwayOccupancy is null)
                return false;
            if (TrustTrafficProjection && TrafficSeparation is null)
                return false;
            return true;
        }
    }

    private static bool PositiveAge(TimeSpan value, TimeSpan maximum) =>
        value > TimeSpan.Zero && value <= maximum;

    private static bool PositiveOrNull(double? value, double maximum) =>
        value is null || (value.Value >= 0 && double.IsFinite(value.Value) && value.Value <= maximum);
}

/// <summary>
/// All data captured for one clearance attempt. The callback is expected to be a
/// fast, same-thread snapshot read; it must not perform network or blocking work.
/// </summary>
public sealed record HostOperationalClearanceInputs
{
    public HostClearanceSessionSnapshot? Session { get; init; }
    public HostCurrentAirportObservation? CurrentAirport { get; init; }
    public string? OriginAirportRecordId { get; init; }
    public string? DestinationAirportRecordId { get; init; }
    public AtcAirspacePlan? AirspacePlan { get; init; }
    public FrequencyPlan? FrequencyPlan { get; init; }
    public HostClearanceGroundObservation? Ground { get; init; }
    public HostDepartureClearanceObservation? DepartureClearance { get; init; }
    public HostDescentClearanceObservation? DescentClearance { get; init; }
    public HostWeatherSnapshot? Weather { get; init; }
    public BridgeTelemetryObservation? Telemetry { get; init; }
    public BridgeTrafficObservation? Traffic { get; init; }
    public LiveAirportFacilityReceiver? FacilityReceiver { get; init; }
    public LiveAirportEvidence? FacilityEvidence { get; init; }
    public BridgeRadioTelemetry? Radio { get; init; }
}

/// <summary>
/// Production, fail-closed data source. It implements both the instruction source
/// and the evidence provider so a runtime uses one consistent capture path. It never
/// creates a controller approval or publishes/phrases a clearance by itself.
/// </summary>
public sealed class HostOperationalClearanceDataSource
    : IHostClearanceInstructionSource, IOperationalClearanceEvidenceProvider
{
    private readonly Func<string, HostOperationalClearanceInputs?> _inputsBySessionId;
    private readonly HostOperationalClearancePolicy _policy;
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly ConditionalWeakTable<OperationalClearanceProposal, HostClearanceInstructionCandidate> _boundCandidates = new();

    internal void BindCandidate(OperationalClearanceProposal proposal, HostClearanceInstructionCandidate candidate) =>
        _boundCandidates.Add(proposal, candidate);


    public HostOperationalClearanceDataSource(
        Func<string, HostOperationalClearanceInputs?> inputsBySessionId,
        HostOperationalClearancePolicy? policy = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        _inputsBySessionId = inputsBySessionId ?? throw new ArgumentNullException(nameof(inputsBySessionId));
        _policy = policy ?? new HostOperationalClearancePolicy();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public HostClearanceInstructionCandidate? GetCandidate(HostClearanceInstructionContext context)
    {
        if (context is null
            || !TryCapture(context, context.Intent, out var state))
            return null;
        return state.Candidate;
    }

    public Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (proposal is null || context is null)
                return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(null);

            var instructionContext = new HostClearanceInstructionContext(
                string.Empty, context.SessionId, context.Callsign, context.ActiveStation,
                context.CurrentFlightPhase, null, proposal.Intent);
            // The provider has no aircraft key; capture still binds every provided
            // identity field to the registered session snapshot and never trusts
            // this empty key as a session match.
            if (!TryCapture(instructionContext, proposal.Intent, out var state, allowMissingAircraftKey: true))
                return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(null);
            if (_boundCandidates.TryGetValue(proposal, out var bound)
                && (bound.Context.ActivePlanVersion != state.Candidate.Context.ActivePlanVersion
                    || bound.Context.AircraftKey != state.Candidate.Context.AircraftKey
                    || bound.AirportId != state.Candidate.AirportId
                    || bound.CurrentSegmentIndex != state.Candidate.CurrentSegmentIndex
                    || bound.Fields != state.Candidate.Fields))
                return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(null);
            return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(state.Evidence);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(null);
        }
    }

    private sealed record CapturedState(
        HostClearanceInstructionCandidate Candidate,
        OperationalClearanceEvidenceSnapshot Evidence);

    private bool TryCapture(
        HostClearanceInstructionContext context,
        AtcIntent intent,
        out CapturedState state,
        bool allowMissingAircraftKey = false)
    {
        state = null!;
        try
        {
            return TryCaptureCore(context, intent, allowMissingAircraftKey, out state);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private bool TryCaptureCore(
        HostClearanceInstructionContext context,
        AtcIntent intent,
        bool allowMissingAircraftKey,
        out CapturedState state)
    {
        state = null!;
        if (!_policy.IsValid
            || !IsSupportedIntent(intent)
            || !IsStationAllowed(intent, context.Station)
            || !IsFlightPhaseAllowed(intent, context.Phase)
            || context.SessionId.Length != 32
            || !Guid.TryParseExact(context.SessionId, "N", out _))
            return false;

        if (!allowMissingAircraftKey
            && (string.IsNullOrWhiteSpace(context.AircraftKey)
                || !string.Equals(context.AircraftKey, context.AircraftKey.Trim(), StringComparison.Ordinal)))
            return false;

        var now = _utcNow();
        if (now == default || now.Offset != TimeSpan.Zero)
            return false;

        HostOperationalClearanceInputs? inputs;
        try
        {
            inputs = _inputsBySessionId(context.SessionId);
        }
        catch (Exception)
        {
            return false;
        }

        if (inputs is null || !TryCaptureSession(context, inputs.Session, out var session, out var plan))
            return false;

        if (allowMissingAircraftKey)
            context = context with { AircraftKey = session!.AircraftKey, ActivePlanVersion = session.ActivePlanVersion };

        if (intent == AtcIntent.ControllerDescent)
            return TryCaptureDescent(context, inputs, session!, plan!, now, out state);

        if (!TryCaptureRoute(context, intent, inputs, plan!, out var resolution, out var segmentIndex,
                out var airportId))
            return false;

        if (intent == AtcIntent.RequestDepartureClearance)
            return TryCaptureDeparture(context, inputs, session!, plan!, resolution!, segmentIndex, airportId, now, out state);

        if (!TryCaptureGround(context, intent, inputs, session!, airportId, now, out var ground)
            || ground is null)
            return false;

        if (!TryCaptureRadio(context, intent, inputs, session!, airportId, inputs.CurrentAirport!, now,
                out var expectedFrequency, out var radioObservedAt))
            return false;

        RunwayOccupancyStatus runwayOccupancy = RunwayOccupancyStatus.Unknown;
        WeatherOperationalStatus weatherStatus = WeatherOperationalStatus.Unknown;
        TrafficSeparationStatus trafficStatus = TrafficSeparationStatus.Unknown;
        string weatherSource = "unavailable";
        DateTimeOffset? weatherObservedAt = null;
        string? weatherDetail = null;
        string trafficDetail = "Traffic projection not requested for this intent.";
        string runwayDetail = "Runway occupancy not requested for this intent.";

        int? windDirection = null;
        int? windSpeed = null;
        if (intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding)
        {
            if (!TryCaptureWeather(inputs, inputs.CurrentAirport!, now, out var wind,
                    out weatherStatus, out weatherSource, out weatherObservedAt, out weatherDetail))
                return false;
            windDirection = wind.WindDirectionDegrees;
            windSpeed = wind.WindSpeedKnots;

            if (!TryCaptureRunway(context, intent, inputs, ground, airportId, now, out runwayOccupancy,
                    out runwayDetail))
                return false;

            if (!TryCaptureTraffic(inputs, now, out trafficStatus, out trafficDetail))
                return false;
        }

        var groundRouteId = ground.GroundRouteId;
        var runway = ground.Runway;
        var evidence = new OperationalClearanceEvidenceSnapshot
        {
            SessionId = session!.SessionId,
            Callsign = session.Callsign,
            AirportId = airportId,
            ObservedAtUtc = now,
            ActiveStation = session.ActiveStation,
            CurrentFlightPhase = session.CurrentFlightPhase,
            ActiveRadioVerified = true,
            Runway = runway,
            GroundRouteId = groundRouteId,
            StandAreaStatus = ground.StandAreaStatus,
            GroundRouteStatus = ground.GroundRouteStatus,
            RunwayCrossingStatus = ground.RunwayCrossingStatus,
            RunwayOccupancy = runwayOccupancy,
            WeatherStatus = weatherStatus,
            TrafficStatus = trafficStatus,
            Provenance = BuildProvenance(
                ground, now, expectedFrequency, radioObservedAt, weatherSource, weatherObservedAt,
                weatherDetail, runwayDetail, trafficDetail, intent)
        };

        var fields = new AtcPhraseologyClearanceContext
        {
            Scenario = ScenarioFor(intent),
            Stand = intent == AtcIntent.RequestPushback ? ground.Stand : null,
            GroundRouteId = intent is AtcIntent.RequestPushback or AtcIntent.RequestTaxi
                ? groundRouteId : null,
            TaxiRoute = intent == AtcIntent.RequestTaxi ? ground.TaxiRoute : null,
            HoldShortPoint = intent == AtcIntent.RequestTaxi ? ground.HoldShortPoint : null,
            Runway = runway,
            WindDirectionDegrees = windDirection,
            WindSpeedKnots = windSpeed
        };

        var candidate = new HostClearanceInstructionCandidate(
            context, airportId, fields, resolution, segmentIndex);
        state = new CapturedState(candidate, evidence);
        return true;
    }

    private bool TryCaptureDescent(HostClearanceInstructionContext context,
        HostOperationalClearanceInputs inputs, HostClearanceSessionSnapshot session,
        ActiveFlightPlan plan, DateTimeOffset now, out CapturedState state)
    {
        state = null!;
        var observation = inputs.DescentClearance;
        var telemetry = inputs.Telemetry;
        var radio = inputs.Radio;
        if (!_policy.TrustDescentClearanceSource || !_policy.TrustRadioObservation
            || observation is null || observation.Source != _policy.TrustedDescentClearanceSource
            || observation.SessionId != session.SessionId
            || !IsFresh(observation.ObservedAtUtc, now, _policy.MaximumInputAge)
            || observation.Values is not { IsValid: true } values
            || values.PlanVersion != plan.PreviewVersion || !plan.RouteSyntaxValid
            || telemetry is null || telemetry.ProcessInstance == Guid.Empty
            || telemetry.ProcessInstance != observation.ProcessInstance || telemetry.Generation != observation.Generation
            || !(telemetry.CurrentAgeSeconds >= 0 && telemetry.CurrentAgeSeconds <= _policy.MaximumInputAge.TotalSeconds)
            || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var flight)
            || flight != observation.FlightSequence
            || !BridgeTelemetryIdentity.TryReadCallsign(telemetry.Json, out var liveCallsign)
            || !BridgeTelemetryIdentity.CallsignsMatch(liveCallsign, session.Callsign)
            || !BridgeTelemetrySnapshotParser.TryParse(telemetry.Json, session.Callsign, now, out var ownship, out _)
            || ownship.IsOnGround
            || !FlightTodAdvisoryService.IsAtDescentWindow(plan, ownship, session.CurrentFlightPhase)
            || inputs.AirspacePlan is null || inputs.FrequencyPlan is null
            || string.IsNullOrWhiteSpace(inputs.OriginAirportRecordId)
            || string.IsNullOrWhiteSpace(inputs.DestinationAirportRecordId)
            || radio is null || !radio.HasRadioData || radio.Issues.Count != 0
            || radio.TransmitRadio is not (RadioUnit.COM1 or RadioUnit.COM2)
            || !IsFresh(radio.ObservedAt, now, _policy.MaximumRadioAge))
            return false;

        var resolution = RealAtcRouteResolver.Resolve(inputs.AirspacePlan,
            inputs.OriginAirportRecordId, inputs.DestinationAirportRecordId, inputs.FrequencyPlan);
        if (!resolution.IsAvailable
            || !values.MatchesRoute(resolution, values.SegmentIndex)) return false;
        var segment = resolution.Segments[values.SegmentIndex];
        var active = radio.TransmitRadio == RadioUnit.COM1 ? radio.Com1 : radio.Com2;
        if (!active.IsAvailable || active.ActiveFrequencyMHz != segment.FrequencyMHz
            || !IsFresh(active.ObservedAt, now, _policy.MaximumRadioAge)) return false;

        var safety = new DescentSafetyEvidence(values, ownship.AltitudeFeet, observation.MinimumSafeAltitudeFeet);
        if (!safety.IsValid || _policy.DescentTrafficSeparation is not { } trafficPolicy
            || inputs.Traffic is not { } liveTraffic) return false;
        var traffic = new TrafficSeparationEvaluator().EvaluateDescentEnvelope(
            telemetry, liveTraffic, trafficPolicy, values.TargetAltitudeFeet);
        var trafficStatus = traffic.Status switch
        {
            TrafficProjectionStatus.NoConflictWithinProjection when traffic.Conflicts.Count == 0 &&
                traffic.Reason == TrafficSeparationEvaluationReason.NoConflictWithinConfiguredModel
                => TrafficSeparationStatus.Satisfied,
            TrafficProjectionStatus.ConflictPredicted when traffic.Conflicts.Count > 0
                => TrafficSeparationStatus.Conflict,
            _ => TrafficSeparationStatus.Unknown
        };
        if (trafficStatus == TrafficSeparationStatus.Unknown) return false;
        // The original traffic sample receipt time is carried into the audit;
        // rereading a cached snapshot cannot make it look fresh.
        var trafficAge = liveTraffic.CurrentAgeSeconds;
        if (!double.IsFinite(trafficAge) || trafficAge < 0 || trafficAge > _policy.MaximumInputAge.TotalSeconds)
            return false;
        var trafficObservedAt = now - TimeSpan.FromSeconds(trafficAge);
        var airportId = resolution.DestinationAirportId;
        var fields = new AtcPhraseologyClearanceContext
        {
            Scenario = AtcPhraseologyScenario.CenterInstruction,
            AssignedAltitudeFeet = values.TargetAltitudeFeet,
            AltitudeInstruction = AtcPhraseologyAltitudeInstruction.Descend
        };
        var evidence = new OperationalClearanceEvidenceSnapshot
        {
            SessionId = session.SessionId, Callsign = session.Callsign,
            AirportId = airportId, ObservedAtUtc = now,
            ActiveStation = session.ActiveStation, CurrentFlightPhase = session.CurrentFlightPhase,
            ActiveRadioVerified = true, DescentSafety = safety, TrafficStatus = trafficStatus,
            Provenance = new Dictionary<OperationalEvidenceField, OperationalEvidenceProvenance>
            {
                [OperationalEvidenceField.ActiveRadio] = new("BridgeRadioTelemetry", active.ObservedAt,
                    OperationalEvidenceTrust.Trusted, $"activeFrequencyMHz={segment.FrequencyMHz:0.###}"),
                [OperationalEvidenceField.DescentClearance] = new(observation.Source, observation.ObservedAtUtc,
                    OperationalEvidenceTrust.Trusted, observation.EvidenceDetail),
                [OperationalEvidenceField.TrafficStatus] = new("TrafficSeparationEvaluator.DescentEnvelope",
                    trafficObservedAt, OperationalEvidenceTrust.Trusted,
                    $"native traffic; pairs={traffic.ComparedPairCount}; conflicts={traffic.Conflicts.Count}")
            }
        };
        state = new CapturedState(new HostClearanceInstructionCandidate(context, airportId, fields,
            resolution, values.SegmentIndex), evidence);
        return true;
    }

    private bool TryCaptureDeparture(
        HostClearanceInstructionContext context, HostOperationalClearanceInputs inputs,
        HostClearanceSessionSnapshot session, ActiveFlightPlan plan,
        RealAtcRouteResolution resolution, int segmentIndex, string airportId,
        DateTimeOffset now, out CapturedState state)
    {
        state = null!;
        // An accepted plan is not an independent clearance. Only an explicitly
        // trusted controller data source may supply initial altitude and squawk.
        var observation = inputs.DepartureClearance;
        if (!_policy.TrustDepartureClearanceSource || observation is null
            || !string.Equals(observation.Source, _policy.TrustedDepartureClearanceSource, StringComparison.Ordinal)
            || observation.SessionId != session.SessionId || observation.AirportRecordId != airportId
            || !IsFresh(observation.ObservedAtUtc, now, _policy.MaximumInputAge)
            || observation.Values is not { IsValid: true } values
            || values.PlanVersion != plan.PreviewVersion || !plan.RouteSyntaxValid
            || values.Destination != plan.Plan.DestinationIcao
            || values.Route != string.Join(" ", plan.Plan.RouteTokens)
            || !TryCaptureRadio(context, context.Intent, inputs, session, airportId,
                inputs.CurrentAirport!, now, out var frequency, out var radioObservedAt))
            return false;

        var fields = new AtcPhraseologyClearanceContext
        {
            Scenario = AtcPhraseologyScenario.ClearanceInstruction,
            Destination = values.Destination, RouteOrDepartureProcedure = values.Route,
            InitialAltitudeFeet = values.InitialAltitudeFeet, Squawk = values.Squawk
        };
        var evidence = new OperationalClearanceEvidenceSnapshot
        {
            SessionId = session.SessionId, Callsign = session.Callsign, AirportId = airportId,
            ObservedAtUtc = now, ActiveStation = session.ActiveStation,
            CurrentFlightPhase = session.CurrentFlightPhase, ActiveRadioVerified = true,
            DepartureClearance = values,
            Provenance = new Dictionary<OperationalEvidenceField, OperationalEvidenceProvenance>
            {
                [OperationalEvidenceField.ActiveRadio] = new("BridgeRadioTelemetry", radioObservedAt,
                    OperationalEvidenceTrust.Trusted, $"activeFrequencyMHz={frequency:0.###}"),
                [OperationalEvidenceField.DepartureClearance] = new(observation.Source, observation.ObservedAtUtc,
                    OperationalEvidenceTrust.Trusted)
            }
        };
        state = new CapturedState(new HostClearanceInstructionCandidate(context, airportId, fields,
            resolution, segmentIndex), evidence);
        return true;
    }

    private static bool TryCaptureSession(
        HostClearanceInstructionContext context,
        HostClearanceSessionSnapshot? session,
        out HostClearanceSessionSnapshot? captured,
        out ActiveFlightPlan? plan)
    {
        captured = null;
        plan = null;
        if (session is null
            || !string.Equals(session.SessionId, context.SessionId, StringComparison.Ordinal)
            || !string.Equals(session.Callsign, context.Callsign, StringComparison.OrdinalIgnoreCase)
            || session.ActiveStation != context.Station
            || session.CurrentFlightPhase != context.Phase
            || string.IsNullOrWhiteSpace(session.AircraftKey)
            || string.IsNullOrWhiteSpace(session.Callsign))
            return false;

        if (!string.IsNullOrWhiteSpace(context.AircraftKey)
            && !string.Equals(session.AircraftKey, context.AircraftKey, StringComparison.Ordinal))
            return false;

        plan = session.ActiveFlightPlan;
        if (plan is null
            || plan.PreviewVersion <= 0
            || plan.ConfirmedAtUtc == default
            || !plan.Plan.IsAccepted
            || session.ActivePlanVersion != plan.PreviewVersion
            || (context.ActivePlanVersion is { } contextVersion
                && contextVersion != plan.PreviewVersion))
            return false;

        if (string.IsNullOrWhiteSpace(plan.Plan.Callsign)
            || !string.Equals(plan.Plan.Callsign, session.Callsign, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(plan.Plan.OriginIcao)
            || string.IsNullOrWhiteSpace(plan.Plan.DestinationIcao))
            return false;

        captured = session;
        return true;
    }

    private static bool TryCaptureRoute(
        HostClearanceInstructionContext context,
        AtcIntent intent,
        HostOperationalClearanceInputs inputs,
        ActiveFlightPlan plan,
        out RealAtcRouteResolution? resolution,
        out int segmentIndex,
        out string airportId)
    {
        resolution = null;
        segmentIndex = -1;
        airportId = string.Empty;

        var current = inputs.CurrentAirport;
        if (current is null
            || current.State != HostCurrentAirportState.Identified
            || string.IsNullOrWhiteSpace(current.AirportRecordId)
            || string.IsNullOrWhiteSpace(current.MatchedIcao))
            return false;

        var originId = inputs.OriginAirportRecordId?.Trim();
        var destinationId = inputs.DestinationAirportRecordId?.Trim();
        if (string.IsNullOrWhiteSpace(originId)
            || string.IsNullOrWhiteSpace(destinationId)
            || string.Equals(originId, destinationId, StringComparison.Ordinal)
            || inputs.AirspacePlan is null
            || inputs.FrequencyPlan is null)
            return false;

        var departure = intent is AtcIntent.RequestDepartureClearance or AtcIntent.RequestPushback
            or AtcIntent.RequestTaxi or AtcIntent.RequestTakeoff;
        var endpointId = departure ? originId : destinationId;
        var endpointIcao = departure ? plan.Plan.OriginIcao : plan.Plan.DestinationIcao;
        if (!string.Equals(current.AirportRecordId, endpointId, StringComparison.Ordinal)
            || !string.Equals(current.MatchedIcao, endpointIcao, StringComparison.OrdinalIgnoreCase))
            return false;

        var resolved = RealAtcRouteResolver.Resolve(
            inputs.AirspacePlan, originId, destinationId, inputs.FrequencyPlan);
        if (!resolved.IsAvailable
            || !string.Equals(resolved.OriginAirportId, originId, StringComparison.Ordinal)
            || !string.Equals(resolved.DestinationAirportId, destinationId, StringComparison.Ordinal)
            || resolved.Segments.Count == 0)
            return false;

        var kind = intent switch
        {
            AtcIntent.RequestDepartureClearance => AtcAirspaceUnitKind.ClearanceDelivery,
            AtcIntent.RequestPushback or AtcIntent.RequestTaxi => AtcAirspaceUnitKind.Ground,
            AtcIntent.RequestTakeoff or AtcIntent.RequestLanding => AtcAirspaceUnitKind.Tower,
            _ => AtcAirspaceUnitKind.Administration
        };

        if (context.Station == AtcStation.ClearanceDelivery && kind != AtcAirspaceUnitKind.ClearanceDelivery)
            return false;
        if (context.Station == AtcStation.Tower && kind != AtcAirspaceUnitKind.Tower)
            return false;
        if (context.Station == AtcStation.Ground && kind != AtcAirspaceUnitKind.Ground)
            return false;
        if (context.Station == AtcStation.Apron)
            return false;

        var matching = Enumerable.Range(0, resolved.Segments.Count)
            .Where(index => resolved.Segments[index].UnitKind == kind)
            .ToArray();
        if (matching.Length == 0)
            return false;
        var expected = intent == AtcIntent.RequestLanding ? matching[^1] : matching[0];

        resolution = resolved;
        segmentIndex = expected;
        airportId = current.AirportRecordId;
        return true;
    }

    private bool TryCaptureGround(
        HostClearanceInstructionContext context,
        AtcIntent intent,
        HostOperationalClearanceInputs inputs,
        HostClearanceSessionSnapshot session,
        string airportId,
        DateTimeOffset now,
        out HostClearanceGroundObservation? ground)
    {
        ground = null;
        var candidate = inputs.Ground;
        var current = inputs.CurrentAirport;
        if (!_policy.TrustGroundSource
            || string.IsNullOrWhiteSpace(_policy.TrustedGroundSource)
            || candidate is null
            || current is null
            || !string.Equals(candidate.Source, _policy.TrustedGroundSource, StringComparison.Ordinal)
            || !string.Equals(candidate.SessionId, session.SessionId, StringComparison.Ordinal)
            || !string.Equals(candidate.AirportRecordId, airportId, StringComparison.Ordinal)
            || !string.Equals(candidate.AirportIcao, current.MatchedIcao, StringComparison.OrdinalIgnoreCase)
            || !IsFresh(candidate.ObservedAtUtc, now, _policy.MaximumInputAge))
            return false;

        if (intent == AtcIntent.RequestPushback)
        {
            if (string.IsNullOrWhiteSpace(candidate.Stand)
                || string.IsNullOrWhiteSpace(candidate.GroundRouteId)
                || candidate.StandAreaStatus == GroundAreaSafetyStatus.Unknown
                || candidate.GroundRouteStatus == GroundRouteValidationStatus.Unknown)
                return false;
        }
        else if (intent == AtcIntent.RequestTaxi)
        {
            if (string.IsNullOrWhiteSpace(candidate.GroundRouteId)
                || string.IsNullOrWhiteSpace(candidate.TaxiRoute)
                || string.IsNullOrWhiteSpace(candidate.HoldShortPoint)
                || string.IsNullOrWhiteSpace(candidate.Runway)
                || candidate.GroundRouteStatus == GroundRouteValidationStatus.Unknown
                || candidate.RunwayCrossingStatus == RunwayCrossingAuthorizationStatus.Unknown)
                return false;
        }
        else if (intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding)
        {
            if (string.IsNullOrWhiteSpace(candidate.Runway))
                return false;
        }

        ground = candidate;
        return true;
    }

    private bool TryCaptureRadio(
        HostClearanceInstructionContext context,
        AtcIntent intent,
        HostOperationalClearanceInputs inputs,
        HostClearanceSessionSnapshot session,
        string airportId,
        HostCurrentAirportObservation current,
        DateTimeOffset now,
        out decimal expectedFrequency,
        out DateTimeOffset observedAt)
    {
        expectedFrequency = 0m;
        observedAt = default;
        if (!_policy.TrustRadioObservation)
            return false;

        var telemetry = inputs.Telemetry;
        var radio = inputs.Radio;
        if (telemetry is null
            || radio is null
            || string.IsNullOrWhiteSpace(telemetry.Json))
            return false;

        var telemetryAge = telemetry.CurrentAgeSeconds;
        if (!double.IsFinite(telemetryAge) || telemetryAge < 0
            || telemetryAge > _policy.MaximumInputAge.TotalSeconds)
            return false;

        if (radio.Issues.Count != 0
            || !radio.HasRadioData
            || radio.TransmitRadio is not (RadioUnit.COM1 or RadioUnit.COM2)
            || !IsFresh(radio.ObservedAt, now, _policy.MaximumRadioAge))
            return false;

        var station = context.Station switch
        {
            AtcStation.ClearanceDelivery => "放行",
            AtcStation.Ground => "地面",
            AtcStation.Apron => "机坪",
            AtcStation.Tower => "塔台",
            _ => string.Empty
        };
        if (station.Length == 0)
            return false;

        var frequencies = current.Positions
            .Where(position => string.Equals(position.Station, station, StringComparison.Ordinal)
                && position.Enabled
                && position.FrequencyEnabled
                && position.FrequencyMHz > 0m)
            .Select(position => position.FrequencyMHz)
            .Distinct()
            .ToArray();
        if (frequencies.Length != 1)
            return false;
        expectedFrequency = frequencies[0];

        var state = radio.TransmitRadio == RadioUnit.COM1 ? radio.Com1 : radio.Com2;
        if (!state.IsAvailable
            || state.ActiveFrequencyMHz is not { } active
            || active != expectedFrequency
            || !IsFresh(state.ObservedAt, now, _policy.MaximumRadioAge))
            return false;

        // Radio and ground observations are bound to the same live session. The
        // airport list above is the current verified airport, so a stale session
        // airport cannot inherit another airport's frequency.
        if (!string.Equals(session.SessionId, inputs.Session?.SessionId, StringComparison.Ordinal))
            return false;

        observedAt = state.ObservedAt;
        return true;
    }

    private bool TryCaptureWeather(
        HostOperationalClearanceInputs inputs,
        HostCurrentAirportObservation current,
        DateTimeOffset now,
        out (int? WindDirectionDegrees, int? WindSpeedKnots) wind,
        out WeatherOperationalStatus status,
        out string source,
        out DateTimeOffset? observedAt,
        out string? detail)
    {
        wind = default;
        status = WeatherOperationalStatus.Unknown;
        source = "unavailable";
        observedAt = null;
        detail = null;

        if (!_policy.TrustWeatherObservation
            || inputs.Weather is null
            || _policy.MinimumVisibilityMeters is not { } minimumVisibility
            || _policy.MaximumWindSpeedKnots is not { } maximumWind
            || inputs.Weather.AirportObservation is not { } observation
            || observation.Kind != WeatherObservationKind.AirportObservation
            || observation.Status != WeatherObservationStatus.Available
            || string.IsNullOrWhiteSpace(observation.Source)
            || observation.Source.Length > 128
            || string.IsNullOrWhiteSpace(current.MatchedIcao)
            || !string.Equals(observation.AirportId, current.MatchedIcao, StringComparison.OrdinalIgnoreCase)
            || observation.ObservedAt == default
            || observation.ObservedAt.Offset != TimeSpan.Zero
            || now < observation.ObservedAt
            || now - observation.ObservedAt > _policy.MaximumWeatherAge)
            return false;

        if (observation.VisibilityMeters is not { } visibility
            || observation.WindSpeedKnots is not { } windSpeed
            || observation.WindDirectionDegreesTrue is not { } windDirection
            || !double.IsFinite(visibility) || visibility < 0
            || !double.IsFinite(windSpeed) || windSpeed < 0 || windSpeed > 200
            || windDirection is < 0 or > 360
            || (_policy.MaximumGustKnots is not null
                && (observation.GustKnots is not { } gust
                    || !double.IsFinite(gust) || gust < 0 || gust > 300)))
            return false;

        wind = (windDirection, (int)Math.Round(windSpeed, MidpointRounding.AwayFromZero));
        status = visibility < minimumVisibility
            || windSpeed > maximumWind
            || (_policy.MaximumGustKnots is { } maximumGust
                && observation.GustKnots is { } observedGust
                && observedGust > maximumGust)
            ? WeatherOperationalStatus.OutsideLimits
            : WeatherOperationalStatus.WithinLimits;
        source = observation.Source;
        observedAt = observation.ObservedAt;
        detail = $"observationObservedAtUtc={observation.ObservedAt:O}; "
            + $"visibilityMeters={visibility:0.##}; windSpeedKnots={windSpeed:0.##}; "
            + $"gustKnots={observation.GustKnots?.ToString("0.##") ?? "missing"}";
        return true;
    }

    private bool TryCaptureRunway(
        HostClearanceInstructionContext context,
        AtcIntent intent,
        HostOperationalClearanceInputs inputs,
        HostClearanceGroundObservation ground,
        string airportId,
        DateTimeOffset now,
        out RunwayOccupancyStatus status,
        out string detail)
    {
        status = RunwayOccupancyStatus.Unknown;
        detail = "Runway occupancy unevaluated.";
        if (!_policy.TrustRunwayObservation
            || _policy.RunwayOccupancy is not { } policy
            || string.IsNullOrWhiteSpace(ground.Runway)
            || inputs.FacilityReceiver is null
            || inputs.FacilityEvidence is null
            || inputs.Telemetry is null
            || inputs.Traffic is null)
            return false;

        var assessment = new RunwayOccupancyEvaluator().Evaluate(
            inputs.FacilityReceiver, inputs.FacilityEvidence, inputs.Telemetry, inputs.Traffic,
            ground.Runway, policy);
        if (assessment.Status == RunwayObservationStatus.Unknown
            || !string.Equals(assessment.AirportRecordId, airportId, StringComparison.Ordinal))
            return false;

        status = assessment.Status switch
        {
            RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet
                when assessment.Reason == RunwayOccupancyEvaluationReason.NoSurfaceOrLowAircraftDetectedWithinObservedSet
                    && assessment.AircraftInRunwayArea.Count == 0 => RunwayOccupancyStatus.Clear,
            RunwayObservationStatus.AircraftOnRunway
                or RunwayObservationStatus.LowAircraftWithinRunwayFootprint => RunwayOccupancyStatus.Occupied,
            _ => RunwayOccupancyStatus.Unknown
        };
        if (status == RunwayOccupancyStatus.Unknown)
            return false;

        detail = $"runwayOccupancyStatus={assessment.Status}; reason={assessment.Reason}; "
            + $"airportRecordId={assessment.AirportRecordId}; requestedRunway={assessment.RequestedRunway}; "
            + $"examinedAircraft={assessment.ExaminedAircraftCount}";
        return true;
    }

    private bool TryCaptureTraffic(
        HostOperationalClearanceInputs inputs,
        DateTimeOffset now,
        out TrafficSeparationStatus status,
        out string detail)
    {
        status = TrafficSeparationStatus.Unknown;
        detail = "Traffic separation unevaluated.";
        if (!_policy.TrustTrafficProjection
            || _policy.TrafficSeparation is not { } policy
            || inputs.Telemetry is null
            || inputs.Traffic is null)
            return false;

        var assessment = new TrafficSeparationEvaluator().Evaluate(
            inputs.Telemetry, inputs.Traffic, policy);
        if (assessment.Status == TrafficProjectionStatus.Unknown)
            return false;

        if (assessment.Status == TrafficProjectionStatus.NoConflictWithinProjection
            && assessment.Reason == TrafficSeparationEvaluationReason.NoConflictWithinConfiguredModel
            && assessment.Conflicts.Count == 0)
            status = TrafficSeparationStatus.Satisfied;
        else if (assessment.Status == TrafficProjectionStatus.ConflictPredicted
            && assessment.Reason == TrafficSeparationEvaluationReason.ConflictDetected
            && assessment.Conflicts.Count > 0)
            status = TrafficSeparationStatus.Conflict;
        else
            return false;

        detail = $"trafficStatus={assessment.Status}; reason={assessment.Reason}; "
            + $"pairs={assessment.ComparedPairCount}; conflicts={assessment.Conflicts.Count}";
        return true;
    }

    private static bool IsFresh(DateTimeOffset observedAt, DateTimeOffset now, TimeSpan maximumAge) =>
        observedAt != default
        && observedAt.Offset == TimeSpan.Zero
        && now >= observedAt
        && now - observedAt <= maximumAge;

    private static bool IsSupportedIntent(AtcIntent intent) => intent is
        AtcIntent.RequestPushback or AtcIntent.RequestTaxi
        or AtcIntent.RequestTakeoff or AtcIntent.RequestLanding or AtcIntent.RequestDepartureClearance
        or AtcIntent.ControllerDescent;

    private static bool IsStationAllowed(AtcIntent intent, AtcStation station) => intent switch
    {
        AtcIntent.RequestDepartureClearance => station == AtcStation.ClearanceDelivery,
        AtcIntent.ControllerDescent => station == AtcStation.Center,
        AtcIntent.RequestPushback => station is AtcStation.Ground or AtcStation.Apron,
        AtcIntent.RequestTaxi => station == AtcStation.Ground,
        AtcIntent.RequestTakeoff or AtcIntent.RequestLanding => station == AtcStation.Tower,
        _ => false
    };

    private static bool IsFlightPhaseAllowed(AtcIntent intent, FlightPhase phase) => intent switch
    {
        AtcIntent.RequestDepartureClearance => phase == FlightPhase.Parked,
        AtcIntent.ControllerDescent => phase == FlightPhase.Cruise,
        AtcIntent.RequestPushback => phase == FlightPhase.Parked,
        AtcIntent.RequestTaxi => phase is FlightPhase.Parked or FlightPhase.Pushback,
        AtcIntent.RequestTakeoff => phase == FlightPhase.Taxi,
        AtcIntent.RequestLanding => phase == FlightPhase.Approach,
        _ => false
    };

    private static AtcPhraseologyScenario ScenarioFor(AtcIntent intent) => intent switch
    {
        AtcIntent.RequestDepartureClearance => AtcPhraseologyScenario.ClearanceInstruction,
        AtcIntent.RequestPushback => AtcPhraseologyScenario.PushbackInstruction,
        AtcIntent.RequestTaxi => AtcPhraseologyScenario.TaxiInstruction,
        AtcIntent.RequestTakeoff => AtcPhraseologyScenario.TakeoffInstruction,
        AtcIntent.RequestLanding => AtcPhraseologyScenario.LandingInstruction,
        _ => AtcPhraseologyScenario.Unknown
    };

    private static IReadOnlyDictionary<OperationalEvidenceField, OperationalEvidenceProvenance> BuildProvenance(
        HostClearanceGroundObservation ground,
        DateTimeOffset now,
        decimal expectedFrequency,
        DateTimeOffset radioObservedAt,
        string weatherSource,
        DateTimeOffset? weatherObservedAt,
        string? weatherDetail,
        string runwayDetail,
        string trafficDetail,
        AtcIntent intent)
    {
        OperationalEvidenceProvenance Item(
            string source, OperationalEvidenceTrust trust = OperationalEvidenceTrust.Trusted,
            string? detail = null, DateTimeOffset? observedAt = null) =>
            new(source, observedAt ?? now, trust, detail);

        var result = new Dictionary<OperationalEvidenceField, OperationalEvidenceProvenance>
        {
            [OperationalEvidenceField.ActiveRadio] = Item(
                "BridgeRadioTelemetry",
                OperationalEvidenceTrust.Trusted,
                $"activeFrequencyMHz={expectedFrequency:0.###}",
                radioObservedAt),
            [OperationalEvidenceField.Runway] = Item(
                ground.Source,
                string.IsNullOrWhiteSpace(ground.Runway)
                    ? OperationalEvidenceTrust.Untrusted : OperationalEvidenceTrust.Trusted,
                "runway label supplied by trusted ground observation",
                ground.ObservedAtUtc),
            [OperationalEvidenceField.GroundRouteId] = Item(
                ground.Source,
                string.IsNullOrWhiteSpace(ground.GroundRouteId)
                    ? OperationalEvidenceTrust.Untrusted : OperationalEvidenceTrust.Trusted,
                observedAt: ground.ObservedAtUtc),
            [OperationalEvidenceField.StandAreaStatus] = Item(
                ground.Source, observedAt: ground.ObservedAtUtc),
            [OperationalEvidenceField.GroundRouteStatus] = Item(
                ground.Source, observedAt: ground.ObservedAtUtc),
            [OperationalEvidenceField.RunwayCrossingStatus] = Item(
                ground.Source, observedAt: ground.ObservedAtUtc),
            [OperationalEvidenceField.RunwayOccupancy] = intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding
                ? Item("RunwayOccupancyEvaluator", OperationalEvidenceTrust.Trusted, runwayDetail)
                : Item("unavailable", OperationalEvidenceTrust.Untrusted, "not requested"),
            [OperationalEvidenceField.WeatherStatus] = weatherSource == "unavailable"
                ? Item("unavailable", OperationalEvidenceTrust.Untrusted, "not required")
                : Item(weatherSource, OperationalEvidenceTrust.Trusted,
                    $"{weatherDetail}; observationObservedAtUtc={weatherObservedAt?.ToString("O") ?? "missing"}",
                    weatherObservedAt),
            [OperationalEvidenceField.TrafficStatus] = intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding
                ? Item("TrafficSeparationEvaluator", OperationalEvidenceTrust.Trusted, trafficDetail)
                : Item("unavailable", OperationalEvidenceTrust.Untrusted, "not requested")
        };
        return result;
    }
}

/// <summary>
/// Optional composition helper for hosts that already have an explicit controller
/// approval authority. It never creates an authority or a default approval path.
/// </summary>
public static class HostOperationalClearanceRuntimeFactory
{
    public static HostOperationalClearanceRuntime? Create(
        HostOperationalClearanceDataSource? dataSource,
        IAtcPhraseologyClearanceAuthority? authority)
    {
        if (dataSource is null || authority is null)
            return null;
        return new HostOperationalClearanceRuntime(dataSource, dataSource, authority);
    }

    /// <summary>
    /// Explicit Host composition. The caller must supply both the live Host
    /// source and an independent approval authority; without them no runtime is
    /// created and the existing RuntimeUnavailable path remains in effect.
    /// </summary>
    public static HostOperationalClearanceRuntime? Create(
        HostOperationalClearanceHostSource? hostSource,
        HostOperationalClearancePolicy? policy,
        IAtcPhraseologyClearanceAuthority? authority,
        Func<DateTimeOffset>? utcNow = null)
    {
        if (hostSource is null || authority is null)
            return null;
        var dataSource = new HostOperationalClearanceDataSource(
            sessionId => hostSource.CaptureBySessionId(sessionId), policy, utcNow);
        return new HostOperationalClearanceRuntime(dataSource, dataSource, authority, utcNow);
    }
}
