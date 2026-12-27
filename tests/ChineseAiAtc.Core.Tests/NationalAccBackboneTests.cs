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

        Assert.AreEqual(548, plan.Cities.Sum(city => city.AccSectors.Count));
        Assert.AreEqual(7, plan.Cities.Count(city => city.AccSectors.Count == 4));
        Assert.AreEqual(260, plan.Cities.Count(city => city.AccSectors.Count == 2));
        foreach (var candidate in candidates)
        {
            var city = plan.Cities.SingleOrDefault(item => item.Id == candidate.Id);
            Assert.IsNotNull(city, $"candidate city {candidate.Id} is missing from the plan");
            Assert.AreEqual(candidate.Name, city.Name);
            var primary = city.AccSectors.Single(item => item.Id == $"ACC-{city.Id}");
            Assert.IsTrue(primary.Enabled);
            Assert.IsFalse(string.IsNullOrWhiteSpace(primary.Name));
            Assert.IsTrue(city.AccSectors.Count is 2 or 4);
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
            Assert.AreEqual(2, city.AccSectors.Count);
            Assert.IsTrue(plan.Regions.Any(region =>
                region.CityIds.Contains(city.Id, StringComparer.Ordinal)),
                $"service area {city.Id} is not assigned to a region");
        }
    }

    [TestMethod]
    public void AccBackbone_FrequenciesAreValidOnRasterAndRespectAdjacencyConstraints()
    {
        var plan = LoadPlan();
        var sectors = plan.Cities.SelectMany(city => city.AccSectors).ToArray();
        var sectorById = sectors.ToDictionary(sector => sector.Id, StringComparer.OrdinalIgnoreCase);

        Assert.AreEqual(548, sectors.Length);
        Assert.AreEqual(548, sectors.Select(sector => sector.Id)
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
        Assert.AreEqual(130.000m, frequencies.Min());
        Assert.AreEqual(136.975m, frequencies.Max());
        Assert.IsTrue(frequencies.Distinct().Count() < sectors.Length,
            "548 ACC sectors exceed 280 channels, so non-adjacent reuse must occur");

        var primaryFrequencies = plan.Cities
            .Select(city => city.AccSectors[0].Frequency.FrequencyMHz)
            .ToArray();
        Assert.AreEqual(267, primaryFrequencies.Length);
        Assert.AreEqual(267, primaryFrequencies.Distinct().Count(),
            "267 primary ACC frequencies must stay globally unique");

        foreach (var city in plan.Cities)
        {
            var own = city.AccSectors.Select(sector => sector.Frequency.FrequencyMHz).ToArray();
            Assert.AreEqual(own.Length, own.Distinct().Count(), city.Id);
            foreach (var sector in city.AccSectors)
            {
                foreach (var adjacentId in sector.AdjacentSectorIds)
                {
                    Assert.IsTrue(sectorById.ContainsKey(adjacentId), $"{sector.Id} -> {adjacentId}");
                    Assert.AreNotEqual(
                        sector.Frequency.FrequencyMHz,
                        sectorById[adjacentId].Frequency.FrequencyMHz,
                        $"{sector.Id} and {adjacentId}");
                }
            }
        }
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

        var routeSet = plan.HandoffRoutes
            .Select(route => (route.FromPositionId, route.ToPositionId))
            .ToHashSet();
        var cityBySector = plan.Cities
            .SelectMany(city => city.AccSectors.Select(sector => (Id: sector.Id, CityId: city.Id)))
            .ToDictionary(item => item.Id, item => item.CityId, StringComparer.OrdinalIgnoreCase);
        var cityAdjacency = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var city in plan.Cities)
            cityAdjacency[city.Id] = plan.Cities
                .Where(other => other.AccSectors.Any(sector => sector.AdjacentSectorIds.Any(id => cityBySector.TryGetValue(id, out var cid) && cid == other.Id)))
                .Select(other => other.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var sector in sectors.Values)
        {
            var adjacent = sector.AdjacentSectorIds;
            Assert.AreEqual(adjacent.Count, adjacent.Distinct(StringComparer.OrdinalIgnoreCase).Count(), sector.Id);
            Assert.IsFalse(adjacent.Contains(sector.Id, StringComparer.OrdinalIgnoreCase), sector.Id);
            CollectionAssert.AreEquivalent(adjacent, sector.HandoffTargetSectorIds);
            var ownCity = cityBySector[sector.Id];
            foreach (var other in sectors.Values.Where(item => cityBySector[item.Id] == ownCity))
            {
                if (other.Id == sector.Id)
                    continue;
                Assert.IsTrue(adjacent.Contains(other.Id, StringComparer.OrdinalIgnoreCase),
                    $"{sector.Id} must be adjacent to same-city {other.Id}");
            }
            foreach (var target in adjacent)
            {
                Assert.IsTrue(sectors.ContainsKey(target));
                Assert.IsTrue(sectors[target].AdjacentSectorIds.Contains(sector.Id, StringComparer.OrdinalIgnoreCase),
                    $"adjacency must be symmetric: {sector.Id} <-> {target}");
                Assert.IsTrue(routeSet.Contains((sector.Id, target)), $"{sector.Id} -> {target}");
                Assert.IsTrue(plan.HandoffRoutes.Any(route =>
                    string.Equals(route.FromPositionId, sector.Id, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(route.ToPositionId, target, StringComparison.OrdinalIgnoreCase)));
                var targetCity = cityBySector[target];
                if (targetCity != ownCity)
                    Assert.IsTrue(cityAdjacency[ownCity].Contains(targetCity), $"{ownCity} <-> {targetCity}");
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
        Assert.AreEqual(4988, plan.HandoffRoutes.Count(route =>
            sectors.ContainsKey(route.FromPositionId) && sectors.ContainsKey(route.ToPositionId)));
        var primaryIds = plan.Cities.Select(city => city.AccSectors[0].Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var primaryToPrimary = plan.HandoffRoutes.Count(route =>
            primaryIds.Contains(route.FromPositionId) && primaryIds.Contains(route.ToPositionId));
        var nonAccRoutes = plan.HandoffRoutes.Count(route =>
            !(sectors.ContainsKey(route.FromPositionId) && sectors.ContainsKey(route.ToPositionId)));
        Assert.AreEqual(534, primaryToPrimary);
        Assert.AreEqual(2964, primaryToPrimary + nonAccRoutes,
            "the original 2964 route semantics (534 ACC + 2430 airport routes) must be preserved");
        Assert.AreEqual(7418, plan.HandoffRoutes.Count);
        Assert.AreEqual(7418, routeSet.Count);
    }

    [TestMethod]
    public void AccBackbone_PrimarySectorsPreserve2A1IdentityAndFrequencies()
    {
        var plan = LoadPlan();
        var lanzhou = plan.Cities.Single(city => city.Id == "CN-CITY-0043");
        var lanzhouPrimary = lanzhou.AccSectors.Single(sector => sector.Id == "ACC-CN-CITY-0043");
        Assert.AreEqual("兰州区调", lanzhouPrimary.Name);
        Assert.AreEqual(130.000m, lanzhouPrimary.Frequency.FrequencyMHz);

        foreach (var city in plan.Cities)
        {
            var primary = city.AccSectors[0];
            Assert.AreEqual($"ACC-{city.Id}", primary.Id);
            Assert.IsFalse(string.IsNullOrWhiteSpace(primary.Name));
            for (var index = 1; index < city.AccSectors.Count; index++)
            {
                var extra = city.AccSectors[index];
                Assert.AreEqual($"ACC-{city.Id}-S{index + 1}", extra.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(extra.Name));
                Assert.AreNotEqual(primary.Name, extra.Name);
            }
        }
        Assert.AreEqual(0, new FrequencyPlanValidator().Validate(plan).Issues.Count);
    }

    [TestMethod]
    public void AccBackbone_ShippedPlanMatchesDeterministicSha256()
    {
        var path = Path.Combine(BaseDirectory, "data", "frequency-plan.json");
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(path))).ToLowerInvariant();
        Assert.AreEqual(
            "fd1cc38a9b7fd27ee9ff12306456429c9fb8e6b3b0ed15d7fe0ce9379c7ecc45",
            hash);
    }

    [TestMethod]
    public void AccBackbone_ValidatorRejectsMultiSectorTopologyAndFrequencyViolations()
    {
        var plan = LoadPlan();
        var city = plan.Cities.First(item => item.AccSectors.Count == 2);
        var primary = city.AccSectors[0];
        var secondary = city.AccSectors[1];

        void AssertHas(FrequencyPlan candidate, string code)
        {
            var result = new FrequencyPlanValidator().Validate(candidate);
            Assert.IsTrue(result.Issues.Any(issue => issue.Code == code),
                $"Expected {code}, got: {string.Join(", ", result.Issues.Select(issue => issue.Code).Distinct())}");
        }

        FrequencyPlan ReplaceCity(FrequencyCity replacement) => plan with
        {
            Cities = plan.Cities
                .Select(item => ReferenceEquals(item, city) ? replacement : item)
                .ToList()
        };

        AssertHas(ReplaceCity(city with { AccSectors = [secondary] }), "ACC_PRIMARY_SECTOR_MISSING");

        var badId = secondary with { Id = "ACC-NOT-THIS-CITY" };
        AssertHas(ReplaceCity(city with { AccSectors = [primary, badId] }), "ACC_SECTOR_ID_CITY_MISMATCH");

        var duplicateFrequencies = secondary with
        {
            Frequency = secondary.Frequency with { FrequencyMHz = primary.Frequency.FrequencyMHz }
        };
        var sameFrequency = ReplaceCity(city with { AccSectors = [primary, duplicateFrequencies] });
        AssertHas(sameFrequency, "DUPLICATE_SAME_CITY_ACC_FREQUENCY");
        AssertHas(sameFrequency, "DUPLICATE_ADJACENT_ACC_FREQUENCY");

        var asymmetricPrimary = primary with
        {
            AdjacentSectorIds = primary.AdjacentSectorIds
                .Where(id => !string.Equals(id, secondary.Id, StringComparison.OrdinalIgnoreCase))
                .ToList(),
            HandoffTargetSectorIds = primary.HandoffTargetSectorIds
                .Where(id => !string.Equals(id, secondary.Id, StringComparison.OrdinalIgnoreCase))
                .ToList()
        };
        AssertHas(ReplaceCity(city with { AccSectors = [asymmetricPrimary, secondary] }), "ASYMMETRIC_ADJACENT_SECTOR");

        var missingRoute = plan with
        {
            HandoffRoutes = plan.HandoffRoutes
                .Where(route => !(string.Equals(route.FromPositionId, primary.Id, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(route.ToPositionId, secondary.Id, StringComparison.OrdinalIgnoreCase)))
                .ToList()
        };
        AssertHas(missingRoute, "SECTOR_HANDOFF_WITHOUT_ROUTE");

        var otherCity = plan.Cities.First(item => item.Id != city.Id && !item.AccSectors.Any(
            sector => sector.AdjacentSectorIds.Contains(primary.Id, StringComparer.OrdinalIgnoreCase)));
        var otherPrimary = otherCity.AccSectors[0];
        var duplicatePrimaryPlan = plan with
        {
            Cities = plan.Cities
                .Select(item => ReferenceEquals(item, otherCity)
                    ? item with
                    {
                        AccSectors =
                        [
                            otherPrimary with
                            {
                                Frequency = otherPrimary.Frequency with { FrequencyMHz = primary.Frequency.FrequencyMHz }
                            },
                            .. item.AccSectors.Skip(1)
                        ]
                    }
                    : item)
                .ToList()
        };
        AssertHas(duplicatePrimaryPlan, "DUPLICATE_PRIMARY_ACC_FREQUENCY");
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
