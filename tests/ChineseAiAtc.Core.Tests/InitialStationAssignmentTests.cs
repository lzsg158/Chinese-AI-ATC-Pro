using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class InitialStationAssignmentTests
{
    private static FrequencyPosition Position(string id, bool enabled = true) => new()
    {
        Id = id,
        DisplayName = id,
        Enabled = enabled,
        Frequency = new FrequencyAssignment { FrequencyMHz = 121.700m, Enabled = enabled }
    };

    private static FrequencyPlanCatalog Catalog(
        bool clearanceDelivery = true,
        bool groundEnabled = true,
        int accSectors = 1)
    {
        var sectors = Enumerable.Range(1, accSectors)
            .Select(index => new FrequencyAccSector
            {
                Id = $"city-acc-{index}",
                Name = $"区域{index}",
                Enabled = true,
                Frequency = new FrequencyAssignment { FrequencyMHz = 125.000m }
            })
            .ToList();
        return new FrequencyPlanCatalog(new FrequencyPlan
        {
            Cities =
            [
                new FrequencyCity
                {
                    Id = "city-1",
                    Name = "示例市",
                    RegionId = "region-1",
                    AccSectors = sectors
                }
            ],
            Airports =
            [
                new FrequencyAirport
                {
                    Id = "airport-1",
                    Name = "示例机场",
                    CityId = "city-1",
                    AirportRecordId = "REC-1",
                    Positions = new AirportFrequencyPositions
                    {
                        ClearanceDelivery = clearanceDelivery ? Position("apt-del") : null,
                        Ground = Position("apt-gnd", groundEnabled),
                        Tower = Position("apt-twr"),
                        Departure = Position("apt-dep"),
                        Approach = Position("apt-app")
                    }
                }
            ]
        });
    }

    [TestMethod]
    public void Resolve_ParkedPrefersClearanceDelivery()
    {
        var result = new InitialStationAssignmentService(Catalog())
            .Resolve(FlightPhase.Parked, "REC-1");

        Assert.AreEqual(InitialStationAssignmentStatus.Assigned, result.Status);
        Assert.AreEqual(AtcStation.ClearanceDelivery, result.Station);
        Assert.AreEqual("apt-del", result.PositionId);
        Assert.IsNotNull(result.Frequency);
    }

    [TestMethod]
    public void Resolve_ParkedWithoutDeliveryFallsBackToGround()
    {
        var result = new InitialStationAssignmentService(Catalog(clearanceDelivery: false))
            .Resolve(FlightPhase.Parked, "REC-1");

        Assert.AreEqual(AtcStation.Ground, result.Station);
    }

    [DataTestMethod]
    [DataRow(FlightPhase.Pushback, AtcStation.Ground)]
    [DataRow(FlightPhase.Taxi, AtcStation.Ground)]
    [DataRow(FlightPhase.Takeoff, AtcStation.Tower)]
    [DataRow(FlightPhase.Landing, AtcStation.Tower)]
    [DataRow(FlightPhase.Climb, AtcStation.Departure)]
    [DataRow(FlightPhase.Descent, AtcStation.Approach)]
    [DataRow(FlightPhase.Approach, AtcStation.Approach)]
    [DataRow(FlightPhase.GoAround, AtcStation.Approach)]
    [DataRow(FlightPhase.Cruise, AtcStation.Center)]
    public void Resolve_PhaseMapsToStation(FlightPhase phase, AtcStation expected)
    {
        var result = new InitialStationAssignmentService(Catalog()).Resolve(phase, "REC-1");

        Assert.AreEqual(InitialStationAssignmentStatus.Assigned, result.Status);
        Assert.AreEqual(expected, result.Station);
    }

    [TestMethod]
    public void Resolve_UnknownPhaseStaysUnassigned()
    {
        var result = new InitialStationAssignmentService(Catalog())
            .Resolve(FlightPhase.Unknown, "REC-1");

        Assert.AreEqual(InitialStationAssignmentStatus.UnassignedUnknownPhase, result.Status);
        Assert.AreEqual(AtcStation.Unknown, result.Station);
        Assert.IsNull(result.Frequency);
    }

    [TestMethod]
    public void Resolve_NoTrustedAirportStaysUnassigned()
    {
        var withCatalog = new InitialStationAssignmentService(Catalog())
            .Resolve(FlightPhase.Taxi, null);
        var withoutCatalog = new InitialStationAssignmentService()
            .Resolve(FlightPhase.Taxi, "REC-1");

        Assert.AreEqual(
            InitialStationAssignmentStatus.UnassignedNoTrustedAirport, withCatalog.Status);
        Assert.AreEqual(
            InitialStationAssignmentStatus.UnassignedNoTrustedAirport, withoutCatalog.Status);
    }

    [TestMethod]
    public void Resolve_AirportNotInPlanStaysUnassigned()
    {
        var result = new InitialStationAssignmentService(Catalog())
            .Resolve(FlightPhase.Taxi, "REC-UNKNOWN");

        Assert.AreEqual(
            InitialStationAssignmentStatus.UnassignedAirportNotInPlan, result.Status);
        Assert.AreEqual(AtcStation.Unknown, result.Station);
    }

    [TestMethod]
    public void Resolve_DisabledGroundStaysUnassigned()
    {
        var result = new InitialStationAssignmentService(
                Catalog(clearanceDelivery: false, groundEnabled: false))
            .Resolve(FlightPhase.Taxi, "REC-1");

        Assert.AreEqual(
            InitialStationAssignmentStatus.UnassignedPositionDisabled, result.Status);
    }

    [TestMethod]
    public void Resolve_MultiSectorCityUsesPrimaryAndDoesNotGuessOtherSectors()
    {
        var basePlan = Catalog(accSectors: 2).Plan;
        var city = basePlan.Cities[0];
        var primaryId = $"ACC-{city.Id}";
        var secondaryId = $"{primaryId}-S2";
        var primary = city.AccSectors[0] with
        {
            Id = primaryId,
            Name = "示例主扇区",
            Frequency = new FrequencyAssignment { FrequencyMHz = 130.000m, Enabled = true, RadioUnit = RadioUnit.COM1 }
        };
        var secondary = city.AccSectors[1] with
        {
            Id = secondaryId,
            Name = "示例第二扇区",
            Frequency = new FrequencyAssignment { FrequencyMHz = 130.025m, Enabled = true, RadioUnit = RadioUnit.COM1 }
        };
        var plan = basePlan with { Cities = [city with { AccSectors = [primary, secondary] }] };

        var assigned = new InitialStationAssignmentService(new FrequencyPlanCatalog(plan))
            .Resolve(FlightPhase.Cruise, "REC-1");
        Assert.AreEqual(InitialStationAssignmentStatus.Assigned, assigned.Status);
        Assert.AreEqual(primaryId, assigned.PositionId);
        Assert.AreEqual(130.000m, assigned.Frequency!.FrequencyMHz);
        Assert.IsTrue(assigned.Basis.Any(line => line.Contains("默认主扇区")));

        var primaryDisabledPlan = plan with
        {
            Cities =
            [
                city with
                {
                    AccSectors = [primary with { Enabled = false }, secondary]
                }
            ]
        };
        var disabled = new InitialStationAssignmentService(new FrequencyPlanCatalog(primaryDisabledPlan))
            .Resolve(FlightPhase.Cruise, "REC-1");
        Assert.AreEqual(InitialStationAssignmentStatus.UnassignedPositionDisabled, disabled.Status);
        Assert.AreEqual(AtcStation.Unknown, disabled.Station);

        var primaryMissingPlan = plan with
        {
            Cities =
            [
                city with
                {
                    AccSectors = [
                        primary with { Id = "ACC-NOT-PRIMARY" },
                        secondary
                    ]
                }
            ]
        };
        var missing = new InitialStationAssignmentService(new FrequencyPlanCatalog(primaryMissingPlan))
            .Resolve(FlightPhase.Cruise, "REC-1");
        Assert.AreEqual(InitialStationAssignmentStatus.UnassignedAmbiguousPosition, missing.Status);
        Assert.AreEqual(AtcStation.Unknown, missing.Station);
    }

    [TestMethod]
    public void Resolve_MultipleAccSectorsIsAmbiguous()
    {
        var result = new InitialStationAssignmentService(Catalog(accSectors: 2))
            .Resolve(FlightPhase.Cruise, "REC-1");

        Assert.AreEqual(
            InitialStationAssignmentStatus.UnassignedAmbiguousPosition, result.Status);
        Assert.AreEqual(AtcStation.Unknown, result.Station);
    }
}
