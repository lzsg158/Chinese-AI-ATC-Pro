namespace ChineseAiAtc.Core.Models;

/// <summary>
/// A controller-issued instruction represented by the protected items that must be read back.
/// Only populated fields are required in the pilot's readback.
/// </summary>
public sealed record ReadbackInstruction
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Callsign { get; init; } = string.Empty;
    public string? Runway { get; init; }
    public int? AltitudeFeet { get; init; }
    public int? HeadingDegrees { get; init; }
    public int? SpeedKnots { get; init; }
}
