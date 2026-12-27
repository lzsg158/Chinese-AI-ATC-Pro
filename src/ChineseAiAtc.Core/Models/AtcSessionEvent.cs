namespace ChineseAiAtc.Core.Models;

public enum AtcSessionEventType
{
    InitialControllerAssigned,
    PilotMessageReceived,
    ControllerResponseGenerated,
    ReadbackModeChanged,
    ReadbackInstructionAssigned,
    ReadbackAwaitingTrigger,
    ReadbackDispatched,
    ReadbackDispatchRejected,
    ReadbackVerified,
    ReadbackCorrectionGenerated,
    ReadbackPlaybackStarted,
    ReadbackPlaybackCompleted,
    ReadbackPlaybackFailed,
    ReadbackPlaybackCancelled,
    FlightPhaseTransitionRejected,
    FlightPhaseChanged,
    ControllerHandoffStarted,
    ControllerHandoffRejected,
    ControllerHandoffCompleted,
    ControllerHandoffCancelled,
    OperationalClearanceReviewRequested,
    OperationalClearanceReviewCompleted,
    OperationalClearanceReviewCancelled,
    AiIntentCandidateEvaluated,
    // Appended last so existing numeric values do not shift.
    SessionRestored,
    // First admission with a trusted initial phase; distinct from recovery.
    InitialFlightStateAssigned,
    // Appended last so persisted event values remain stable.
    ReadbackInstructionCancelled,
    OperationalClearancePhraseologyAuthorized
}

/// <summary>
/// Immutable, ordered audit event emitted by one ATC session.
/// Optional fields are populated according to the event type.
/// </summary>
public sealed record AtcSessionEvent
{
    public string EventId { get; init; } = Guid.NewGuid().ToString("N");
    public string SessionId { get; init; } = string.Empty;
    public long Sequence { get; init; }
    public DateTimeOffset Timestamp { get; init; }
    public AtcSessionEventType Type { get; init; }
    public string? CorrelationId { get; init; }
    public string? Callsign { get; init; }
    public string? Text { get; init; }
    public string? InstructionId { get; init; }
    public ReadbackMode? ReadbackMode { get; init; }
    public ReadbackTrigger? ReadbackTrigger { get; init; }
    public ReadbackDispatchStatus? ReadbackDispatchStatus { get; init; }
    public ReadbackStatus? ReadbackStatus { get; init; }
    public ReadbackCorrectionStatus? ReadbackCorrectionStatus { get; init; }
    public ReadbackPlaybackStatus? ReadbackPlaybackStatus { get; init; }
    public FlightPhaseTransitionStatus? PhaseTransitionStatus { get; init; }
    public FlightPhase? PreviousFlightPhase { get; init; }
    public FlightPhase? CurrentFlightPhase { get; init; }
    public ControllerHandoffStatus? HandoffStatus { get; init; }
    public AtcStation? FromStation { get; init; }
    public AtcStation? ToStation { get; init; }
    public decimal? FrequencyMHz { get; init; }
    public RadioUnit? RadioUnit { get; init; }
    public OperationalClearanceProposal? ClearanceProposal { get; init; }
    public ClearanceValidationResult? ClearanceValidation { get; init; }
    public AiIntentCandidateEvaluation? AiIntentCandidateEvaluation { get; init; }
    public AtcPhraseologyApprovalAudit? PhraseologyApproval { get; init; }
}

/// <summary>Records authorization of generated text, not speech or simulator execution.</summary>
public sealed record AtcPhraseologyApprovalAudit(
    string ApprovalId,
    AtcPhraseologyScenario Scenario,
    DateTimeOffset ApprovedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    long? ActivePlanVersion)
{
    internal static bool IsValidApprovalId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= 128 && !id.Any(char.IsControl);
}
