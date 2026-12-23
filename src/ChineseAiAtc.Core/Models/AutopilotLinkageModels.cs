namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Optional autopilot-linkage state (MOD-07 / V07, offline).
/// <see cref="Disabled"/> is the default (0) on purpose: linkage is off
/// unless the pilot explicitly enables it, and an unset state never links.
/// </summary>
public enum AutopilotLinkageState
{
    Disabled = 0,
    Enabled,
    DisengagedByPilot
}

/// <summary>
/// One autopilot-linkage evaluation request (V07, offline). Every gate is
/// nullable so "unknown" is distinguishable from an explicit answer and
/// fails closed instead of being read as a default:
/// <see cref="PilotExplicitlyEnabled"/> must be exactly true to link,
/// <see cref="ManualControlDetected"/> true disengages immediately, and
/// <see cref="PilotTakeoverActive"/> true (or unknown) blocks linkage.
/// The vector is validated by the R04.05 validator and bound to whitelisted,
/// fresh evidence exactly like R04.08.
/// </summary>
public sealed record AutopilotLinkageRequest
{
    /// <summary>True only when the pilot explicitly switched linkage on. Null = unknown.</summary>
    public bool? PilotExplicitlyEnabled { get; init; }

    /// <summary>True when manual control input was detected. Null = unknown.</summary>
    public bool? ManualControlDetected { get; init; }

    /// <summary>True while pilot takeover (R04.09) is active. Null = unknown.</summary>
    public bool? PilotTakeoverActive { get; init; }

    /// <summary>The R04.05 vector request to link; null is rejected when linkage is on.</summary>
    public RadarVectorRequest? Vector { get; init; }

    /// <summary>Claimed evidence source; only the RunwayEvidenceSources whitelist is trusted.</summary>
    public string? Source { get; init; }

    /// <summary>UTC observation time of the underlying state. Null = unknown.</summary>
    public DateTimeOffset? ObservedAtUtc { get; init; }

    /// <summary>UTC evaluation time. Null = unknown; freshness cannot be proven.</summary>
    public DateTimeOffset? EvaluationTimeUtc { get; init; }
}

/// <summary>
/// Linkage decision. Rejected is the safe default (0): a default result
/// carries no command and must never be executed.
/// </summary>
public enum AutopilotLinkageStatus
{
    Rejected = 0,

    /// <summary>Linkage is off (never enabled); no command was prepared.</summary>
    DisabledNotLinked,

    /// <summary>Manual control or takeover disengaged linkage; no command.</summary>
    DisengagedByPilot,

    /// <summary>
    /// A linkage command model was prepared offline. It has NOT been sent to
    /// any real autopilot and has NOT been executed.
    /// </summary>
    CommandPreparedNotExecuted
}

/// <summary>
/// Offline linkage command derived from a validated R04.05 instruction.
/// Targets are null when the instruction has no such component; unknown
/// targets are never filled with defaults. Nothing here touches a real
/// autopilot: <see cref="ActuallyExecuted"/> is always false.
/// </summary>
public sealed record AutopilotLinkageCommand
{
    public string Callsign { get; init; } = string.Empty;
    public double? TargetHeadingDegrees { get; init; }
    public RadarTurnDirection TurnDirection { get; init; } = RadarTurnDirection.None;
    public double? TurnAmountDegrees { get; init; }
    public bool MaintainHeading { get; init; }
    public double? TargetAltitudeMeters { get; init; }
    public bool MaintainAltitude { get; init; }
    public double? TargetSpeedKnots { get; init; }
    public bool MaintainSpeed { get; init; }

    /// <summary>Chinese phraseology of the linked instruction.</summary>
    public string ChineseText { get; init; } = string.Empty;

    /// <summary>Always false offline: prepared is never reported as executed.</summary>
    public bool ActuallyExecuted => false;
}

/// <summary>One rejection reason: stable code plus a Chinese explanation.</summary>
public sealed record AutopilotLinkageIssue(string Code, string Message);

/// <summary>Result of one linkage evaluation; default is Rejected, no command.</summary>
public sealed record AutopilotLinkageResult
{
    public AutopilotLinkageStatus Status { get; init; } = AutopilotLinkageStatus.Rejected;
    public AutopilotLinkageState State { get; init; } = AutopilotLinkageState.Disabled;

    /// <summary>Prepared command; non-null only for CommandPreparedNotExecuted.</summary>
    public AutopilotLinkageCommand? Command { get; init; }

    public IReadOnlyList<AutopilotLinkageIssue> Issues { get; init; } = [];

    /// <summary>Chinese explanation; success states plainly that nothing executed.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Always false offline.</summary>
    public bool ActuallyExecuted => false;
}

/// <summary>Thresholds for <see cref="Services.AutopilotLinkageEvaluator"/>.</summary>
public sealed record AutopilotLinkageOptions
{
    /// <summary>Maximum evidence age; same 30 s rule as R04.06/R04.07/V06/R04.08.</summary>
    public TimeSpan EvidenceMaxAge { get; init; } = TimeSpan.FromSeconds(30);

    public void Validate()
    {
        if (EvidenceMaxAge <= TimeSpan.Zero || EvidenceMaxAge > TimeSpan.FromMinutes(10))
            throw new ArgumentException("Evidence max age must be within (0, 10 min].", nameof(EvidenceMaxAge));
    }
}
