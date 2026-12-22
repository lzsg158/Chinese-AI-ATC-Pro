namespace ChineseAiAtc.Core.Models;

public enum FrequencyPlanCoverageStage
{
    Empty,
    AccBackboneOnly,
    Partial,
    Complete
}

public sealed record FrequencyPlanCoverageReport
{
    public int SchemaVersion { get; init; } = 1;
    public DateTimeOffset GeneratedAtUtc { get; init; }
    public string PlanId { get; init; } = string.Empty;
    public string PlanVersion { get; init; } = string.Empty;
    public FrequencyPlanCoverageStage CoverageStage { get; init; }
    public bool IsComplete { get; init; }
    public int TargetAirportCount { get; init; }
    public int RegisteredAirportCount { get; init; }
    public int ExpectedAirportPositionCount { get; init; }
    public int ConfiguredAirportPositionCount { get; init; }
    public double AirportCoveragePercent { get; init; }
    public double AirportPositionCoveragePercent { get; init; }
    public int ConfiguredAirportLogicalPositionCount { get; init; }
    public int AirportCommunicationGroupCount { get; init; }
    public int CityOrServiceAreaNodeCount { get; init; }
    public int AccSectorCount { get; init; }
    public int AssignedFrequencyCount { get; init; }
    public int AccFrequencyAssignedCount { get; init; }
    public int MissingFrequencyCount { get; init; }
    public int HandoffRouteCount { get; init; }
    public int ValidationErrorCount { get; init; }
    public int ValidationWarningCount { get; init; }
    public List<FrequencyPlanIssue> ValidationIssues { get; init; } = [];
}
