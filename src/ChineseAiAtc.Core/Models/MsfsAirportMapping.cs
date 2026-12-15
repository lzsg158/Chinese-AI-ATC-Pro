namespace ChineseAiAtc.Core.Models;

public sealed record MsfsAirportMappingLedger
{
    public int SchemaVersion { get; init; } = 1;
    public string LedgerId { get; init; } = "chinese-ai-atc-msfs-airport-mapping";
    public string LedgerVersion { get; init; } = "0.1.0";
    public string Simulator { get; init; } = "Microsoft Flight Simulator 2024";
    public string MappingPolicy { get; init; } = "simulator-facility-evidence-only-no-inference";
    public string Status { get; init; } = "prepared-not-mapped";
    public int AirportCount { get; init; }
    public int VerifiedMatchCount { get; init; }
    public int PendingMatchCount { get; init; }
    public List<MsfsAirportMappingEntry> AirportMappings { get; init; } = [];
}

public sealed record MsfsAirportMappingEntry
{
    public string AirportRecordId { get; init; } = string.Empty;
    public string MatchStatus { get; init; } = "pending-msfs-data";
    public MsfsAirportFacilityReference? Facility { get; init; }
    public string SceneStatus { get; init; } = "not-verified";
    public MsfsAirportGeometryCapability Geometry { get; init; } = new();
    public MsfsAirportMappingEvidence? Evidence { get; init; }
}

public sealed record MsfsAirportFacilityReference
{
    public string Icao { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string AirportName { get; init; } = string.Empty;
    public string CityState { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double ElevationM { get; init; }
    public int Runways { get; init; }
    public int TaxiPoints { get; init; }
    public int TaxiPaths { get; init; }
    public int ParkingSpots { get; init; }
    public int TaxiNames { get; init; }
    public int Jetways { get; init; }
    public int Starts { get; init; }
    public int Approaches { get; init; }
}

public sealed record MsfsAirportGeometryCapability
{
    public string Runways { get; init; } = "unknown";
    public string TaxiwayNetwork { get; init; } = "unknown";
    public string Parking { get; init; } = "unknown";
    public string Jetways { get; init; } = "unknown";
}

public sealed record MsfsAirportMappingEvidence
{
    public string Source { get; init; } = "MSFS2024_SIMCONNECT";
    public string InventoryStatus { get; init; } = "complete";
    public string FacilityStatus { get; init; } = "complete";
    public string MatchMethod { get; init; } = "exact-normalized-name";
    public bool HumanReviewed { get; init; }
}

public sealed record MsfsAirportInventoryRecord
{
    public string Icao { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double ElevationM { get; init; }
    public int PacketIndex { get; init; }
    public int RowIndex { get; init; }
    public string Key => $"{Icao.Trim().ToUpperInvariant()}|{Region.Trim().ToUpperInvariant()}";
}

public sealed record MsfsAirportFacilityRecord
{
    public string Icao { get; init; } = string.Empty;
    public string ReportedIcao { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string AirportName { get; init; } = string.Empty;
    public string CityState { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double ElevationM { get; init; }
    public int Runways { get; init; }
    public int TaxiPoints { get; init; }
    public int TaxiPaths { get; init; }
    public int ParkingSpots { get; init; }
    public int TaxiNames { get; init; }
    public int Jetways { get; init; }
    public int Starts { get; init; }
    public int Approaches { get; init; }
    public string Key => $"{Icao.Trim().ToUpperInvariant()}|{Region.Trim().ToUpperInvariant()}";
}

public sealed record MsfsAirportFacilityResult
{
    public string Icao { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public string Key => $"{Icao.Trim().ToUpperInvariant()}|{Region.Trim().ToUpperInvariant()}";
}

public sealed record MsfsAirportFacilityImportResult
{
    public string InventoryStatus { get; init; } = "missing";
    public int? InventoryReportedRows { get; init; }
    public int? InventoryValidRows { get; init; }
    public int? InventoryInvalidRows { get; init; }
    public int? InventoryRejectedPackets { get; init; }
    public List<MsfsAirportInventoryRecord> InventoryRecords { get; init; } = [];
    public List<MsfsAirportFacilityRecord> FacilityRecords { get; init; } = [];
    public List<MsfsAirportFacilityResult> FacilityResults { get; init; } = [];
    public List<string> Issues { get; init; } = [];

    public bool HasCompleteFacilityScan
    {
        get
        {
            if (Issues.Count != 0
                || !string.Equals(InventoryStatus, "complete", StringComparison.Ordinal)
                || InventoryRecords.Count == 0
                || InventoryReportedRows != InventoryRecords.Count
                || InventoryValidRows != InventoryRecords.Count
                || InventoryInvalidRows != 0
                || InventoryRejectedPackets != 0
                || InventoryRecords.Any(row => string.IsNullOrWhiteSpace(row.Icao) || string.IsNullOrWhiteSpace(row.Region)))
                return false;

            var inventoryKeys = InventoryRecords.Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (inventoryKeys.Count != InventoryRecords.Count) return false;

            var resultKeys = FacilityResults.Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (resultKeys.Count != FacilityResults.Count || !inventoryKeys.SetEquals(resultKeys)) return false;
            if (FacilityResults.Any(row => !string.Equals(row.Status, "complete", StringComparison.Ordinal))) return false;

            var facilityKeys = FacilityRecords.Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (facilityKeys.Count != FacilityRecords.Count || !inventoryKeys.SetEquals(facilityKeys)) return false;

            return FacilityRecords.All(row => !string.IsNullOrWhiteSpace(row.AirportName)
                && !row.AirportName.Contains('?') && !row.AirportName.Contains('\uFFFD'));
        }
    }
}

public sealed record AirportFacilityMatchSuggestion
{
    public string AirportRecordId { get; init; } = string.Empty;
    public string AirportName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? Icao { get; init; }
    public string? Region { get; init; }
    public string? FacilityName { get; init; }
    public string Reason { get; init; } = string.Empty;
}
