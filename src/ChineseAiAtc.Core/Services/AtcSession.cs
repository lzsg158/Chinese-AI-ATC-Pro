using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 单架飞机的对话会话。管理飞行阶段、当前管制席位和待确认的席位交接。
/// 当前阶段由显式事件推进；后续由 MSFS 2024 SimConnect Bridge 提供可信状态事件。
/// </summary>
public sealed class AtcSession
{
    private readonly AtcIntentParser _parser = new();
    private readonly AtcResponseEngine _engine = new();
    private readonly ReadbackVerifier _readbackVerifier = new();
    private readonly FlightPhaseStateMachine _flightPhaseStateMachine = new();

    public AircraftSnapshot Aircraft { get; private set; }
    public AtcStation ActiveStation { get; private set; } = AtcStation.Unknown;
    public FlightPhase CurrentFlightPhase { get; private set; } = FlightPhase.Unknown;
    public AtcStation? ExpectedNextStation { get; private set; }
    public AtcStation? PendingHandoffStation { get; private set; }

    public List<AtcResponse> History { get; } = [];
    public ReadbackInstruction? PendingReadbackInstruction { get; private set; }
    public List<ReadbackVerificationResult> ReadbackHistory { get; } = [];
    public List<FlightPhaseTransitionRecord> FlightPhaseHistory { get; } = [];
    public List<ControllerHandoffRecord> HandoffHistory { get; } = [];

    public AtcSession(AircraftSnapshot? aircraft = null)
    {
        Aircraft = aircraft ?? new AircraftSnapshot();
    }

    public void UpdateAircraft(AircraftSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Aircraft = snapshot;
    }

    /// <summary>
    /// Sets the initial controller position only. Later controller changes must use the
    /// handoff workflow so that radio verification cannot be bypassed.
    /// </summary>
    public void SetActiveStation(AtcStation station)
    {
        if (station == AtcStation.Unknown || !Enum.IsDefined(station))
            throw new ArgumentOutOfRangeException(nameof(station), "A valid initial controller station is required.");

        if (PendingHandoffStation is not null)
            throw new InvalidOperationException("A controller handoff is pending radio verification.");

        if (ActiveStation != AtcStation.Unknown && ActiveStation != station)
            throw new InvalidOperationException("The active controller can only change through the handoff workflow.");

        ActiveStation = station;
        RefreshExpectedNextStation();
    }

    public FlightPhaseTransitionResult TryTransitionFlightPhase(
        FlightPhase expectedCurrentPhase,
        FlightPhase nextPhase)
    {
        var result = _flightPhaseStateMachine.TryTransition(
            CurrentFlightPhase,
            expectedCurrentPhase,
            nextPhase);

        if (!result.IsAccepted)
            return result;

        var previousPhase = CurrentFlightPhase;
        CurrentFlightPhase = nextPhase;
        FlightPhaseHistory.Add(new FlightPhaseTransitionRecord(
            previousPhase,
            nextPhase,
            DateTimeOffset.UtcNow));

        RefreshExpectedNextStation();
        return result;
    }

    /// <summary>
    /// Starts the logical handoff only after any pending instruction has been correctly read back.
    /// This does not tune a radio and does not change ActiveStation.
    /// </summary>
    public ControllerHandoffResult TryBeginControllerHandoff(AtcStation targetStation)
    {
        if (targetStation == AtcStation.Unknown || !Enum.IsDefined(targetStation))
            return HandoffResult(ControllerHandoffStatus.WrongTarget, "目标管制席位无效。");

        if (PendingReadbackInstruction is not null)
            return HandoffResult(
                ControllerHandoffStatus.ReadbackPending,
                "仍有管制指令等待正确复诵，暂不能开始席位交接。");

        if (PendingHandoffStation is not null)
            return HandoffResult(
                ControllerHandoffStatus.AlreadyPending,
                $"正在等待无线电确认转至 {PendingHandoffStation}。");

        if (targetStation == ActiveStation)
            return HandoffResult(
                ControllerHandoffStatus.AlreadyActive,
                "目标席位已经是当前活动席位。");

        if (ExpectedNextStation is null)
            return HandoffResult(
                ControllerHandoffStatus.NoExpectedHandoff,
                "当前飞行阶段没有待交接的目标席位。");

        if (targetStation != ExpectedNextStation)
            return HandoffResult(
                ControllerHandoffStatus.WrongTarget,
                $"当前阶段预期交接至 {ExpectedNextStation}，不能交接至 {targetStation}。");

        PendingHandoffStation = targetStation;
        HandoffHistory.Add(new ControllerHandoffRecord(
            ActiveStation,
            targetStation,
            ControllerHandoffStatus.PendingRadioVerification,
            DateTimeOffset.UtcNow));

        return HandoffResult(
            ControllerHandoffStatus.PendingRadioVerification,
            $"已建立至 {targetStation} 的待交接请求；等待实际 COM 活动频率核验。");
    }

    /// <summary>
    /// Completes a logical handoff only when the radio adapter reports that the active COM
    /// frequency has been verified against the target frequency. This Core method does not
    /// perform radio I/O; the SimConnect/radio integration is a later milestone.
    /// </summary>
    public ControllerHandoffResult TryConfirmControllerHandoff(
        AtcStation targetStation,
        bool activeComFrequencyVerified)
    {
        if (PendingHandoffStation is null)
            return HandoffResult(
                ControllerHandoffStatus.NoPendingHandoff,
                "当前没有等待确认的管制席位交接。");

        if (targetStation != PendingHandoffStation || targetStation != ExpectedNextStation)
            return HandoffResult(
                ControllerHandoffStatus.StaleTarget,
                "交接目标已过期或与待交接席位不一致。");

        if (PendingReadbackInstruction is not null)
            return HandoffResult(
                ControllerHandoffStatus.ReadbackPending,
                "仍有管制指令等待正确复诵，不能完成席位交接。");

        if (!activeComFrequencyVerified)
            return HandoffResult(
                ControllerHandoffStatus.RadioNotVerified,
                "尚未确认 COM 活动频率与目标席位频率一致，不能完成交接。");

        var previousStation = ActiveStation;
        ActiveStation = targetStation;
        PendingHandoffStation = null;

        HandoffHistory.Add(new ControllerHandoffRecord(
            previousStation,
            targetStation,
            ControllerHandoffStatus.Completed,
            DateTimeOffset.UtcNow));

        RefreshExpectedNextStation();

        return HandoffResult(
            ControllerHandoffStatus.Completed,
            $"已确认活动 COM 频率，当前管制席位为 {ActiveStation}。");
    }

    public void SetPendingReadbackInstruction(ReadbackInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        if (PendingHandoffStation is not null)
            throw new InvalidOperationException("不能在席位交接等待无线电确认期间新增待复诵指令。");

        if (string.IsNullOrWhiteSpace(instruction.Callsign) || instruction.Callsign == "未知呼号")
            throw new ArgumentException("A valid callsign is required for readback verification.", nameof(instruction));

        if (instruction.Runway is null
            && instruction.AltitudeFeet is null
            && instruction.HeadingDegrees is null
            && instruction.SpeedKnots is null)
            throw new ArgumentException("At least one protected instruction field is required.", nameof(instruction));

        if (instruction.Runway is not null && string.IsNullOrWhiteSpace(instruction.Runway))
            throw new ArgumentException("Runway cannot be empty.", nameof(instruction));

        if (instruction.AltitudeFeet is < 0)
            throw new ArgumentOutOfRangeException(nameof(instruction), "Altitude cannot be negative.");

        if (instruction.HeadingDegrees is < 0 or > 359)
            throw new ArgumentOutOfRangeException(nameof(instruction), "Heading must be between 0 and 359 degrees.");

        if (instruction.SpeedKnots is <= 0)
            throw new ArgumentOutOfRangeException(nameof(instruction), "Speed must be greater than zero.");

        PendingReadbackInstruction = instruction;
    }

    public ReadbackVerificationResult VerifyReadback(string pilotMessage)
    {
        var result = _readbackVerifier.Verify(PendingReadbackInstruction, pilotMessage);

        if (result.Status == ReadbackStatus.Correct)
            PendingReadbackInstruction = null;

        ReadbackHistory.Add(result);
        return result;
    }

    public AtcResponse ProcessPilotMessage(string message)
    {
        var request = _parser.Parse(message, Aircraft);

        if (request.Station == AtcStation.Unknown && ActiveStation != AtcStation.Unknown)
            request = request with { Station = ActiveStation };

        var response = _engine.Generate(request, Aircraft);
        History.Add(response);
        return response;
    }

    private void RefreshExpectedNextStation()
    {
        var requiredStation = _flightPhaseStateMachine.GetRequiredControllerStation(CurrentFlightPhase);
        ExpectedNextStation = requiredStation == AtcStation.Unknown || requiredStation == ActiveStation
            ? null
            : requiredStation;

        if (PendingHandoffStation is not null && PendingHandoffStation != ExpectedNextStation)
        {
            HandoffHistory.Add(new ControllerHandoffRecord(
                ActiveStation,
                PendingHandoffStation.Value,
                ControllerHandoffStatus.CancelledByPhaseChange,
                DateTimeOffset.UtcNow));

            PendingHandoffStation = null;
        }
    }

    private ControllerHandoffResult HandoffResult(ControllerHandoffStatus status, string message) =>
        new()
        {
            Status = status,
            ActiveStation = ActiveStation,
            ExpectedNextStation = ExpectedNextStation,
            PendingStation = PendingHandoffStation,
            Message = message
        };
}
