namespace ChineseAiAtc.Core.Models;

/// <summary>
/// A point-in-time observation returned by a radio adapter.
/// Frequencies are MHz values from the simulator radio, not catalogue guesses.
/// </summary>
public sealed record RadioState
{
    public RadioUnit RadioUnit { get; init; }
    public bool IsAvailable { get; init; }
    public decimal? ActiveFrequencyMHz { get; init; }
    public decimal? StandbyFrequencyMHz { get; init; }
    public DateTimeOffset ObservedAt { get; init; }
    public string? Detail { get; init; }
}

public sealed record RadioOperationResult
{
    public RadioOperationStatus Status { get; init; }
    public RadioUnit RadioUnit { get; init; }
    public decimal? RequestedFrequencyMHz { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsSuccess => Status == RadioOperationStatus.Succeeded;
}
