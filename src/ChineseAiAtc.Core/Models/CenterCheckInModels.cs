namespace ChineseAiAtc.Core.Models;

/// <summary>区调进入检查的风格：FAA roger / ICAO identified。</summary>
public enum CenterCheckInStyle
{
    Faa = 0,
    Icao = 1
}

public sealed record CenterCheckInResult
{
    public string Text { get; init; } = string.Empty;
    public bool AltitudeMismatch { get; init; }
    public double? ExpectedAltitudeFeet { get; init; }
}
