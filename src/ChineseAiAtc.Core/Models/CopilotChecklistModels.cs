namespace ChineseAiAtc.Core.Models;

/// <summary>Project-authored generic aircraft classes for copilot checklists.
/// These are not manufacturer checklists and do not assert a specific add-on.</summary>
public enum ChecklistAircraftClass { SinglePiston, TwinPiston, Turboprop, Jet }

/// <summary>Full-flight checklist phases. Approach and Landing carry landing-configuration items.</summary>
public enum CopilotChecklistPhase
{
    Preflight,
    EngineStart,
    Taxi,
    Takeoff,
    Climb,
    Cruise,
    Descent,
    Approach,
    Landing,
    Shutdown
}

public enum CopilotChecklistItemStatus { Pending, ReadOut, Confirmed }

public sealed record CopilotChecklistItemDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Prompt { get; init; } = string.Empty;
    public string ExpectedResponse { get; init; } = string.Empty;
    public bool IsLandingConfiguration { get; init; }
}

public sealed record CopilotChecklistDefinition
{
    public string Id { get; init; } = string.Empty;
    public ChecklistAircraftClass AircraftClass { get; init; }
    public CopilotChecklistPhase Phase { get; init; }
    public string Title { get; init; } = string.Empty;
    public IReadOnlyList<CopilotChecklistItemDefinition> Items { get; init; } = [];
}

public sealed class CopilotChecklistItemState
{
    public CopilotChecklistItemDefinition Definition { get; init; } = new();
    public CopilotChecklistItemStatus Status { get; set; }
    public bool IsCurrent { get; init; }
}

public sealed record CopilotChecklistSnapshot
{
    public ChecklistAircraftClass AircraftClass { get; init; }
    public CopilotChecklistPhase Phase { get; init; }
    public string Title { get; init; } = string.Empty;
    public IReadOnlyList<CopilotChecklistItemState> Items { get; init; } = [];
    public string? CurrentItemId { get; init; }
    public string? LandingConfigurationReminder { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool IsPhaseComplete => Items.Count > 0 && Items.All(i => i.Status == CopilotChecklistItemStatus.Confirmed);
}

public enum CopilotChecklistActionStatus { Read, Confirmed, PhaseComplete, NoItem, PhaseChanged, Reset, Rejected }

public sealed record CopilotChecklistActionResult
{
    public CopilotChecklistActionStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? SpokenText { get; init; }
    public CopilotChecklistSnapshot Snapshot { get; init; } = new();
}
