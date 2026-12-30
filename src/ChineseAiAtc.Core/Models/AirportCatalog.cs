namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Official airport identity catalogue. It deliberately contains no real ATC frequency data.
/// City grouping, scheduled-service status and MSFS scene matching remain independently verifiable fields.
/// </summary>
public sealed record AirportCatalog
{
    public int SchemaVersion { get; init; } = 1;
    public string CatalogId { get; init; } = string.Empty;
    public string CatalogVersion { get; init; } = string.Empty;
    public string Origin { get; init; } = "airport-identity-reference-only";
    public string FrequencyDataOrigin { get; init; } = "project-authored-fictional";
    public AirportCatalogScope Scope { get; init; } = new();
    public AirportCatalogBaseline Baseline { get; init; } = new();
    public AirportCatalogSource Source { get; init; } = new();
    public string CatalogStatus { get; init; } = string.Empty;
    public List<AirportCatalogRecord> AirportRecords { get; init; } = [];
    public AirportCatalogFrequencyPolicy FrequencyPolicy { get; init; } = new();
}

public sealed record AirportCatalogScope
{
    public string Territory { get; init; } = string.Empty;
    public List<string> Included { get; init; } = [];
    public List<string> Excluded { get; init; } = [];
    public DateOnly BaselineDate { get; init; }
}

public sealed record AirportCatalogBaseline
{
    public int LicensedTransportAirportCount { get; init; }
    public int ScheduledServiceAirportCount { get; init; }
    public string Note { get; init; } = string.Empty;
}

public sealed record AirportCatalogSource
{
    public string Agency { get; init; } = string.Empty;
    public string AirportListUrl { get; init; } = string.Empty;
    public string StatisticsUrl { get; init; } = string.Empty;
    public DateOnly SnapshotAsOf { get; init; }
    public int ListPageCount { get; init; }
    public int RecordsPerPage { get; init; }
    public List<string> AllowedFields { get; init; } = [];
    public List<string> ProhibitedFields { get; init; } = [];
}

public sealed record AirportCatalogRecord
{
    public string Id { get; init; } = string.Empty;
    public string AirportName { get; init; } = string.Empty;
    public string ProvinceOrMunicipality { get; init; } = string.Empty;
    public string CaacRegion { get; init; } = string.Empty;
    public string AirportStatus { get; init; } = string.Empty;
    public string ScheduledServiceStatus { get; init; } = "not-individually-verified";
    public string? CityName { get; init; }
    public string CityMappingStatus { get; init; } = "not-verified";
    public string? CityMappingSourceUrl { get; init; }
    public string? SimulatorAirportIdent { get; init; }
    public string SimulatorMatchStatus { get; init; } = "not-verified";
    public int SourcePageNumber { get; init; }
    public string SourcePageUrl { get; init; } = string.Empty;
    public override string ToString() => AirportName;
}

public sealed record AirportCatalogFrequencyPolicy
{
    public string Origin { get; init; } = "project-authored-fictional";
    public bool CopyRealFrequencies { get; init; }
    public bool ImportRealFrequencyTables { get; init; }
    public string FrequencyMasterPath { get; init; } = "data/frequency-plan.json";
}

public enum AirportCatalogIssueSeverity
{
    Warning,
    Error
}

public sealed record AirportCatalogIssue(
    string Code,
    AirportCatalogIssueSeverity Severity,
    string Path,
    string Message);

public sealed record AirportCatalogValidationResult(IReadOnlyList<AirportCatalogIssue> Issues)
{
    public bool IsValid => Issues.All(issue => issue.Severity != AirportCatalogIssueSeverity.Error);
    public int ErrorCount => Issues.Count(issue => issue.Severity == AirportCatalogIssueSeverity.Error);
    public int WarningCount => Issues.Count(issue => issue.Severity == AirportCatalogIssueSeverity.Warning);
}
