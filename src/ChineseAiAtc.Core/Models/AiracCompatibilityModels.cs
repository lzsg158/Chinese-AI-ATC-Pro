namespace ChineseAiAtc.Core.Models;

/// <summary>MOD-14 AIRAC cycle evidence from one source. Cycle format YYNN, e.g. 2413.</summary>
public sealed record AiracCycleEvidence
{
    public string? SourceName { get; init; }
    public string? Cycle { get; init; }
}

public sealed record AiracIssue(string Code, string Message);

public enum AiracCompatibilityStatus { Rejected, Compatible, CycleConflict, WaypointConflict }

public sealed record AiracCompatibilityRequest
{
    public IReadOnlyList<AiracCycleEvidence?>? Cycles { get; init; }
    public bool CycleSetComplete { get; init; }
    public IReadOnlyList<string?>? RequestedWaypoints { get; init; }
    /// <summary>Waypoints known to exist in the active navigation data.</summary>
    public IReadOnlyList<string?>? AvailableWaypoints { get; init; }
    public bool AvailableSetComplete { get; init; }
    /// <summary>Missing waypoint -> candidate substitutes. Candidates need pilot confirmation
    /// except a single unambiguous waypoint-conflict substitute, which is applied
    /// automatically and explicitly announced (lin rule).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string?>>? SubstituteCandidates { get; init; }
    /// <summary>Substitutes the pilot explicitly confirmed: missing -> chosen.</summary>
    public IReadOnlyDictionary<string, string?>? PilotConfirmedSubstitutes { get; init; }
}

public sealed record AiracCompatibilityResult
{
    public AiracCompatibilityStatus Status { get; init; }
    public bool IsAccepted => Status == AiracCompatibilityStatus.Compatible;
    public string? AgreedCycle { get; init; }
    /// <summary>Final route after any announced substitution. Original kept on rejection.</summary>
    public IReadOnlyList<string> FinalWaypoints { get; init; } = [];
    public IReadOnlyList<string> Announcements { get; init; } = [];
    public IReadOnlyList<AiracIssue> Issues { get; init; } = [];
    public string Message { get; init; } = "AIRAC 兼容性未判定。";
}
