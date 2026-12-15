namespace ChineseAiAtc.Core.Models;

public sealed record FlightPhaseTransitionResult
{
    public FlightPhase PreviousPhase { get; init; }
    public FlightPhase RequestedPhase { get; init; }
    public FlightPhaseTransitionStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsAccepted => Status == FlightPhaseTransitionStatus.Accepted;
}
