namespace ChineseAiAtc.Core.Models;

/// <summary>Approach-sequencing status (V06). Rejected is the safe default.</summary>
public enum ApproachSequenceStatus
{
    Rejected,
    Sequenced,
    SequencedWithConflicts
}

/// <summary>Per-aircraft spacing verdict inside a sequence (V06).</summary>
public enum ApproachSequenceEntryStatus
{
    Unknown,
    SpacingOk,
    TooCloseToPredecessor
}

/// <summary>
/// One approach-sequencing request (MOD-06 / V06, offline). Reuses the
/// R04.07 <see cref="RunwayApproachTrafficRecord"/> evidence shape:
/// every record carries a whitelisted source, UTC observation time and
/// airport/runway binding. The set must be explicitly declared
/// complete; an undeclared set proves nothing by being empty.
/// </summary>
public sealed record ApproachSequenceRequest
{
    public string? AirportRecordId { get; init; }
    public string? RunwayDesignator { get; init; }
    public DateTimeOffset? EvaluationTimeUtc { get; init; }

    /// <summary>All aircraft on approach to this runway. Null = data missing.</summary>
    public IReadOnlyList<RunwayApproachTrafficRecord?>? Approaches { get; init; }

    /// <summary>True only when the approach set is known complete. Null = unknown.</summary>
    public bool? ApproachSetComplete { get; init; }
}

/// <summary>One sequenced aircraft with spacing verdict and delay advice.</summary>
public sealed record ApproachSequenceEntry
{
    /// <summary>1-based position in touchdown order.</summary>
    public int Position { get; init; }
    public string AircraftId { get; init; } = string.Empty;
    public double EstimatedSecondsToTouchdown { get; init; }

    /// <summary>Gap to the predecessor in seconds; null for the first aircraft.</summary>
    public double? GapToPredecessorSeconds { get; init; }

    public ApproachSequenceEntryStatus Status { get; init; }

    /// <summary>
    /// Extra seconds this aircraft should delay touchdown so the whole
    /// sequence respects the minimum separation, assuming predecessors
    /// also apply their advice. Advice only, never a clearance.
    /// </summary>
    public double SuggestedDelaySeconds { get; init; }

    public string ChineseAdvice { get; init; } = string.Empty;
}

/// <summary>
/// Sequencing result. The default instance is Rejected with no entries
/// and no text. A sequence is an ordering and spacing assessment only:
/// it is never a landing clearance, and SequencedWithConflicts must
/// not be treated as permission to land.
/// </summary>
public sealed record ApproachSequenceResult
{
    public ApproachSequenceStatus Status { get; init; }
    public bool IsAccepted => Status == ApproachSequenceStatus.Sequenced;
    public IReadOnlyList<ApproachSequenceEntry> Entries { get; init; } = [];
    public IReadOnlyList<RunwayConflictIssue> Issues { get; init; } = [];

    /// <summary>Chinese explanation; empty when rejected.</summary>
    public string ChineseText { get; init; } = string.Empty;
}

/// <summary>Thresholds for <see cref="Services.ApproachSequenceEvaluator"/>.</summary>
public sealed record ApproachSequenceOptions
{
    /// <summary>Maximum evidence age; same 30 s rule as R04.06/R04.07.</summary>
    public TimeSpan EvidenceMaxAge { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Minimum touchdown separation between consecutive approaches,
    /// seconds. Same project design value as R04.07 (90 s, confirmed
    /// by lin); not a real-world procedure standard.
    /// </summary>
    public double MinTouchdownSeparationSeconds { get; init; } = 90;

    public void Validate()
    {
        if (EvidenceMaxAge <= TimeSpan.Zero
            || !double.IsFinite(MinTouchdownSeparationSeconds)
            || MinTouchdownSeparationSeconds <= 0
            || MinTouchdownSeparationSeconds > 3600)
            throw new ArgumentException("Invalid approach sequence options.");
    }
}
