using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 单架飞机的对话会话。后续可扩展为多飞机、多席位会话管理。
/// </summary>
public sealed class AtcSession
{
    private readonly AtcIntentParser _parser = new();
    private readonly AtcResponseEngine _engine = new();

    public AircraftSnapshot Aircraft { get; private set; }
    public AtcStation ActiveStation { get; private set; } = AtcStation.Unknown;
    public List<AtcResponse> History { get; } = [];

    public AtcSession(AircraftSnapshot? aircraft = null)
    {
        Aircraft = aircraft ?? new AircraftSnapshot();
    }

    public void UpdateAircraft(AircraftSnapshot snapshot) => Aircraft = snapshot;

    public void SetActiveStation(AtcStation station) => ActiveStation = station;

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
