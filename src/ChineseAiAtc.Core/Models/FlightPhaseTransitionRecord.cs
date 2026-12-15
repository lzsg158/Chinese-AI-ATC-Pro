namespace ChineseAiAtc.Core.Models;

public sealed record FlightPhaseTransitionRecord(
    FlightPhase PreviousPhase,
    FlightPhase NewPhase,
    DateTimeOffset Timestamp);
