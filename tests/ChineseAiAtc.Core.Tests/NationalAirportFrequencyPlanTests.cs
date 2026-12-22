using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class NationalAirportFrequencyPlanTests
{
    private static FrequencyPlan LoadPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));

    private static AirportCatalog LoadCatalog() =>
        AirportCatalogJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json")));

    [TestMethod]
    public void Airports_UseProjectRecordKeysAndHaveSixLogicalPositions()
    {
        var plan = LoadPlan();
        var catalog = LoadCatalog();

        Assert.AreEqual(270, plan.Airports.Count);
        CollectionAssert.AreEqual(
            catalog.AirportRecords.Select(airport => airport.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            plan.Airports.Select(airport => airport.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray());
        foreach (var airport in plan.Airports)
        {
            Assert.AreEqual(airport.Id, airport.AirportRecordId);
            Assert.IsTrue(string.IsNullOrEmpty(airport.SimAirportIdent));
            var positions = new[]
            {
                airport.Positions.ClearanceDelivery,
                airport.Positions.Ground,
                airport.Positions.Apron,
                airport.Positions.Tower,
                airport.Positions.Departure,
                airport.Positions.Approach
            };
            Assert.IsTrue(positions.All(position => position is not null));
            foreach (var position in positions)
            {
                Assert.IsTrue(position!.Enabled);
                Assert.AreEqual(25m, position.Frequency.SpacingKHz);
                Assert.AreEqual(RadioUnit.COM1, position.Frequency.RadioUnit);
                Assert.IsTrue(FrequencyPlanValidator.IsValidFrequencyAssignment(
                    position.Frequency, out var error), error);
            }

            var apron = airport.Positions.Apron!;
            var ground = airport.Positions.Ground!;
            Assert.AreEqual(ground.Frequency.FrequencyMHz, apron.Frequency.FrequencyMHz);
            CollectionAssert.AreEqual(new[] { ground.Id }, apron.CombinedWithPositionIds);
            CollectionAssert.AreEqual(new[] { apron.Id }, ground.CombinedWithPositionIds);
        }

        Assert.AreEqual(1620, plan.Airports.Sum(airport => 6));
        Assert.AreEqual(1350, plan.Airports.Sum(airport => 5));
    }

    [TestMethod]
    public void AirportFrequencies_AreUniqueWithinEachRegionByCommunicationGroup()
    {
        var plan = LoadPlan();
        var cityRegion = plan.Cities.ToDictionary(city => city.Id, city => city.RegionId);
        var frequenciesByRegion = plan.Cities
            .SelectMany(city => city.AccSectors
                .Where(sector => sector.Enabled)
                .Select(sector => (city.RegionId, sector.Frequency.FrequencyMHz)))
            .ToList();

        foreach (var airport in plan.Airports)
        {
            var region = cityRegion[airport.CityId];
            var airportFrequencies = new[]
                {
                    airport.Positions.ClearanceDelivery,
                    airport.Positions.Ground,
                    airport.Positions.Apron,
                    airport.Positions.Tower,
                    airport.Positions.Departure,
                    airport.Positions.Approach
                }
                .Where(position => position is { Enabled: true })
                .Select(position => position!.Frequency.FrequencyMHz)
                .Distinct()
                .ToArray();
            Assert.AreEqual(5, airportFrequencies.Length, airport.Id);
            foreach (var frequency in airportFrequencies)
                frequenciesByRegion.Add((region, frequency));
        }

        foreach (var group in frequenciesByRegion.GroupBy(item => item.RegionId))
        {
            var frequencies = group.Select(item => item.FrequencyMHz).ToArray();
            Assert.AreEqual(
                frequencies.Length,
                frequencies.Distinct().Count(),
                $"duplicate enabled communication frequencies in {group.Key}");
        }
    }

    [TestMethod]
    public void AirportRoutes_LinkTerminalPositionsToCityAccAndCoverAllAirports()
    {
        var plan = LoadPlan();
        var routes = plan.HandoffRoutes
            .Select(route => (route.FromPositionId, route.ToPositionId))
            .ToHashSet();
        var cities = plan.Cities.ToDictionary(city => city.Id);

        foreach (var airport in plan.Airports)
        {
            var city = cities[airport.CityId];
            var acc = city.AccSectors.Single();
            var clearance = airport.Positions.ClearanceDelivery!;
            var ground = airport.Positions.Ground!;
            var apron = airport.Positions.Apron!;
            var tower = airport.Positions.Tower!;
            var departure = airport.Positions.Departure!;
            var approach = airport.Positions.Approach!;

            CollectionAssert.AreEqual(new[] { apron.Id }, clearance.HandoffTargetPositionIds);
            CollectionAssert.AreEqual(new[] { ground.Id }, apron.HandoffTargetPositionIds);
            CollectionAssert.AreEqual(new[] { tower.Id, apron.Id }, ground.HandoffTargetPositionIds);
            CollectionAssert.AreEqual(new[] { departure.Id, ground.Id }, tower.HandoffTargetPositionIds);
            CollectionAssert.AreEqual(new[] { acc.Id }, departure.HandoffTargetPositionIds);
            CollectionAssert.AreEqual(new[] { tower.Id }, approach.HandoffTargetPositionIds);

            Assert.IsTrue(routes.Contains((clearance.Id, apron.Id)));
            Assert.IsTrue(routes.Contains((apron.Id, ground.Id)));
            Assert.IsTrue(routes.Contains((ground.Id, tower.Id)));
            Assert.IsTrue(routes.Contains((ground.Id, apron.Id)));
            Assert.IsTrue(routes.Contains((tower.Id, departure.Id)));
            Assert.IsTrue(routes.Contains((tower.Id, ground.Id)));
            Assert.IsTrue(routes.Contains((departure.Id, acc.Id)));
            Assert.IsTrue(routes.Contains((acc.Id, approach.Id)));
            Assert.IsTrue(routes.Contains((approach.Id, tower.Id)));

            Assert.IsTrue(city.TerminalPositionIds.Contains(departure.Id));
            Assert.IsTrue(city.TerminalPositionIds.Contains(approach.Id));
        }

        Assert.IsTrue(plan.Cities.All(city => city.TerminalPositionIds.Count > 0));
        Assert.AreEqual(2964, plan.HandoffRoutes.Count);
    }
}
