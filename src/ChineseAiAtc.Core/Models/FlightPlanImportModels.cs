namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Result of reading an operator-selected local flight-plan file. The parser
/// never connects to the simulator, a navigation database or a protected
/// aircraft module; coordinates and procedures are kept exactly as supplied.
/// </summary>
public sealed record FlightPlanImportResult
{
    public bool IsAccepted { get; init; }
    public FlightPlanNavigationSnapshot? Snapshot { get; init; }
    public IReadOnlyList<string> Issues { get; init; } = [];
    public string Message { get; init; } = string.Empty;

    public static FlightPlanImportResult Rejected(string issue, string message) =>
        new() { IsAccepted = false, Issues = [issue], Message = message };
}
