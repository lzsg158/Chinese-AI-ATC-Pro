namespace ChineseAiAtc.Core.Models;

public enum CockpitManualTuningStatus
{
    Baseline,
    Unchanged,
    ExpectedChange,
    ManualChange,
    Unavailable,
    StaleObservation
}

/// <summary>
/// Result of comparing one radio observation with the previous observation of
/// the same COM. ManualChange means a changed frequency did not match the
/// caller-supplied expectation; it does not prove which cockpit control moved.
/// </summary>
public sealed record CockpitManualTuningResult
{
    public RadioUnit Unit { get; init; }
    public CockpitManualTuningStatus Status { get; init; }
    public bool IsManualChange => Status == CockpitManualTuningStatus.ManualChange;
    public bool ActiveChanged { get; init; }
    public bool StandbyChanged { get; init; }
    public bool ActiveMatchedExpectation { get; init; }
    public bool StandbyMatchedExpectation { get; init; }
    public decimal? PreviousActiveFrequencyMHz { get; init; }
    public decimal? PreviousStandbyFrequencyMHz { get; init; }
    public decimal? ActiveFrequencyMHz { get; init; }
    public decimal? StandbyFrequencyMHz { get; init; }
    public DateTimeOffset ObservedAt { get; init; }
    public string Message { get; init; } = string.Empty;
}
