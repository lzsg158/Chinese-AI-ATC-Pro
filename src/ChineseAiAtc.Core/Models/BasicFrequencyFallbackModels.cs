namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Result origin for the phase 1A basic fallback. Formal means the existing
/// project frequency plan supplied every value; BasicFallback means at least
/// one missing value came from the project-authored generic pool; Degraded
/// means a structural input (plan/airport/city) was missing and the result is
/// an explicit, usable fallback rather than a complete formal plan.
/// </summary>
public enum BasicFallbackResolutionStatus
{
    FormalPlan,
    BasicFallback,
    Degraded
}

/// <summary>
/// One project-authored fictional role in the generic fallback pool. These
/// values are simulation-only placeholders, not real-world ATC assignments.
/// </summary>
public sealed record BasicFallbackPoolRole(
    AtcStation Station,
    string RoleKey,
    string PositionId,
    string DisplayName,
    decimal FrequencyMHz,
    decimal SpacingKHz,
    RadioUnit RadioUnit,
    string Origin);

/// <summary>
/// One airport/center seat resolved from the formal plan or the basic pool.
/// Source is the human-facing origin label; IssueCode is stable for callers.
/// </summary>
public sealed record BasicFallbackPositionResult(
    BasicFallbackResolutionStatus Status,
    string Source,
    AtcStation Station,
    string RequestedPositionId,
    string PositionId,
    string DisplayName,
    FrequencyAssignment Frequency,
    bool UsedFallback,
    string? IssueCode,
    string? Reason);

/// <summary>
/// One ordered handoff edge resolved from the formal plan or the basic
/// fallback chain. A fallback endpoint always forces a fallback edge.
/// </summary>
public sealed record BasicFallbackHandoffResult(
    string FromPositionId,
    string ToPositionId,
    bool UsedFallback,
    string Source,
    string? IssueCode,
    string? Reason);

/// <summary>
/// Deterministic ordered chain. Complete formal data keeps every position and
/// edge on the formal path; missing parts are filled from the basic pool and
/// the overall source is marked as basic fallback, never as a complete plan.
/// </summary>
public sealed record BasicFallbackChainResult(
    BasicFallbackResolutionStatus Status,
    string Source,
    string? RequestedAirportId,
    IReadOnlyList<BasicFallbackPositionResult> Positions,
    IReadOnlyList<BasicFallbackHandoffResult> Handoffs,
    IReadOnlyList<string> Issues)
{
    public bool UsedFallback => Status != BasicFallbackResolutionStatus.FormalPlan;
    public bool IsCompleteFormalChain => Status == BasicFallbackResolutionStatus.FormalPlan;
}
