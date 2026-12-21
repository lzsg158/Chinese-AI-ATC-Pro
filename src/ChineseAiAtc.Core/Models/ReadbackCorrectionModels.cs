namespace ChineseAiAtc.Core.Models;

public enum ReadbackCorrectionStatus
{
    CorrectionRequired,
    NoCorrectionRequired,
    NoPendingInstruction,
    InvalidVerification
}

/// <summary>
/// A deterministic controller correction prompt derived from a verified readback result.
/// </summary>
public sealed record ReadbackCorrectionResult
{
    public string? InstructionId { get; init; }
    public ReadbackCorrectionStatus Status { get; init; }
    public AtcPhraseologyLanguage Language { get; init; } = AtcPhraseologyLanguage.Chinese;
    public IReadOnlyList<ReadbackMismatch> Mismatches { get; init; } =
        Array.Empty<ReadbackMismatch>();
    public string Text { get; init; } = string.Empty;

    public bool RequiresCorrection => Status == ReadbackCorrectionStatus.CorrectionRequired;
}
