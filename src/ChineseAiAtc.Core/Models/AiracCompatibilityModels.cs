namespace ChineseAiAtc.Core.Models;

/// <summary>MOD-14 AIRAC cycle evidence from one source. Cycle format YYNN, e.g. 2413.</summary>
public sealed record AiracCycleEvidence
{
    public string? SourceName { get; init; }
    public string? Cycle { get; init; }
}

public sealed record AiracIssue(string Code, string Message);

public enum AiracCompatibilityStatus { Rejected, Compatible, CycleConflict, WaypointConflict, ProcedureConflict }

/// <summary>One occurrence matched by a navigation-data adapter. IdentityKey must
/// identify the same verified navigation entity across cycles, not merely its label.</summary>
public sealed record AiracResolvedOccurrence(string OriginalLabel, string ResolvedLabel, string IdentityKey);

/// <summary>Adapter-supplied, ordered route evidence, including validation of all legs.
/// This offline evaluator cannot independently verify an adapter or database.</summary>
public sealed record AiracSourceRouteEvidence
{
    public string? SourceName { get; init; }
    public string? Cycle { get; init; }
    public IReadOnlyList<AiracResolvedOccurrence?>? Occurrences { get; init; }
    public bool LegsVerified { get; init; }
}

/// <summary>Procedure evidence from one navigation source. Name and kind must
/// match the filed plan; the ordered leg identity keys prove the body of the
/// procedure corresponds to the same entity across sources, not merely a name.</summary>
public sealed record AiracProcedureEvidence
{
    public string? SourceName { get; init; }
    public string? Kind { get; init; }
    public string? Name { get; init; }
    public IReadOnlyList<string?>? LegIdentityKeys { get; init; }
}

public sealed record AiracCompatibilityRequest
{
    public IReadOnlyList<AiracCycleEvidence?>? Cycles { get; init; }
    public bool CycleSetComplete { get; init; }
    public IReadOnlyList<AiracSourceRouteEvidence?>? RouteEvidence { get; init; }
    /// <summary>Filed SID/STAR name (Host binds this from the OFP preview).</summary>
    public string? RequestedSid { get; init; }
    public string? RequestedStar { get; init; }
    /// <summary>Adapter-supplied procedure evidence; required whenever a SID/STAR is filed.</summary>
    public IReadOnlyList<AiracProcedureEvidence?>? Procedures { get; init; }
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

/// <summary>A resolved substitute that needs the pilot's explicit confirmation.
/// Candidates and resolved waypoint are evidence supplied by the caller; the
/// evaluator never invents a replacement.</summary>
public sealed record AiracPendingConfirmation
{
    public string OriginalWaypoint { get; init; } = string.Empty;
    public string ResolvedWaypoint { get; init; } = string.Empty;
    public IReadOnlyList<string> Candidates { get; init; } = [];
}

public sealed record AiracCompatibilityResult
{
    public AiracCompatibilityStatus Status { get; init; }
    public bool IsAccepted => Status == AiracCompatibilityStatus.Compatible;
    public string? AgreedCycle { get; init; }
    public bool CyclesDiffer { get; init; }
    /// <summary>Final route after any announced substitution. Original kept on rejection.</summary>
    public IReadOnlyList<string> FinalWaypoints { get; init; } = [];
    public IReadOnlyList<string> Announcements { get; init; } = [];
    /// <summary>Substitutes awaiting pilot confirmation; empty once confirmed.</summary>
    public IReadOnlyList<AiracPendingConfirmation> PendingConfirmations { get; init; } = [];
    public IReadOnlyList<AiracIssue> Issues { get; init; } = [];
    public string Message { get; init; } = "AIRAC 兼容性未判定。";
}
