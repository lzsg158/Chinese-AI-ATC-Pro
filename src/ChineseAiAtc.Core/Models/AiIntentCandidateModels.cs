namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Result of testing an AI-proposed intent against deterministic session data.
/// AI output is advisory; only an accepted intent can reach the phraseology engine.
/// </summary>
public enum AiIntentCandidateStatus
{
    NotNeeded,
    Accepted,
    NoCandidate,
    RejectedInvalidIntent,
    RejectedLowConfidence,
    RejectedInvalidValue,
    RejectedUntrustedInput,
    RejectedCallsignMismatch,
    RejectedConflictingField,
    RejectedMissingReportedValue,
    ProviderFailed,
    ProviderTimedOut
}

/// <summary>
/// Read-only context supplied to an AI language-understanding adapter.
/// It contains the pilot utterance and safe session context, not authority to change state.
/// </summary>
public sealed record AiIntentCandidateContext
{
    public string PilotMessage { get; init; } = string.Empty;
    public string AircraftCallsign { get; init; } = "未知呼号";
    public AtcStation ActiveStation { get; init; } = AtcStation.Unknown;
    public FlightPhase CurrentFlightPhase { get; init; } = FlightPhase.Unknown;
    public AtcPhraseologyLanguage Language { get; init; } = AtcPhraseologyLanguage.Chinese;
}

/// <summary>
/// Structured output proposed by an AI adapter. The object is a proposal only.
/// </summary>
public sealed record AiIntentCandidate
{
    public string? Callsign { get; init; }
    public AtcIntent Intent { get; init; } = AtcIntent.Unknown;
    public int? AltitudeFeet { get; init; }
    public int? SpeedKnots { get; init; }
    public int? HeadingDegrees { get; init; }
    public string? Runway { get; init; }
    public string? Route { get; init; }
    public double Confidence { get; init; }
}

/// <summary>
/// Auditable decision on one AI candidate. Proposed fields are retained only as bounded,
/// validated metadata; accepted candidates can contribute only an otherwise unknown intent.
/// </summary>
public sealed record AiIntentCandidateEvaluation
{
    public AiIntentCandidateStatus Status { get; init; } = AiIntentCandidateStatus.NoCandidate;
    public AtcIntent EffectiveIntent { get; init; } = AtcIntent.Unknown;
    public AtcIntent ProposedIntent { get; init; } = AtcIntent.Unknown;
    public double? ProposedConfidence { get; init; }
    public string ProviderId { get; init; } = "unknown";

    /// <summary>
    /// Deterministic fields the candidate conflicted with (audit only).
    /// Candidate values are never written back; the deterministic values
    /// stay authoritative and the conflict is marked untrusted here.
    /// </summary>
    public IReadOnlyList<AtcParsedField> ConflictingFields { get; init; } = [];
}

/// <summary>
/// Result of processing a pilot message with an optional AI candidate provider.
/// </summary>
public sealed record AiIntentCandidateProcessingResult
{
    public AiIntentCandidateEvaluation Evaluation { get; init; } = new();
    public AtcRequest EffectiveRequest { get; init; } = new();
    public AtcResponse Response { get; init; } = new();
}
