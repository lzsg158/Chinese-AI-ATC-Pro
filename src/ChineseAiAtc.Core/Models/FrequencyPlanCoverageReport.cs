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
    // V02 apron seat records in the project-authored plan. These counts
    // describe plan records only; they do not claim MSFS apron geometry
    // or any live simulator source has been verified.
    public int ApronPositionCount { get; init; }
    public int ApronMergedWithGroundCount { get; init; }
    public int ApronMergeConsistentCount { get; init; }
    public int ApronIndependentCount { get; init; }
    public int ApronMissingCount { get; init; }
    public int ValidationErrorCount { get; init; }
    public int ValidationWarningCount { get; init; }
    public List<FrequencyPlanIssue> ValidationIssues { get; init; } = [];
}
