namespace ChineseAiAtc.Core.Models;

/// <summary>Outcome of resolving a trusted initial controller station for a new session.</summary>
public enum InitialStationAssignmentStatus
{
    /// <summary>An enabled position in the project frequency plan was assigned.</summary>
    Assigned,

    /// <summary>The flight phase is unknown, so no station is guessed.</summary>
    UnassignedUnknownPhase,

    /// <summary>No trusted airport identity (or no frequency plan) was supplied.</summary>
    UnassignedNoTrustedAirport,

    /// <summary>The trusted airport is not present in the frequency plan.</summary>
    UnassignedAirportNotInPlan,

    /// <summary>More than one plan airport carries the supplied airport record id.</summary>
    UnassignedAmbiguousAirport,

    /// <summary>The plan airport has no position for the required station.</summary>
    UnassignedPositionNotInPlan,

    /// <summary>The required position exists but is disabled in the plan.</summary>
    UnassignedPositionDisabled,

    /// <summary>Several enabled positions match (for example multiple ACC sectors).</summary>
    UnassignedAmbiguousPosition
}

/// <summary>
/// Result of initial-station resolution. When the status is not
/// <see cref="InitialStationAssignmentStatus.Assigned"/>, <see cref="Station"/>
/// is <see cref="AtcStation.Unknown"/> and the session must stay unassigned;
/// a station is never fabricated from missing evidence.
/// </summary>
public sealed record InitialStationAssignment
{
    public InitialStationAssignmentStatus Status { get; init; }
    public FlightPhase Phase { get; init; }
    public AtcStation Station { get; init; } = AtcStation.Unknown;
    public string? AirportRecordId { get; init; }
    public string? PositionId { get; init; }
    public FrequencyAssignment? Frequency { get; init; }
    public IReadOnlyList<string> Basis { get; init; } = Array.Empty<string>();
    public string Message { get; init; } = string.Empty;

    public bool IsAssigned => Status == InitialStationAssignmentStatus.Assigned;
}
