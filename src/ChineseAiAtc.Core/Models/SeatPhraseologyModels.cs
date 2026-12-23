namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Project-authored Chinese phraseology profile for one controller seat. These
/// examples are reference phraseology, not an operational clearance and not a
/// substitute for live data or validated controller instructions.
/// </summary>
public sealed record SeatPhraseologyProfile
{
    public AtcStation Station { get; init; }
    public string ChineseName { get; init; } = string.Empty;
    public string EnglishName { get; init; } = string.Empty;
    public string InitialContactInstruction { get; init; } = string.Empty;
    public string EnglishInitialContactInstruction { get; init; } = string.Empty;
    public IReadOnlyList<SeatPhraseologyExample> Examples { get; init; } = [];
}

public sealed record SeatPhraseologyExample
{
    public string Context { get; init; } = string.Empty;
    public string PilotPhrase { get; init; } = string.Empty;
    public string ControllerPhrase { get; init; } = string.Empty;
    public bool RequiresOperationalValidation { get; init; }
}
