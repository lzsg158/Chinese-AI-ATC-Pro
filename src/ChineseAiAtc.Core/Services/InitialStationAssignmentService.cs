using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R01.04: resolves the trusted initial controller station for a newly
/// admitted session from its flight phase and the project-authored frequency
/// plan, keyed by the project <c>airportRecordId</c>.
///
/// Ground phases map to Clearance Delivery / Ground, takeoff and landing to
/// Tower, climb to Departure, descent/approach/go-around to Approach and
/// cruise to the ACC sector of the airport's city. Without a trusted phase,
/// a trusted airport identity and an enabled plan position the result is an
/// explicit unassigned status with a reason; no station or frequency is
/// ever guessed, and no real-world frequency is used.
/// </summary>
public sealed class InitialStationAssignmentService
{
    private readonly FrequencyPlanCatalog? _catalog;

    public InitialStationAssignmentService(FrequencyPlanCatalog? catalog = null)
    {
        _catalog = catalog;
    }

    public InitialStationAssignment Resolve(
        FlightPhase phase,
        string? airportRecordId,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        string Msg(string chinese, string english) =>
            language == AtcPhraseologyLanguage.English ? english : chinese;
        var basis = new List<string>();
        var recordId = string.IsNullOrWhiteSpace(airportRecordId)
            ? null
            : airportRecordId.Trim();

        InitialStationAssignment Unassigned(
            InitialStationAssignmentStatus status, string message) => new()
            {
                Status = status,
                Phase = phase,
                Station = AtcStation.Unknown,
                AirportRecordId = recordId,
                Basis = basis,
                Message = message
            };

        if (!Enum.IsDefined(phase) || phase == FlightPhase.Unknown)
        {
            return Unassigned(
                InitialStationAssignmentStatus.UnassignedUnknownPhase,
                Msg("飞行阶段未知，不猜测初始席位，会话保持未分配。",
                    "Flight phase is unknown; no initial station is guessed and the session stays unassigned."));
        }

        var preferred = PreferredStations(phase);
        basis.Add(Msg(
            $"阶段 {phase} 对应席位顺序：{string.Join(" → ", preferred)}。",
            $"Phase {phase} maps to station preference: {string.Join(" -> ", preferred)}."));

        if (_catalog is null || recordId is null)
        {
            return Unassigned(
                InitialStationAssignmentStatus.UnassignedNoTrustedAirport,
                Msg("无可信机场标识或频率计划，不分配初始席位。",
                    "No trusted airport identity or frequency plan; initial station is not assigned."));
        }

        var airports = _catalog.Plan.Airports
            .Where(airport => string.Equals(
                airport.AirportRecordId, recordId, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (airports.Length == 0)
        {
            return Unassigned(
                InitialStationAssignmentStatus.UnassignedAirportNotInPlan,
                Msg($"机场 {recordId} 不在频率计划中，不分配初始席位。",
                    $"Airport {recordId} is not in the frequency plan; initial station is not assigned."));
        }

        if (airports.Length > 1)
        {
            return Unassigned(
                InitialStationAssignmentStatus.UnassignedAmbiguousAirport,
                Msg($"机场标识 {recordId} 在频率计划中对应多个机场，不分配初始席位。",
                    $"Airport record id {recordId} matches multiple plan airports; initial station is not assigned."));
        }

        var airport = airports[0];
        basis.Add(Msg(
            $"可信机场 {recordId}（{airport.Name}）。",
            $"Trusted airport {recordId} ({airport.Name})."));

        var sawDisabled = false;
        foreach (var station in preferred)
        {
            var candidates = station == AtcStation.Center
                ? _catalog.Positions
                    .Where(position => position.IsAccSector
                        && position.Station == AtcStation.Center
                        && string.Equals(position.CityId, airport.CityId, StringComparison.OrdinalIgnoreCase))
                    .ToArray()
                : _catalog.Positions
                    .Where(position => !position.IsAccSector
                        && position.Station == station
                        && string.Equals(position.AirportId, airport.Id, StringComparison.OrdinalIgnoreCase))
                    .ToArray();

            if (candidates.Length == 0)
            {
                basis.Add(Msg(
                    $"计划中无 {station} 席位。",
                    $"The plan has no {station} position."));
                continue;
            }

            if (station == AtcStation.Center && candidates.Length > 1)
            {
                var primaryId = $"ACC-{airport.CityId}";
                var primary = candidates.FirstOrDefault(position =>
                    string.Equals(position.Id, primaryId, StringComparison.OrdinalIgnoreCase));
                if (primary is null)
                {
                    return Unassigned(
                        InitialStationAssignmentStatus.UnassignedAmbiguousPosition,
                        Msg($"城市/服务区 '{airport.CityId}' 有多个区调扇区但缺少主扇区 {primaryId}，不猜测初始席位。",
                            $"City {airport.CityId} has multiple ACC sectors but no primary sector {primaryId}; the initial station is not guessed."));
                }

                if (!primary.IsEnabled
                    || !FrequencyPlanValidator.IsValidFrequencyAssignment(primary.Frequency, out var primaryError))
                {
                    basis.Add(Msg(
                        $"多扇区城市主扇区 {primary.Id} 已禁用或频率无效，不自动改用其他扇区。",
                        $"The primary sector {primary.Id} of the multi-sector city is disabled or has an invalid frequency; no other sector is selected."));
                    return Unassigned(
                        InitialStationAssignmentStatus.UnassignedPositionDisabled,
                        Msg("所需的主扇区已禁用或频率无效，不分配初始席位。",
                            "The required primary sector is disabled or has an invalid frequency; initial station is not assigned."));
                }

                basis.Add(Msg(
                    $"多扇区城市采用默认主扇区 {primary.Id}（默认主扇区，未确定具体扇区）。",
                    $"Multi-sector city uses default primary sector {primary.Id} (default primary sector; exact sector not determined)."));
                return new InitialStationAssignment
                {
                    Status = InitialStationAssignmentStatus.Assigned,
                    Phase = phase,
                    Station = station,
                    AirportRecordId = recordId,
                    PositionId = primary.Id,
                    Frequency = primary.Frequency,
                    Basis = basis,
                    Message = Msg(
                        $"初始席位已分配为 {station}（默认主扇区）。",
                        $"Initial station assigned as {station} (default primary sector).")
                };
            }

            var enabled = candidates.Where(position => position.IsEnabled).ToArray();
            if (enabled.Length == 0)
            {
                sawDisabled = true;
                basis.Add(Msg(
                    $"{station} 席位存在但已禁用。",
                    $"The {station} position exists but is disabled."));
                continue;
            }

            if (enabled.Length > 1)
            {
                return Unassigned(
                    InitialStationAssignmentStatus.UnassignedAmbiguousPosition,
                    Msg($"{station} 有多个启用席位，无法确定初始席位，不猜测。",
                        $"Multiple enabled {station} positions exist; the initial station cannot be determined and is not guessed."));
            }

            var chosen = enabled[0];
            basis.Add(Msg(
                $"分配 {station} 席位 {chosen.Id}（项目原创频率 {chosen.Frequency.FrequencyMHz:0.000} MHz）。",
                $"Assigned {station} position {chosen.Id} (project-authored frequency {chosen.Frequency.FrequencyMHz:0.000} MHz)."));
            return new InitialStationAssignment
            {
                Status = InitialStationAssignmentStatus.Assigned,
                Phase = phase,
                Station = station,
                AirportRecordId = recordId,
                PositionId = chosen.Id,
                Frequency = chosen.Frequency,
                Basis = basis,
                Message = Msg(
                    $"初始席位已分配为 {station}。",
                    $"Initial station assigned as {station}.")
            };
        }

        return Unassigned(
            sawDisabled
                ? InitialStationAssignmentStatus.UnassignedPositionDisabled
                : InitialStationAssignmentStatus.UnassignedPositionNotInPlan,
            sawDisabled
                ? Msg("所需席位在频率计划中已禁用，不分配初始席位。",
                    "The required position is disabled in the frequency plan; initial station is not assigned.")
                : Msg("频率计划中无所需席位，不分配初始席位。",
                    "The frequency plan has no required position; initial station is not assigned."));
    }

    private static AtcStation[] PreferredStations(FlightPhase phase) => phase switch
    {
        // Parked aircraft first contact Clearance Delivery when the plan has
        // one; otherwise Ground. Pushback/taxi are Ground work.
        FlightPhase.Parked => [AtcStation.ClearanceDelivery, AtcStation.Ground],
        FlightPhase.Pushback or FlightPhase.Taxi => [AtcStation.Ground],
        FlightPhase.Takeoff or FlightPhase.Landing => [AtcStation.Tower],
        FlightPhase.Climb => [AtcStation.Departure],
        FlightPhase.Cruise => [AtcStation.Center],
        FlightPhase.Descent or FlightPhase.Approach or FlightPhase.GoAround =>
            [AtcStation.Approach],
        _ => []
    };
}
