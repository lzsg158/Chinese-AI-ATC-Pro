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
    public void AirportTerminalFrequencies_AreUniqueWithinEachRegionByCommunicationGroup()
    {
        var plan = LoadPlan();
        var cityRegion = plan.Cities.ToDictionary(city => city.Id, city => city.RegionId);
        var frequenciesByRegion = new List<(string RegionId, decimal FrequencyMHz)>();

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
            var acc = city.AccSectors.Single(sector => sector.Id == $"ACC-{city.Id}");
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
        Assert.AreEqual(7418, plan.HandoffRoutes.Count);
        var sectorIds = cities.Values.SelectMany(city => city.AccSectors)
            .Select(sector => sector.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.AreEqual(2430, plan.HandoffRoutes.Count(route =>
            !(sectorIds.Contains(route.FromPositionId) && sectorIds.Contains(route.ToPositionId))));
    }

    private static readonly decimal[] ReservedFrequencies =
    {
        121.500m,
        122.800m,
        123.450m,
        126.500m,
        126.600m,
        126.700m,
        126.800m,
        126.900m,
        127.000m,
        127.100m
    };

    [TestMethod]
    public void PlanStructure_IsPreservedAfterFrequencyReauthoring()
    {
        var plan = LoadPlan();
        var sectors = plan.Cities.SelectMany(city => city.AccSectors).ToArray();

        Assert.AreEqual(2, plan.SchemaVersion);
        Assert.AreEqual("CN-SIM-FREQ-PLAN", plan.PlanId);
        Assert.AreEqual("0.6.0", plan.PlanVersion);
        Assert.AreEqual("project-authored-fictional", plan.Origin);
        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero),
            plan.UpdatedAt);
        Assert.AreEqual(7, plan.Regions.Count);
        Assert.AreEqual(7, plan.Regions.Select(region => region.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.AreEqual(267, plan.Cities.Count);
        Assert.AreEqual(267, plan.Cities.Select(city => city.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.AreEqual(548, sectors.Length);
        Assert.AreEqual(548, sectors.Select(sector => sector.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.AreEqual(7, plan.Cities.Count(city => city.AccSectors.Count == 4));
        Assert.AreEqual(260, plan.Cities.Count(city => city.AccSectors.Count == 2));
        Assert.AreEqual(270, plan.Airports.Count);
        Assert.AreEqual(270, plan.Airports.Select(airport => airport.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.AreEqual(270, plan.Airports
            .Select(airport => airport.AirportRecordId)
            .Where(id => !string.IsNullOrEmpty(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count());
        Assert.AreEqual(1620, plan.Airports.Sum(airport => 6));
        Assert.AreEqual(1350, plan.Airports.Sum(airport => 5));
        foreach (var city in plan.Cities)
        {
            var primaryId = $"ACC-{city.Id}";
            Assert.IsTrue(city.AccSectors.Any(sector => sector.Id == primaryId));
            for (var index = 1; index < city.AccSectors.Count; index++)
                Assert.AreEqual($"ACC-{city.Id}-S{index + 1}", city.AccSectors[index].Id);
        }
        Assert.AreEqual(7418, plan.HandoffRoutes.Count);
    }

    [TestMethod]
    public void AirportAndAccFrequencies_UseRoleBandsAndNeverReservedChannels()
    {
        var plan = LoadPlan();

        foreach (var airport in plan.Airports)
        {
            var clearance = airport.Positions.ClearanceDelivery!;
            var ground = airport.Positions.Ground!;
            var apron = airport.Positions.Apron!;
            var tower = airport.Positions.Tower!;
            var departure = airport.Positions.Departure!;
            var approach = airport.Positions.Approach!;

            AssertBand(tower.Frequency, 118.000m, 119.475m, $"{airport.Id} tower");
            AssertBand(ground.Frequency, 119.500m, 120.975m, $"{airport.Id} ground");
            AssertBand(apron.Frequency, 119.500m, 120.975m, $"{airport.Id} apron");
            AssertBand(clearance.Frequency, 121.000m, 122.475m, $"{airport.Id} clearance");
            AssertBand(departure.Frequency, 122.500m, 123.975m, $"{airport.Id} departure");
            AssertBand(approach.Frequency, 124.000m, 129.975m, $"{airport.Id} approach");
            Assert.AreEqual(ground.Frequency.FrequencyMHz, apron.Frequency.FrequencyMHz, airport.Id);
            Assert.AreEqual(5, new[]
            {
                clearance.Frequency.FrequencyMHz,
                ground.Frequency.FrequencyMHz,
                tower.Frequency.FrequencyMHz,
                departure.Frequency.FrequencyMHz,
                approach.Frequency.FrequencyMHz
            }.Distinct().Count(), airport.Id);
        }

        var accFrequencies = new List<decimal>();
        foreach (var sector in plan.Cities.SelectMany(city => city.AccSectors))
        {
            AssertBand(sector.Frequency, 130.000m, 136.975m, sector.Id);
            accFrequencies.Add(sector.Frequency.FrequencyMHz);
        }

        Assert.AreEqual(548, accFrequencies.Count);
        Assert.IsTrue(accFrequencies.Distinct().Count() < accFrequencies.Count,
            "non-adjacent ACC sectors may reuse frequencies");
        var primaryFrequencies = plan.Cities
            .Select(city => city.AccSectors.Single(sector => sector.Id == $"ACC-{city.Id}").Frequency.FrequencyMHz)
            .ToArray();
        Assert.AreEqual(267, primaryFrequencies.Length);
        Assert.AreEqual(267, primaryFrequencies.Distinct().Count());
        Assert.AreEqual(130.000m, accFrequencies.Min());
        Assert.IsTrue(accFrequencies.Max() <= 136.975m);
    }

    [TestMethod]
    public void SortedAirportAndCityFrequencies_AreNotSequentiallyIncreasing()
    {
        var plan = LoadPlan();
        var accByCityId = plan.Cities
            .OrderBy(city => city.Id, StringComparer.Ordinal)
            .Select(city => city.AccSectors.Single(sector => sector.Id == $"ACC-{city.Id}").Frequency.FrequencyMHz)
            .ToArray();
        Assert.IsFalse(
            IsStrictlyIncreasing(accByCityId),
            "ACC frequencies must not increase sequentially in city-ID order");

        var roles = new (string Name, Func<FrequencyAirport, decimal> Frequency)[]
        {
            ("tower", airport => airport.Positions.Tower!.Frequency.FrequencyMHz),
            ("ground", airport => airport.Positions.Ground!.Frequency.FrequencyMHz),
            ("clearance", airport => airport.Positions.ClearanceDelivery!.Frequency.FrequencyMHz),
            ("departure", airport => airport.Positions.Departure!.Frequency.FrequencyMHz),
            ("approach", airport => airport.Positions.Approach!.Frequency.FrequencyMHz)
        };
        foreach (var role in roles)
        {
            var sortedFrequencies = plan.Airports
                .OrderBy(airport => airport.Id, StringComparer.Ordinal)
                .Select(role.Frequency)
                .ToArray();
            Assert.IsFalse(
                IsStrictlyIncreasing(sortedFrequencies),
                $"{role.Name} frequencies must not increase sequentially in airport-ID order");
        }
    }

    private static void AssertBand(
        FrequencyAssignment assignment,
        decimal minimumMHz,
        decimal maximumMHz,
        string label)
    {
        Assert.AreEqual(25m, assignment.SpacingKHz, $"{label} spacing");
        Assert.AreEqual(RadioUnit.COM1, assignment.RadioUnit, $"{label} radio unit");
        Assert.AreEqual(
            0m,
            (assignment.FrequencyMHz * 1000m) % 25m,
            $"{label} must be on the 25 kHz raster");
        Assert.IsTrue(
            assignment.FrequencyMHz >= minimumMHz && assignment.FrequencyMHz <= maximumMHz,
            $"{label} frequency {assignment.FrequencyMHz} is outside {minimumMHz:F3}-{maximumMHz:F3}");
        Assert.IsFalse(
            ReservedFrequencies.Contains(assignment.FrequencyMHz),
            $"{label} uses reserved frequency {assignment.FrequencyMHz:F3}");
    }

    private static bool IsStrictlyIncreasing(IReadOnlyList<decimal> values)
    {
        if (values.Count < 2)
            return true;
        for (var index = 1; index < values.Count; index++)
        {
            if (values[index] <= values[index - 1])
                return false;
        }

        return true;
    }
}
