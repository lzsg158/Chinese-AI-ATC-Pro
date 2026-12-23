using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AirportGeometryCapabilityValidatorTests
{
    private static MsfsAirportFacilityReference Facility() => new()
    {
        Icao = "ZXXX",
        Region = "ZB",
        AirportName = "测试机场",
        Country = "China",
        Latitude = 39.9,
        Longitude = 116.4,
        ElevationM = 35,
        Runways = 2,
        TaxiPoints = 40,
        TaxiPaths = 55,
        Aprons = 3,
        ParkingSpots = 20,
        TaxiNames = 12,
        Jetways = 8,
        Starts = 4,
        Approaches = 6
    };

    private static MsfsAirportMappingEntry Verified(MsfsAirportFacilityReference facility) => new()
    {
        AirportRecordId = "CN-APT-0001",
        MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch,
        Facility = facility,
        FacilityVerificationStatus = MsfsAirportFacilityVerificationStatuses.Verified,
        Geometry = MsfsAirportGeometryCapability.FromFacility(facility)
    };

    [TestMethod]
    public void PendingEntry_StaysUnknown_NothingInvented()
    {
        var assessment = AirportGeometryCapabilityValidator.Assess(
            new MsfsAirportMappingEntry { AirportRecordId = "CN-APT-0001" });
        Assert.AreEqual(AirportGeometryGrades.Unknown, assessment.Overall);
        Assert.AreEqual(AirportGeometryGrades.Unknown, assessment.Runways);
        Assert.AreEqual(0, assessment.Issues.Count);
    }

    [TestMethod]
    public void CompleteVerifiedGeometry_GradesReadable()
    {
        var assessment = AirportGeometryCapabilityValidator.Assess(Verified(Facility()));
        Assert.AreEqual(AirportGeometryGrades.Readable, assessment.Overall);
        Assert.AreEqual(AirportGeometryGrades.Readable, assessment.TaxiwayNetwork);
        Assert.AreEqual(0, assessment.Issues.Count);
    }

    [TestMethod]
    public void MissingApronData_GradesApronsUnknown_OverallPartial()
    {
        var assessment = AirportGeometryCapabilityValidator.Assess(
            Verified(Facility() with { Aprons = null }));
        Assert.AreEqual(AirportGeometryGrades.Unknown, assessment.Aprons);
        Assert.AreEqual(AirportGeometryGrades.Partial, assessment.Overall);
    }

    [TestMethod]
    public void ConflictingCounts_DowngradeWithIssues()
    {
        var assessment = AirportGeometryCapabilityValidator.Assess(
            Verified(Facility() with { TaxiPoints = 0, ParkingSpots = 0 }));
        Assert.IsTrue(assessment.Issues.Contains("TAXI_PATHS_WITHOUT_NODES"));
        Assert.IsTrue(assessment.Issues.Contains("JETWAYS_WITHOUT_PARKING"));
        Assert.AreEqual(AirportGeometryGrades.Partial, assessment.Overall);
        Assert.AreNotEqual(AirportGeometryGrades.Readable, assessment.Parking);
    }

    [TestMethod]
    public void InvalidCoordinates_NeverReadable()
    {
        foreach (var facility in new[]
        {
            Facility() with { Latitude = 91 },
            Facility() with { Longitude = double.NaN },
            Facility() with { Latitude = 0, Longitude = 0 }
        })
        {
            var assessment = AirportGeometryCapabilityValidator.Assess(Verified(facility));
            Assert.AreNotEqual(AirportGeometryGrades.Readable, assessment.Overall);
            Assert.IsTrue(assessment.Issues.Count > 0);
        }
    }

    [TestMethod]
    public void NegativeCounts_AreFlagged()
    {
        var assessment = AirportGeometryCapabilityValidator.Assess(
            Verified(Facility() with { Runways = -1 }));
        Assert.IsTrue(assessment.Issues.Contains("NEGATIVE_GEOMETRY_COUNT:runways"));
        Assert.AreNotEqual(AirportGeometryGrades.Readable, assessment.Runways);
    }

    [TestMethod]
    public void LedgerAssessment_270Pending_AllUnknown()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json");
        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(path));
        var ledger = MsfsAirportMappingLedgerFactory.CreateEmpty(catalog);

        var assessments = AirportGeometryCapabilityValidator.AssessLedger(ledger);
        Assert.AreEqual(270, assessments.Count);
        Assert.IsTrue(assessments.All(item =>
            item.Overall == AirportGeometryGrades.Unknown));
    }
}
