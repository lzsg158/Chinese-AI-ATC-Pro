namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Automation families that pilot takeover (MOD-08 / R04.09) stops.
/// <see cref="Unknown"/> is the default (0) and is never a real family.
/// </summary>
public enum PilotAutomationKind
{
    Unknown = 0,

    /// <summary>R04.08 automatic voice radar guidance.</summary>
    VoiceRadarGuidance,

    /// <summary>V07 optional autopilot linkage.</summary>
    AutopilotLinkage,

    /// <summary>V06 automatic approach-sequencing advice execution path.</summary>
    ApproachSequencing,

    /// <summary>R04.06 automatic approach guidance / go-around application.</summary>
    ApproachGuidance,

    /// <summary>R04.07 automatic runway-conflict checks.</summary>
    RunwayConflictCheck
}

/// <summary>
/// Requested takeover transition. <see cref="Unknown"/> is the default (0):
/// an unset action changes nothing. Engaging takeover is the safe direction
/// and is never blocked by missing metadata; releasing it restores
/// automation and therefore requires an explicit pilot confirmation.
/// </summary>
public enum PilotTakeoverAction
{
    Unknown = 0,
    EngageTakeover,
    ReleaseTakeover
}

/// <summary>One takeover transition request (R04.09, offline).</summary>
public sealed record PilotTakeoverRequest
{
    public string? AircraftKey { get; init; }
    public PilotTakeoverAction Action { get; init; } = PilotTakeoverAction.Unknown;

    /// <summary>
    /// Required exactly true to release takeover (restoring automation needs
    /// an explicit pilot action). Null/false rejects the release and leaves
    /// takeover active. Ignored when engaging.
    /// </summary>
    public bool? ExplicitPilotConfirmation { get; init; }

    /// <summary>Optional UTC transition time; when supplied it must be UTC.</summary>
    public DateTimeOffset? TransitionTimeUtc { get; init; }

    /// <summary>Optional free-text reason, trimmed and length-capped.</summary>
    public string? Reason { get; init; }
}

/// <summary>Transition outcome. Rejected is the safe default (0).</summary>
public enum PilotTakeoverStatus
{
    Rejected = 0,
    TakeoverEngaged,
    TakeoverReleased,
    AlreadyEngaged,
    AlreadyReleased
}

/// <summary>One rejection reason: stable code plus a Chinese explanation.</summary>
public sealed record PilotTakeoverIssue(string Code, string Message);

/// <summary>
/// Takeover state for one aircraft. Manual functions are never removed by
/// takeover: only the listed automatic families stop.
/// </summary>
public sealed record PilotTakeoverState
{
    public string AircraftKey { get; init; } = string.Empty;
    public bool IsTakeoverActive { get; init; }

    /// <summary>UTC engage time when known; null means unknown, never invented.</summary>
    public DateTimeOffset? EngagedAtUtc { get; init; }

    public string? Reason { get; init; }

    /// <summary>Automatic families stopped while takeover is active; empty otherwise.</summary>
    public IReadOnlyList<PilotAutomationKind> StoppedAutomation { get; init; } = [];
}

/// <summary>Result of one takeover transition; default is Rejected.</summary>
public sealed record PilotTakeoverResult
{
    public PilotTakeoverStatus Status { get; init; } = PilotTakeoverStatus.Rejected;
    public PilotTakeoverState? State { get; init; }
    public IReadOnlyList<PilotTakeoverIssue> Issues { get; init; } = [];

    /// <summary>Chinese explanation; states that manual functions remain.</summary>
    public string Message { get; init; } = string.Empty;
}
