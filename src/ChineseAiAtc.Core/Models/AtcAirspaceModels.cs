namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Project-authored data model for real-world ATC control units, internal
/// handoff segments and route chains. Frequencies are project-owned values,
/// not real AIP assignments.
/// </summary>
public sealed record AtcAirspacePlan
{
    public int SchemaVersion { get; init; } = 1;
    public string PlanId { get; init; } = "real-atc-airspace";
    public string PlanVersion { get; init; } = "0.1.0";
    public string Origin { get; init; } = "project-authored-fictional";
    public DateTimeOffset UpdatedAt { get; init; }
    public string Disclaimer { get; init; } = string.Empty;
    public List<AtcAirspaceUnit> Units { get; init; } = [];
    public List<AtcAirspaceFrequency> Frequencies { get; init; } = [];
    public List<AtcAirspaceSegment> Segments { get; init; } = [];
    public List<AtcAirspaceRoute> Routes { get; init; } = [];
    public List<AtcAirspaceUnverifiedItem> UnverifiedItems { get; init; } = [];
}

public enum AtcAirspaceUnitKind
{
    Administration,
    ClearanceDelivery,
    Ground,
    Tower,
    Departure,
    Approach,
    AreaControl
}

public sealed record AtcAirspaceUnit
{
    public string Id { get; init; } = string.Empty;
    public AtcAirspaceUnitKind Kind { get; init; }
    public string RealName { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string? ParentUnitId { get; init; }
    public string SourceUrl { get; init; } = string.Empty;
}

public sealed record AtcAirspaceFrequency
{
    public string Id { get; init; } = string.Empty;
    public decimal FrequencyMHz { get; init; }
    public decimal SpacingKHz { get; init; } = 25m;
    public string Origin { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
}

/// <summary>
/// Internal handoff segment. Segment IDs are internal only; display names always
/// come from the owning unit's real name. No official sector number is implied.
/// </summary>
public sealed record AtcAirspaceSegment
{
    public string Id { get; init; } = string.Empty;
    public string UnitId { get; init; } = string.Empty;
    public string FrequencyId { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
}

public sealed record AtcAirspaceRoute
{
    public string Id { get; init; } = string.Empty;
    public string OriginAirportId { get; init; } = string.Empty;
    public string DestinationAirportId { get; init; } = string.Empty;
    public string SourceNote { get; init; } = string.Empty;
    public List<string> SegmentIds { get; init; } = [];
}

public sealed record AtcAirspaceUnverifiedItem
{
    public string Id { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
}

public sealed record AtcAirspaceIssue(string Code, string Message, string? Path = null);

public sealed record AtcAirspaceValidationResult(
    bool IsValid,
    IReadOnlyList<AtcAirspaceIssue> Issues);

public enum RealAtcRouteStatus
{
    Available,
    Unavailable
}

public sealed record RealAtcResolvedSegment(
    int Sequence,
    string SegmentId,
    string UnitId,
    AtcAirspaceUnitKind UnitKind,
    string DisplayName,
    string Region,
    string? ParentUnitId,
    decimal FrequencyMHz,
    decimal SpacingKHz,
    string FrequencyOrigin,
    string? HandoffToNextSegmentId);

public sealed record RealAtcRouteResolution(
    RealAtcRouteStatus Status,
    string? RouteId,
    string OriginAirportId,
    string DestinationAirportId,
    IReadOnlyList<RealAtcResolvedSegment> Segments,
    IReadOnlyList<AtcAirspaceIssue> Issues)
{
    public bool IsAvailable => Status == RealAtcRouteStatus.Available;
}
