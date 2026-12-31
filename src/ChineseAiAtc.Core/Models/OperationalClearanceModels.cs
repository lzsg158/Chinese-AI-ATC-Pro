namespace ChineseAiAtc.Core.Models;

public enum GroundAreaSafetyStatus
{
    Unknown,
    Clear,
    Occupied
}

public enum GroundRouteValidationStatus
{
    Unknown,
    Validated,
    Blocked
}

public enum RunwayOccupancyStatus
{
    Unknown,
    Clear,
    Occupied
}

public enum WeatherOperationalStatus
{
    Unknown,
    WithinLimits,
    OutsideLimits
}

public enum TrafficSeparationStatus
{
    Unknown,
    Satisfied,
    Conflict
}

public enum RunwayCrossingAuthorizationStatus
{
    Unknown,
    NotRequired,
    Authorized,
    Unauthorized
}

public enum ClearanceValidationStatus
{
    Rejected,
    ValidatedForControllerReview
}

public enum ClearanceValidationFailure
{
    EvidenceProviderUnavailable,
    EvidenceProviderFailure,
    EvidenceUnavailable,
    InvalidProposal,
    UnsupportedIntent,
    InvalidContext,
    ContextMismatch,
    StationNotAllowed,
    FlightPhaseNotAllowed,
    InvalidEvidence,
    StaleEvidence,
    RadioNotVerified,
    StandAreaNotClear,
    GroundRouteNotValidated,
    RunwayCrossingNotAuthorized,
    RunwayMismatch,
    RunwayNotClear,
    WeatherNotWithinLimits,
    TrafficSeparationNotConfirmed,
    // Appended last so existing numeric values do not shift.
    EvidenceNotTrusted,
    DepartureClearanceMismatch
}

/// <summary>One independent operational evidence value carried by a snapshot.</summary>
public enum OperationalEvidenceField
{
    ActiveRadio,
    Runway,
    GroundRouteId,
    StandAreaStatus,
    GroundRouteStatus,
    RunwayCrossingStatus,
    RunwayOccupancy,
    WeatherStatus,
    TrafficStatus,
    DepartureClearance
}

/// <summary>Explicit trust decision made by the trusted host, never by the AI.</summary>
public enum OperationalEvidenceTrust
{
    Untrusted,
    Trusted
}

/// <summary>
/// Provenance for one evidence value. ObservedAtUtc is the sample/evaluation time
/// used for freshness; source detail may describe the underlying report time.
/// </summary>
public sealed record OperationalEvidenceProvenance(
    string Source,
    DateTimeOffset ObservedAtUtc,
    OperationalEvidenceTrust Trust,
    string? Detail = null);

/// <summary>
/// An AI/controller-generated candidate only. It is not an issued clearance.
/// </summary>
public sealed record DepartureClearanceValues(
    long PlanVersion, string Destination, string Route, int InitialAltitudeFeet, string Squawk)
{
    public bool IsValid => PlanVersion > 0
        && Destination is { Length: 4 }
        && Destination.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9')
        && Route is { Length: >= 1 and <= 256 } && Route == Route.Trim()
        && Route.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ' or '/' or '-' or '.')
        && InitialAltitudeFeet is > 0 and <= 100000
        && Squawk is { Length: 4 } && Squawk.All(c => c is >= '0' and <= '7')
        && Squawk is not ("7500" or "7600" or "7700");

    public bool Matches(AtcPhraseologyClearanceContext fields) =>
        IsValid && Destination == fields.Destination && Route == fields.RouteOrDepartureProcedure
        && InitialAltitudeFeet == fields.InitialAltitudeFeet && Squawk == fields.Squawk;
}

public sealed record OperationalClearanceProposal
{
    public string ProposalId { get; init; } = Guid.NewGuid().ToString("N");
    public string SessionId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public string AirportId { get; init; } = string.Empty;
    public AtcIntent Intent { get; init; } = AtcIntent.Unknown;
    public AtcStation RequestedByStation { get; init; } = AtcStation.Unknown;
    public string? Runway { get; init; }
    public string? GroundRouteId { get; init; }
    public DepartureClearanceValues? DepartureClearance { get; init; }
}

/// <summary>
/// Current session state supplied by the trusted host, not by the language model.
/// </summary>
public sealed record OperationalClearanceContext(
    string SessionId,
    string Callsign,
    string AirportId,
    AtcStation ActiveStation,
    FlightPhase CurrentFlightPhase);

/// <summary>
/// A fresh evidence snapshot returned by the trusted simulator/project-data adapter.
/// The gate never creates or infers evidence values itself.
/// </summary>
public sealed record OperationalClearanceEvidenceSnapshot
{
    public string SnapshotId { get; init; } = Guid.NewGuid().ToString("N");
    public string SessionId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public string AirportId { get; init; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; init; }
    public AtcStation ActiveStation { get; init; } = AtcStation.Unknown;
    public FlightPhase CurrentFlightPhase { get; init; } = FlightPhase.Unknown;
    public bool ActiveRadioVerified { get; init; }
    public string? Runway { get; init; }
    public string? GroundRouteId { get; init; }
    public DepartureClearanceValues? DepartureClearance { get; init; }
    public GroundAreaSafetyStatus StandAreaStatus { get; init; }
    public GroundRouteValidationStatus GroundRouteStatus { get; init; }
    public RunwayCrossingAuthorizationStatus RunwayCrossingStatus { get; init; }
    public RunwayOccupancyStatus RunwayOccupancy { get; init; }
    public WeatherOperationalStatus WeatherStatus { get; init; }
    public TrafficSeparationStatus TrafficStatus { get; init; }

    /// <summary>
    /// Per-value source, sample time and trust. A snapshot without provenance for
    /// the fields required by its proposal fails closed in the gate.
    /// </summary>
    public IReadOnlyDictionary<OperationalEvidenceField, OperationalEvidenceProvenance> Provenance
    {
        get;
        init;
    } = new Dictionary<OperationalEvidenceField, OperationalEvidenceProvenance>();
}

public sealed record ClearanceValidationResult(
    ClearanceValidationStatus Status,
    IReadOnlyList<ClearanceValidationFailure> Failures,
    string? EvidenceSnapshotId)
{
    /// <summary>
    /// The structurally valid evidence used for this decision. Retained for audit even
    /// when the evidence is stale or conflicts with the current session context.
    /// Structurally invalid provider payloads are intentionally omitted.
    /// </summary>
    public OperationalClearanceEvidenceSnapshot? EvidenceSnapshot { get; init; }

    public bool CanPresentForControllerReview =>
        Status == ClearanceValidationStatus.ValidatedForControllerReview;
}
