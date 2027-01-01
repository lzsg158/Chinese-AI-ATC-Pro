namespace ChineseAiAtc.Core.Models;

/// <summary>模板应答的输入上下文（移植 OpenFrequency core/atc_template_responder.py，MIT）。</summary>
public sealed record AtcTemplateContext
{
    public string Callsign { get; init; } = "Aircraft";
    /// <summary>当前管制角色，例如 Clearance / Ground / Tower / Departure / Center / Approach。</summary>
    public string Role { get; init; } = "ATC";
    public string? CurrentAirport { get; init; }
    public string? Origin { get; init; }
    public string? Destination { get; init; }
    public string? Route { get; init; }
    public int CruiseAltitudeFeet { get; init; }
    public IReadOnlyList<string> GroundTaxiways { get; init; } = Array.Empty<string>();
}
