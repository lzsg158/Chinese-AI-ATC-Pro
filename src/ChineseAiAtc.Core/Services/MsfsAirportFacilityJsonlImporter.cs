using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Reads the JSON-lines output produced by the MSFS 2024 SimConnect bridge.
/// Only complete airport facility requests are exposed as matchable evidence.
/// </summary>
public sealed class MsfsAirportFacilityJsonlImporter
{
    public MsfsAirportFacilityImportResult Import(string jsonl)
    {
        ArgumentNullException.ThrowIfNull(jsonl);

        var inventory = new List<MsfsAirportInventoryRecord>();
        var roots = new List<MsfsAirportFacilityRecord>();
        var facilityResults = new List<MsfsAirportFacilityResult>();
        var issues = new List<string>();
        var inventoryStatus = "missing";
        int? inventoryReportedRows = null;
        int? inventoryValidRows = null;
        int? inventoryInvalidRows = null;
        int? inventoryRejectedPackets = null;

        foreach (var rawLine in jsonl.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                using var document = JsonDocument.Parse(rawLine);
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    issues.Add("INVALID_JSON_LINE");
                    continue;
                }
                var type = ReadString(root, "type");

                switch (type)
                {
                    case "airportInventory":
                        if (!TryReadInventory(root, out var inventoryRow))
                            issues.Add("INVALID_AIRPORT_INVENTORY_ROW");
                        else
                            inventory.Add(inventoryRow);
                        break;

                    case "airportInventoryScope":
                        // A scoped candidate acquisition is not complete global
                        // facility evidence, even if every selected query succeeds.
                        issues.Add("SCOPED_CANDIDATE_SCAN_NOT_GLOBAL");
                        break;

                    case "airportInventoryResult":
                        var nextStatus = ReadString(root, "status");
                        if (nextStatus is not ("complete" or "partial" or "unavailable"))
                            issues.Add("INVALID_AIRPORT_INVENTORY_RESULT_STATUS");
                        else if (inventoryStatus != "missing")
                            issues.Add("DUPLICATE_AIRPORT_INVENTORY_RESULT");
                        else if (!TryReadInt(root, "reportedRows", out var reported)
                            || !TryReadInt(root, "validRows", out var valid)
                            || !TryReadInt(root, "invalidRows", out var invalid)
                            || !TryReadInt(root, "rejectedPackets", out var rejected))
                            issues.Add("INVALID_AIRPORT_INVENTORY_RESULT_COUNTS");
                        else
                        {
                            inventoryStatus = nextStatus;
                            inventoryReportedRows = reported;
                            inventoryValidRows = valid;
                            inventoryInvalidRows = invalid;
                            inventoryRejectedPackets = rejected;
                        }
                        break;

                    case "facility":
                        if (!string.Equals(ReadString(root, "kind"), "airport", StringComparison.Ordinal))
                            break;
                        if (!TryReadFacility(root, out var facilityRow))
                            issues.Add("INVALID_AIRPORT_FACILITY_ROOT");
                        else
                            roots.Add(facilityRow);
                        break;

                    case "facilityResult":
                        if (!TryReadFacilityResult(root, out var facilityResult))
                            issues.Add("INVALID_AIRPORT_FACILITY_RESULT");
                        else
                            facilityResults.Add(facilityResult);
                        break;
                }
            }
            catch (JsonException)
            {
                issues.Add("INVALID_JSON_LINE");
            }
        }

        if (inventoryStatus == "missing")
            issues.Add("AIRPORT_INVENTORY_RESULT_MISSING");


        // The world-wide inventory may omit Region even when the detailed airport
        // root supplies it. Resolve only when the ICAO is unique in all three
        // collections; never guess when repeated ICAOs make the key ambiguous.
        if (inventory.Any(row => string.IsNullOrWhiteSpace(row.Region)))
        {
            var byIcao = inventory.ToLookup(row => row.Icao, StringComparer.OrdinalIgnoreCase);
            var rootIcaos = roots.ToLookup(row => row.Icao, StringComparer.OrdinalIgnoreCase);
            var resultIndices = Enumerable.Range(0, facilityResults.Count)
                .ToLookup(index => facilityResults[index].Icao, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < inventory.Count; i++)
            {
                var row = inventory[i];
                if (!string.IsNullOrWhiteSpace(row.Region)
                    || byIcao[row.Icao].Count() != 1 || rootIcaos[row.Icao].Count() != 1
                    || resultIndices[row.Icao].Count() != 1)
                    continue;

                var resultIndex = resultIndices[row.Icao].Single();
                var result = facilityResults[resultIndex];
                var region = string.IsNullOrWhiteSpace(result.Region)
                    ? rootIcaos[row.Icao].Single().Region
                    : result.Region;
                if (string.IsNullOrWhiteSpace(region)) continue;

                inventory[i] = row with { Region = region };
                if (string.IsNullOrWhiteSpace(result.Region))
                    facilityResults[resultIndex] = result with { Region = region };
            }
        }

        if (inventory.GroupBy(row => row.Key, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            issues.Add("DUPLICATE_AIRPORT_INVENTORY_KEY");
        var resultKeys = facilityResults.Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (resultKeys.Count != facilityResults.Count)
            issues.Add("DUPLICATE_AIRPORT_FACILITY_RESULT");
        var rootsByKey = roots.ToLookup(row => row.Key, StringComparer.OrdinalIgnoreCase);
        if (rootsByKey.Count != roots.Count)
            issues.Add("DUPLICATE_AIRPORT_FACILITY_ROOT");

        var inventoryKeys = inventory.Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (facilityResults.Any(result => !inventoryKeys.Contains(result.Key))
            || roots.Any(root => !inventoryKeys.Contains(root.Key)))
            issues.Add("FACILITY_DETAIL_NOT_PRESENT_IN_INVENTORY");

        var completeFacilities = new List<MsfsAirportFacilityRecord>();
        foreach (var result in facilityResults.Where(row => row.Status == "complete" && inventoryKeys.Contains(row.Key)))
        {
            var matchingRoots = rootsByKey[result.Key];
            if (matchingRoots.Count() != 1)
            {
                issues.Add(matchingRoots.Count() == 0
                    ? "COMPLETE_FACILITY_RESULT_WITHOUT_AIRPORT_ROOT"
                    : "FACILITY_RESULT_HAS_MULTIPLE_AIRPORT_ROOTS");
                continue;
            }

            var facility = matchingRoots.Single();
            if (!string.Equals(facility.ReportedIcao, facility.Icao, StringComparison.OrdinalIgnoreCase))
            {
                issues.Add("FACILITY_REPORTED_ICAO_MISMATCH");
                continue;
            }

            completeFacilities.Add(facility);
        }

        foreach (var root in roots)
        {
            if (!resultKeys.Contains(root.Key))
                issues.Add("AIRPORT_FACILITY_RESULT_MISSING");
        }

        return new MsfsAirportFacilityImportResult
        {
            InventoryStatus = inventoryStatus,
            InventoryReportedRows = inventoryReportedRows,
            InventoryValidRows = inventoryValidRows,
            InventoryInvalidRows = inventoryInvalidRows,
            InventoryRejectedPackets = inventoryRejectedPackets,
            InventoryRecords = inventory,
            FacilityRecords = completeFacilities,
            FacilityResults = facilityResults,
            Issues = issues,
            SourceSha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jsonl)))
        };
    }

    private static bool TryReadInventory(JsonElement root, out MsfsAirportInventoryRecord record)
    {
        record = new MsfsAirportInventoryRecord();
        if (!string.Equals(ReadString(root, "source"), "MSFS2024_SIMCONNECT", StringComparison.Ordinal))
            return false;

        var icao = ReadString(root, "icao");
        var region = ReadString(root, "region");
        if (string.IsNullOrWhiteSpace(icao)
            || !TryReadDouble(root, "lat", out var latitude)
            || !TryReadDouble(root, "lon", out var longitude)
            || !TryReadDouble(root, "elevationM", out var elevation)
            || !TryReadInt(root, "packetIndex", out var packetIndex)
            || !TryReadInt(root, "rowIndex", out var rowIndex)
            || latitude is < -90 or > 90 || longitude is < -180 or > 180)
            return false;

        record = new MsfsAirportInventoryRecord
        {
            Icao = icao.Trim(),
            Region = region.Trim(),
            Latitude = latitude,
            Longitude = longitude,
            ElevationM = elevation,
            PacketIndex = packetIndex,
            RowIndex = rowIndex
        };
        return true;
    }

    private static bool TryReadFacility(JsonElement root, out MsfsAirportFacilityRecord record)
    {
        record = new MsfsAirportFacilityRecord();
        var icao = ReadString(root, "icao");
        var reportedIcao = ReadString(root, "reportedIcao");
        var region = ReadString(root, "region");

        if (string.IsNullOrWhiteSpace(icao) || string.IsNullOrWhiteSpace(reportedIcao)
            || !TryReadDouble(root, "lat", out var latitude)
            || !TryReadDouble(root, "lon", out var longitude)
            || !TryReadDouble(root, "elevationM", out var elevation)
            || !TryReadInt(root, "runways", out var runways)
            || !TryReadInt(root, "taxiPoints", out var taxiPoints)
            || !TryReadInt(root, "taxiPaths", out var taxiPaths)
            || !TryReadInt(root, "parkingSpots", out var parkingSpots)
            || !TryReadInt(root, "taxiNames", out var taxiNames)
            || !TryReadInt(root, "jetways", out var jetways)
            || !TryReadInt(root, "starts", out var starts)
            || !TryReadInt(root, "approaches", out var approaches)
            || latitude is < -90 or > 90 || longitude is < -180 or > 180
            || new[] { runways, taxiPoints, taxiPaths, parkingSpots, taxiNames, jetways, starts, approaches }.Any(value => value < 0))
            return false;

        int? aprons = null;
        if (root.TryGetProperty("aprons", out var apronValue) && apronValue.ValueKind != JsonValueKind.Null)
        {
            if (!TryReadInt(root, "aprons", out var count) || count < 0)
                return false;
            aprons = count;
        }

        record = new MsfsAirportFacilityRecord
        {
            Icao = icao.Trim(),
            ReportedIcao = reportedIcao.Trim(),
            Region = region.Trim(),
            AirportName = ReadString(root, "name64").Trim(),
            CityState = ReadString(root, "cityState").Trim(),
            Country = ReadString(root, "country").Trim(),
            Latitude = latitude,
            Longitude = longitude,
            ElevationM = elevation,
            Runways = runways,
            TaxiPoints = taxiPoints,
            TaxiPaths = taxiPaths,
            Aprons = aprons,
            ParkingSpots = parkingSpots,
            TaxiNames = taxiNames,
            Jetways = jetways,
            Starts = starts,
            Approaches = approaches
        };
        return true;
    }

    private static bool TryReadFacilityResult(JsonElement root, out MsfsAirportFacilityResult result)
    {
        result = new MsfsAirportFacilityResult();
        var icao = ReadString(root, "icao");
        var region = ReadString(root, "region");
        var status = ReadString(root, "status");
        if (string.IsNullOrWhiteSpace(icao)
            || status is not ("complete" or "partial" or "unavailable"))
            return false;

        result = new MsfsAirportFacilityResult
        {
            Icao = icao.Trim(),
            Region = region.Trim(),
            Status = status,
            Reason = ReadString(root, "reason")
        };
        return true;
    }

    private static string ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static bool TryReadDouble(JsonElement element, string propertyName, out double value)
    {
        value = 0;
        return element.TryGetProperty(propertyName, out var item)
            && item.ValueKind == JsonValueKind.Number
            && item.TryGetDouble(out value)
            && double.IsFinite(value);
    }

    private static bool TryReadInt(JsonElement element, string propertyName, out int value)
    {
        value = 0;
        return element.TryGetProperty(propertyName, out var item)
            && item.ValueKind == JsonValueKind.Number
            && item.TryGetInt32(out value);
    }
}

public static class AirportFacilityNameNormalizer
{
    public static bool IsReadable(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && !value.Contains('?')
        && !value.Contains('\uFFFD');

    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return string.Concat(value.Normalize(NormalizationForm.FormKC)
            .Where(char.IsLetterOrDigit)).ToUpperInvariant();
    }
}
