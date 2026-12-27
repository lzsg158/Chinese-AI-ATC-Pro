using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class BasicFrequencyFallbackTests
{
    [TestMethod]
    public void ResolvePosition_WhenDedicatedSeatOrFrequencyMissing_UsesBasicFallbackWithSourceLabel()
    {
        var plan = LoadPlan();
        var airport = plan.Airports.First(item => !string.IsNullOrWhiteSpace(item.AirportRecordId));
        var airportId = airport.AirportRecordId!;
        var tower = airport.Positions.Tower!;

        var missingSeatPlan = ReplaceAirport(plan, airport,
            airport with { Positions = airport.Positions with { Tower = null } });
        var missingSeat = BasicFrequencyFallbackService.ResolvePosition(
            missingSeatPlan, airportId, AtcStation.Tower);

        Assert.AreEqual(BasicFallbackResolutionStatus.BasicFallback, missingSeat.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.BasicFallbackSource, missingSeat.Source);
        Assert.IsTrue(missingSeat.UsedFallback);
        Assert.AreEqual("AIRPORT_POSITION_MISSING", missingSeat.IssueCode);
        Assert.AreEqual("BASIC-FALLBACK-TWR", missingSeat.PositionId);
        Assert.AreEqual(FallbackFrequency(AtcStation.Tower), missingSeat.Frequency.FrequencyMHz);
        Assert.IsTrue(missingSeat.Frequency.Enabled);
        StringAssert.Contains(missingSeat.Frequency.Notes, "非真实频率");

        var disabledSeatPlan = ReplaceAirport(plan, airport,
            airport with
            {
                Positions = airport.Positions with
                {
                    Tower = tower with { Enabled = false }
                }
            });
        var disabledSeat = BasicFrequencyFallbackService.ResolvePosition(
            disabledSeatPlan, airportId, AtcStation.Tower);

        Assert.AreEqual(BasicFallbackResolutionStatus.BasicFallback, disabledSeat.Status);
        Assert.AreEqual("AIRPORT_POSITION_DISABLED", disabledSeat.IssueCode);
        Assert.IsTrue(disabledSeat.UsedFallback);
        Assert.AreEqual(tower.Id, disabledSeat.RequestedPositionId);

        var disabledFrequencyPlan = ReplaceAirport(plan, airport,
            airport with
            {
                Positions = airport.Positions with
                {
                    Tower = tower with { Frequency = tower.Frequency with { Enabled = false } }
                }
            });
        var disabledFrequency = BasicFrequencyFallbackService.ResolvePosition(
            disabledFrequencyPlan, airportId, AtcStation.Tower);

        Assert.AreEqual(BasicFallbackResolutionStatus.BasicFallback, disabledFrequency.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.BasicFallbackSource, disabledFrequency.Source);
        Assert.AreEqual("AIRPORT_FREQUENCY_UNAVAILABLE", disabledFrequency.IssueCode);
        Assert.IsTrue(disabledFrequency.UsedFallback);
        Assert.AreEqual(FallbackFrequency(AtcStation.Tower), disabledFrequency.Frequency.FrequencyMHz);
    }

    [TestMethod]
    public void ResolveOrderedChain_WhenCenterAndHandoffRouteMissing_ReturnsOrderedFallbackChain()
    {
        var plan = LoadPlan();
        var airport = plan.Airports.First(item => !string.IsNullOrWhiteSpace(item.AirportRecordId));
        var airportId = airport.AirportRecordId!;
        var city = plan.Cities.First(item => item.Id == airport.CityId);
        var towerId = airport.Positions.Tower!.Id;
        var departureId = airport.Positions.Departure!.Id;

        var missingCenterPlan = plan with
        {
            Cities = plan.Cities
                .Select(item => ReferenceEquals(item, city)
                    ? item with { AccSectors = [] }
                    : item)
                .ToList(),
            HandoffRoutes = plan.HandoffRoutes
                .Where(item => !(item.FromPositionId == towerId && item.ToPositionId == departureId))
                .ToList()
        };

        var chain = BasicFrequencyFallbackService.ResolveOrderedChain(
            missingCenterPlan, airportId, arrival: false);

        Assert.AreEqual(BasicFallbackResolutionStatus.BasicFallback, chain.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.BasicFallbackSource, chain.Source);
        Assert.AreEqual(6, chain.Positions.Count);
        CollectionAssert.AreEqual(
            new[]
            {
                AtcStation.ClearanceDelivery,
                AtcStation.Apron,
                AtcStation.Ground,
                AtcStation.Tower,
                AtcStation.Departure,
                AtcStation.Center
            },
            chain.Positions.Select(item => item.Station).ToArray());

        var fallbackCenter = chain.Positions[^1];
        Assert.IsTrue(fallbackCenter.UsedFallback);
        Assert.AreEqual(BasicFrequencyFallbackService.BasicFallbackSource, fallbackCenter.Source);
        Assert.AreEqual("AIRPORT_CENTER_MISSING", fallbackCenter.IssueCode);
        Assert.AreEqual("BASIC-FALLBACK-CTR", fallbackCenter.PositionId);
        Assert.AreEqual(FallbackFrequency(AtcStation.Center), fallbackCenter.Frequency.FrequencyMHz);

        Assert.AreEqual(5, chain.Handoffs.Count);
        Assert.IsTrue(chain.Handoffs.Any(item =>
            item.IssueCode == "HANDOFF_ROUTE_MISSING"
            && item.UsedFallback
            && item.FromPositionId == towerId
            && item.ToPositionId == departureId));
        Assert.IsTrue(chain.Handoffs.Any(item =>
            item.IssueCode == "HANDOFF_ENDPOINT_FALLBACK"
            && item.UsedFallback
            && item.ToPositionId == "BASIC-FALLBACK-CTR"));
        Assert.IsTrue(chain.Issues.Any(item => item.Contains("AIRPORT_CENTER_MISSING", StringComparison.Ordinal)));
        Assert.IsTrue(chain.Issues.Any(item => item.Contains("HANDOFF_ROUTE_MISSING", StringComparison.Ordinal)));
        Assert.IsTrue(chain.Issues.Any(item => item.Contains("HANDOFF_ENDPOINT_FALLBACK", StringComparison.Ordinal)));
        Assert.IsFalse(chain.Issues.Any(item => item.Contains("PLAN_MISSING", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ResolveOrderedChain_WithCompleteFormalPlan_KeepsExistingFormalPathForAll270Airports()
    {
        var plan = LoadPlan();
        Assert.AreEqual(270, plan.Airports.Count);

        foreach (var airport in plan.Airports)
        {
            var airportId = airport.AirportRecordId ?? airport.Id;
            foreach (var arrival in new[] { false, true })
            {
                var chain = BasicFrequencyFallbackService.ResolveOrderedChain(plan, airportId, arrival);

                Assert.AreEqual(BasicFallbackResolutionStatus.FormalPlan, chain.Status, $"{airportId}/{arrival}");
                Assert.AreEqual(BasicFrequencyFallbackService.FormalPlanSource, chain.Source, $"{airportId}/{arrival}");
                Assert.IsTrue(chain.IsCompleteFormalChain, $"{airportId}/{arrival}");
                Assert.IsFalse(chain.UsedFallback, $"{airportId}/{arrival}");
                Assert.AreEqual(0, chain.Issues.Count, $"{airportId}/{arrival}");
                Assert.IsTrue(chain.Positions.All(item =>
                    !item.UsedFallback && item.Source == BasicFrequencyFallbackService.FormalPlanSource));
                Assert.IsTrue(chain.Handoffs.All(item =>
                    !item.UsedFallback && item.Source == BasicFrequencyFallbackService.FormalPlanSource));
                Assert.AreEqual(chain.Positions.Count - 1, chain.Handoffs.Count);
            }
        }
    }

    [TestMethod]
    public void ResolvePosition_MultiSectorCity_UsesPrimaryAndFallsBackOnlyWhenPrimaryUnavailable()
    {
        var plan = LoadPlan();
        var airport = plan.Airports.First(item => !string.IsNullOrWhiteSpace(item.AirportRecordId)
            && plan.Cities.Single(city => city.Id == item.CityId).AccSectors.Count > 1);
        var airportId = airport.AirportRecordId!;
        var city = plan.Cities.Single(item => item.Id == airport.CityId);
        var primary = city.AccSectors.Single(sector => sector.Id == $"ACC-{city.Id}");

        var formal = BasicFrequencyFallbackService.ResolvePosition(plan, airportId, AtcStation.Center);
        Assert.AreEqual(BasicFallbackResolutionStatus.FormalPlan, formal.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.FormalPlanSource, formal.Source);
        Assert.AreEqual(primary.Id, formal.PositionId);
        Assert.AreEqual(primary.Frequency.FrequencyMHz, formal.Frequency.FrequencyMHz);
        Assert.IsFalse(formal.UsedFallback);
        Assert.IsNull(formal.IssueCode);
        Assert.IsTrue(formal.Reason is not null && formal.Reason.Contains("默认主扇区"));

        var secondaryDisabledPlan = plan with
        {
            Cities = plan.Cities
                .Select(item => ReferenceEquals(item, city)
                    ? item with
                    {
                        AccSectors = item.AccSectors
                            .Select(sector => sector.Id == primary.Id
                                ? sector
                                : sector with { Enabled = false })
                            .ToList()
                    }
                    : item)
                .ToList()
        };
        var stillFormal = BasicFrequencyFallbackService.ResolvePosition(
            secondaryDisabledPlan, airportId, AtcStation.Center);
        Assert.AreEqual(BasicFallbackResolutionStatus.FormalPlan, stillFormal.Status);
        Assert.AreEqual(primary.Id, stillFormal.PositionId);

        var primaryDisabledPlan = plan with
        {
            Cities = plan.Cities
                .Select(item => ReferenceEquals(item, city)
                    ? item with
                    {
                        AccSectors = item.AccSectors
                            .Select(sector => sector.Id == primary.Id
                                ? sector with { Enabled = false }
                                : sector)
                            .ToList()
                    }
                    : item)
                .ToList()
        };
        var disabled = BasicFrequencyFallbackService.ResolvePosition(
            primaryDisabledPlan, airportId, AtcStation.Center);
        Assert.AreEqual(BasicFallbackResolutionStatus.BasicFallback, disabled.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.BasicFallbackSource, disabled.Source);
        Assert.IsTrue(disabled.UsedFallback);
        Assert.AreEqual("AIRPORT_CENTER_MISSING", disabled.IssueCode);
        Assert.AreEqual("BASIC-FALLBACK-CTR", disabled.PositionId);
        Assert.AreEqual(FallbackFrequency(AtcStation.Center), disabled.Frequency.FrequencyMHz);
        StringAssert.Contains(disabled.Reason ?? string.Empty, "不自动改用其他扇区");

        var primaryFrequencyDisabledPlan = plan with
        {
            Cities = plan.Cities
                .Select(item => ReferenceEquals(item, city)
                    ? item with
                    {
                        AccSectors = item.AccSectors
                            .Select(sector => sector.Id == primary.Id
                                ? sector with
                                {
                                    Frequency = sector.Frequency with { Enabled = false }
                                }
                                : sector)
                            .ToList()
                    }
                    : item)
                .ToList()
        };
        var unavailable = BasicFrequencyFallbackService.ResolvePosition(
            primaryFrequencyDisabledPlan, airportId, AtcStation.Center);
        Assert.AreEqual(BasicFallbackResolutionStatus.BasicFallback, unavailable.Status);
        Assert.AreEqual("AIRPORT_CENTER_UNAVAILABLE", unavailable.IssueCode);
        Assert.AreEqual(FallbackFrequency(AtcStation.Center), unavailable.Frequency.FrequencyMHz);
    }

    [TestMethod]
    public void MissingPlanUnknownAirportAndUnsupportedStation_DegradeWithoutThrowing()
    {
        var noPlan = BasicFrequencyFallbackService.ResolveOrderedChain(null, "CN-APT-0001");

        Assert.AreEqual(BasicFallbackResolutionStatus.Degraded, noPlan.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.BasicFallbackSource, noPlan.Source);
        Assert.AreEqual(6, noPlan.Positions.Count);
        Assert.IsTrue(noPlan.Positions.All(item =>
            item.UsedFallback
            && item.Source == BasicFrequencyFallbackService.BasicFallbackSource
            && item.IssueCode == "PLAN_MISSING"));
        Assert.IsTrue(noPlan.Handoffs.All(item =>
            item.UsedFallback && item.IssueCode == "HANDOFF_ENDPOINT_FALLBACK"));
        Assert.IsTrue(noPlan.Issues.Any(item => item.Contains("PLAN_MISSING", StringComparison.Ordinal)));

        var plan = LoadPlan();
        var unknownAirport = BasicFrequencyFallbackService.ResolveOrderedChain(
            plan, "CN-APT-NOT-IN-PLAN");

        Assert.AreEqual(BasicFallbackResolutionStatus.Degraded, unknownAirport.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.BasicFallbackSource, unknownAirport.Source);
        Assert.AreEqual(6, unknownAirport.Positions.Count);
        Assert.IsTrue(unknownAirport.Positions.All(item =>
            item.UsedFallback && item.IssueCode == "AIRPORT_NOT_FOUND"));
        Assert.IsTrue(unknownAirport.Issues.Any(item =>
            item.Contains("AIRPORT_NOT_FOUND", StringComparison.Ordinal)));

        var airport = plan.Airports.First(item => !string.IsNullOrWhiteSpace(item.AirportRecordId));
        var unsupported = BasicFrequencyFallbackService.ResolvePosition(
            plan, airport.AirportRecordId, AtcStation.Unknown);

        Assert.AreEqual(BasicFallbackResolutionStatus.Degraded, unsupported.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.DegradedSource, unsupported.Source);
        Assert.IsFalse(unsupported.UsedFallback);
        Assert.IsFalse(unsupported.Frequency.Enabled);
        Assert.AreEqual("UNSUPPORTED_STATION", unsupported.IssueCode);
    }

    [TestMethod]
    public void ResolveOrderedChain_IsDeterministicAndPoolUsesNoFormalOrRealFrequency()
    {
        var plan = LoadPlan();
        var first = BasicFrequencyFallbackService.ResolveOrderedChain(null, "CN-APT-0001");
        var second = BasicFrequencyFallbackService.ResolveOrderedChain(null, "CN-APT-0001");

        CollectionAssert.AreEqual(
            first.Positions.Select(item => item.PositionId).ToArray(),
            second.Positions.Select(item => item.PositionId).ToArray());
        CollectionAssert.AreEqual(
            first.Positions.Select(item => item.Frequency.FrequencyMHz).ToArray(),
            second.Positions.Select(item => item.Frequency.FrequencyMHz).ToArray());
        CollectionAssert.AreEqual(
            first.Handoffs.Select(item => $"{item.FromPositionId}->{item.ToPositionId}").ToArray(),
            second.Handoffs.Select(item => $"{item.FromPositionId}->{item.ToPositionId}").ToArray());

        var formalFrequencies = plan.Airports
            .SelectMany(item => new[]
            {
                item.Positions.ClearanceDelivery,
                item.Positions.Apron,
                item.Positions.Ground,
                item.Positions.Tower,
                item.Positions.Departure,
                item.Positions.Approach
            })
            .Where(item => item is not null)
            .Select(item => item!.Frequency.FrequencyMHz)
            .Concat(plan.Cities.SelectMany(item => item.AccSectors)
                .Select(sector => sector.Frequency.FrequencyMHz))
            .ToHashSet();

        Assert.AreEqual(7, BasicFrequencyFallbackService.Pool.Count);
        Assert.AreEqual(7, BasicFrequencyFallbackService.Pool
            .Select(item => item.FrequencyMHz)
            .Distinct()
            .Count());
        foreach (var role in BasicFrequencyFallbackService.Pool)
        {
            Assert.AreEqual(BasicFrequencyFallbackService.FallbackOrigin, role.Origin);
            Assert.AreEqual(25m, role.SpacingKHz);
            Assert.IsTrue(role.FrequencyMHz >= 118m && role.FrequencyMHz <= 136.990m);
            Assert.IsFalse(formalFrequencies.Contains(role.FrequencyMHz),
                $"基础兜底频率 {role.FrequencyMHz} 与正式计划重复。");
        }

        var fallbackPosition = first.Positions.Single(item => item.Station == AtcStation.Tower);
        StringAssert.Contains(fallbackPosition.Frequency.Notes, "非真实频率");
        Assert.AreEqual(BasicFrequencyFallbackService.BasicFallbackSource, fallbackPosition.Source);
    }

    private static FrequencyPlan LoadPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));

    private static FrequencyPlan ReplaceAirport(
        FrequencyPlan plan,
        FrequencyAirport original,
        FrequencyAirport replacement) =>
        plan with
        {
            Airports = plan.Airports
                .Select(item => ReferenceEquals(item, original) ? replacement : item)
                .ToList()
        };

    private static decimal FallbackFrequency(AtcStation station) =>
        BasicFrequencyFallbackService.Pool
            .Single(item => item.Station == station)
            .FrequencyMHz;
}
