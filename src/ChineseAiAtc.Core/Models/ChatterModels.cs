namespace ChineseAiAtc.Core.Models;

/// <summary>背景无线电通话（移植自 OpenFrequency core/chatter_generator.py，MIT）。</summary>
public sealed record ChatterLine
{
    public required string Text { get; init; }
    public required bool IsAtc { get; init; }
    public required string Callsign { get; init; }
    public required string NewState { get; init; }
}
