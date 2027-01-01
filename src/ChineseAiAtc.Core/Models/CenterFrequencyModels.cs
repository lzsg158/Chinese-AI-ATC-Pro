namespace ChineseAiAtc.Core.Models;

/// <summary>区调频率的取得方式。</summary>
public enum CenterFrequencyOrigin
{
    Unavailable = 0,
    SimulatorPublished = 1,
    FrequencyTable = 2,
    ConfiguredDefault = 3,
    SyntheticHash = 4
}

public sealed record CenterFrequencyResolution
{
    public double? FrequencyMHz { get; init; }
    public CenterFrequencyOrigin Origin { get; init; }
    public string Detail { get; init; } = string.Empty;
}
