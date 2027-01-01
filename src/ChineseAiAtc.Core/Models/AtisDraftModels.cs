namespace ChineseAiAtc.Core.Models;

/// <summary>ATIS 生成输入。结构参考 OpenFrequency atis_generator（MIT）的确定性播报思路。</summary>
public sealed record AtisWeatherInput
{
    public string AirportName { get; init; } = string.Empty;
    public string Icao { get; init; } = string.Empty;
    public char InformationLetter { get; init; } = 'A';
    public string ObservationTimeUtc { get; init; } = "0000";
    public int WindDirectionDegrees { get; init; }
    public int WindSpeedMetersPerSecond { get; init; }
    public int? WindGustMetersPerSecond { get; init; }
    public int VisibilityMeters { get; init; } = 10000;
    public string CloudSummary { get; init; } = "无云";
    public string CloudSummaryEnglish { get; init; } = "no cloud";
    public int TemperatureCelsius { get; init; }
    public int DewPointCelsius { get; init; }
    public int QnhHectopascals { get; init; } = 1013;
    public string ActiveRunway { get; init; } = string.Empty;
    public string? HoldingPoint { get; init; }
    public string? Trend { get; init; }
    public string? Remark { get; init; }
}

public sealed record AtisTextResult
{
    public string ChineseText { get; init; } = string.Empty;
    public string EnglishText { get; init; } = string.Empty;
    public string LetterWord { get; init; } = string.Empty;
}
