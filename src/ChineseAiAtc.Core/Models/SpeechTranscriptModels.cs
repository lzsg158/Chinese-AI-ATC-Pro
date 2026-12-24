namespace ChineseAiAtc.Core.Models;

public sealed record MandarinAviationNormalizationResult(
    string RawText,
    string NormalizedText,
    IReadOnlyList<string> Warnings,
    bool RequiresManualReview);

public enum SpeechTranscriptUpdateStatus
{
    RejectedNoActiveTurn,
    RejectedTurnMismatch,
    RejectedGenerationMismatch,
    RejectedEmptyText,
    RejectedInvalidConfidence,
    PartialAccepted,
    FinalAccepted,
    FinalRequiresManualReview,
}

public sealed record SpeechTranscriptUpdate(
    SpeechTranscriptUpdateStatus Status,
    string? PartialText,
    string? FinalRawText,
    string? FinalNormalizedText,
    bool RequiresManualReview,
    string Message);
