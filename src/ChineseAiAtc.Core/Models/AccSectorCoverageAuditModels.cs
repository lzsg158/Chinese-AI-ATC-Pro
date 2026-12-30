namespace ChineseAiAtc.Core.Models;

/// <summary>Severity of one ACC sector coverage audit finding.</summary>
public enum AccSectorCoverageIssueSeverity
{
    Warning,
    Error
}

/// <summary>
/// One deterministic finding from the full-plan ACC sector coverage audit.
/// IDs are copied from the plan as-is; a missing ID stays null instead of
/// being invented.
/// </summary>
public sealed record AccSectorCoverageIssue(
    string Code,
    AccSectorCoverageIssueSeverity Severity,
    string? CityId,
    string? AirportId,
    string? SectorId,
    decimal? FrequencyMHz,
    string Message);

/// <summary>
/// Full-plan audit of self-built ACC sector coverage: every city and airport
/// in the frequency plan is traversed. <see cref="IsComplete"/> only means
/// no error-severity finding exists in the plan data; it is not proof of
/// real-world sector boundaries, MSFS binding or live validation. Frequency
/// reuse between non-adjacent sectors is not flagged, because the plan
/// carries no sector geometry that could prove or disprove separation;
/// reuse inside one city or between declared adjacent/handoff sectors is
/// flagged as a conflict.
/// </summary>
public sealed record AccSectorCoverageAuditReport(
    bool IsComplete,
    int CityCount,
    int AirportCount,
    int SectorCount,
    int UsableSectorCount,
    int CitiesWithUsableSectorCount,
    int AirportsWithKnownCityCount,
    IReadOnlyList<AccSectorCoverageIssue> Issues)
{
    public int ErrorCount => Issues.Count(
        issue => issue.Severity == AccSectorCoverageIssueSeverity.Error);

    public int WarningCount => Issues.Count(
        issue => issue.Severity == AccSectorCoverageIssueSeverity.Warning);
}
