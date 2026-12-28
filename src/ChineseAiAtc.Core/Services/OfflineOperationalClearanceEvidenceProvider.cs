using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Explicit host trust/limit policy for the offline evidence adapter (R01.10).
/// Observation layers deliberately do not assert operational clearance states;
/// a positive mapping happens only when the trusted host opts in here and
/// supplies weather limits. Defaults trust nothing (fail-closed).
/// </summary>
public sealed record OfflineEvidencePolicy
{
    public bool TrustTrafficProjection { get; init; }
    public bool TrustRunwayObservation { get; init; }
    public bool TrustMetarWeather { get; init; }
    public double? MinimumVisibilityMeters { get; init; }
    public double? MaximumWindSpeedKnots { get; init; }
    public double? MaximumGustKnots { get; init; }
    public TimeSpan MaximumMetarAge { get; init; } = TimeSpan.FromMinutes(90);

    public bool IsValid =>
        MaximumMetarAge > TimeSpan.Zero
        && MaximumMetarAge <= TimeSpan.FromHours(6)
        && PositiveOrNull(MinimumVisibilityMeters, 100_000)
        && PositiveOrNull(MaximumWindSpeedKnots, 300)
        && PositiveOrNull(MaximumGustKnots, 300);

    private static bool PositiveOrNull(double? value, double maximum) =>
        value is null || (double.IsFinite(value.Value) && value.Value > 0 && value.Value <= maximum);
}

/// <summary>
/// One offline assembly input: existing observation-layer assessments plus
/// explicitly trusted ground/radio states. Anything omitted stays
/// Unknown/false in the evidence; nothing is inferred or fabricated.
/// </summary>
public sealed record OfflineEvidenceInputs
{
    public TrafficSeparationAssessment? Traffic { get; init; }
    public RunwayOccupancyAssessment? Runway { get; init; }
    public AirportAmbientWeatherAssessment? AmbientWeather { get; init; }
    public MetarObservation? Metar { get; init; }
    public DateTimeOffset? MetarObservedAtUtc { get; init; }
    public bool ActiveRadioVerified { get; init; }
    public GroundAreaSafetyStatus StandAreaStatus { get; init; }
    public GroundRouteValidationStatus GroundRouteStatus { get; init; }
    public string? GroundRouteId { get; init; }
    public RunwayCrossingAuthorizationStatus RunwayCrossingStatus { get; init; }
}

/// <summary>
/// Offline <see cref="IOperationalClearanceEvidenceProvider"/> assembling the
/// existing observation layers (traffic projection, runway occupancy, airport
/// ambient weather, METAR parsing) into gate-consumable evidence. Strictly
/// fail-closed: missing, stale, conflicting or untrusted inputs map to
/// Unknown (or the negative state), never to a positive clearance state.
/// Ambient weather alone never yields WithinLimits. No MSFS/COM/cloud access.
/// </summary>
public sealed class OfflineOperationalClearanceEvidenceProvider
    : IOperationalClearanceEvidenceProvider
{
    private readonly Func<OfflineEvidenceInputs?> _inputs;
    private readonly OfflineEvidencePolicy _policy;
    private readonly Func<DateTimeOffset> _utcNow;

    public OfflineOperationalClearanceEvidenceProvider(
        Func<OfflineEvidenceInputs?> inputs,
        OfflineEvidencePolicy? policy = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
        _policy = policy ?? new OfflineEvidencePolicy();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var now = _utcNow();
        if (!_policy.IsValid || now == default || now.Offset != TimeSpan.Zero)
            return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(null);

        OfflineEvidenceInputs? inputs;
        try
        {
            inputs = _inputs();
        }
        catch (Exception)
        {
            return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(null);
        }
        if (inputs is null)
            return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(null);

        var snapshot = new OperationalClearanceEvidenceSnapshot
        {
            SessionId = context.SessionId,
            Callsign = context.Callsign,
            AirportId = context.AirportId,
            ObservedAtUtc = now,
            ActiveStation = context.ActiveStation,
            CurrentFlightPhase = context.CurrentFlightPhase,
            ActiveRadioVerified = inputs.ActiveRadioVerified,
            Runway = MapRunwayDesignator(proposal, inputs),
            GroundRouteId = inputs.GroundRouteId,
            StandAreaStatus = Defined(inputs.StandAreaStatus),
            GroundRouteStatus = Defined(inputs.GroundRouteStatus),
            RunwayCrossingStatus = Defined(inputs.RunwayCrossingStatus),
            RunwayOccupancy = MapRunwayOccupancy(proposal, context, inputs),
            WeatherStatus = MapWeather(context, inputs, now),
            TrafficStatus = MapTraffic(inputs),
            Provenance = BuildProvenance(inputs, now)
        };
        return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(snapshot);
    }

    private IReadOnlyDictionary<OperationalEvidenceField, OperationalEvidenceProvenance>
        BuildProvenance(OfflineEvidenceInputs inputs, DateTimeOffset now)
    {
        const string source = "OfflineOperationalClearanceEvidenceProvider";
        OperationalEvidenceProvenance Item(bool trusted, string? detail = null) =>
            new(source, now, trusted ? OperationalEvidenceTrust.Trusted : OperationalEvidenceTrust.Untrusted, detail);
        return new Dictionary<OperationalEvidenceField, OperationalEvidenceProvenance>
        {
            [OperationalEvidenceField.ActiveRadio] = Item(inputs.ActiveRadioVerified),
            [OperationalEvidenceField.Runway] = Item(_policy.TrustRunwayObservation),
            [OperationalEvidenceField.GroundRouteId] = Item(true),
            [OperationalEvidenceField.StandAreaStatus] = Item(true),
            [OperationalEvidenceField.GroundRouteStatus] = Item(true),
            [OperationalEvidenceField.RunwayCrossingStatus] = Item(true),
            [OperationalEvidenceField.RunwayOccupancy] = Item(_policy.TrustRunwayObservation),
            [OperationalEvidenceField.WeatherStatus] = Item(
                _policy.TrustMetarWeather,
                inputs.MetarObservedAtUtc is { } metarAt
                    ? $"metarObservedAtUtc={metarAt:O}"
                    : "metarObservedAtUtc=missing"),
            [OperationalEvidenceField.TrafficStatus] = Item(_policy.TrustTrafficProjection)
        };
    }

    private TrafficSeparationStatus MapTraffic(OfflineEvidenceInputs inputs)
    {
        var traffic = inputs.Traffic;
        if (traffic is null)
            return TrafficSeparationStatus.Unknown;
        if (traffic.Status == TrafficProjectionStatus.ConflictPredicted
            || traffic.Conflicts.Count > 0)
            return TrafficSeparationStatus.Conflict;
        if (traffic.Status != TrafficProjectionStatus.NoConflictWithinProjection
            || traffic.Reason != TrafficSeparationEvaluationReason.NoConflictWithinConfiguredModel
            || !_policy.TrustTrafficProjection)
            return TrafficSeparationStatus.Unknown;
        return TrafficSeparationStatus.Satisfied;
    }

    private RunwayOccupancyStatus MapRunwayOccupancy(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        OfflineEvidenceInputs inputs)
    {
        var runway = inputs.Runway;
        if (runway is null)
            return RunwayOccupancyStatus.Unknown;
        if (!AirportMatches(runway.AirportIcao, context.AirportId)
            || !RunwayMatches(runway.RequestedRunway, proposal.Runway))
            return RunwayOccupancyStatus.Unknown;
        return runway.Status switch
        {
            RunwayObservationStatus.AircraftOnRunway
                or RunwayObservationStatus.LowAircraftWithinRunwayFootprint
                => RunwayOccupancyStatus.Occupied,
            RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet
                when _policy.TrustRunwayObservation
                    && runway.AircraftInRunwayArea.Count == 0
                => RunwayOccupancyStatus.Clear,
            _ => RunwayOccupancyStatus.Unknown
        };
    }

    private static string? MapRunwayDesignator(
        OperationalClearanceProposal proposal, OfflineEvidenceInputs inputs) =>
        inputs.Runway?.RequestedRunway is { Length: > 0 } requested
            ? requested
            : proposal.Runway;

    private WeatherOperationalStatus MapWeather(
        OperationalClearanceContext context,
        OfflineEvidenceInputs inputs,
        DateTimeOffset now)
    {
        // Ambient sample alone is never operational weather evidence.
        var metar = inputs.Metar;
        if (metar is null || inputs.MetarObservedAtUtc is not { } observedAt)
            return WeatherOperationalStatus.Unknown;
        if (observedAt == default || observedAt.Offset != TimeSpan.Zero
            || now < observedAt || now - observedAt > _policy.MaximumMetarAge)
            return WeatherOperationalStatus.Unknown;
        if (!AirportMatches(metar.StationId, context.AirportId))
            return WeatherOperationalStatus.Unknown;
        if (inputs.AmbientWeather is { } ambient
            && ambient.Status == AirportAmbientWeatherStatus.LocalAmbientSampleAvailable
            && !AirportMatches(ambient.AirportIcao, context.AirportId))
            return WeatherOperationalStatus.Unknown;

        var visibility = metar.Cavok ? 10_000d : metar.Visibility?.Meters;
        var wind = metar.Wind?.SpeedKnots;
        var gust = metar.Wind?.GustKnots;
        if (_policy.MinimumVisibilityMeters is { } minimumVisibility)
        {
            if (visibility is null)
                return WeatherOperationalStatus.Unknown;
            if (visibility.Value < minimumVisibility)
                return WeatherOperationalStatus.OutsideLimits;
        }
        if (_policy.MaximumWindSpeedKnots is { } maximumWind)
        {
            if (wind is null)
                return WeatherOperationalStatus.Unknown;
            if (wind.Value > maximumWind)
                return WeatherOperationalStatus.OutsideLimits;
        }
        if (_policy.MaximumGustKnots is { } maximumGust && gust is { } gustValue
            && gustValue > maximumGust)
            return WeatherOperationalStatus.OutsideLimits;

        var hasAnyLimit = _policy.MinimumVisibilityMeters is not null
            || _policy.MaximumWindSpeedKnots is not null
            || _policy.MaximumGustKnots is not null;
        return _policy.TrustMetarWeather && hasAnyLimit
            ? WeatherOperationalStatus.WithinLimits
            : WeatherOperationalStatus.Unknown;
    }

    private static bool AirportMatches(string? observed, string contextAirport) =>
        !string.IsNullOrWhiteSpace(observed)
        && string.Equals(observed.Trim(), contextAirport, StringComparison.OrdinalIgnoreCase);

    private static bool RunwayMatches(string? observed, string? proposalRunway) =>
        proposalRunway is null
        || (!string.IsNullOrWhiteSpace(observed)
            && string.Equals(
                observed.Trim(), proposalRunway.Trim(),
                StringComparison.OrdinalIgnoreCase));

    private static T Defined<T>(T value) where T : struct, Enum =>
        Enum.IsDefined(value) ? value : default;
}
