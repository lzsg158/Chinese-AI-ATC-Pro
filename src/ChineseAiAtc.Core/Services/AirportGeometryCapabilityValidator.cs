using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Offline geometry capability validation and grading (R17.03).
/// Coordinates, counts and cross-field consistency are checked fail-closed:
/// missing or conflicting geometry is graded unknown/partial, never
/// invented or upgraded. Only a verified facility reference can be graded
/// readable; pending entries stay unknown.
/// </summary>
public static class AirportGeometryCapabilityValidator
{
    public static AirportGeometryCapabilityAssessment Assess(MsfsAirportMappingEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var issues = new List<string>();

        if (entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch
            || entry.Facility is null)
        {
            if (entry.Facility is not null
                && entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch)
                issues.Add("GEOMETRY_WITHOUT_VERIFIED_FACILITY");
            return new AirportGeometryCapabilityAssessment
            {
                AirportRecordId = entry.AirportRecordId,
                Issues = issues
            };
        }

        var facility = entry.Facility;
        if (!double.IsFinite(facility.Latitude) || facility.Latitude is < -90 or > 90)
            issues.Add("INVALID_FACILITY_LATITUDE");
        if (!double.IsFinite(facility.Longitude) || facility.Longitude is < -180 or > 180)
            issues.Add("INVALID_FACILITY_LONGITUDE");
        if (!double.IsFinite(facility.ElevationM))
            issues.Add("INVALID_FACILITY_ELEVATION");
        if (facility.Latitude == 0 && facility.Longitude == 0)
            issues.Add("FACILITY_COORDINATES_UNSET");

        var counts = new Dictionary<string, int>
        {
            ["runways"] = facility.Runways,
            ["taxiPoints"] = facility.TaxiPoints,
            ["taxiPaths"] = facility.TaxiPaths,
            ["parkingSpots"] = facility.ParkingSpots,
            ["taxiNames"] = facility.TaxiNames,
            ["jetways"] = facility.Jetways,
            ["starts"] = facility.Starts,
            ["approaches"] = facility.Approaches
        };
        foreach (var (name, value) in counts)
            if (value < 0)
                issues.Add($"NEGATIVE_GEOMETRY_COUNT:{name}");
        if (facility.Aprons is < 0)
            issues.Add("NEGATIVE_GEOMETRY_COUNT:aprons");

        // Cross-field consistency: paths need nodes, names need paths,
        // jetways/starts need parking/runway context. Conflicts downgrade.
        if (facility.TaxiPaths > 0 && facility.TaxiPoints == 0)
            issues.Add("TAXI_PATHS_WITHOUT_NODES");
        if (facility.TaxiNames > 0 && facility.TaxiPaths == 0)
            issues.Add("TAXI_NAMES_WITHOUT_PATHS");
        if (facility.Jetways > 0 && facility.ParkingSpots == 0)
            issues.Add("JETWAYS_WITHOUT_PARKING");
        if (facility.Starts > 0 && facility.Runways == 0)
            issues.Add("STARTS_WITHOUT_RUNWAYS");
        if (facility.Approaches > 0 && facility.Runways == 0)
            issues.Add("APPROACHES_WITHOUT_RUNWAYS");

        var coordinatesValid = !issues.Any(issue =>
            issue.StartsWith("INVALID_FACILITY_", StringComparison.Ordinal)
            || issue == "FACILITY_COORDINATES_UNSET");
        string Grade(bool present, bool conflicted) =>
            !coordinatesValid || conflicted
                ? AirportGeometryGrades.Partial
                : present ? AirportGeometryGrades.Readable : AirportGeometryGrades.Unknown;

        var runways = Grade(facility.Runways > 0,
            facility.Runways < 0
            || (facility.Starts > 0 && facility.Runways == 0)
            || (facility.Approaches > 0 && facility.Runways == 0));
        var taxiway = facility.TaxiPoints > 0 && facility.TaxiPaths > 0
            ? Grade(true, facility.TaxiNames > 0 && facility.TaxiPaths == 0)
            : facility.TaxiPoints > 0 || facility.TaxiPaths > 0
                ? AirportGeometryGrades.Partial
                : AirportGeometryGrades.Unknown;
        var aprons = facility.Aprons is null
            ? AirportGeometryGrades.Unknown
            : Grade(facility.Aprons > 0, facility.Aprons < 0);
        var parking = Grade(facility.ParkingSpots > 0,
            facility.ParkingSpots < 0
            || (facility.Jetways > 0 && facility.ParkingSpots == 0));
        var jetways = Grade(facility.Jetways > 0,
            facility.Jetways < 0
            || (facility.Jetways > 0 && facility.ParkingSpots == 0));

        var grades = new[] { runways, taxiway, aprons, parking, jetways };
        var overall = issues.Count > 0
            ? AirportGeometryGrades.Partial
            : grades.All(grade => grade == AirportGeometryGrades.Readable)
                ? AirportGeometryGrades.Readable
                : grades.Any(grade => grade != AirportGeometryGrades.Unknown)
                    ? AirportGeometryGrades.Partial
                    : AirportGeometryGrades.Unknown;

        return new AirportGeometryCapabilityAssessment
        {
            AirportRecordId = entry.AirportRecordId,
            Runways = runways,
            TaxiwayNetwork = taxiway,
            Aprons = aprons,
            Parking = parking,
            Jetways = jetways,
            Overall = overall,
            Issues = issues
        };
    }

    /// <summary>Assesses every ledger row; counts always sum to the row total.</summary>
    public static IReadOnlyList<AirportGeometryCapabilityAssessment> AssessLedger(
        MsfsAirportMappingLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        return (ledger.AirportMappings ?? [])
            .Where(entry => entry is not null)
            .Select(Assess)
            .ToList();
    }
}
