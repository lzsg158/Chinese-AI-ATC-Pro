namespace ChineseAiAtc.Core.Models;

/// <summary>
/// A controller-issued instruction represented by the protected items that must be read back.
/// Only populated fields are required in the pilot's readback.
/// </summary>
public sealed record ReadbackInstruction
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Callsign { get; init; } = string.Empty;
    // Set only by the authorized-clearance commit path; preview instructions stay legacy.
    public string? ClearanceApprovalId { get; init; }
    public AtcPhraseologyScenario? ClearanceScenario { get; init; }
    public string? Destination { get; init; }
    public string? DepartureRoute { get; init; }
    public string? Squawk { get; init; }
    public string? TaxiRoute { get; init; }
    public string? HoldShortPoint { get; init; }
    public string? Runway { get; init; }
    public int? AltitudeFeet { get; init; }
    public int? HeadingDegrees { get; init; }
    public int? SpeedKnots { get; init; }
}
