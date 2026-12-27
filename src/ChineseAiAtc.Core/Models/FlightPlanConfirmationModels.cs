using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Models;

/// <summary>Phase 1B normalized navigation source identity.</summary>
public enum FlightPlanNavigationSourceKind
{
    SimBrief,
    AircraftFms,
    MsfsWorldNavigation
}

public enum FlightPlanConfirmationStatus
{
    Degraded,
    NeedsConfirmation,
    Consistent,
    Confirmed
}

public enum FlightPlanIssueSeverity
{
    Info,
    Warning,
    Error
}

public enum FlightPlanAtcSource
{
    NotRequested,
    FormalPlan,
    BasicFallback,
    Degraded
}

/// <summary>One normalized waypoint from an operator-provided snapshot or OFP.
/// Coordinates stay null when absent; no coordinate or procedure is inferred.</summary>
public sealed record FlightPlanWaypoint(
    string Identifier,
    double? LatitudeDegrees = null,
    double? LongitudeDegrees = null);

/// <summary>
/// Normalized FMS or MSFS world-navigation snapshot supplied by the caller.
/// This service never reads a protected aircraft file or connects SimConnect.
/// </summary>
public sealed record FlightPlanNavigationSnapshot
{
    public string? OriginIcao { get; init; }
    public string? DestinationIcao { get; init; }
    public IReadOnlyList<FlightPlanWaypoint?>? OrderedWaypoints { get; init; }
    public int? CruiseAltitudeFeet { get; init; }
    public string? DepartureRunway { get; init; }
    public string? ArrivalRunway { get; init; }
    public string? AiracCycle { get; init; }
}

/// <summary>
/// Caller-supplied request for offline four-source confirmation. The request is
/// read-only input; no file, network, Bridge/COM, MSFS or current-time access is
/// performed. AtcRouteClaims are the caller's per-leg formal ACC position claims
/// (the same claims accepted by FormalFrequencyRouteResolver); the service never
/// guesses enroute responsibility.
/// </summary>
public sealed record FlightPlanConfirmationRequest
{
    public SimBriefPlanResult? SimBrief { get; init; }
    public FlightPlanNavigationSnapshot? AircraftFms { get; init; }
    public FlightPlanNavigationSnapshot? MsfsWorldNavigation { get; init; }
    public string? OriginAirportRecordId { get; init; }
    public string? DestinationAirportRecordId { get; init; }
    public FrequencyPlan? FrequencyPlan { get; init; }
    public string? NavigationVersion { get; init; }
    public IReadOnlyList<FormalRouteSegmentClaim?>? AtcRouteClaims { get; init; }
    /// <summary>Explicit operator source choice. Selecting a usable source confirms it.</summary>
    public FlightPlanNavigationSourceKind? SelectedSource { get; init; }
    /// <summary>Explicit operator confirmation. With multiple usable sources a source must be selected.</summary>
    public bool OperatorConfirmed { get; init; }
}

public sealed record FlightPlanIssue(
    string Code,
    string Message,
    FlightPlanIssueSeverity Severity = FlightPlanIssueSeverity.Warning,
    FlightPlanNavigationSourceKind? Source = null);

public sealed record FlightPlanSourceSnapshot(
    FlightPlanNavigationSourceKind Source,
    string SourceId,
    string SourceLabel,
    bool IsProvided,
    bool IsUsable,
    string? OriginIcao,
    string? DestinationIcao,
    IReadOnlyList<FlightPlanWaypoint> OrderedWaypoints,
    int? CruiseAltitudeFeet,
    string? DepartureRunway,
    string? ArrivalRunway,
    string? AiracCycle,
    string? NavigationVersion,
    IReadOnlyList<string> MissingFields,
    IReadOnlyList<FlightPlanIssue> Issues,
    string SourceDisclosure)
{
    public bool IsPartial => IsProvided && !IsUsable;
}

/// <summary>One pairwise difference between two usable navigation sources.</summary>
public sealed record FlightPlanDifference(
    string Field,
    FlightPlanNavigationSourceKind SourceA,
    FlightPlanNavigationSourceKind SourceB,
    string ValueA,
    string ValueB,
    bool IsSubstantive,
    string Message);

/// <summary>The selected source and its normalized snapshot after explicit confirmation.</summary>
public sealed record FlightPlanConfirmedSnapshot(
    FlightPlanNavigationSourceKind Source,
    string SourceId,
    string SourceLabel,
    string SourceDisclosure,
    string? NavigationVersion,
    string? OriginIcao,
    string? DestinationIcao,
    IReadOnlyList<FlightPlanWaypoint> OrderedWaypoints,
    int? CruiseAltitudeFeet,
    string? DepartureRunway,
    string? ArrivalRunway,
    string? AiracCycle,
    bool NavigationIdentityValidated);

public sealed record FlightPlanAtcPosition(
    AtcStation Station,
    string PositionId,
    string RequestedPositionId,
    string DisplayName,
    decimal FrequencyMHz,
    decimal SpacingKHz,
    RadioUnit? RadioUnit,
    string Source,
    bool UsedFallback,
    bool IsCombinedPosition,
    bool RequiresRetuneFromPrevious,
    string? IssueCode,
    string? Reason);

public sealed record FlightPlanAtcHandoff(
    string FromPositionId,
    string ToPositionId,
    string Source,
    bool UsedFallback,
    bool RequiresRetune,
    string? HandoffRouteId,
    string? IssueCode,
    string? Reason);

public sealed record FlightPlanAtcBinding(
    FlightPlanAtcSource Status,
    string Source,
    bool UsedBasicFallback,
    bool UsedFormalRouteResolver,
    string? OriginAirportRecordId,
    string? DestinationAirportRecordId,
    IReadOnlyList<FlightPlanAtcPosition> Positions,
    IReadOnlyList<FlightPlanAtcHandoff> Handoffs,
    IReadOnlyList<FlightPlanIssue> Issues,
    string FallbackNote,
    string FallbackFrequencyNote,
    FormalRouteResolution? FormalRoute,
    BasicFallbackChainResult? DepartureChain,
    BasicFallbackChainResult? ArrivalChain);

public sealed record FlightPlanConfirmationResult(
    FlightPlanConfirmationStatus Status,
    bool IsConfirmed,
    bool IsDegraded,
    bool RequiresExplicitConfirmation,
    bool RequiresSourceSelection,
    bool RequiresManualEditing,
    bool NavigationIdentityValidated,
    string NavigationVerificationNote,
    IReadOnlyList<FlightPlanSourceSnapshot> Sources,
    IReadOnlyList<FlightPlanNavigationSourceKind> NotProvidedSources,
    IReadOnlyList<FlightPlanNavigationSourceKind> PartialSources,
    IReadOnlyList<FlightPlanDifference> Differences,
    bool HasSubstantiveDifferences,
    IReadOnlyList<FlightPlanIssue> Issues,
    FlightPlanAtcBinding AtcBinding,
    FlightPlanNavigationSourceKind? SelectedSource,
    FlightPlanConfirmedSnapshot? ConfirmedPlan,
    string DegradationReason,
    string ManualRadarGuidance,
    string Summary);
