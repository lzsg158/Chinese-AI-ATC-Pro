using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class NationalAccBackboneTests
{
    private static string BaseDirectory => AppContext.BaseDirectory;

    private static FrequencyPlan LoadPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(BaseDirectory, "data", "frequency-plan.json")));

    private static AirportCatalog LoadAirportCatalog() =>
        AirportCatalogJson.Deserialize(File.ReadAllText(
            Path.Combine(BaseDirectory, "data", "airport-catalog.json")));

    [TestMethod]
    public void AccBackbone_ProvidesAllSevenRegionsAndCoversEveryAirportWithProjectNodes()
    {
        var plan = LoadPlan();
        var airports = LoadAirportCatalog().AirportRecords;
        using var candidatesDocument = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(BaseDirectory, "data", "city-node-candidates.json")));

        var candidates = candidatesDocument.RootElement.GetProperty("candidates")
            .EnumerateArray()
            .Select(item => new
            {
                Id = item.GetProperty("id").GetString()!,
                Name = item.GetProperty("displayName").GetString()!,
                AirportIds = item.GetProperty("seedAirportRecordIds")
                    .EnumerateArray().Select(id => id.GetString()!).ToArray()
            })
            .ToArray();
        var linkedAirportIds = candidates.SelectMany(candidate => candidate.AirportIds)
            .ToHashSet(StringComparer.Ordinal);

        Assert.AreEqual(7, plan.Regions.Count);
        Assert.AreEqual(267, plan.Cities.Count);
        Assert.AreEqual(270, airports.Count);
        Assert.AreEqual(270, plan.Airports.Count);
        Assert.AreEqual(270, plan.Airports.Select(airport => airport.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var cityIds = plan.Cities.Select(city => city.Id).ToHashSet(StringComparer.Ordinal);
        Assert.AreEqual(plan.Cities.Count, cityIds.Count);
        foreach (var region in plan.Regions)
        {
            Assert.IsTrue(region.CityIds.Count > 0, $"region {region.Id} must have city nodes");
            foreach (var cityId in region.CityIds)
                Assert.IsTrue(cityIds.Contains(cityId), $"region {region.Id} references unknown city {cityId}");
        }

        foreach (var candidate in candidates)
        {
            var city = plan.Cities.SingleOrDefault(item => item.Id == candidate.Id);
            Assert.IsNotNull(city, $"candidate city {candidate.Id} is missing from the plan");
            Assert.AreEqual(candidate.Name, city.Name);
            Assert.AreEqual(1, city.AccSectors.Count);
        }

        var serviceAirports = airports.Where(airport => !linkedAirportIds.Contains(airport.Id)).ToArray();
        Assert.AreEqual(88, linkedAirportIds.Count);
        Assert.AreEqual(182, serviceAirports.Length);
        foreach (var airport in serviceAirports)
        {
            var suffix = airport.Id["CN-APT-".Length..];
            var city = plan.Cities.SingleOrDefault(item => item.Id == $"CN-CITY-SVC-{suffix}");
            Assert.IsNotNull(city, $"service area for {airport.Id} is missing");
            Assert.AreEqual($"{airport.AirportName}服务区", city.Name);
            Assert.AreEqual(1, city.AccSectors.Count);
            Assert.IsTrue(plan.Regions.Any(region =>
                region.CityIds.Contains(city.Id, StringComparer.Ordinal)),
                $"service area {city.Id} is not assigned to a region");
        }
    }

    [TestMethod]
    public void AccBackbone_FrequenciesAreValidOnRasterAndUnique()
    {
        var plan = LoadPlan();
        var sectors = plan.Cities.SelectMany(city => city.AccSectors).ToArray();

        Assert.AreEqual(267, sectors.Length);
        Assert.AreEqual(267, sectors.Select(sector => sector.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var sector in sectors)
        {
            Assert.IsTrue(sector.Enabled);
            Assert.AreEqual(25m, sector.Frequency.SpacingKHz);
            Assert.AreEqual(RadioUnit.COM1, sector.Frequency.RadioUnit);
            Assert.IsTrue(FrequencyPlanValidator.IsValidFrequencyAssignment(
                sector.Frequency, out var error), error);
        }

        var frequencies = sectors.Select(sector => sector.Frequency.FrequencyMHz).ToArray();
        Assert.AreEqual(267, frequencies.Distinct().Count());
        Assert.AreEqual(130.000m, frequencies.Min());
        Assert.AreEqual(136.650m, frequencies.Max());
    }

    [TestMethod]
    public void AccBackbone_HandoffGraphIsConnectedAndTargetsHaveRoutes()
    {
        var plan = LoadPlan();
        var sectors = plan.Cities.SelectMany(city => city.AccSectors)
            .ToDictionary(sector => sector.Id, StringComparer.OrdinalIgnoreCase);
        var adjacency = sectors.Keys.ToDictionary(
            id => id,
            _ => new List<string>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var route in plan.HandoffRoutes)
        {
            if (!sectors.ContainsKey(route.FromPositionId)
                || !sectors.ContainsKey(route.ToPositionId))
                continue;
            adjacency[route.FromPositionId].Add(route.ToPositionId);
        }

        foreach (var sector in sectors.Values)
        {
            foreach (var target in sector.HandoffTargetSectorIds)
            {
                Assert.IsTrue(sectors.ContainsKey(target));
                Assert.IsTrue(plan.HandoffRoutes.Any(route =>
                    string.Equals(route.FromPositionId, sector.Id, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(route.ToPositionId, target, StringComparison.OrdinalIgnoreCase)));
            }
        }

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        var start = sectors.Keys.First();
        visited.Add(start);
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var next in adjacency[current])
                if (visited.Add(next))
                    queue.Enqueue(next);
        }

        Assert.AreEqual(sectors.Count, visited.Count);
        Assert.AreEqual(534, plan.HandoffRoutes.Count(route =>
            sectors.ContainsKey(route.FromPositionId) && sectors.ContainsKey(route.ToPositionId)));
        Assert.AreEqual(2964, plan.HandoffRoutes.Count);
    }

    [TestMethod]
    public void AccBackbone_ValidatorHasNoIssuesForFullPlan()
    {
        var plan = LoadPlan();

        var result = new FrequencyPlanValidator().Validate(plan);

        Assert.AreEqual(0, result.ErrorCount, string.Join("; ", result.Issues.Select(issue => $"{issue.Code}: {issue.Message}")));
        Assert.AreEqual(0, result.WarningCount);
        Assert.AreEqual(0, result.Issues.Count);
    }
}
