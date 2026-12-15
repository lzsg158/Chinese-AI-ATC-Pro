using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 单架飞机的对话会话。后续可扩展为多飞机、多席位会话管理。
/// </summary>
public sealed class AtcSession
{
    private readonly AtcIntentParser _parser = new();
    private readonly AtcResponseEngine _engine = new();
    private readonly ReadbackVerifier _readbackVerifier = new();

    public AircraftSnapshot Aircraft { get; private set; }
    public AtcStation ActiveStation { get; private set; } = AtcStation.Unknown;
    public List<AtcResponse> History { get; } = [];
    public ReadbackInstruction? PendingReadbackInstruction { get; private set; }
    public List<ReadbackVerificationResult> ReadbackHistory { get; } = [];

    public AtcSession(AircraftSnapshot? aircraft = null)
    {
        Aircraft = aircraft ?? new AircraftSnapshot();
    }

    public void UpdateAircraft(AircraftSnapshot snapshot) => Aircraft = snapshot;

    public void SetActiveStation(AtcStation station) => ActiveStation = station;

    public void SetPendingReadbackInstruction(ReadbackInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);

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
}
