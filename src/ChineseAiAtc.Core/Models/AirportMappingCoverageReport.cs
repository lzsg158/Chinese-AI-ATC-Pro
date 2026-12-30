namespace ChineseAiAtc.Core.Models;

public sealed record AirportMappingCoverageReport
{
    public int SchemaVersion { get; init; } = 1;
    public DateTimeOffset GeneratedAtUtc { get; init; }
    public string Simulator { get; init; } = "Microsoft Flight Simulator 2024";
    public int CatalogueAirportCount { get; init; }
    public int LedgerAirportCount { get; init; }
    public int FacilityVerifiedCount { get; init; }
    public int AutoVerifiedCount { get; init; }
    public int OfficialIdentityVerifiedCount { get; init; }
    public int SimulatorIdentityVerifiedCount { get; init; }
    public int HumanVerifiedCount { get; init; }
    public int PendingCount { get; init; }
    public int SuggestedCount { get; init; }
    public int AmbiguousCount { get; init; }
    public int NoExactNameCandidateCount { get; init; }
    public int RejectedCount { get; init; }
    public int UnavailableCount { get; init; }
    public double FacilityCoveragePercent { get; init; }
    public int VisualSceneryVerifiedCount { get; init; }
    public int FacilityOnlySceneCount { get; init; }
    public int SceneNotVerifiedCount { get; init; }
    public int SceneUnavailableCount { get; init; }
    public AirportMappingGeometryCoverage Geometry { get; init; } = new();
    public List<AirportMappingCoverageGroup> ByCaacRegion { get; init; } = [];
    public List<AirportMappingCoverageGroup> ByProvinceOrMunicipality { get; init; } = [];
    public List<AirportMappingFollowUp> FollowUp { get; init; } = [];
    public List<AirportMappingCoverageAirport> UnresolvedAirports { get; init; } = [];
}

public sealed record AirportMappingGeometryCoverage
{
    public AirportMappingGeometryStatusCounts Runways { get; init; } = new();
    public AirportMappingGeometryStatusCounts TaxiwayNetwork { get; init; } = new();
    public AirportMappingGeometryStatusCounts Aprons { get; init; } = new();
    public AirportMappingGeometryStatusCounts Parking { get; init; } = new();
    public AirportMappingGeometryStatusCounts Jetways { get; init; } = new();
}

public sealed record AirportMappingGeometryStatusCounts
{
    public int RecordsPresent { get; init; }
    public int Partial { get; init; }
    public int NoRecords { get; init; }
    public int Unknown { get; init; }
}

public sealed record AirportMappingCoverageGroup
{
    public string Name { get; init; } = string.Empty;
    public int AirportCount { get; init; }
    public int VerifiedCount { get; init; }
    public int AutoVerifiedCount { get; init; }
    public int HumanVerifiedCount { get; init; }
    public int PendingCount { get; init; }
    public int SuggestedCount { get; init; }
    public int AmbiguousCount { get; init; }
    public int NoExactNameCandidateCount { get; init; }
    public int RejectedCount { get; init; }
    public int UnavailableCount { get; init; }
}

public sealed record AirportMappingCoverageAirport
{
    public string AirportRecordId { get; init; } = string.Empty;
    public string AirportName { get; init; } = string.Empty;
    public string ProvinceOrMunicipality { get; init; } = string.Empty;
    public string CaacRegion { get; init; } = string.Empty;
    public string MatchStatus { get; init; } = string.Empty;
    public string DecisionReason { get; init; } = string.Empty;
    public int CandidateCount { get; init; }
    public List<string> CandidateFacilityKeys { get; init; } = [];
    public string? SelectedFacilityKey { get; init; }
}

public sealed record AirportMappingFollowUp(
    string AirportRecordId,
    string AirportName,
    string MatchStatus,
    string SceneStatus,
    string ActionCode,
    string Action,
    List<string> MissingGeometry);
