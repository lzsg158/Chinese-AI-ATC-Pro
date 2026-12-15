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
    private readonly ReadbackCorrectionBuilder _readbackCorrectionBuilder = new();
    private readonly ReadbackDispatchCoordinator _readbackDispatchCoordinator = new();
    private readonly FlightPhaseStateMachine _flightPhaseStateMachine = new();

    public AircraftSnapshot Aircraft { get; private set; }
    public AtcStation ActiveStation { get; private set; } = AtcStation.Unknown;
    public FlightPhase CurrentFlightPhase { get; private set; } = FlightPhase.Unknown;
    public AtcStation? ExpectedNextStation { get; private set; }
    public AtcStation? PendingHandoffStation { get; private set; }
    public FrequencyAssignment? PendingHandoffFrequency { get; private set; }
    public DateTimeOffset? PendingHandoffStartedAt { get; private set; }

    public List<AtcResponse> History { get; } = [];
    public ReadbackInstruction? PendingReadbackInstruction { get; private set; }
    public ReadbackMode ReadbackMode => _readbackDispatchCoordinator.Mode;
    public ReadbackDispatchResult? LastReadbackDispatch { get; private set; }
    public ReadbackCorrectionResult? LastReadbackCorrection { get; private set; }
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
    /// frequency-backed handoff workflow so that radio verification cannot be bypassed.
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
    /// Starts a handoff only after any pending instruction has been correctly read back.
    /// The target frequency must come from the validated project-authored catalogue.
    /// Starting a handoff never changes the active controller or active COM frequency.
    /// </summary>
    public ControllerHandoffResult TryBeginControllerHandoff(
        AtcStation targetStation,
        FrequencyAssignment targetFrequency)
    {
        ArgumentNullException.ThrowIfNull(targetFrequency);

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

        if (!FrequencyPlanValidator.IsValidFrequencyAssignment(targetFrequency, out var validationError))
            return HandoffResult(
                ControllerHandoffStatus.FrequencyNotConfigured,
                $"目标席位没有可用的模拟频率：{validationError}");

        if (!targetFrequency.Enabled)
            return HandoffResult(
                ControllerHandoffStatus.FrequencyNotConfigured,
                "目标席位频率已停用。");

        var targetRadioUnit = targetFrequency.RadioUnit;
        if (targetRadioUnit is null)
            return HandoffResult(
                ControllerHandoffStatus.FrequencyNotConfigured,
                "目标席位未指定 COM 设备。");

        PendingHandoffStation = targetStation;
        PendingHandoffFrequency = targetFrequency;
        PendingHandoffStartedAt = DateTimeOffset.UtcNow;

        HandoffHistory.Add(new ControllerHandoffRecord(
            ActiveStation,
            targetStation,
            ControllerHandoffStatus.PendingRadioVerification,
            PendingHandoffStartedAt.Value,
            targetFrequency.FrequencyMHz,
            targetRadioUnit));

        return HandoffResult(
            ControllerHandoffStatus.PendingRadioVerification,
            $"已建立至 {targetStation} 的待交接请求，目标频率 {targetFrequency.FrequencyMHz:0.000} MHz；等待活动 COM 频率核验。");
    }

    /// <summary>
    /// Completes a handoff only from a fresh radio observation whose active frequency and
    /// COM device exactly match the pending catalogue assignment.
    /// </summary>
    public ControllerHandoffResult TryConfirmControllerHandoff(
        AtcStation targetStation,
        RadioState radioState)
    {
        ArgumentNullException.ThrowIfNull(radioState);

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

        var pendingFrequency = PendingHandoffFrequency;
        var pendingRadioUnit = pendingFrequency?.RadioUnit;
        if (pendingFrequency is null || pendingRadioUnit is null)
            return HandoffResult(
                ControllerHandoffStatus.FrequencyNotConfigured,
                "待交接席位没有有效的目标频率或 COM 设备。");

        if (!radioState.IsAvailable)
            return HandoffResult(
                ControllerHandoffStatus.RadioUnavailable,
                "无法读取 COM 电台当前状态，不能确认席位交接。");

        if (radioState.RadioUnit != pendingRadioUnit.Value)
            return HandoffResult(
                ControllerHandoffStatus.RadioUnitMismatch,
                $"观测到的设备为 {radioState.RadioUnit}，目标设备为 {pendingRadioUnit.Value}。");

        var now = DateTimeOffset.UtcNow;
        if (PendingHandoffStartedAt is null
            || radioState.ObservedAt == default
            || radioState.ObservedAt < PendingHandoffStartedAt.Value
            || radioState.ObservedAt > now.AddSeconds(1)
            || now - radioState.ObservedAt > TimeSpan.FromSeconds(10))
            return HandoffResult(
                ControllerHandoffStatus.StaleRadioState,
                "无线电状态观测已过期或早于本次交接请求，必须重新读取 COM 状态。");

        if (radioState.ActiveFrequencyMHz is null)
            return HandoffResult(
                ControllerHandoffStatus.RadioNotVerified,
                "COM 活动频率不可用，不能完成席位交接。");

        if (radioState.ActiveFrequencyMHz.Value != pendingFrequency.FrequencyMHz)
            return HandoffResult(
                ControllerHandoffStatus.FrequencyMismatch,
                $"COM 活动频率为 {radioState.ActiveFrequencyMHz.Value:0.000} MHz，与目标 {pendingFrequency.FrequencyMHz:0.000} MHz 不一致。");

        var previousStation = ActiveStation;
        var completedFrequency = pendingFrequency;
        ActiveStation = targetStation;
        PendingHandoffStation = null;
        PendingHandoffFrequency = null;
        PendingHandoffStartedAt = null;

        HandoffHistory.Add(new ControllerHandoffRecord(
            previousStation,
            targetStation,
            ControllerHandoffStatus.Completed,
            radioState.ObservedAt,
            completedFrequency.FrequencyMHz,
            completedFrequency.RadioUnit));

        RefreshExpectedNextStation();

        return new ControllerHandoffResult
        {
            Status = ControllerHandoffStatus.Completed,
            ActiveStation = ActiveStation,
            ExpectedNextStation = ExpectedNextStation,
            PendingStation = PendingHandoffStation,
            TargetFrequencyMHz = completedFrequency.FrequencyMHz,
            RadioUnit = completedFrequency.RadioUnit,
            Message = $"已核验 {completedFrequency.RadioUnit} 活动频率 {completedFrequency.FrequencyMHz:0.000} MHz，当前管制席位为 {ActiveStation}。"
        };
    }

    public ControllerHandoffResult CancelControllerHandoff(string reason = "操作员取消交接。")
    {
        if (PendingHandoffStation is null)
            return HandoffResult(
                ControllerHandoffStatus.NoPendingHandoff,
                "当前没有等待取消的管制席位交接。");

        var targetStation = PendingHandoffStation.Value;
        var frequency = PendingHandoffFrequency;
        HandoffHistory.Add(new ControllerHandoffRecord(
            ActiveStation,
            targetStation,
            ControllerHandoffStatus.CancelledByOperator,
            DateTimeOffset.UtcNow,
            frequency?.FrequencyMHz,
            frequency?.RadioUnit));

        PendingHandoffStation = null;
        PendingHandoffFrequency = null;
        PendingHandoffStartedAt = null;

        return HandoffResult(ControllerHandoffStatus.CancelledByOperator, reason);
    }

    public ReadbackDispatchResult ConfigureReadbackMode(ReadbackMode mode)
    {
        _readbackDispatchCoordinator.SetMode(mode);
        LastReadbackDispatch = _readbackDispatchCoordinator.TryDispatch(ReadbackTrigger.Automatic);
        return LastReadbackDispatch;
    }

    public ReadbackDispatchResult TryDispatchPendingReadback(ReadbackTrigger trigger)
    {
        LastReadbackDispatch = _readbackDispatchCoordinator.TryDispatch(trigger);
        return LastReadbackDispatch;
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
        LastReadbackCorrection = null;
        LastReadbackDispatch = _readbackDispatchCoordinator.SetPendingInstruction(instruction);
    }

    public ReadbackVerificationResult VerifyReadback(string pilotMessage)
    {
        var instruction = PendingReadbackInstruction;
        var result = _readbackVerifier.Verify(instruction, pilotMessage);
        LastReadbackCorrection = _readbackCorrectionBuilder.Build(instruction, result);

        if (result.Status == ReadbackStatus.Correct && PendingReadbackInstruction is not null)
        {
            var completedInstructionId = PendingReadbackInstruction.Id;
            PendingReadbackInstruction = null;
            _readbackDispatchCoordinator.ClearPendingInstruction(completedInstructionId);
            LastReadbackDispatch = _readbackDispatchCoordinator.TryDispatch(ReadbackTrigger.Automatic);
        }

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
                DateTimeOffset.UtcNow,
                PendingHandoffFrequency?.FrequencyMHz,
                PendingHandoffFrequency?.RadioUnit));

            PendingHandoffStation = null;
            PendingHandoffFrequency = null;
            PendingHandoffStartedAt = null;
        }
    }

    private ControllerHandoffResult HandoffResult(ControllerHandoffStatus status, string message) =>
        new()
        {
            Status = status,
            ActiveStation = ActiveStation,
            ExpectedNextStation = ExpectedNextStation,
            PendingStation = PendingHandoffStation,
            TargetFrequencyMHz = PendingHandoffFrequency?.FrequencyMHz,
            RadioUnit = PendingHandoffFrequency?.RadioUnit,
            Message = message
        };
}
