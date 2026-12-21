namespace ChineseAiAtc.Core.Models;

public sealed record AtcRequest
{
    public string RawText { get; init; } = string.Empty;
    public string Callsign { get; init; } = "未知呼号";
    public string? ReportedAirline { get; init; }
    public AtcStation Station { get; init; } = AtcStation.Unknown;
    public AtcIntent Intent { get; init; } = AtcIntent.Unknown;
    public int? ReportedAltitudeFeet { get; init; }
    public int? ReportedSpeedKnots { get; init; }
    public int? ReportedHeadingDegrees { get; init; }
    public string? ReportedRunway { get; init; }
    public string? ReportedRoute { get; init; }
    public IReadOnlyList<AtcParsedField> UntrustedFields { get; init; } = Array.Empty<AtcParsedField>();
    public double Confidence { get; init; }
}
