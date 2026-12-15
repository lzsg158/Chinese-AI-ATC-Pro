using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Read-only lookup facade over a versioned fictional frequency plan.
/// </summary>
public sealed class FrequencyPlanCatalog
{
    private readonly Dictionary<string, FrequencyPositionInfo> _positions =
        new(StringComparer.OrdinalIgnoreCase);

    public FrequencyPlan Plan { get; }
    public IReadOnlyCollection<FrequencyPositionInfo> Positions => _positions.Values;

    public FrequencyPlanCatalog(FrequencyPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Plan = plan;

        var cities = plan.Cities.ToDictionarySafe(city => city.Id);

        foreach (var airport in plan.Airports)
        {
            if (airport.Positions is null
                || string.IsNullOrWhiteSpace(airport.CityId)
                || !cities.TryGetValue(airport.CityId, out var city))
                continue;

            AddAirportPosition(airport, city, airport.Positions.ClearanceDelivery, AtcStation.ClearanceDelivery);
            AddAirportPosition(airport, city, airport.Positions.Ground, AtcStation.Ground);
            AddAirportPosition(airport, city, airport.Positions.Apron, AtcStation.Apron);
            AddAirportPosition(airport, city, airport.Positions.Tower, AtcStation.Tower);
            AddAirportPosition(airport, city, airport.Positions.Departure, AtcStation.Departure);
            AddAirportPosition(airport, city, airport.Positions.Approach, AtcStation.Approach);
        }

        foreach (var city in plan.Cities)
        {
            foreach (var sector in city.AccSectors)
            {
                if (string.IsNullOrWhiteSpace(sector.Id))
                    continue;

                _positions.TryAdd(
                    sector.Id,
                    new FrequencyPositionInfo(
                        sector.Id,
                        sector.Name,
                        city.Id,
                        city.RegionId,
                        AtcStation.Center,
                        sector.Frequency ?? new FrequencyAssignment { Enabled = false },
                        sector.Enabled,
                        null,
                        true));
            }
        }
    }

    public FrequencyPositionInfo? FindPosition(string positionId) =>
        _positions.TryGetValue(positionId, out var position) ? position : null;

    public bool TryGetPosition(string positionId, out FrequencyPositionInfo? position) =>
        _positions.TryGetValue(positionId, out position);

    public FrequencyHandoffRoute? FindHandoffRoute(string fromPositionId, string toPositionId) =>
        Plan.HandoffRoutes.FirstOrDefault(route =>
            string.Equals(route.FromPositionId, fromPositionId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(route.ToPositionId, toPositionId, StringComparison.OrdinalIgnoreCase));

    public bool IsHandoffAllowed(string fromPositionId, string toPositionId) =>
        FindHandoffRoute(fromPositionId, toPositionId) is not null;

    private void AddAirportPosition(
        FrequencyAirport airport,
        FrequencyCity city,
        FrequencyPosition? position,
        AtcStation station)
    {
        if (position is null || string.IsNullOrWhiteSpace(position.Id))
            return;

        _positions.TryAdd(
            position.Id,
            new FrequencyPositionInfo(
                position.Id,
                position.DisplayName,
                city.Id,
                city.RegionId,
                station,
                position.Frequency ?? new FrequencyAssignment { Enabled = false },
                position.Enabled,
                airport.Id,
                false));
    }
}

internal static class FrequencyPlanCollectionExtensions
{
    public static Dictionary<string, TValue> ToDictionarySafe<TValue>(
        this IEnumerable<TValue> values,
        Func<TValue, string> keySelector)
    {
        var result = new Dictionary<string, TValue>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in values)
        {
            var key = keySelector(value);
            if (!string.IsNullOrWhiteSpace(key))
                result.TryAdd(key, value);
        }

        return result;
    }
}
