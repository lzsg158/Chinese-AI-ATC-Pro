namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Versioned, project-authored fictional frequency catalogue.
/// All frequency values are simulation data, not real-world ATC assignments.
/// </summary>
public sealed record FrequencyPlan
{
    public int SchemaVersion { get; init; } = 1;
    public string PlanId { get; init; } = string.Empty;
    public string PlanVersion { get; init; } = string.Empty;
    public string Origin { get; init; } = "project-authored-fictional";
    public DateTimeOffset UpdatedAt { get; init; }
    public List<FrequencyRegion> Regions { get; init; } = [];
    public List<FrequencyCity> Cities { get; init; } = [];
    public List<FrequencyAirport> Airports { get; init; } = [];
    public List<FrequencyHandoffRoute> HandoffRoutes { get; init; } = [];
    public string? AirportCatalogId { get; init; }
    public FrequencyCoverageScope? CoverageScope { get; init; }
}

public sealed record FrequencyRegion
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public List<string> CityIds { get; init; } = [];
}

public sealed record FrequencyCity
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string RegionId { get; init; } = string.Empty;
    public List<string> TerminalPositionIds { get; init; } = [];
    public List<FrequencyAccSector> AccSectors { get; init; } = [];
}

public sealed record FrequencyAccSector
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public FrequencyAssignment Frequency { get; init; } = new();
    public bool Enabled { get; init; }
    public string? CoverageRef { get; init; }
    public List<string> AdjacentSectorIds { get; init; } = [];
    public List<string> HandoffTargetSectorIds { get; init; } = [];
}

public sealed record FrequencyAirport
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string CityId { get; init; } = string.Empty;
    /// <summary>
    /// Stable project airport key from data/airport-catalog.json. Frequency design
    /// and simulator binding are independent; this key is required by schema v2.
    /// </summary>
    public string? AirportRecordId { get; init; }
    /// <summary>
    /// MSFS facility/scene identifier. Remains optional in schema v2 until the
    /// separate simulator-binding ledger verifies it.
    /// </summary>
    public string SimAirportIdent { get; init; } = string.Empty;
    public AirportFrequencyPositions Positions { get; init; } = new();
}

public sealed record AirportFrequencyPositions
{
    public FrequencyPosition? ClearanceDelivery { get; init; }
    public FrequencyPosition? Ground { get; init; }
    public FrequencyPosition? Tower { get; init; }
    public FrequencyPosition? Departure { get; init; }
    public FrequencyPosition? Approach { get; init; }
    public FrequencyPosition? Apron { get; init; }
}

public sealed record FrequencyPosition
{
    public string Id { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public FrequencyAssignment Frequency { get; init; } = new();
    public bool Enabled { get; init; }
    public List<string> CombinedWithPositionIds { get; init; } = [];
    public List<string> HandoffTargetPositionIds { get; init; } = [];
}

public sealed record FrequencyAssignment
{
    public decimal FrequencyMHz { get; init; }
    public decimal SpacingKHz { get; init; } = 25m;
    public bool Enabled { get; init; } = true;
    public RadioUnit? RadioUnit { get; init; }
    public string? Notes { get; init; }
}

public sealed record FrequencyHandoffRoute
{
    public string Id { get; init; } = string.Empty;
    public string FromPositionId { get; init; } = string.Empty;
    public string ToPositionId { get; init; } = string.Empty;
    public string? Condition { get; init; }
}

public sealed record FrequencyCoverageScope
{
    public string Territory { get; init; } = string.Empty;
    public string AirportCategory { get; init; } = string.Empty;
    public DateOnly BaselineDate { get; init; }
    public int TargetAirportCount { get; init; }
}

/// <summary>
/// A flattened airport position or ACC sector returned by the catalogue.
/// </summary>
public sealed record FrequencyPositionInfo(
    string Id,
    string DisplayName,
    string CityId,
    string RegionId,
    AtcStation Station,
    FrequencyAssignment Frequency,
    bool PositionEnabled,
    string? AirportId,
    bool IsAccSector)
{
    public bool IsEnabled => PositionEnabled && Frequency.Enabled;
}
