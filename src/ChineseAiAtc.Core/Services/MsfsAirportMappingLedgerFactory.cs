using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public static class MsfsAirportMappingLedgerJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static MsfsAirportMappingLedger Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<MsfsAirportMappingLedger>(json, Options)
            ?? throw new JsonException("MSFS airport mapping ledger JSON produced a null document.");
    }

    public static string Serialize(MsfsAirportMappingLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        return JsonSerializer.Serialize(ledger, Options);
    }
}

public static class MsfsAirportMappingLedgerFactory
{
    public static MsfsAirportMappingLedger CreateEmpty(AirportCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var entries = catalog.AirportRecords.Select(airport => new MsfsAirportMappingEntry
        {
            AirportRecordId = airport.Id,
            MatchStatus = "pending-msfs-data",
            Facility = null,
            SceneStatus = "not-verified",
            Geometry = new MsfsAirportGeometryCapability(),
            Evidence = null
        }).ToList();

        return new MsfsAirportMappingLedger
        {
            AirportCount = entries.Count,
            VerifiedMatchCount = 0,
            PendingMatchCount = entries.Count,
            Status = "prepared-not-mapped",
            AirportMappings = entries
        };
    }
}

public static class MsfsAirportMappingLedgerValidator
{
    private static readonly HashSet<string> MatchStatuses = new(StringComparer.Ordinal)
    {
        "pending-msfs-data", "suggested-needs-review", "verified-match",
        "ambiguous", "no-match", "unavailable"
    };

    private static readonly HashSet<string> SceneStatuses = new(StringComparer.Ordinal)
    {
        "not-verified", "default-scenery-verified", "third-party-scenery-verified",
        "facility-only", "not-installed", "unavailable"
    };

    private static readonly HashSet<string> GeometryStatuses = new(StringComparer.Ordinal)
    {
        "unknown", "records-present", "no-records", "partial"
    };

    public static IReadOnlyList<string> Validate(MsfsAirportMappingLedger ledger, AirportCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(catalog);

        var issues = new List<string>();
        if (ledger.SchemaVersion != 1) issues.Add("UNSUPPORTED_SCHEMA_VERSION");
        if (ledger.LedgerId != "chinese-ai-atc-msfs-airport-mapping") issues.Add("INVALID_LEDGER_ID");
        if (ledger.Simulator != "Microsoft Flight Simulator 2024") issues.Add("INVALID_SIMULATOR");
        if (ledger.MappingPolicy != "simulator-facility-evidence-only-no-inference") issues.Add("INVALID_MAPPING_POLICY");
        if (ledger.Status is not ("prepared-not-mapped" or "mapping-in-progress" or "mapping-review-required" or "complete"))
            issues.Add("INVALID_LEDGER_STATUS");

        var expectedIds = catalog.AirportRecords.Select(airport => airport.Id).ToHashSet(StringComparer.Ordinal);
        var actualIds = ledger.AirportMappings.Select(entry => entry.AirportRecordId).ToList();

        if (ledger.AirportCount != catalog.AirportRecords.Count)
            issues.Add("AIRPORT_COUNT_MISMATCH");
        if (ledger.VerifiedMatchCount != ledger.AirportMappings.Count(entry => entry.MatchStatus == "verified-match"))
            issues.Add("VERIFIED_MATCH_COUNT_MISMATCH");
        if (ledger.PendingMatchCount != ledger.AirportMappings.Count(entry => entry.MatchStatus == "pending-msfs-data"))
            issues.Add("PENDING_MATCH_COUNT_MISMATCH");
        if (actualIds.Count != expectedIds.Count || actualIds.Distinct(StringComparer.Ordinal).Count() != actualIds.Count
            || !expectedIds.SetEquals(actualIds))
            issues.Add("AIRPORT_RECORD_COVERAGE_MISMATCH");

        foreach (var entry in ledger.AirportMappings)
        {
            if (!MatchStatuses.Contains(entry.MatchStatus))
                issues.Add($"INVALID_MATCH_STATUS:{entry.AirportRecordId}");
            if (!SceneStatuses.Contains(entry.SceneStatus))
                issues.Add($"INVALID_SCENE_STATUS:{entry.AirportRecordId}");

            if (entry.MatchStatus is "verified-match" or "suggested-needs-review")
            {
                if (entry.Facility is null)
                    issues.Add($"FACILITY_REQUIRED:{entry.AirportRecordId}");
            }
            else if (entry.Facility is not null)
            {
                issues.Add($"UNCONFIRMED_FACILITY_MUST_NOT_BE_STORED:{entry.AirportRecordId}");
            }

            if (entry.MatchStatus == "verified-match" && (entry.Evidence is null || !entry.Evidence.HumanReviewed))
                issues.Add($"HUMAN_REVIEW_EVIDENCE_REQUIRED:{entry.AirportRecordId}");

            if (!GeometryStatuses.Contains(entry.Geometry.Runways)
                || !GeometryStatuses.Contains(entry.Geometry.TaxiwayNetwork)
                || !GeometryStatuses.Contains(entry.Geometry.Parking)
                || !GeometryStatuses.Contains(entry.Geometry.Jetways))
                issues.Add($"INVALID_GEOMETRY_STATUS:{entry.AirportRecordId}");

            if (entry.SceneStatus is "default-scenery-verified" or "third-party-scenery-verified" or "facility-only"
                && entry.MatchStatus != "verified-match")
                issues.Add($"SCENE_VERIFICATION_REQUIRES_VERIFIED_FACILITY:{entry.AirportRecordId}");
        }

        return issues;
    }
}
