namespace ChineseAiAtc.Core.Models;

public sealed record ReadbackVerificationResult
{
    public string? InstructionId { get; init; }
    public ReadbackStatus Status { get; init; }
    public IReadOnlyList<ReadbackMismatch> Mismatches { get; init; } =
        Array.Empty<ReadbackMismatch>();

    public bool IsAccepted => Status == ReadbackStatus.Correct;
}
