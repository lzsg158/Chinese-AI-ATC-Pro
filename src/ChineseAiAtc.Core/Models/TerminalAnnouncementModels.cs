namespace ChineseAiAtc.Core.Models;

/// <summary>
/// 2-10 offline terminal/boarding announcement scenarios. Text is built from
/// operator-provided flight details and the project airport catalog; no real
/// flight, gate or schedule is looked up or invented.
/// </summary>
public enum TerminalAnnouncementScenario
{
    BoardingStarted,
    FinalCall,
    Arrival
}

/// <summary>
/// Input for one terminal announcement. Empty or whitespace optional fields
/// are treated as missing: the service then produces an honest generic call
/// that does not mention unconfirmed flight numbers, gates or destinations.
/// </summary>
public sealed record TerminalAnnouncementRequest
{
    public required string AirportRecordId { get; init; }
    public required string AirportName { get; init; }
    public required TerminalAnnouncementScenario Scenario { get; init; }
    public string? AirlineName { get; init; }
    public string? FlightNumber { get; init; }
    public string? OtherCity { get; init; }
    public string? OtherAirportName { get; init; }
    public string? Gate { get; init; }
}

/// <summary>
/// Result of building an announcement. <see cref="IsGeneric"/> means at least
/// one requested flight/gate field was missing, so only unconfirmed-free
/// generic wording is produced; the missing field keys are listed for the UI.
/// </summary>
public sealed record TerminalAnnouncementBuildResult
{
    public bool IsAccepted { get; init; }
    public string Text { get; init; } = string.Empty;
    public bool IsGeneric { get; init; }
    public IReadOnlyList<string> MissingFields { get; init; } = [];
    public IReadOnlyList<string> Issues { get; init; } = [];
    public string Message { get; init; } = string.Empty;
}
